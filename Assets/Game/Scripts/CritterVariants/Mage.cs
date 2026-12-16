// Mage.cs

using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Scripts.CritterVariants
{
    public enum ERobeColor
    {
        Red,
        Blue,
        Yellow,
        Fancy
    }

    public enum ESkinColor
    {
        Light,
        Medium,
        Dark
    }

    public enum EFacialHair
    {
        None,
        Mustache,
        Beard
    }

    public enum EFringe
    {
        None,
        Present
    }
    
    public enum EMageHairColour
    {
        LightGrey,
        DarkGrey,
        Black,
        Golden
    }

    public enum EMageEyeColour
    {
        Blue,
        Brown,
        Yellow,
        Red
    }

    [Serializable]
    public struct MageCustomization
    {
        public string name;
        [FilterableEnumList]
        public EWhoAmI whoami;
        public ERobeColor robeColor;
        public ESkinColor skinColor;
        public EFacialHair facialHair;
        public EFringe fringe;
        public EMageHairColour hairColor;
        public EMageEyeColour eyeColor;
        public bool hasGlasses;
    }

    public class Mage : Caster
    {
        // GameObjects for different parts of the mage model
        public GameObject robes;
        public GameObject[] skin;
        public GameObject eyebrows;
        public GameObject eyes;
        public GameObject glasses;
        public GameObject fringe;
        public GameObject[] mustache;
        public GameObject beard;
        public GameObject staff; // A mage's weapon

        // Material arrays to be assigned in the Unity Editor
        public Material[] robeMats;
        public Material[] skinMats;
        public Material[] hairMats;
        public Material[] eyeMats;
        public Material[] eyebrowMats;

        // Array of pre-defined customizations
        public MageCustomization[] customizations;

        protected override string[] GetAttackCandidateStates()
        {
            if (type == EObjectType.Tyball)
            {
                return movementType == EMovementType.Flying
                    ? new[] { "Cast_Fly", "Throw_Knife_Fly" }
                    : new[] { "Cast1", "Cast2", "Throw_Knife" };
            }
            // In the melee band a mage throws its knife, or strikes with its staff; it casts from
            // farther off (GetCastStates()).
            else if (HasStaff)
            {
                return new[] { "Thrust" };
            }

            return new[] { "Throw_Knife" };
        }

        protected override string[] GetCastStates()
        {
            return HasStaff ? new[] { "Cast" } : base.GetCastStates();
        }

        private bool HasStaff => type is EObjectType.MageB or EObjectType.MageF;

        protected override void ChangeAnimation(string animationName)
        {
            if (type == EObjectType.Tyball && movementType == EMovementType.Flying && animationName != "Attack")
            {
                // his cast from afar in the air is the clip of his cast in the air (Caster.ChangeAnimation() picks
                // Cast1 or Cast2 on the ground)
                base.ChangeAnimation(animationName == "ProjectileAttack" ? "Cast_Fly" : animationName + "_Fly");
                return;
            }
            base.ChangeAnimation(animationName);
        }

        /// <summary>
        /// Sets the material for a specific GameObject's renderer.
        /// </summary>
        private void SetPartMaterial(GameObject part, Material mat)
        {
            if (part != null)
            {
                SkinnedMeshRenderer skinned = part.GetComponent<SkinnedMeshRenderer>();
                if (skinned != null)
                {
                    skinned.material = mat;
                }
            }
        }

        /// <summary>
        /// Applies the full set of customizations to the mage model.
        /// </summary>
        private void Customize(MageCustomization cust)
        {
            // Set materials for parts that are always visible
            SetPartMaterial(robes, robeMats[(int)cust.robeColor]);
            foreach (GameObject go in skin)
            {
                SetPartMaterial(go, skinMats[(int)cust.skinColor]);
            }
            SetPartMaterial(eyes, eyeMats[(int)cust.eyeColor]);

            // Determine hair material and apply to all hair-related parts
            Material hairMat = hairMats[(int)cust.hairColor];
            SetPartMaterial(fringe, hairMat);
            SetPartMaterial(mustache[0], hairMat);
            SetPartMaterial(mustache[1], hairMat);
            SetPartMaterial(beard, hairMat);
            SetPartMaterial(eyebrows, eyebrowMats[(int)cust.hairColor]);

            // Enable/disable optional parts
            if (fringe != null)
            {
                cachedVisibilityGroup.SetGameObjectState(fringe, cust.fringe == EFringe.Present);
            }

            if (mustache[0] != null && mustache[1] != null)
            {
                cachedVisibilityGroup.SetGameObjectState(mustache[0], cust.facialHair == EFacialHair.Beard);
                cachedVisibilityGroup.SetGameObjectState(mustache[1], cust.facialHair == EFacialHair.Mustache);
            }

            if (beard != null)
            {
                cachedVisibilityGroup.SetGameObjectState(beard, cust.facialHair == EFacialHair.Beard);
            }

            // Set staff visibility once. It will not change based on state.
            if (staff != null)
            {
                cachedVisibilityGroup.SetGameObjectState(staff, type is EObjectType.MageB or EObjectType.MageF);
            }

            if (glasses != null)
            {
                cachedVisibilityGroup.SetGameObjectState(glasses, cust.hasGlasses);
            }
        }

        /// <summary>
        /// Initializes the critter's appearance after it has been loaded.
        /// </summary>
        public override void PostLoadInitialize(bool restoredFromSave = false)
        {
            base.PostLoadInitialize(restoredFromSave);

            bool foundSpecific = false;
            if (whoami != EWhoAmI.None)
            {
                // Look for a pre-defined customization matching this critter's identity
                foreach (MageCustomization cust in customizations)
                {
                    if (cust.whoami == whoami)
                    {
                        foundSpecific = true;
                        Customize(cust);
                        break;
                    }
                }
            }

            // If no specific customization was found, create a random one
            if (!foundSpecific)
            {
                // Generate deterministic seed from level and objectIndex for consistent appearance
                int level = originalLevel != 0 ? originalLevel : levelIndex;
                int deterministicSeed = (level * 1024) + objectIndex;
                // Put the game's own random sequence back afterwards: every roll in the game draws
                // from this generator, and left seeded, each load would leave it at the seed of the
                // last creature set up, so the rolls after a reload would repeat.
                Random.State gameRandom = Random.state;
                Random.InitState(deterministicSeed);
                
                MageCustomization cust;

                cust.name = "Random";
                cust.whoami = whoami;
                cust.robeColor = (ERobeColor)Random.Range(0, 3); // don't randomly choose the fancy robe
                cust.skinColor = Utils.RandomEnum<ESkinColor>();
                cust.facialHair = Random.value < 0.9f ? EFacialHair.Beard : EFacialHair.None;
                cust.fringe = Random.value < 0.8f ? EFringe.None : EFringe.Present;
                cust.hairColor = Utils.RandomEnum<EMageHairColour>();
                cust.eyeColor = Random.value < 0.5f ? EMageEyeColour.Blue : EMageEyeColour.Brown;
                cust.hasGlasses = Random.value < 0.2f;

                Customize(cust);
                Random.state = gameRandom;
            }
        }

        protected override void SetState(EState newState)
        {
            base.SetState(newState);

            switch (newState)
            {
            case EState.Die:
                if (staff != null)
                {
                    // Hide staff when dead to avoid confusion with loot
                    cachedVisibilityGroup.SetGameObjectState(staff, false);
                }
                break;
            }
        }

        protected override void LaunchProjectile()
        {
            // The staff's thrust is a blow: its clip calls the projectile event and has no type of
            // its own, so it threw the last spell again.
            if (HasStaff && state == EState.Attack)
            {
                TryDamageTarget();
                return;
            }

            // The summoning mage's third spell (Critter.ChooseCastSpell()): a creature instead of a missile.
            if (state == EState.ProjectileAttack && castSpell == SpellSummonMonster)
            {
                if (SummonMonster() != null)
                {
                    Utils.PlayClipOccluded(Magic.sMagic.castSpellSound[(int)Magic.ESpell.SummonMonster], transform.position);
                }
                return;
            }

            base.LaunchProjectile();
        }

        /// <summary>How far ahead the summoned creature appears: twelve eighths of a tile (UW.EXE 0x351e5).</summary>
        private const float SummonDistance = 1.5f * Tile.xzScale;

        /// <summary>How far the summoning turns from the mage's heading, either way: 13 of 256 of a turn.</summary>
        private const float SummonSpreadDegrees = 13.0f * 360.0f / 256.0f;

        /// <summary>
        /// Summon Monster cast by a mage, as the original casts it (UW.EXE 0x351e5, creat_spell, SPELLS.C,
        /// mode 4): only the mage whose third spell it is, type 106, on any level, with no limit. The type is
        /// 64 + n + rand() % n, n four times the dungeon level and at least 2, drawn again for one with no hit
        /// points, one with bit 1 of byte 0x0a, one that swims, and 123 and 124; it appears 1.5 tiles ahead,
        /// the heading turned by up to 13/256 of a turn, if there is room, hostile and heading for the
        /// player. Its mark (summonerIndex) lets the mage's missiles pass through it and takes it away when
        /// the mage dies, both ours (fix 662). This
        /// replaces the remake's summoning of every mage on level 4, 30% of its casts and three at most,
        /// from a list of five: the user's choice of 30 November 2026, fix 266.
        /// </summary>
        private Critter SummonMonster()
        {
            EObjectType monsterType = SummonedType();
            if (monsterType == 0)
            {
                return null;
            }

            // The original's spot, ahead; with the defensive spells' option, in close combat the player stands
            // there, so the mage's left and right are tried after it (ours, the user's rule of 30 November 2026).
            Vector3 ahead = Quaternion.AngleAxis(Random.Range(-SummonSpreadDegrees, SummonSpreadDegrees), Vector3.up) * transform.forward;
            Vector3[] headings = PlayerInput.CreatureDefensiveSpells
                ? new[] { ahead, Quaternion.AngleAxis(90.0f, Vector3.up) * ahead, Quaternion.AngleAxis(-90.0f, Vector3.up) * ahead }
                : new[] { ahead };
            Vector3 spawnPos = Vector3.zero;
            bool found = false;
            foreach (Vector3 heading in headings)
            {
                if (SummonSpot(heading, out spawnPos))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                // no room: the original makes nothing, and says nothing for a creature's cast
                return null;
            }

            // its hit points as the original rolls a new creature's: the average times 16 to 39 over 32
            // (UW.EXE 0x7010e, creature_obj_init, CREATURE.C)
            int hitPoints = getStats(monsterType).AvgHit * (Random.Range(0, 24) + 16) / 32;
            Critter monster = CreateFromStats(monsterType, EAttitude.Hostile, hitPoints);
            if (monster == null)
            {
                return null;
            }
            monster.transform.position = spawnPos;
            monster.x = Tile.GetSubTileX(spawnPos.x);
            monster.y = Tile.GetSubTileY(spawnPos.z);
            LevelLoader.AddToWorld(monster);
            monster.WorldInitialize();
            monster.PostLoadInitialize();
            if (monster.movementType == EMovementType.Flying)
            {
                spawnPos.y += 2.0f;
            }
            monster.transform.position = spawnPos; // Reposition after WorldInitialize snaps to tile corner
            monster.xhome = Tile.GetTileX(spawnPos.x);
            monster.yhome = Tile.GetTileY(spawnPos.z);
            monster.attitude = EAttitude.Hostile;
            monster.attackTarget = PlayerObject.Player.GetComponent<Critter>();
            monster.summonerIndex = objectIndex;
            ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, spawnPos);
            return monster;
        }

        /// <summary>
        /// Where a summoned creature appears along a heading: 1.5 tiles out, on the floor there, with no wall
        /// on the way and no body in the spot (the original's can_place, UW.EXE 0x351e5).
        /// </summary>
        private bool SummonSpot(Vector3 heading, out Vector3 spawnPos)
        {
            heading.y = 0.0f;
            heading.Normalize();
            spawnPos = transform.position + heading * SummonDistance;
            if (Physics.Raycast(transform.position + Vector3.up, heading, SummonDistance + 0.5f, LayerMasks.EnvironmentAndCeiling))
            {
                return false;
            }
            if (Physics.Raycast(spawnPos + Vector3.up * 2.0f, Vector3.down, out RaycastHit hit, 5.0f, LayerMasks.EnvironmentOnly))
            {
                spawnPos = hit.point + Vector3.up * 0.1f;
            }
            int bodies = (1 << LayerMask.NameToLayer("Characters")) | (1 << LayerMask.NameToLayer("Player"));
            return !Physics.CheckSphere(spawnPos + Vector3.up, 0.5f, bodies);
        }

        /// <summary>The type a summoning makes on this level, 0 if none can be found (UW.EXE 0x351e5).</summary>
        private static EObjectType SummonedType()
        {
            int n = Mathf.Max(2, LevelLoader.sLevelLoader.loadedLevel * 4);
            for (int tries = 0; tries < 100; ++tries)
            {
                int t = 64 + n + Random.Range(0, n);
                if (t >= 128 || t == (int)EObjectType.Tyball || t == (int)EObjectType.SlasherOfVeils)
                {
                    continue;
                }
                ObjectsData.CritterData stats = getStats((EObjectType)t);
                // byte 0x0a: bit 1, and bit 6 the swimmers
                if (stats.AvgHit == 0 || (stats.Passive & 0x02) != 0 || (stats.Passive & 0x40) != 0)
                {
                    continue;
                }
                return (EObjectType)t;
            }
            return 0;
        }

        public override void Update()
        {
            base.Update();

            if (type != EObjectType.Tyball)
            {
                switch (state)
                {
                case EState.Die:
                    {
                        float t = Mathf.Min(stateTime, 1.0f);
                        // s-curve
                        float ease = 3.0f * t * t - 2.0f * t * t * t;
                        float yScale = 1.0f - 0.9f * ease;
                        transform.localScale = new Vector3(1.0f, yScale, 1.0f);
                    }
                    break;
                }
            }
            else
            {
                // force Tyball to be hostile, despite the conversation changing it to Upset
                attitude = EAttitude.Hostile;
            }
        }
    }
}
