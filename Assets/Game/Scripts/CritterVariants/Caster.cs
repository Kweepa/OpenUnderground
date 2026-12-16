using UnityEngine;

namespace Game.Scripts.CritterVariants
{
    public class Caster : Critter
    {
        // base class of Mage and Sorceress to add particle effects when firing projectile

        public GameObject electricEffect;
        public GameObject leftHand;
        public GameObject rightHand;
        public GameObject knife;

        private bool effectsActive;

        // Every caster keeps its distance and casts, Tyball too, as the original's (his row has bit 0 of byte 0x2d,
        // crit_offense, AI.C): he ran at the player to fight hand to hand, where his fireball had no room to leave
        // (the user's report of 17 December 2026; Kweepa's had kept him close). A mage on level 7 with the orb whole
        // has no magic to cast.
        protected override bool CastsFromRange => !MagicTakenByTheOrb;

        /// <summary>The states that cast a spell, from afar; GetAttackCandidateStates() has those for the melee band.</summary>
        protected virtual string[] GetCastStates()
        {
            return new[] { "Cast1", "Cast2" };
        }

        protected override void ChangeAnimation(string animationName)
        {
            if (animationName == "ProjectileAttack" && CastsFromRange)
            {
                string[] castStates = GetCastStates();
                animationName = castStates.Length == 1 || castSpell < 0
                    ? castStates[Random.Range(0, castStates.Length)]
                    : CastStateFor(castSpell);
            }
            base.ChangeAnimation(animationName);
        }

        /// <summary>
        /// The clip of a staffless caster for the spell it casts: Cast1 throws from the hands at the chest
        /// (the fireball's clip), Cast2 sweeps them with the crackle between (the lightning bolt's, and
        /// here the magic missile's too). A spell that does nothing, the third slot's heal, is cast with
        /// the first, which has no crackle.
        /// </summary>
        private static string CastStateFor(int spell)
        {
            return MissileOfSpell(spell) is EObjectType.LightningBolt or EObjectType.MagicMissile ? "Cast2" : "Cast1";
        }

        // Every caster rolls its spell as the original does (Critter.ChooseCastSpell()): mage 115 too, Sheet
        // Lightning and Flame Wind, and Tyball, Fireball and Sheet Lightning, now that those two spells strike as
        // the original's (fix 265; until then their clips chose, the user's choice of 30 November 2026).

        private void EffectsEvent(int active)
        {
            if (electricEffect != null)
            {
                effectsActive = active > 0;
                cachedVisibilityGroup.SetGameObjectState(electricEffect, effectsActive);
            }
        }

        protected override void SetState(EState newState)
        {
            switch (state)
            {
            case EState.ProjectileAttack:
                // turn off effects
                EffectsEvent(0);
                break;
            case EState.Attack:
                // hide knife
                ShowKnifeEvent(0);
                break;
            }

            base.SetState(newState);

            if (newState == EState.ProjectileAttack)
            {
                // the crackle of the sweeping clip in the colour of the spell it casts: Magic Arrow's
                // violet, the lightning bolt's own blue (the user's choice of 30 November 2026)
                TintCrackle(electricEffect, MissileOfSpell(castSpell) == EObjectType.MagicMissile ? MagicArrowColour : null);
            }
        }

        protected override Vector3 GetProjectileLaunchPosition(bool estimate)
        {
            if (estimate)
            {
                return transform.position + 0.5f * Vector3.up;
            }
            switch (projectileType)
            {
            case 0:
                return rightHand.transform.position;
            case 1:
            case 2:
                return 0.5f * (leftHand.transform.position + rightHand.transform.position);
            case 3:
                return knife.transform.position;
            }
            return transform.position + 0.5f * Vector3.up;
        }

        public override void Update()
        {
            base.Update();

            if (electricEffect != null && leftHand != null && rightHand != null && effectsActive)
            {
                electricEffect.transform.position = 0.5f * (leftHand.transform.position + rightHand.transform.position);
            }
        }

        private int projectileType;

        private void ProjectileTypeEvent(int _projectileType)
        {
            projectileType = _projectileType;
        }

        protected override EObjectType GetProjectileType()
        {
            // A cast throws the spell rolled for it, whatever the clip says: none for one that does
            // nothing or for a summoning (Mage.LaunchProjectile()). The knife is the clip's.
            // Tyball casts from his attack's clips (Mage.GetAttackCandidateStates()), with the spell rolled for
            // the cast (Critter.ProjectileEvent()).
            if ((state == EState.ProjectileAttack || type == EObjectType.Tyball) && castSpell >= 0)
            {
                return MissileOfSpell(castSpell);
            }

            switch (projectileType)
            {
            case 1:
                // one and two handed fireball
                return EObjectType.Fireball;
            case 2:
                return EObjectType.LightningBolt;
            case 3:
                return EObjectType.Knife;
            }

            return 0;
        }

        protected override void LaunchProjectile()
        {
            Magic.ESpell spell = Magic.ESpell.Curse;
            switch (GetProjectileType())
            {
            case EObjectType.Fireball:
                spell = Magic.ESpell.Fireball;
                break;
            case EObjectType.LightningBolt:
                spell = Magic.ESpell.Lightning;
                break;
            case EObjectType.MagicMissile:
                spell = Magic.ESpell.MagicArrow;
                break;
            }

            if (spell != Magic.ESpell.Curse && HasRoomToLaunch(GetProjectileType()))
            {
                Utils.PlayClipOccluded(Magic.sMagic.castSpellSound[(int)spell], transform.position);
            }
            
            base.LaunchProjectile();
        }

        private void ShowKnifeEvent(int active)
        {
            cachedVisibilityGroup.SetGameObjectState(knife, active > 0);
        }

        private void ThrowKnifeEvent()
        {
            cachedVisibilityGroup.SetGameObjectState(knife, false);

            LaunchProjectile();
        }
    }
}
