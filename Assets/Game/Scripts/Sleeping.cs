using System.Collections;
using UnityEngine;

/// <summary>
/// Sleeping, as UW.EXE 0x81f8f does it.
/// </summary>
/// <remarks>
/// Three ways in: Use on a bedroll; F10, or the D-pad held left, which sleep on a bedroll when there is
/// one anywhere in the pack and otherwise without one (0x82345); and the collapse after a drink, the
/// forced sleep (Food). A sleep lasts 2 to 6 hours, after which the poison is paid and a hostile
/// creature may come and wake the player (Critter.AmbushSleeper()). Otherwise it goes on to 7 to 10
/// hours in all, and heals a share of the hit points and of the mana: twice as much fed on a bedroll,
/// nothing at all when starving. The hunger and fatigue of the remake run on their own scales; the
/// original's food above 64 is hunger below 191 here, and a fatigue term that the original fills in 50
/// minutes awake fills here in 48 (Needs has the pace of both).
/// </remarks>
public static class Sleeping
{
    // The ways in, as the original's argument to 0x81f8f: a bedroll, none, and the forced sleep.
    private const int OnBedroll = 1;
    private const int WithoutBedroll = 0;
    private const int Forced = -2;

    /// <summary>Sleeps on a bedroll that was used, if the player can sleep here and says yes.</summary>
    public static void TryOnBedroll()
    {
        AskThenSleep(OnBedroll);
    }

    /// <summary>
    /// The sleep key, F10 or the D-pad held left: on a bedroll if there is one anywhere in the pack,
    /// containers included, and otherwise on the bare floor (UW.EXE 0x82345).
    /// </summary>
    public static void TryFromKey()
    {
        AskThenSleep(Inventory.Contains(EObjectType.Bedroll) ? OnBedroll : WithoutBedroll);
    }

    // The original lies down at once. Ours, the user's choice: it asks first, once it knows the player
    // can sleep here, so that a refusal is not preceded by a question.
    // ours, on the model of the original's 126, "You are too full to eat that now."
    private const string TooHungryToSleep = "You are too hungry to sleep now.";

    private static void AskThenSleep(int way)
    {
        // not inside a sleep already under way
        if (Resting)
        {
            return;
        }

        if (Utils.CanSleepHere(notify: true))
        {
            // Ours, with the option Hunger and fatigue (the user's choice, 24 December 2026): a famished or starving
            // player does not fall asleep, so the hunger is met awake, where its damage is, and not slept through.
            // The forced sleep does not come through here.
            if (Needs.Enabled && Needs.HungerLevel <= Needs.Famished)
            {
                Messages.Add(TooHungryToSleep);
                return;
            }

            RepairDialog.AskYesNo("Do you wish to go to sleep?", yes =>
            {
                if (yes)
                {
                    PlayerObject.Player.StartCoroutine(Sleep(way));
                }
            });
        }
    }

    /// <summary>
    /// The forced sleep after a drink too many: no refusal, never fed, no dream, and death where
    /// Utils.SafeToSleepOffDrink() says so.
    /// </summary>
    public static IEnumerator Collapse()
    {
        return Sleep(Forced);
    }

    private static bool Resting => PlayerObject.Player != null && (PlayerObject.Player.controlsDisabled & EControlMask.Resting) != 0;

    private static IEnumerator Sleep(int way)
    {
        // one sleep at a time: a second one started inside the first would pay the hours, the healing and the hunger twice
        if (Resting)
        {
            yield break;
        }

        PlayerObject.DisableControls(EControlMask.Resting, true);

        if (way != Forced)
        {
            Messages.Add(1, 15); // you make camp

            // turn out the lights
            foreach (EInvSlot slot in LightSource.WornSlots)
            {
                LightSource lightSource = Inventory.sInv.invSlotContents[(int)slot] as LightSource;
                if (lightSource != null && lightSource.IsLit())
                {
                    lightSource.SetLit(false);
                    Messages.Add($"You extinguish your {lightSource.singularName}.");
                }
            }
        }

        PlayerObject.Player.fadeIn = false;

        while (PlayerObject.Player.fade < 0.5f)
        {
            PlayerObject.Player.fade += Time.unscaledDeltaTime;
            yield return null;
        }

        if (way != Forced)
        {
            Messages.Add(1, 16); // you go to sleep
        }

        // The original plays its own track while you sleep.
        Music.Sleep();

        while (PlayerObject.Player.fade < 1.0f)
        {
            PlayerObject.Player.fade += Time.unscaledDeltaTime;
            yield return null;
        }

        PlayerObject.Player.fade = 1.0f;

        if (way == Forced)
        {
            PlayerData.sData.passedOutDrunk = true;
            yield return new WaitForSeconds(1.0f);

            if (!Utils.SafeToSleepOffDrink() && !Cheats.sCheats.invincible)
            {
                // Passed out where something kills him in his sleep: go into the death routine, sober,
                // as Kweepa's had it, or the drunken blur outlives the death and the rebirth.
                PlayerData.sData.drunkenness = 0;
                PlayerObject.DisableControls(EControlMask.Resting, false);
                PlayerObject.Player.Damage(Skills.ESkillTestResult.Success, PlayerData.sData.hp + 1, EDamageType.Direct);
                yield break;
            }
        }

        // Every sleep, interrupted or not: the doors, the spells, the hallucination, the first hours and
        // the poison.
        Door.CloseDoorsInSleep();
        bool inTheAir = way == Forced && PlayerObject.Player.HeldInTheAir;
        Magic.sMagic.StopAllSpells();
        PlayerObject.Player.GetComponent<PlayerEffectsController>()?.EndMushroomTrip();

        int hours = Random.Range(2, 7);
        Magic.SkipTime(hours * 60 * 60);
        // Ours: the repopulation makes up the hours as if the player had stayed awake where he lies,
        // before a creature may come and wake him.
        Repopulation.Update();

        PlayerObject.Player.PayPoisonInSleep();
        if (way == Forced)
        {
            ForcedSleepHazards(inTheAir);
        }

        if (PlayerData.sData.dead)
        {
            // the death takes over from here
            PlayerObject.DisableControls(EControlMask.Resting, false);
            yield break;
        }

        string waking;
        int dreamIndex = -1;
        if (Critter.AmbushSleeper())
        {
            // Woken by a creature: some rest, no healing. The original takes 32 of its 255 fatigue,
            // a level and a half of its 23-point levels, which is 7 of the remake's 5-point ones.
            PlayerData.sData.fatigue = Mathf.Max(PlayerData.sData.fatigue - 7, 0);
            PlayerData.sData.hunger = Mathf.Min(PlayerData.sData.hunger + Random.Range(12, 28), 255);
            PlayerData.sData.drunkenness = Mathf.Max(PlayerData.sData.drunkenness - 16, 0);
            waking = StringLoader.GetString(1, 21); // your sleep is interrupted
        }
        else
        {
            // A full sleep. The original also puts every creature of the level back here, as at a
            // level exit (fix 126, not yet in the remake), deletes the creatures the repopulation
            // made and fires every respawn trap at any distance; here the repopulation makes up the
            // hours instead (Repopulation).
            int moreHours = Random.Range(7, 11) - hours;
            if (PlayerData.sData.hp < 10)
            {
                moreHours += Random.Range(1, 3);
            }
            Magic.SkipTime(moreHours * 60 * 60);
            hours += moreHours;
            Repopulation.Update();
            // and no creature of the level is his ally after it (UW.EXE 0x70c05, up_crit, CRITTIME.C)
            Critter.EndAlliances(LevelLoader.sLevelLoader.loadedLevel);

            bool fed = PlayerData.sData.hunger < 191 && way == OnBedroll;
            int full = fed ? 1 : 0;

            // The original's fatigue goes up one every 24 world ticks, 8.4 minutes, and this term is full
            // after six steps; the remake's goes up one every 12 minutes (Needs), so it is full after four.
            int cure = Mathf.Min(PlayerData.sData.fatigue * 5 / 7 + 2, 5);
            PlayerData.sData.fatigue = 0;

            if (PlayerData.sData.hunger < 255)
            {
                // Ours, with the option Hunger and fatigue (the user's choice, 24 December 2026): a famished or
                // starving player, who sleeps only when a drink drops him, gets no hit points back from it.
                if (!(Needs.Enabled && Needs.HungerLevel <= Needs.Famished))
                {
                    PlayerObject.Player.RestoreHealth(Sixteenths(cure * full + cure - 1, PlayerData.sData.vitality));
                }
                RestoreMana(6);
                RestoreMana(Sixteenths((cure + 1) * full + cure - 1, PlayerData.sData.maxMana));
            }
            else
            {
                Messages.Add(1, 17); // you are starving
                PlayerObject.Player.Damage(Skills.ESkillTestResult.Success, 2, EDamageType.Direct);
            }

            PlayerData.sData.hunger = Mathf.Min(PlayerData.sData.hunger + Random.Range(24, 56), 255);
            PlayerData.sData.drunkenness = Mathf.Max(PlayerData.sData.drunkenness - 32, 0);
            waking = StringLoader.GetString(1, fed ? 18 : 19); // you feel rested, your sleep is uneasy

            // A dream comes only at the end of a full sleep the player chose, as in the original
            // (UW.EXE 0x81f8f, player_sleep, SKILLS.C).
            if (way != Forced && !PlayerData.sData.dead)
            {
                dreamIndex = PlayerData.PickDream();
            }
        }

        if (PlayerData.sData.dead)
        {
            PlayerObject.DisableControls(EControlMask.Resting, false);
            yield break;
        }

        // the waking rebuilds the worn effects, and a worn Cursed item bites (UW.EXE 0x7e444, FixPlayerEquips, from
        // player_sleep, SKILLS.C)
        Magic.sMagic.EquipmentRebuilt();

        if (dreamIndex >= 0)
        {
            PlayerData.sData.MarkDreamDreamt(dreamIndex);
            CutscenePlayer dream = Object.Instantiate(GetDreams()[dreamIndex]);
            while (dream != null)
            {
                yield return null;
            }
        }
        else if (way != Forced)
        {
            yield return new WaitForSeconds(2.0f);
        }

        // The original says only how the sleep went. Ours: how long it was, and how the player is now.
        Messages.Add($"{waking.TrimEnd()} You slept {hours} hours; you are {FatigueWord()} and {HungerWord()}.");

        if (way == Forced)
        {
            Messages.Add(1, 243);
        }

        while (PlayerObject.Player.fade > 0.0f)
        {
            PlayerObject.Player.fade -= Time.unscaledDeltaTime;
            yield return null;
        }
        PlayerObject.Player.fade = 0.0f;

        PlayerObject.DisableControls(EControlMask.Resting, false);

        // The sleep music runs on a little rather than stopping the instant the eyes open. With
        // no dream to play the whole sleep is two seconds, so cutting it on the last frame left
        // barely a bar of it. Control is already back, so this waits without holding anything up.
        // A creature that woke the player may have started a fight meanwhile, and the fight keeps the music.
        yield return new WaitForSeconds(2.0f);
        Music.AfterSleep();
    }

    /// <summary>
    /// What the original's restores give for a positive argument (UW.EXE 0x346c2, 0x34656): one point,
    /// plus n to n + 3 sixteenths of the maximum.
    /// </summary>
    private static int Sixteenths(int n, int max)
    {
        return 1 + (((n + Random.Range(0, 4)) * max) >> 4);
    }

    private static void RestoreMana(int mana)
    {
        PlayerData.sData.mana = Mathf.Min(PlayerData.sData.mana + mana, PlayerData.sData.maxMana);
    }

    /// <summary>
    /// The forced sleep's own dangers, as the original's (UW.EXE 0x81eea (drop_drunk_player, SKILLS.C)): passing
    /// out in water or on lava kills, and one who passed out held in the air by a spell, which the sleep has
    /// ended, falls for 12 to 62 unless something worn still holds him.
    /// </summary>
    private static void ForcedSleepHazards(bool inTheAir)
    {
        PlayerObject player = PlayerObject.Player;
        if (player.TouchingLava)
        {
            player.Damage(Skills.ESkillTestResult.Success, 255, EDamageType.Lava);
            return;
        }

        if (player.isInWater)
        {
            player.Damage(Skills.ESkillTestResult.Success, PlayerData.sData.hp + 1, EDamageType.Drowning);
            return;
        }

        if (inTheAir
            && !Magic.sMagic.IsSpellActive(Magic.ESpell.SlowFall)
            && !Magic.sMagic.IsSpellActive(Magic.ESpell.Levitate)
            && !Magic.sMagic.IsSpellActive(Magic.ESpell.Fly))
        {
            player.Damage(Skills.ESkillTestResult.Success, Random.Range(0, 6) * 10 + 12, EDamageType.Direct, Resistance.Poison);
        }
    }

    // The dream cutscenes hang on the bedroll's prefab, which F10 may have to do without.
    private static CutscenePlayer[] GetDreams()
    {
        return LevelLoader.sLevelLoader.objectModelMap.objects[(int)EObjectType.Bedroll].GetComponent<Bedroll>().dreams;
    }

    // The status words of the stats panel, block 1: 113 fatigued to 118 wide awake (StatsPanel).
    private static string FatigueWord()
    {
        return StringLoader.GetString(1, 113 + Mathf.Min((30 - PlayerData.sData.fatigue) / 5, 5));
    }

    // And 104 starving to 112 satiated.
    private static string HungerWord()
    {
        return StringLoader.GetString(1, 104 + (255 - PlayerData.sData.hunger) / 30);
    }
}
