using UnityEngine;
using Random = UnityEngine.Random;

[System.Serializable]
public class ProjectileSaveData : UUObjectSaveData
{
    // Projectile-specific state
    public bool doDamage;
    public bool isPlayerProjectile;  // For collision layers and skill checks
    // the creature that shot it, by its object index on the missile's level; 0, none, for the
    // player's missiles and in an older save
    public int shooterIndex;
    public bool createdByCursedEntity;
    // what the player's launcher adds to the shot (RangedWeapon.AccuracyOfShot, DamageOfShot); 0 in an older save
    public int launcherAccuracy;
    public int launcherDamage;
}

public class Projectile : UUObject
{
    // false on the sling stone, arrow and bolt prefabs, armed when they are shot
    public bool doDamage = true;
    public GameObject hitEffect;
    public float hitEffectScale;

    public GameObject projectileOwner;
    public bool createdByCursedEntity = false;

    /// <summary>
    /// What the player's launcher adds to this shot: its Accuracy enchantment to the Missile roll that scales the
    /// damage, its Damage enchantment to the damage after the scale (RangedWeapon.AccuracyOfShot, DamageOfShot).
    /// </summary>
    [System.NonSerialized] public int launcherAccuracy;
    [System.NonSerialized] public int launcherDamage;
    
    [Tooltip("Radius of the projectile capsule for collision detection")]
    public float collisionRadius = 0.1f; // 0.2 on the spell projectiles
    
    [Tooltip("Half-length of the projectile capsule (from center to end)")]
    public float collisionHalfLength = 0.3f; // each projectile's prefab sets its own, 0 to 0.5

    public Vector3 oldPos = Vector3.zero;
    private Collider[] overlapCache = new Collider[8];
    private static readonly Collider[] burstCache = new Collider[32];

    // No quality is forced on missiles: sling stones, bolts and arrows join at any quality, as in the original
    // (Inventory.SameStackMergeIdentity()).

    /// <summary>
    /// The sling stone's picture fills only the bottom rows of its frame, 11 to 15 of 16 in
    /// OBJECTS.GR. In an inventory cell it lay on the cell's lower edge while a click on it lands
    /// in the middle, and carried on the cursor it showed below the point that clicks. In the pack
    /// and on the cursor it is drawn raised, its middle at a third of the frame's height; the world
    /// keeps the frame as it is, since there the stone rests on the floor.
    /// </summary>
    public override Texture2D GetInventoryTex()
    {
        Texture2D tex = base.GetInventoryTex();
        return type == EObjectType.SlingStone ? Raised(tex) : tex;
    }

    private static Texture2D raisedSource;
    private static Texture2D raised;

    private static Texture2D Raised(Texture2D source)
    {
        if (source == null || source == raisedSource)
        {
            return source == null ? null : raised;
        }

        raisedSource = source;
        raised = source;
        try
        {
            int w = source.width;
            int h = source.height;
            Color[] pixels = source.GetPixels();

            // The rows the picture covers. Texture rows count up from the bottom.
            int low = -1;
            int high = -1;
            for (int y = 0; y < h; ++y)
            {
                for (int x = 0; x < w; ++x)
                {
                    if (pixels[y * w + x].a > 0.0f)
                    {
                        if (low < 0)
                        {
                            low = y;
                        }
                        high = y;
                        break;
                    }
                }
            }

            int shift = low < 0 ? 0 : Mathf.RoundToInt(h / 3.0f - (low + high + 1) / 2.0f);
            if (shift <= 0)
            {
                return raised;
            }

            Color[] moved = new Color[pixels.Length];
            for (int y = 0; y + shift < h; ++y)
            {
                for (int x = 0; x < w; ++x)
                {
                    moved[(y + shift) * w + x] = pixels[y * w + x];
                }
            }

            raised = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = source.name + " (raised)",
                filterMode = source.filterMode,
                wrapMode = source.wrapMode
            };
            raised.SetPixels(moved);
            raised.Apply();
        }
        catch (UnityException)
        {
            // an unreadable texture: the stone keeps its frame as it was
        }

        return raised;
    }

    private void HitSomething()
    {
        // depending on missile skill you can keep more weapon projectiles
        // think of it like being better at finding and recovering them
        
        Skills.ESkillTestResult result = Skills.ESkillTestResult.Failure;

        if (type is EObjectType.SlingStone or EObjectType.Arrow or EObjectType.CrossbowBolt)
        {
            if (projectileOwner == PlayerObject.Player.gameObject)
            {
                result = Skills.GetResult(Skills.GetSkill(ESkill.Missile), 0);
            }
            else
            {
                result = Random.value < 0.7f ? Skills.ESkillTestResult.Failure : Skills.ESkillTestResult.Success;
            }
        }
        
        Rigidbody rb = transform.root.GetComponentInChildren<Rigidbody>();

        bool sank = false;
        if (type is EObjectType.Fireball or EObjectType.LightningBolt)
        {
            sank = Burst(GetContactPoint());
        }

        if (sank)
        {
            // Ours: on water the missile sinks with a splash, as a dropped object does, instead of
            // its burst
            SpawnSplash(DataLoader.sDataLoader.splash, DataLoader.sDataLoader.waterSplashParticle,
                rb != null ? rb.linearVelocity : Vector3.zero);
        }
        else if (hitEffect != null)
        {
            Vector3 offset = Vector3.zero;
            if (rb != null)
            {
                offset = hitEffectScale * rb.linearVelocity.normalized;
            }
            GameObject eff = Instantiate(hitEffect, transform.position - offset, transform.rotation);
            eff.transform.localScale = new Vector3(hitEffectScale, hitEffectScale, hitEffectScale);
        }

        if (type == EObjectType.Knife)
        {
            DropKnife();
        }
        else if (result < Skills.ESkillTestResult.Success)
        {
            Utils.DestroyItem(this);
        }
        else
        {
            if (rb != null)
            {
                // Stop the projectile (bounce a bit)
                rb.linearVelocity *= Random.Range(-0.1f, 0.0f);
                rb.useGravity = true; // for arrows/bolts so they fall and rest
            }
        }
    }

    /// <summary>
    /// How far the blast of a fireball or a lightning bolt reaches from where it stops. Ours: the
    /// original blasts the one tile, 3 m a side, where the missile comes to rest (UW.EXE 0x2be7f,
    /// 0x3abca), so how far it reaches depends on where in the tile it stops; a sphere around the
    /// point of contact reaches as far every way.
    /// </summary>
    private const float BurstRadius = 2.2f;

    /// <summary>Where a missile is born: 7/8 of a tile ahead of its launcher's centre (UW.EXE 0x282b1).</summary>
    private const float BirthDistance = 7.0f / 8.0f * Tile.xzScale;

    private static readonly RaycastHit[] roomCache = new RaycastHit[32];

    /// <summary>
    /// Whether a missile has room to leave its launcher. In the original every missile - a spell's,
    /// a bow's, a thrown one, a creature's - is born 7/8 of a tile ahead of its launcher's centre,
    /// and is not launched at all when its box there meets a wall, the floor or a body (UW.EXE
    /// 0x282b1, which all five launches of 0x27ef1 go through). Nothing else keeps a caster out of
    /// its own blast: the blast spares nobody, and no contact routine reads who launched the
    /// missile. Here the missile leaves from the hand, so the whole way out to that point has to be
    /// clear, and for a fireball or a lightning bolt far enough that the launcher is outside the
    /// burst's reach. The way is tested along the aim - a creature's up or down, the player's when
    /// he looks up - and not on the level of the hand, as it was until 28 December 2026: a fire elemental under a ledge four floor steps high, its
    /// view of the player clear, never threw its fireball, the level line from its jaw meeting the
    /// ledge's face (the user), and the player at the foot of a ledge, looking up over it, had no
    /// room to release a spell (fix 801). The original's point is not on the level either: it is
    /// raised by twice the missile's pitch (UW.EXE 0x27ef1 (missile_fire, MISSILE.C)) - the player's
    /// from the look, a creature's four times the height to its target over the distance (UW.EXE
    /// 0x1af71 (compute_trz_or_try_rather, AI.C)) - which puts it about on the line of the aim. With
    /// aimRadius, a creature's launch, the way is as wide as the missile: a mage's fireball struck
    /// the mage standing in front of it, a little off the line, and the burst killed it (fix 397).
    ///
    /// With <paramref name="target"/>, the one a creature launches at, two departures from the
    /// original, the user's choices of 28 December 2026 (fix 799). The original refuses the launch on
    /// the target's own body as on any other (UW.EXE 0x282b1 (push_missile, MISSILE.C)), so a spell is
    /// lost whenever the target comes near during the cast; with a cast that may start from 3.75 m and
    /// a refusal from about 3.5 m, an imp's was lost at every step the player took toward it, which he
    /// found too strict. So the target's body does not refuse a missile that does not burst - it
    /// leaves the hand and strikes at once - and a missile that bursts is refused by a body only where
    /// it would stop within the burst's reach of the launcher's own body (BurstsOnLauncher()). The
    /// distance from the hand asked half a metre more than that, the hand being ahead of the body: the
    /// caster was safe and the spell was lost all the same. A wall refuses as before, and also,
    /// for the player's missile as for a creature's, wherever the missile would stop within the
    /// burst's reach of its launcher: the floor by the feet, met at a slant beyond the distance.
    /// </summary>
    public static bool HasRoomToLaunch(EObjectType missileType, GameObject launcher, float launcherRadius,
        Vector3 start, Vector3 direction, float aimRadius = 0.0f, Transform target = null)
    {
        bool bursts = missileType is EObjectType.Fireball or EObjectType.LightningBolt;
        Vector3 aim = direction;
        if (aimRadius <= 0.0f && aim.y < 0.0f && !bursts)
        {
            // The player's launch with the look down is tested on the level, as it always was: along
            // the look the floor is within the distance, and a spell aimed at a rat at his feet would
            // have no room. Ours; the original's point goes down with the look. Not for a missile
            // that bursts: thrown at the floor by his feet it would burn him (the user, 28 December
            // 2026), so that one follows the look down to where it would stop.
            aim.y = 0.0f;
        }
        if (aim.sqrMagnitude < 1e-6f)
        {
            aim = launcher.transform.forward;
            aim.y = 0.0f;
        }
        aim.Normalize();

        float distance = BirthDistance;
        float bodyDistance;
        float sweep;
        Transform spared = null;
        CharacterController burstBody = null;
        if (bursts)
        {
            distance = Mathf.Max(distance, launcherRadius + BurstRadius + 0.1f);
            // a creature's is refused by a body only where it would burst on the creature
            bodyDistance = target != null ? 0.0f : distance;
            sweep = distance;
            if (launcher.TryGetComponent(out burstBody))
            {
                // as far as a missile can go and still stop within the burst's reach of the body
                sweep = Mathf.Max(sweep, BurstRadius + BurstMargin + burstBody.height + 2.0f * burstBody.radius);
            }
        }
        else
        {
            if (missileType is EObjectType.Arrow or EObjectType.CrossbowBolt or EObjectType.SlingStone)
            {
                // Ours, the user's choice of 14 October 2026: half the way for a bow's, a crossbow's
                // or a sling's missile, which cannot hurt its launcher, so that a creature in melee
                // can still be shot.
                distance /= 2.0f;
            }
            bodyDistance = distance;
            sweep = distance;
            spared = target != null ? target.root : null;
        }

        return IsWayClear(start, aimRadius > 0.0f ? aimRadius : 0.1f, aim, sweep, distance, bodyDistance,
            launcher.transform.root, spared, burstBody);
    }

    /// <summary>
    /// Whether a sphere passes from <paramref name="start"/> for <paramref name="sweep"/> without
    /// meeting the level within <paramref name="distance"/>, or a body within
    /// <paramref name="bodyDistance"/> other than the launcher's and the spared one, or, with
    /// <paramref name="burstBody"/>, the launcher's own, anything at all where a missile stopped
    /// by it would burst on the launcher (BurstsOnLauncher()).
    /// </summary>
    private static bool IsWayClear(Vector3 start, float radius, Vector3 direction, float sweep, float distance,
        float bodyDistance, Transform own, Transform spared, CharacterController burstBody)
    {
        int bodies = (1 << LayerMask.NameToLayer("Characters")) | (1 << LayerMask.NameToLayer("Player"));
        int count = Physics.SphereCastNonAlloc(start, radius, direction, roomCache, sweep,
            LayerMasks.EnvironmentAndCeiling | bodies, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; ++i)
        {
            Collider met = roomCache[i].collider;
            Transform root = met.transform.root;
            if (root == own || root == spared)
            {
                continue;
            }

            float travelled = roomCache[i].distance;
            bool body = (bodies & (1 << met.gameObject.layer)) != 0;
            if (travelled <= (body ? bodyDistance : distance)
                || (burstBody != null && BurstsOnLauncher(start + travelled * direction, burstBody)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What a burst is kept from its launcher's body by, over its own reach: the body's skin and a little more.</summary>
    private const float BurstMargin = 0.2f;

    /// <summary>
    /// Whether a fireball or a lightning bolt that stops at <paramref name="point"/> would catch its
    /// launcher: the burst is a sphere of BurstRadius there (Burst()), and the launcher's body its capsule.
    /// </summary>
    private static bool BurstsOnLauncher(Vector3 point, CharacterController body)
    {
        Vector3 centre = body.transform.TransformPoint(body.center);
        float half = Mathf.Max(0.0f, 0.5f * body.height - body.radius);
        Vector3 nearest = centre + Mathf.Clamp(point.y - centre.y, -half, half) * Vector3.up;
        return (point - nearest).magnitude - body.radius <= BurstRadius + BurstMargin;
    }

    /// <summary>
    /// How wide a missile is, as its prefab's collisionRadius has it: 0.1 m for the physical ones
    /// and the mage's knife, 0.2 m for the spells and the acid.
    /// </summary>
    public static float MissileRadius(EObjectType missileType)
    {
        return missileType is EObjectType.SlingStone or EObjectType.Arrow or EObjectType.CrossbowBolt or EObjectType.Knife
            ? 0.1f : 0.2f;
    }

    /// <summary>
    /// A fireball or a lightning bolt bursts where it stops, whatever stopped it - a wall, the floor,
    /// a door or a creature, after its direct hit. In the original these two have landing class 9
    /// (COMOBJ byte 7) and never bounce (elasticity 0), so a contact leaves them at rest, and a missile
    /// at rest of that class becomes an explosion or a splash and blasts its tile (UW.EXE 0x2be7f,
    /// 0x3abca, 0x35bca): every object there takes, rolled for each, 10d6 typed fire and magic from a
    /// fireball or 6d5 typed magic from a lightning bolt (the table at DS:0x9d3), straight through the
    /// damage gate, so no armour takes anything off it, and the one who cast it is not spared. On water
    /// it only splashes. A creature's missile hurts the creatures caught in it too, as its direct hit
    /// does. Ours: the objects lying there are left alone. Returns whether it stopped on water, where
    /// it does not burst.
    /// </summary>
    private bool Burst(Vector3 point)
    {
        Tile tile = LevelLoader.GetTile(point);
        if (tile != null && tile.GetFloorTerrain() == ETerrainType.Water && point.y < tile.GetFloorY(point.x, point.z) + 0.25f)
        {
            return true;
        }

        bool fireball = type == EObjectType.Fireball;
        bool playersMissile = projectileOwner == PlayerObject.Player.gameObject;
        int mask = fireball ? Resistance.Fire | Resistance.Magic : Resistance.Magic;
        int layers = (1 << LayerMask.NameToLayer("Characters")) | (1 << LayerMask.NameToLayer("Player"));
        int count = Physics.OverlapSphereNonAlloc(point, BurstRadius, burstCache, layers);
        Critter shooter = projectileOwner != null ? projectileOwner.GetComponent<Critter>() : null;
        for (int i = 0; i < count; ++i)
        {
            if (burstCache[i] is not CharacterController body)
            {
                continue;
            }
            if (shooter != null)
            {
                shooter.MissileHit(body.transform, otherIsMiss: false);
            }

            int damage = fireball ? Utils.DiceRoll(6, 10) : Utils.DiceRoll(5, 6);
            if (createdByCursedEntity)
            {
                damage /= 2;
            }

            PlayerObject player = body.GetComponent<PlayerObject>();
            if (player != null)
            {
                player.Damage(Skills.ESkillTestResult.Success, damage, EDamageType.Direct, mask);
                continue;
            }

            Critter critter = body.transform.root.GetComponent<Critter>();
            if (critter != null && critter.IsDamageable() && !SparedBy(critter.transform))
            {
                critter.TryDamage(damage, Skills.ESkillTestResult.Success, mask);
                if (playersMissile)
                {
                    critter.StruckByPlayer();
                }
                else if (shooter != null)
                {
                    critter.StruckByCreature(shooter);
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Where the missile met what stopped it: the wall or the floor along its last step if it ran
    /// into one, otherwise where it is.
    /// </summary>
    private Vector3 GetContactPoint()
    {
        Vector3 step = transform.position - oldPos;
        float length = step.magnitude;
        if (oldPos != Vector3.zero && length > 0.0f
            && Physics.Raycast(oldPos, step / length, out RaycastHit hit, length + collisionRadius, LayerMasks.EnvironmentAndCeiling))
        {
            return hit.point;
        }

        return transform.position;
    }

    /// <summary>When a spent knife disappears: 0 while it flies.</summary>
    private float knifeVanishAt;

    /// <summary>
    /// A mage's knife that has struck, or met anything, falls to the floor and disappears a moment
    /// later. Ours, the user's choice of 14 October 2026: it had no gravity in flight then, and
    /// bounced slowly off what it met and floated there. It flies in an arc now
    /// (Critter.KnifeSpeed).
    /// </summary>
    private void DropKnife()
    {
        doDamage = false;
        if (knifeVanishAt > 0.0f)
        {
            return;
        }
        knifeVanishAt = Time.time + KnifeVanishSeconds;
        Rigidbody rb = transform.root.GetComponentInChildren<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity *= Random.Range(-0.1f, 0.0f);
            rb.useGravity = true;
        }
    }

    private const float KnifeVanishSeconds = 1.5f;

    /// <summary>
    /// The knife is a rigid body, and a contact that the physics step resolved before Update()
    /// looked - against the player's capsule, say - bounced it back unseen: it now strikes or drops.
    /// </summary>
    public override void OnCollisionEnter(Collision collision)
    {
        base.OnCollisionEnter(collision);
        if (!doDamage || this == null)
        {
            return;
        }

        if (type != EObjectType.Knife)
        {
            // A creature's missile that the physics stopped against a wall or a floor before Update()
            // saw it there has missed all the same (Critter.MissileMissed()).
            if (projectileOwner != null && (LayerMasks.EnvironmentAndCeiling & (1 << collision.collider.gameObject.layer)) != 0
                && projectileOwner.TryGetComponent(out Critter shooter))
            {
                shooter.MissileMissed(transform.position);
            }
            return;
        }

        Transform root = collision.collider.transform.root;
        if (root.gameObject != projectileOwner && !SparedBy(root)
            && (root.GetComponent<PlayerObject>() != null || root.GetComponent<Critter>() != null))
        {
            HitSomething(root);
        }
        else
        {
            DropKnife();
        }
    }

    public override void Update()
    {
        base.Update();

        if (type == EObjectType.Knife && !doDamage)
        {
            // Also a spent knife from a save.
            DropKnife();
            if (Time.time >= knifeVanishAt)
            {
                Utils.DestroyItem(this);
                return;
            }
        }

        // Check for collisions using overlap detection
        if (doDamage && oldPos != Vector3.zero)
        {
            // Calculate point0 (back of projectile last frame) and point1 (front of projectile this frame)
            Vector3 point0 = oldPos - transform.forward * collisionHalfLength;
            Vector3 point1 = transform.position + transform.forward * collisionHalfLength;
            
            Debug.DrawLine(point0, point1, Color.red, 5.0f);
            
            // First check for character/player collisions using capsule overlap
            // player shouldn't collide with player
            int characterLayerMask = 1 << LayerMask.NameToLayer("Characters");
            if (projectileOwner != PlayerObject.Player.gameObject)
            {
                characterLayerMask |= 1 << LayerMask.NameToLayer("Player");
            }
            
            int numOverlaps = Physics.OverlapCapsuleNonAlloc(point0, point1, collisionRadius, overlapCache, characterLayerMask);
            
            for (int i = 0; i < numOverlaps; i++)
            {
                Collider col = overlapCache[i];
                if (col != null)
                {
                    // CharacterController components ARE returned by OverlapCapsuleNonAlloc!
                    CharacterController cc = col as CharacterController;
                    if (cc != null && cc.enabled && cc.gameObject != projectileOwner && cc.gameObject.activeSelf
                        && !SparedBy(cc.transform))
                    {
                        HitSomething(cc.transform);
                        oldPos = transform.position;
                        return; // Exit early after hitting a character
                    }
                }
            }
            
            // Then check for environment collisions using sphere overlap
            int environmentLayerMask = LayerMasks.EnvironmentAndCeiling;
            numOverlaps = Physics.OverlapCapsuleNonAlloc(point0, point1, collisionRadius, overlapCache, environmentLayerMask);
            
            for (int i = 0; i < numOverlaps; i++)
            {
                Collider col = overlapCache[i];
                if (col != null)
                {
                    Door door = col.GetComponentInParent<Door>();
                    if (door != null && projectileOwner == PlayerObject.Player.gameObject)
                    {
                        HitSomething(door.transform);
                        oldPos = transform.position;
                        return;
                    }

                    // Hit environment - stop projectile
                    DrawAxes(transform.position, Color.red, 5.0f);
                    doDamage = false;
                    if (projectileOwner != null && projectileOwner.TryGetComponent(out Critter shooter))
                    {
                        shooter.MissileMissed(transform.position);
                    }
                    HitSomething();
                    break;
                }
            }
        }
        
        oldPos = transform.position;
    }

    private void DrawAxes(Vector3 pos, Color col, float time)
    {
        Debug.DrawLine(pos - Vector3.up, pos + Vector3.up, col, time);
        Debug.DrawLine(pos - Vector3.left, pos + Vector3.left, col, time);
        Debug.DrawLine(pos - Vector3.back, pos + Vector3.back, col, time);
    }

    /// <summary>
    /// Whether the missile passes by a creature: one its launcher summoned (Critter.summonerIndex), so
    /// that a summoning mage's missiles do not strike what stands in its line of fire. Ours, the user's
    /// choice of 30 November 2026: the original's do (fix 662).
    /// </summary>
    private bool SparedBy(Transform body)
    {
        Critter critter = body.root.GetComponent<Critter>();
        return critter != null && critter.summonerIndex != 0 && projectileOwner != null
            && projectileOwner.TryGetComponent(out Critter launcher) && launcher.objectIndex == critter.summonerIndex;
    }

    private void HitSomething(Transform root)
    {
        if (doDamage && type == EObjectType.Knife && root.gameObject != projectileOwner
            && projectileOwner != null && projectileOwner.TryGetComponent(out Critter thrower))
        {
            // A mage's knife carries the mage's blow, its roll to hit and its damage (fix 608).
            thrower.KnifeBlowLands(root, transform.position.y);
            thrower.MissileHit(root);
            doDamage = false;
            HitSomething();
            return;
        }

        if (doDamage)
        {
            if (root.gameObject != projectileOwner)
            {
                int damage = GetDamage();

                // What kind of damage the missile does, which the target's resistances are
                // asked about once armour has had its share (UW.EXE 0x2b2bd to 0x258cf to
                // 0x24cb5, whose gate 0x25f0a filters): so Missile Protection stops ammunition and
                // the magic missile, and Flameproof a fireball.
                int mask = Resistance.OfMissile(type);

                PlayerObject player = root.GetComponent<PlayerObject>();
                if (player != null)
                {
                    // Missiles and melee share the damage routine in the original (UW.EXE
                    // 0x259e7 and 0x2527e), so armour soaks an arrow exactly as it soaks a
                    // swing, by the protection covering wherever it struck.
                    EBodyPart struck = player.PickBodyPart(transform.position.y);
                    int beforeArmour = damage;
                    damage = player.AbsorbWithArmour(damage, struck);
                    Critter.PlayBlowSoundOnPlayer(Critter.BlowEnd(beforeArmour, damage), struck, damage);
                    damage = PlayerObject.EasyCut(damage);
                    if (damage > 0)
                    {
                        player.Damage(Skills.ESkillTestResult.Success, damage, EDamageType.Damage, mask);
                    }
                }
                else
                {
                    Critter critter = root.GetComponent<Critter>();
                    if (critter != null)
                    {
                        // Same routine as a swing in the original (UW.EXE 0x259e7 and 0x2527e both
                        // call 0x24cb5), and the missile path picks a body part of its own before
                        // it gets there (0x25988), so a creature's armour soaks an arrow too.
                        int beforeArmour = damage;
                        damage = critter.AbsorbWithArmour(damage, transform.position.y);
                        critter.PlayBlowSound(Critter.BlowEnd(beforeArmour, damage), damage);
                        critter.TryDamage(damage, Skills.ESkillTestResult.Success, mask);
                        if (projectileOwner == PlayerObject.Player.gameObject)
                        {
                            critter.StruckByPlayer();
                        }
                        else if (projectileOwner != null && projectileOwner.TryGetComponent(out Critter launcher))
                        {
                            // across the ally divide the creature hit answers its launcher
                            critter.StruckByCreature(launcher);
                        }
                    }
                    else if (projectileOwner == PlayerObject.Player.gameObject)
                    {
                        Door door = root.GetComponentInParent<Door>();
                        if (door != null)
                        {
                            door.TryDamage(damage, Skills.ESkillTestResult.Success, mask);
                        }
                    }
                }

                if (projectileOwner != null && projectileOwner.TryGetComponent(out Critter shooter))
                {
                    shooter.MissileHit(root);
                }
                doDamage = false;
                HitSomething();
            }
        }
    }

    /// <summary>
    /// The Missile skill scales a physical missile's damage rather than adding to it, and the
    /// scale is a fraction of 256: 192 with no skill at all, eight more for every point of it.
    /// So an untrained shot does three quarters of the table's damage and a fully trained one
    /// a little over one and two thirds (UW.EXE 0x2b2ec-0x2b32b, read whole).
    /// </summary>
    private const int MissileScaleUntrained = 192;
    private const int MissileScalePerPoint = 8;
    private const int MissileScaleUnit = 256;

    /// <summary>
    /// Every shot the player takes rolls the skill at this difficulty, and only the two critical
    /// outcomes move the scale - by which the worst a trained archer can do is still better than
    /// the best an untrained one manages.
    /// </summary>
    private const int MissileRollDifficulty = 10;
    private const int MissileScaleCriticalFailure = -128;
    private const int MissileScaleCriticalSuccess = 192;

    /// <summary>
    /// The marker the missile table carries on the four physical projectiles. The original tests
    /// the row's third byte for exactly this before letting any of the character into the sum,
    /// which is how a fireball ends up owing nothing to the mage who cast it.
    /// </summary>
    private const int PhysicalMissileMarker = 0xC0;

    /// <summary>
    /// Nothing is ever rolled against a maximum lower than this: the routine that rolls the
    /// damage lifts one up to two before it starts (UW.EXE 0x24cd9). Melee shares that routine,
    /// but with this game's data only a scaled missile can arrive under two - a sling stone whose
    /// skill roll came out a critical failure below Missile 5 - so this is where it belongs. The
    /// unscaled rows are all five or more.
    /// </summary>
    private const int MinimumRolledMaximum = 2;

    /// <summary>
    /// The most damage one of the player's shots of this kind can do, for the panel under a
    /// launcher: the sum <see cref="GetMaxDamage"/> makes, on an ordinary roll of the skill. The
    /// two critical outcomes are left out because only the shot itself rolls them.
    /// </summary>
    public static int GetPlayerMaxDamage(EObjectType type)
    {
        if ((int)type < 16 || (int)type > 23)
        {
            return 0;
        }

        ObjectsData.MissileData row = DataLoader.sDataLoader.objectsData.missileStats[(int)type & 15];
        if (row.marker != PhysicalMissileMarker)
        {
            return row.damage;
        }

        int scale = MissileScaleUntrained + MissileScalePerPoint * Skills.GetSkill(ESkill.Missile);
        return Mathf.Max(MinimumRolledMaximum, row.damage * scale / MissileScaleUnit);
    }

    /// <summary>
    /// The most damage this shot can do, before the roll: the missile table's own byte, scaled
    /// by the Missile skill where the row allows it.
    /// </summary>
    private int GetMaxDamage()
    {
        // Object types 16-23 are the eight rows of the missile table that carry a damage value;
        // 24-31 are the launchers, whose byte reads 3 and means nothing.
        if ((int)type < 16 || (int)type > 23)
        {
            return 0;
        }

        ObjectsData.MissileData row = DataLoader.sDataLoader.objectsData.missileStats[(int)type & 15];

        // Neither a creature's shot nor a spell takes anything from the player's skill. The
        // original decides both at once: it scales only when the shot is the player's and the
        // row carries the physical marker.
        if (projectileOwner != PlayerObject.Player.gameObject || row.marker != PhysicalMissileMarker)
        {
            return row.damage;
        }

        int missile = Skills.GetSkill(ESkill.Missile);
        int scale = MissileScaleUntrained + MissileScalePerPoint * missile;
        switch (Skills.GetResult(missile + launcherAccuracy, MissileRollDifficulty))
        {
        case Skills.ESkillTestResult.CriticalFailure:
            scale += MissileScaleCriticalFailure;
            break;
        case Skills.ESkillTestResult.CriticalSuccess:
            scale += MissileScaleCriticalSuccess;
            break;
        }

        return Mathf.Max(MinimumRolledMaximum, row.damage * scale / MissileScaleUnit) + launcherDamage;
    }

    private int GetDamage()
    {
        int damage;

        if (type == EObjectType.Knife)
        {
            // A mage weapon this project added rather than the original: type 27 lands among the
            // launchers, which have no damage of their own. A mage's knife carries its blow instead
            // (Critter.KnifeBlowLands()); this roll is left to a knife whose thrower is gone.
            damage = Random.Range(3, 6);
        }
        else if (type == EObjectType.SlingStone && projectileOwner != null && projectileOwner.TryGetComponent(out Critter _))
        {
            // A creature's sling stone rolls 1d4+1 where the original's rolls 1d5 (UW.EXE 0x2b2bd
            // (missile_newhit, OBJPHYS.C), 0x24e4a (do_damage, COMBAT.C)): the goblin whirls its sling
            // once before each throw here, so it throws a seventh to a fifth less often than the original's
            // (UW.EXE 0x19eab (crit_missile_attack, AI.C), 0x1b138 (critter_ai, AI.C)), and each stone
            // that gets past the armour does a quarter more, which keeps its harm over a fight the
            // original's. The player's own stones keep the table's roll.
            damage = Random.Range(1, 5) + 1;
        }
        else
        {
            // The table byte is a maximum and the original rolls it down, the same way and with
            // the same helper melee damage uses - the two share the routine that finally takes
            // the hit points off (UW.EXE 0x2b2bd to 0x258cf to 0x24cb5, each read whole).
            damage = Utils.GetDamageRoll(GetMaxDamage());
        }

        if (createdByCursedEntity)
        {
            damage /= 2;
        }

        return damage;
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);
        
        if (data is ProjectileSaveData projData)
        {
            projData.doDamage = doDamage;
            projData.isPlayerProjectile = (projectileOwner == PlayerObject.Player?.gameObject);
            projData.shooterIndex = !projData.isPlayerProjectile && projectileOwner != null
                && projectileOwner.TryGetComponent(out Critter shooter) ? shooter.objectIndex : 0;
            projData.createdByCursedEntity = createdByCursedEntity;
            projData.launcherAccuracy = launcherAccuracy;
            projData.launcherDamage = launcherDamage;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        
        if (data is ProjectileSaveData projData)
        {
            doDamage = projData.doDamage;
            createdByCursedEntity = projData.createdByCursedEntity;
            launcherAccuracy = projData.launcherAccuracy;
            launcherDamage = projData.launcherDamage;
            
            // The player, or for now no one: the creature that shot it may not be restored yet, and
            // is found in PostLoadInitialize().
            projectileOwner = projData.isPlayerProjectile ? PlayerObject.Player.gameObject : null;
            pendingShooterIndex = projData.isPlayerProjectile ? 0 : projData.shooterIndex;
        }
    }

    /// <summary>The object index of the creature that shot this missile, read from a save and not yet looked up.</summary>
    private int pendingShooterIndex;

    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);

        // A creature's missile gets its shooter back, so the shooter hears of the hit or the miss and
        // is not struck by its own missile.
        if (restoredFromSave && pendingShooterIndex > 0)
        {
            if (LevelLoader.GetObj(pendingShooterIndex, levelIndex) is Critter shooter)
            {
                projectileOwner = shooter.gameObject;
            }
            pendingShooterIndex = 0;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        ProjectileSaveData data = new ProjectileSaveData();
        PopulateSaveData(data);
        
        return new ObjectSaveData
        {
            objectTypeName = GetType().Name,
            objectType = (int)type,
            objectIndex = objectIndex,
            level = levelIndex,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
            return;
        
        ProjectileSaveData data = JsonUtility.FromJson<ProjectileSaveData>(objData.jsonData);
        RestoreFromSaveData(data);
    }
}
