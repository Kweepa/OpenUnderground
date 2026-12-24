using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a click on a picture of the HUD prints in the message scroll, in the original's own words:
/// the compass tells the player's state, the flasks their points, an active spell how long it holds.
/// The original's three click areas are UW.EXE 0x26122 (print_info, INTERACT.C), 0x261ff (flask_info,
/// INTERACT.C) and 0x78d09 (try_clear, RUNES.C), set up by 0x2635f (start_gameinp, INTERACT.C). Here the
/// pictures take a click only while a panel is open, as the rune shelf does (Magic.HudTakesClicks()):
/// with none, the mouse looks around.
/// </summary>
public static class HudInfo
{
    private static string S(int index)
    {
        return StringLoader.GetString(1, index).Replace("\r", "");
    }

    /// <summary>
    /// The compass's report, one sentence a line: how hungry and how tired, the level, the day of the
    /// imprisonment and the time of day (print_info). Each word that changes goes through emphasis, which
    /// the stats panel uses for bold; firstString is the opening, 64 "You are currently " as the
    /// original prints it; costly marks a hunger or a fatigue that hurts or hinders (Needs), which the stats
    /// panel shows in red.
    /// </summary>
    public static string Status(Func<string, string> emphasis = null, int firstString = 64, Func<string, string> costly = null)
    {
        emphasis ??= s => s;
        costly ??= s => s;
        PlayerData data = PlayerData.sData;
        string status = S(firstString);
        string hunger = emphasis(S(104 + Needs.HungerLevel));
        status += Needs.Enabled && Needs.HungerLevel <= Needs.Famished ? costly(hunger) : hunger;
        status += S(103);
        string fatigue = emphasis(S(113 + Needs.FatigueLevel));
        status += Needs.Enabled && Needs.FatigueLevel <= Needs.Drowsy ? costly(fatigue) : fatigue;
        status += ".\n";
        status += S(65);
        status += emphasis(S(410 + LevelLoader.sLevelLoader.loadedLevel));
        status += S(66);

        // The original counts the days from 0 and names them up to the 101st, the ordinals running from
        // string 411; past that a sentence of its own. Its 101st is string 511, "uncountable", so that
        // day reads "It is the uncountable day", as it does there.
        const int secondsADay = 24 * 60 * 60;
        int day = (int)(data.gameTime / secondsADay);
        if (day > 100)
        {
            status += S(69);
        }
        else
        {
            status += S(67);
            status += emphasis(S(411 + day));
            status += S(68);
        }

        // twelve periods of two hours from midnight
        int period = (int)(data.gameTime % secondsADay) / (2 * 60 * 60);
        status += S(70);
        status += emphasis(S(71 + period)) + ".";
        return status;
    }

    /// <summary>
    /// "You are badly poisoned.", the line the vitality flask prints first while the player is poisoned:
    /// the adverb is 84 + (level - 1) / 3, so the levels 1 to 15 take the five adverbs three each
    /// (flask_info). Empty when he is not.
    /// </summary>
    public static string Poisoned(Func<string, string> emphasis = null)
    {
        int poison = PlayerData.sData.poison;
        if (poison <= 0)
        {
            return "";
        }
        emphasis ??= s => s;
        return S(91) + emphasis(S(84 + Mathf.Clamp((poison - 1) / 3, 0, 4))) + S(92).TrimEnd('\n');
    }

    /// <summary>The vitality flask's line, "Your current vitality is 20 out of 30", after the poison's when poisoned (flask_info).</summary>
    public static string Vitality()
    {
        string vitality = S(89) + PlayerData.sData.hp + " out of " + PlayerData.sData.vitality;
        string poisoned = Poisoned();
        return poisoned.Length > 0 ? poisoned + "\n" + vitality : vitality;
    }

    /// <summary>The mana flask's line, "Your current mana points are 5 out of 12" (flask_info).</summary>
    public static string Mana()
    {
        return S(90) + PlayerData.sData.mana + " out of " + PlayerData.sData.maxMana;
    }

    /// <summary>
    /// An active spell's name and how long it holds: "Levitate is unstable". The original keeps an active
    /// spell's life in world ticks and says "is nearly done" at 2 or fewer, "is unstable" at 10 or fewer,
    /// "is stable" above (try_clear); here the seconds left are counted in ticks of PlayerObject.WorldTickSeconds,
    /// rounded up, as a spell with n ticks left ends on the n-th tick from now (UW.EXE 0x2acbd (duration_check,
    /// PLAYTIME.C)).
    /// </summary>
    public static string ActiveSpell(string name, float secondsLeft)
    {
        int ticks = Mathf.CeilToInt(secondsLeft / PlayerObject.WorldTickSeconds);
        int stability = ticks <= 2 ? 0 : ticks <= 10 ? 1 : 2;
        return name + S(137 + stability).TrimEnd('\n');
    }

    // Where the pictures that answer a click were drawn, this frame and the one before, so that a right
    // click on one is not taken for a click outside the panel, which closes it (PlayerPanelInput runs in
    // Update, before the pictures see the click in OnGUI).
    private static readonly List<Rect> drawnRects = new(8);
    private static readonly List<Rect> lastFrameRects = new(8);
    private static int drawnFrame = -1;

    private static void Register(Rect guiRect)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint)
        {
            return;
        }
        if (drawnFrame != Time.frameCount)
        {
            lastFrameRects.Clear();
            if (drawnFrame == Time.frameCount - 1)
            {
                lastFrameRects.AddRange(drawnRects);
            }
            drawnRects.Clear();
            drawnFrame = Time.frameCount;
        }
        drawnRects.Add(guiRect);
    }

    /// <summary>Whether a point in GUI space is on a picture that took clicks in the last frame drawn.</summary>
    public static bool Contains(Vector2 guiPoint)
    {
        if (drawnFrame < Time.frameCount - 1)
        {
            return false;
        }
        foreach (Rect r in drawnRects)
        {
            if (r.Contains(guiPoint))
            {
                return true;
            }
        }
        foreach (Rect r in lastFrameRects)
        {
            if (r.Contains(guiPoint))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Makes a picture at a rect in GUI space take clicks, from OnGUI: it blocks the world behind it, and a
    /// press of either button on it is eaten. Returns 0 for the left button, 1 for the right, -1 for none.
    /// </summary>
    public static int Click(Rect guiRect)
    {
        GuiInput.RegisterBlockingRect(guiRect);
        Register(guiRect);
        return GuiInput.TryConsumeLeftOrRightClickInRect(guiRect);
    }
}
