using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class CascadingSpellEffectSaveData : LevelObjectSaveData
{
    public int ownerObjectIndex;  // Track owner for damage attribution
    public bool isPlayerOwned;
    public string particlePrefabName;  // "SheetLightning" or "FlameWind"
    /// <summary>The tiles drawn, the time each is struck, and whether it has been; null in a save of the waves before.</summary>
    public int[] tileX;
    public int[] tileY;
    public float[] strikeTime;
    public bool[] struck;
    public float elapsed;
}

/// <summary>
/// Sheet Lightning and Flame Wind, as the user designed them on 15 and 16 December 2026 (fix 265): the storm strikes every
/// open tile of a 90 degree cone reaching seven tiles ahead of the caster that the caster can see, a wall or a closed
/// door hiding the rest, his own tile first, then those one tile away, two, and so on, so that it rolls away from him,
/// lightning or fire shown on each. Every creature on those tiles takes one blast of the original's (UW.EXE 0x35bca,
/// damage_square, SPELLS.C): Sheet Lightning 6d5 magic, halved four times in five, Flame Wind 10d6 fire and magic, whole
/// (UW.EXE 0x34a0e, sp_sheet_light, and 0x34a9b, sp_meteor; RollBlast()), no armour. The original's storm strikes only
/// 3d4 tiles of a 6 x 6 square four tiles ahead, Flame Wind each with its four neighbours, drawn a tile at a time with a
/// chance of the count left in 28, through walls (UW.EXE 0x3515a, nail_area, and 0x34d67, process_area): against nine
/// golems Sheet Lightning did about 4 to each a cast and Flame Wind about 36 (measured under DOSBox by the user, 17
/// December 2026). The caster takes nothing (the user's choice). This replaces Kweepa's nine points in three waves, each striking every
/// creature within 6 m for 8-11 or 14-17; his particles are kept, one on each tile.
/// </summary>
public class CascadingSpellEffect : LevelObject
{
    /// <summary>How far the cone reaches, in tiles: the far side of the original's square.</summary>
    private const float ReachTiles = 7.0f;

    /// <summary>Half the cone's width: 90 degrees in all, the original square's area (the user's choice, 14 December 2026).</summary>
    private const float HalfAngle = 45.0f;

    /// <summary>The time between one tile of distance and the next.</summary>
    private const float StepSeconds = 0.15f;

    /// <summary>How long a tile's flash stays.</summary>
    private const float ParticleSeconds = 1.5f;

    private MonoBehaviour owner;
    private bool byPlayer;
    private GameObject particlePrefab;
    private bool flameWind;

    private readonly List<Vector2Int> tiles = new();
    private readonly List<float> strikeTimes = new();
    private readonly List<bool> struck = new();
    private readonly List<GameObject> particles = new();
    private readonly List<float> particleTimes = new();
    private float elapsed;
    private bool initialized;

    private readonly Collider[] cachedColliders = new Collider[32];

    public void Initialize(MonoBehaviour ownerMono, bool isFlameWind)
    {
        owner = ownerMono;
        flameWind = isFlameWind;
        particlePrefab = flameWind ? Magic.sMagic.flameWindParticle : Magic.sMagic.sheetLightningParticle;

        byPlayer = owner == PlayerObject.Player;
        Vector3 origin = owner.transform.position;
        Vector3 eye = byPlayer ? PlayerObject.Player.mainCamera.transform.position : CasterEye(owner);
        Vector3 forward = byPlayer ? PlayerObject.Player.mainCamera.transform.forward : PlayerObject.Player.transform.position - origin;
        forward.y = 0.0f;
        forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : owner.transform.forward;

        Vector2Int home = Critter.TileOf(origin);
        List<Vector2Int> cone = new();
        int reach = Mathf.CeilToInt(ReachTiles);
        for (int x = home.x - reach; x <= home.x + reach; ++x)
        {
            for (int y = home.y - reach; y <= home.y + reach; ++y)
            {
                Tile t = LevelLoader.GetTile(x, y);
                if (t == null || t.type == 0)
                {
                    continue;
                }

                Vector3 to = TileCentre(new Vector2Int(x, y)) - origin;
                to.y = 0.0f;
                float tilesAway = to.magnitude / Tile.xzScale;
                bool ownTile = x == home.x && y == home.y;
                if (ownTile || (tilesAway <= ReachTiles && Vector3.Angle(forward, to) <= HalfAngle))
                {
                    cone.Add(new Vector2Int(x, y));
                }
            }
        }

        // every tile of the cone the caster sees, his own included
        foreach (Vector2Int tile in cone)
        {
            Vector3 point = StrikePoint(tile);
            bool ownTile = tile == home;
            if (!ownTile && !Sees(eye, point))
            {
                continue;
            }

            Vector3 flat = point - origin;
            flat.y = 0.0f;
            tiles.Add(tile);
            strikeTimes.Add(StepSeconds * Mathf.Round(flat.magnitude / Tile.xzScale));
            struck.Add(false);
        }

        initialized = true;
    }

    private static Vector3 CasterEye(MonoBehaviour caster)
    {
        CharacterController body = caster.GetComponentInChildren<CharacterController>();
        return body != null ? body.bounds.center + 0.5f * Vector3.up : caster.transform.position + Vector3.up;
    }

    private static Vector3 TileCentre(Vector2Int tile)
    {
        return new Vector3((tile.x + 0.5f) * Tile.xzScale, 0.0f, (tile.y + 0.5f) * Tile.xzScale);
    }

    /// <summary>Where a tile is struck and shown: a metre above its floor.</summary>
    private static Vector3 StrikePoint(Vector2Int tile)
    {
        Tile t = LevelLoader.GetTile(tile.x, tile.y);
        Vector3 floor = t != null ? t.GetCenter() : TileCentre(tile);
        return floor + Vector3.up;
    }

    private static bool Sees(Vector3 eye, Vector3 point)
    {
        Vector3 to = point - eye;
        float distance = to.magnitude;
        return distance < 0.01f || !Physics.Raycast(eye, to / distance, distance, LayerMasks.EnvironmentAndCeiling);
    }

    public void Stop()
    {
        CleanupAndDestroy();
    }

    public void Update()
    {
        if (!initialized || particlePrefab == null)
        {
            return;
        }

        elapsed += Time.deltaTime;
        bool waiting = false;
        for (int i = 0; i < tiles.Count; ++i)
        {
            if (struck[i])
            {
                continue;
            }
            if (strikeTimes[i] <= elapsed)
            {
                struck[i] = true;
                Strike(tiles[i]);
            }
            else
            {
                waiting = true;
            }
        }

        for (int i = particles.Count - 1; i >= 0; --i)
        {
            if (elapsed - particleTimes[i] >= ParticleSeconds)
            {
                if (particles[i] != null)
                {
                    Destroy(particles[i]);
                }
                particles.RemoveAt(i);
                particleTimes.RemoveAt(i);
            }
        }

        if (!waiting && particles.Count == 0)
        {
            CleanupAndDestroy();
        }
    }

    private void Strike(Vector2Int tile)
    {
        particles.Add(Instantiate(particlePrefab, StrikePoint(tile), Quaternion.identity));
        particleTimes.Add(elapsed);

        DamageTile(tile);
    }

    /// <summary>
    /// The kind of damage the blasts do: Flame Wind's are fire and magic, Sheet Lightning's magic
    /// alone (the original's table at DS:0x9d3, read by UW.EXE 0x35bca).
    /// </summary>
    private int DamageMask => flameWind ? Resistance.FlameWind : Resistance.SheetLightning;

    /// <summary>
    /// One blast, rolled for each creature: 10d6 or 6d5 (UW.EXE 0x35bca's table: ten d6, six d5). Sheet Lightning's is
    /// halved four times in five, about the odds that the original's 3d4 tiles miss the creature's tile (the user's
    /// design of 16 December 2026): about 11 a creature, where the original's does about 4 to each of a group of nine
    /// golems (measured under DOSBox by the user, 17 December 2026). Flame Wind's is whole: the original's 3d4 crosses
    /// of five tiles strike about every tile of its square once, so each creature of a group takes about one blast,
    /// 35 (measured the same day); a third halved left it weaker than the original's, and the user wanted it whole.
    /// </summary>
    private int RollBlast()
    {
        if (flameWind)
        {
            return Utils.DiceRoll(6, 10);
        }

        int roll = Utils.DiceRoll(5, 6);
        return Random.value < 4.0f / 5.0f ? (roll + 1) / 2 : roll;
    }

    // The creatures already struck, and the player: each takes one blast, on whichever of its tiles comes first.
    private readonly List<Critter> struckCritters = new();
    private bool struckPlayer;

    /// <summary>Every creature on the tile takes a blast, and the player too when a creature cast it; never the caster.</summary>
    private void DamageTile(Vector2Int tile)
    {
        int count = Physics.OverlapSphereNonAlloc(TileCentre(tile) + StrikePoint(tile).y * Vector3.up, Tile.xzScale,
                     cachedColliders, 1 << LayerMask.NameToLayer("Characters"));
        List<Critter> hit = new();
        for (int j = 0; j < count; j++)
        {
            Critter critter = cachedColliders[j].transform.root.GetComponent<Critter>();
            // not a body: a creature dying still has its collider, and it was struck again, its hit points
            // falling below zero and its pack alarm sounding from the corpse (fix 400)
            if (critter != null && (owner == null || critter != owner) && critter.IsDamageable() && !hit.Contains(critter)
                && !struckCritters.Contains(critter) && Critter.TileOf(critter.transform.position) == tile)
            {
                hit.Add(critter);
                struckCritters.Add(critter);
                critter.TryDamage(RollBlast(), Skills.ESkillTestResult.Success, DamageMask);
                if (byPlayer)
                {
                    critter.StruckByPlayer();
                }
            }
        }

        if (!byPlayer && !struckPlayer && Critter.TileOf(PlayerObject.Player.transform.position) == tile)
        {
            struckPlayer = true;
            // Neither armour nor the shield spells take anything off a blast: the original sends it
            // straight to the damage gate, past the blow routine, and only its kind can stop it
            // (UW.EXE 0x35bca).
            PlayerObject.Player.Damage(Skills.ESkillTestResult.Success, RollBlast(), EDamageType.Damage, DamageMask);
        }
    }

    private void CleanupAndDestroy()
    {
        foreach (GameObject go in particles)
        {
            if (go != null)
            {
                Destroy(go);
            }
        }
        particles.Clear();
        particleTimes.Clear();

        LevelLoader.worldObj.Remove(this);
        Destroy(gameObject);
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);

        if (data is CascadingSpellEffectSaveData effectData)
        {
            effectData.isPlayerOwned = byPlayer;
            if (!effectData.isPlayerOwned && owner is UUObject uuOwner)
            {
                effectData.ownerObjectIndex = uuOwner.objectIndex;
            }
            effectData.particlePrefabName = flameWind ? "FlameWind" : "SheetLightning";
            effectData.elapsed = elapsed;
            effectData.tileX = new int[tiles.Count];
            effectData.tileY = new int[tiles.Count];
            for (int i = 0; i < tiles.Count; ++i)
            {
                effectData.tileX[i] = tiles[i].x;
                effectData.tileY[i] = tiles[i].y;
            }
            effectData.strikeTime = strikeTimes.ToArray();
            effectData.struck = struck.ToArray();
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);

        if (data is not CascadingSpellEffectSaveData effectData)
        {
            return;
        }

        byPlayer = effectData.isPlayerOwned;
        if (byPlayer)
        {
            owner = PlayerObject.Player;
        }
        else if (effectData.ownerObjectIndex > 0)
        {
            UUObject ownerObj = LevelLoader.GetObj(effectData.ownerObjectIndex);
            if (ownerObj != null)
            {
                owner = ownerObj.GetComponent<MonoBehaviour>();
            }
        }

        flameWind = effectData.particlePrefabName == "FlameWind";
        particlePrefab = flameWind ? Magic.sMagic.flameWindParticle : Magic.sMagic.sheetLightningParticle;
        elapsed = effectData.elapsed;

        // A save of the waves before this rule has no tiles: the storm is over at the load. The flashes already
        // shown are not drawn again; the tiles still to come are struck on time.
        tiles.Clear();
        strikeTimes.Clear();
        struck.Clear();
        int n = effectData.tileX != null && effectData.tileY != null && effectData.strikeTime != null && effectData.struck != null
            ? Mathf.Min(Mathf.Min(effectData.tileX.Length, effectData.tileY.Length), Mathf.Min(effectData.strikeTime.Length, effectData.struck.Length))
            : 0;
        for (int i = 0; i < n; ++i)
        {
            tiles.Add(new Vector2Int(effectData.tileX[i], effectData.tileY[i]));
            strikeTimes.Add(effectData.strikeTime[i]);
            struck.Add(effectData.struck[i]);
        }

        initialized = true;
    }

    public override ObjectSaveData SaveToData()
    {
        CascadingSpellEffectSaveData data = new CascadingSpellEffectSaveData();
        PopulateSaveData(data);

        return new ObjectSaveData
        {
            objectTypeName = GetType().Name,
            objectType = 0,
            objectIndex = objectIndex,
            level = levelIndex,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
            return;

        CascadingSpellEffectSaveData data = JsonUtility.FromJson<CascadingSpellEffectSaveData>(objData.jsonData);
        RestoreFromSaveData(data);
    }
}
