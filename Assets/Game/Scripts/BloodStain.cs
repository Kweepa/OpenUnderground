using UnityEngine;
using UnityEngine.Rendering;

[System.Serializable]
public class BloodStainSaveData : UUObjectSaveData
{
    public int shape; // from 1; 0 in a save made before the shapes
    public float size;
}

/// <summary>
/// A stain of blood on the floor. A choice, the user's of 29 December 2026: the original has two flat pictures of 16
/// pixels, one red and one green, the last things drawn so among the 3D ones; here a stain is one of ten shapes, turned
/// and sized at random when it is made, and saved so. It is fresh and shiny under a creature just killed and dry in
/// the level's data; it dries when the body goes and leaves its remains (Critter.EnsureRemainsSpawnedOnce()), when the
/// player leaves the level, and at a load, which takes the bodies away as well, so no save says that one is fresh.
/// </summary>
public class BloodStain : UUObject
{
    private const float FloorAlignRayDistance = 3.0f;

    [Tooltip("The shapes when fresh, the big pool last: relief in red and green, thickness in blue, opacity in alpha.")]
    public Texture2D[] freshPictures;
    [Tooltip("The same shapes, in the same order, when dry.")]
    public Texture2D[] dryPictures;
    public Material redFresh;
    public Material redDry;
    public Material greenFresh;
    public Material greenDry;

    /// <summary>How many metres of floor a picture covers at size 1.</summary>
    private const float PictureSpan = 1.4f;

    private const float LeastSize = 0.85f;
    private const float GreatestSize = 1.15f;

    // By the weight of the original's creature (COMOBJ.DAT): the worms, slugs, rats, bats and the imp weigh 40 to 100,
    // a goblin 600, a man 800, the headless 1000, the trolls 1300 and 1600.
    private const int SmallCreatureWeight = 100;
    private const int BigCreatureWeight = 1300;
    private const float SmallCreatureStain = 0.7f;

    private static readonly int GroundProperty = Shader.PropertyToID("_Ground");
    private static readonly int PictureProperty = Shader.PropertyToID("_MainTex");

    private int shape;
    private float size;
    private bool fresh;
    private bool started;

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);

        transform.rotation = Quaternion.AngleAxis(360.0f * Random.value, Vector3.up) * transform.rotation;
    }
    
    /// <summary>
    /// The first time its level is entered with it, when it lies in its place: a stain with no shape yet, of the
    /// level's data or of an old save, draws one of all but the big pool, which is kept for the big creatures.
    /// </summary>
    protected void Start()
    {
        started = true;
        if (shape < 1 || shape > freshPictures.Length)
        {
            DrawShape(false, 1.0f);
        }
        Show();
    }

    /// <summary>The player is back on its level.</summary>
    protected void OnEnable()
    {
        if (started)
        {
            Dry();
        }
    }

    private void DrawShape(bool big, float scale)
    {
        shape = big ? freshPictures.Length : Random.Range(1, freshPictures.Length);
        size = scale * Random.Range(LeastSize, GreatestSize);
    }

    public void Dry()
    {
        if (fresh)
        {
            fresh = false;
            Show();
        }
    }

    private void Show()
    {
        if (cachedRenderer == null)
        {
            return;
        }

        bool green = type == EObjectType.BloodStainA;
        cachedRenderer.sharedMaterial = fresh ? (green ? greenFresh : redFresh) : (green ? greenDry : redDry);
        cachedRenderer.shadowCastingMode = ShadowCastingMode.Off;
        cachedRenderer.transform.localScale = new Vector3(PictureSpan * size, PictureSpan * size, 1.0f);

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetTexture(PictureProperty, (fresh ? freshPictures : dryPictures)[shape - 1]);
        block.SetVector(GroundProperty, LevelGround());
        cachedRenderer.SetPropertyBlock(block);
    }

    /// <summary>
    /// The ground the stain can be drawn on, its least x and z and its greatest: up to the side of its tile where the
    /// next one's floor is not level with it, or it would hang in the air over a ledge, and without end elsewhere.
    /// </summary>
    private Vector4 LevelGround()
    {
        const float far = 100000.0f;
        Vector4 ground = new Vector4(-far, -far, far, far);
        Vector3 at = transform.position;
        int tileX = Tile.GetTileX(at.x);
        int tileY = Tile.GetTileY(at.z);
        if (!IsLevelWith(tileX, tileY, at.x, at.z))
        {
            return ground; // not on the tile's floor: on a bridge
        }

        // a picture turned by 45 degrees reaches its corners
        float reach = 0.5f * Mathf.Sqrt(2.0f) * PictureSpan * size;
        float left = tileX * Tile.xzScale;
        float right = left + Tile.xzScale;
        float bottom = tileY * Tile.xzScale;
        float top = bottom + Tile.xzScale;
        float x0 = Mathf.Max(left, at.x - reach);
        float x1 = Mathf.Min(right, at.x + reach);
        float z0 = Mathf.Max(bottom, at.z - reach);
        float z1 = Mathf.Min(top, at.z + reach);
        if (at.x - reach < left && !(IsLevelWith(tileX - 1, tileY, at.x - reach, z0) && IsLevelWith(tileX - 1, tileY, left, z1)))
        {
            ground.x = left;
        }
        if (at.z - reach < bottom && !(IsLevelWith(tileX, tileY - 1, x0, at.z - reach) && IsLevelWith(tileX, tileY - 1, x1, bottom)))
        {
            ground.y = bottom;
        }
        if (at.x + reach > right && !(IsLevelWith(tileX + 1, tileY, at.x + reach, z0) && IsLevelWith(tileX + 1, tileY, right, z1)))
        {
            ground.z = right;
        }
        if (at.z + reach > top && !(IsLevelWith(tileX, tileY + 1, x0, at.z + reach) && IsLevelWith(tileX, tileY + 1, x1, top)))
        {
            ground.w = top;
        }
        return ground;
    }

    /// <summary>
    /// Whether the floor of a tile, at a point of it, is on the plane the stain lies on, and not water or lava.
    /// </summary>
    private bool IsLevelWith(int tileX, int tileY, float px, float pz)
    {
        const float tolerance = 0.03f;
        Tile tile = LevelLoader.GetTile(levelIndex, tileX, tileY);
        if (tile == null || tile.type == 0 || tile.GetFloorTerrain() is ETerrainType.Water or ETerrainType.Lava)
        {
            return false;
        }

        Vector3 at = transform.position;
        Vector3 up = transform.up;
        float plane = at.y - (up.x * (px - at.x) + up.z * (pz - at.z)) / Mathf.Max(up.y, 0.1f);
        return Mathf.Abs(tile.GetStandingFloorY(px, pz) - plane) < tolerance;
    }

    private static void AlignTransformToFloorBelow(Transform t)
    {
        if (Physics.Raycast(t.position + Vector3.up, Vector3.down, out RaycastHit r, FloorAlignRayDistance,
                LayerMasks.EnvironmentOnly))
        {
            t.position = r.point;
            t.rotation = Quaternion.FromToRotation(t.up, r.normal) * t.rotation;
        }
    }

    /// <summary>
    /// Raycast down from above worldPosition; returns false if nothing solid within range (avoids mid-air stains).
    /// </summary>
    private static bool TryProbeFloorBelow(Vector3 worldPosition, out RaycastHit hit)
    {
        return Physics.Raycast(worldPosition + Vector3.up, Vector3.down, out hit, FloorAlignRayDistance,
            LayerMasks.EnvironmentOnly);
    }

    /// <summary>
    /// Uses the tile under the hit point (floor texture / terrain mapping) — no blood on water or lava.
    /// </summary>
    private static bool IsFloorTerrainOkForBloodstain(RaycastHit floorHit)
    {
        Tile tile = LevelLoader.GetTile(floorHit.point);
        if (tile == null)
        {
            return false;
        }

        ETerrainType terrain = tile.GetFloorTerrain();
        return terrain != ETerrainType.Water && terrain != ETerrainType.Lava;
    }

    /// <summary>
    /// Raycast down from above the current position and snap to the floor with up aligned to hit normal.
    /// </summary>
    public void AlignDecalToFloorBelow()
    {
        AlignTransformToFloorBelow(transform);
    }

    public override void WorldInitialize(Tile t, int tx, int ty)
    {
        base.WorldInitialize(t, tx, ty);
        AlignDecalToFloorBelow();
    }

    /// <summary>
    /// Spawns a bloodstain for a dead critter when its splat type is red or green blood: a fresh one, small under a
    /// small creature, the big pool under a big one. Returns it, or null.
    /// </summary>
    public static BloodStain TrySpawnDeathStain(Vector3 worldPosition, EObjectType creature, int remains, int blood)
    {
        if (LevelLoader.sLevelLoader == null)
        {
            return null;
        }

        EParticleType pt = Utils.MapRemainsToParticleType(remains, blood);
        EObjectType? stainType = pt switch
        {
            EParticleType.BloodSplat => EObjectType.BloodStainB,
            EParticleType.PoisonSplat => EObjectType.BloodStainA,
            _ => null
        };

        if (stainType == null)
        {
            return null;
        }

        if (!TryProbeFloorBelow(worldPosition, out RaycastHit floorProbe)
            || !IsFloorTerrainOkForBloodstain(floorProbe))
        {
            return null;
        }

        BloodStain stain = LevelLoader.CreateObjectOfType(stainType.Value) as BloodStain;
        if (stain == null)
        {
            return null;
        }

        int loadedLevel = LevelLoader.sLevelLoader.loadedLevel;
        // Decals are worldObj-only — not lev.ark objects[] entries (objectIndex 0; CreateObjectOfType sets originalLevel 0).
        stain.objectIndex = 0;
        stain.levelIndex = loadedLevel;
        stain.used = true;
        stain.transform.position = worldPosition;
        stain.PostLoadInitialize();
        stain.transform.position = floorProbe.point;
        stain.transform.rotation = Quaternion.FromToRotation(stain.transform.up, floorProbe.normal) * stain.transform.rotation;
        int weight = DataLoader.sDataLoader.comObjProps[(int)creature].massStuff >> 4;
        stain.fresh = true;
        stain.DrawShape(weight >= BigCreatureWeight, weight <= SmallCreatureWeight ? SmallCreatureStain : 1.0f);
        LevelLoader.AddToWorld(stain);
        return stain;
    }

    public override string GetUnderCursorName()
    {
        return null;
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);
        if (data is BloodStainSaveData stainData)
        {
            stainData.shape = shape;
            stainData.size = size;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        if (data is BloodStainSaveData stainData)
        {
            shape = stainData.shape;
            size = stainData.size;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        BloodStainSaveData data = new BloodStainSaveData();
        PopulateSaveData(data);

        return new ObjectSaveData
        {
            objectName = name,
            objectTypeName = GetType().Name,
            objectType = (int)type,
            objectIndex = objectIndex,
            level = levelIndex,
            originalLevel = originalLevel,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
        {
            return;
        }

        RestoreFromSaveData(JsonUtility.FromJson<BloodStainSaveData>(objData.jsonData));
    }
}
