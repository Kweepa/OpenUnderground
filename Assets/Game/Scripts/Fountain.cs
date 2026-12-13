using UnityEngine;

public class Fountain : UUObject
{
    public AudioClip drinkSound;

    public override void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        if (action == EAction.Use)
        {
            // Play drink sound
            Utils.PlayClip2d(drinkSound);

            // An enchanted fountain casts the spell it carries, as UW.EXE 0x37ca4 (UseMagic, USEITEMS.C) does: the
            // three of levels 1, 2 and 3 carry class 4 (heal) power 6, so 6d8 hit points up to the maximum
            // (UW.EXE 0x347cc, healing, SPELLS.C), with no mana and no cure of poison, as often as it is used. A
            // no-magic flag on the fountain's own tile refuses the heal (UW.EXE 0x34418, do_spell, SPELLS.C), and
            // the message comes all the same. Kweepa's fountain healed fully, raised the mana to half and cured
            // poison; the original's rule replaced it by the user's choice of 13 December 2026 (fix 189).
            int spellClass = (special & 511) >> 4;
            if (isEnchanted && spellClass == 4)
            {
                bool refused = initialTile != null && initialTile.NoMagic;
                if (!refused)
                {
                    PlayerObject.Player.RestoreHealth(Utils.DiceRoll(8, special & 15));
                }
                Messages.Add(1, 249);

                if (!refused)
                {
                    // Play Heal sound from Magic singleton
                    if (Magic.sMagic != null && Magic.sMagic.castSpellSound != null)
                    {
                        int healIndex = (int)Magic.ESpell.Heal;
                        if (healIndex < Magic.sMagic.castSpellSound.Length)
                        {
                            Utils.PlayClip2d(Magic.sMagic.castSpellSound[healIndex]);
                        }
                    }

                    ParticleSpawner.SpawnParticle(EParticleType.FountainMagic, transform.position);
                }
            }
            else
            {
                // the water refreshes you
                Messages.Add(1, 237);
            }
        }
    }
}
