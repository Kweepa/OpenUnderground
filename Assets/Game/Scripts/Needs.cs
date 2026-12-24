using UnityEngine;

/// <summary>
/// Hunger and fatigue: their levels, their pace, and what each costs a player who is awake.
///
/// In the original neither does anything to a player awake: they are two counters the click on the compass reads
/// (UW.EXE 0x26122 (print_info, INTERACT.C)) and the sleep spends (UW.EXE 0x81f8f (player_sleep, SKILLS.C)), and no
/// line warns of either. The costs here are a choice, the user's of 24 December 2026, behind the option Hunger and
/// fatigue, on unless the player turns it off: hunger wears the hit points away and can kill, since an empty stomach
/// that costs nothing makes food a thing to ignore; tiredness never hurts, and hinders instead, since a player
/// cannot always sleep where he stands and should not die of it; and each step down is told, so that neither comes
/// unseen. Off, the two only count, as in the original.
///
/// The pace holds with the option on or off. Hunger is the original's: 3 to 6 points every 24 world ticks (UW.EXE
/// 0x2acbd (duration_check, PLAYTIME.C)), about five hours from a new character to starving. Fatigue is not: the
/// original takes sixteen hours awake to reach fatigued, where its cost would never be met, so a point comes every
/// twelve minutes and fatigued after 5 h 12. Twelve minutes because the anvil already turned its minutes into
/// fatigue at one point in twelve, a rate settled by playing it, so an hour at the anvil tires as an hour of
/// walking does; and because it brings fatigue due together with hunger.
/// </summary>
public static class Needs
{
    /// <summary>Whether hunger hurts, tiredness hinders and each step down is told (the option Hunger and fatigue).</summary>
    public static bool Enabled => PlayerInput.HungerAndFatigue;

    public const float HungerSeconds = 24 * PlayerObject.WorldTickSeconds;
    public const float FatigueSeconds = 12 * 60.0f;

    // The levels are the status report's words: block 1, 104 starving to 112 satiated, 113 fatigued to 118 wide awake.
    public const int Starving = 0;
    public const int Famished = 1;
    public const int Hungry = 3;
    public const int Peckish = 4;
    public const int Drowsy = 2;
    public const int Awake = 3;

    public static int HungerLevel => (255 - PlayerData.sData.hunger) / 30;
    public static int FatigueLevel => Mathf.Min((30 - PlayerData.sData.fatigue) / 5, 5);

    /// <summary>What hunger gains at each of its steps: the original's 3 + (rand() &amp; 3).</summary>
    public static int RollHunger()
    {
        return Random.Range(3, 7);
    }

    public const float FamishedDamageSeconds = 60.0f;
    public const float StarvingDamageSeconds = 20.0f;

    /// <summary>Seconds between two points of hunger damage: a point a minute famished, one every 20 seconds starving.</summary>
    public static float HungerDamageSeconds(int hungerLevel)
    {
        return hungerLevel <= Starving ? StarvingDamageSeconds : FamishedDamageSeconds;
    }

    /// <summary>"You are hungry." and its like, in the game's own words; for starving the original's own line, 17.</summary>
    public static string HungerLine(int hungerLevel)
    {
        return hungerLevel <= Starving
            ? StringLoader.GetString(1, 17).TrimEnd()
            : $"{StringLoader.GetString(1, 91)}{StringLoader.GetString(1, 104 + hungerLevel)}.";
    }

    /// <summary>"You are drowsy." and its like.</summary>
    public static string FatigueLine(int fatigueLevel)
    {
        return $"{StringLoader.GetString(1, 91)}{StringLoader.GetString(1, 113 + fatigueLevel)}.";
    }

    /// <summary>What tiredness takes off the player's attack score and defence: 1 drowsy, 2 very tired, 4 fatigued.</summary>
    public static int FatigueMalus
    {
        get
        {
            if (PlayerData.sData == null || !Enabled)
            {
                return 0;
            }

            switch (FatigueLevel)
            {
                case 2: return 1;
                case 1: return 2;
                case 0: return 4;
                default: return 0;
            }
        }
    }

    /// <summary>
    /// The share of the sprint's gauge a tired player can still fill: three quarters drowsy, half very tired, a
    /// quarter fatigued. Whole when the sprint is off, where the gauge only serves an overloaded walk.
    /// </summary>
    public static float StaminaCap
    {
        get
        {
            if (PlayerData.sData == null || !Enabled || !PlayerInput.Sprint)
            {
                return 1.0f;
            }

            return Mathf.Min(FatigueLevel + 1, 4) / 4.0f;
        }
    }

    /// <summary>
    /// A rebirth at the silver sapling leaves the player no worse than hungry and drowsy, so that one who starved
    /// has the time to find food and a place to rest before it starts again. The original's rebirth touches
    /// neither (UW.EXE 0x82880 (player_is_dead, SKILLS.C) and do_resurrect), and there neither kills.
    /// </summary>
    public static void AtRebirth()
    {
        if (!Enabled)
        {
            return;
        }

        PlayerData.sData.hunger = Mathf.Min(PlayerData.sData.hunger, 255 - 30 * (Hungry + 1) + 1);
        PlayerData.sData.fatigue = Mathf.Min(PlayerData.sData.fatigue, 30 - 5 * (Drowsy + 1) + 1);
    }
}
