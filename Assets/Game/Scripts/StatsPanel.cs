using UnityEngine;
using UnityEngine.InputSystem;

public class StatsPanel : MonoBehaviour
{
    public Font font;
    public Texture2D background;
    // the d-pad's picture of the hints (Assets/Game/UI/dPadUpDown.png, set in StatsPanel.prefab), for the hint under the panel
    public Texture2D dPadIcon;
    private float lerpIn;
    private float slideTarget;
    private float holdTime;
    private bool pinnedOpen;
    private bool onLeft;

    public static StatsPanel sStatsPanel;

    // The scroll that tells what an entry means (mod 1930), and the entry it is asked for: the one under the pointer,
    // found while drawing, or the one the pad's cursor is on.
    private readonly HelpScroll help = new HelpScroll();
    private StatsHelp.EEntry hoveredEntry = StatsHelp.EEntry.None;
    private int padRow = -1;
    private int padColumn;

    /// <summary>
    /// The entries in the pad cursor's rows: the class and the level, the measures by their two columns, the condition
    /// lines, the skills by their two columns, the skill points.
    /// </summary>
    private static readonly StatsHelp.EEntry[][] padRows = BuildPadRows();

    private static StatsHelp.EEntry[][] BuildPadRows()
    {
        var rows = new System.Collections.Generic.List<StatsHelp.EEntry[]>
        {
            new[] { StatsHelp.EEntry.Class, StatsHelp.EEntry.Level },
            new[] { StatsHelp.EEntry.Strength, StatsHelp.EEntry.Vitality },
            new[] { StatsHelp.EEntry.Dexterity, StatsHelp.EEntry.Mana },
            new[] { StatsHelp.EEntry.Intellect, StatsHelp.EEntry.Experience },
            new[] { StatsHelp.EEntry.Condition }
        };
        for (int i = 0; i < 10; ++i)
        {
            rows.Add(new[] { StatsHelp.SkillEntry(i), StatsHelp.SkillEntry(i + 10) });
        }

        rows.Add(new[] { StatsHelp.EEntry.SkillPoints });
        return rows.ToArray();
    }

    // where the cursor starts: Strength
    private const int PadStartRow = 1;

    /// <summary>
    /// Whether the stats' cursor has the pad's button an action is bound to: a d-pad direction, while the player keeps
    /// the panel open. Sleep, Track and the message scroll on the d-pad wait meanwhile, as they do for the pack's cursor.
    /// </summary>
    public static bool ClaimsPadButton(UnityEngine.InputSystem.InputAction action)
    {
        if (sStatsPanel == null || !sStatsPanel.pinnedOpen)
        {
            return false;
        }

        string path = GameBindings.PadPath(action);
        return path != null && path.StartsWith("<Gamepad>/dpad", System.StringComparison.Ordinal);
    }

    /// <summary>Whether the panel is on the left of the screen, where it covers the magic panel.</summary>
    public bool IsOnLeft => onLeft;

    public void Show()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        // on the side it last opened on: a shrine or a book shows it, and the click or key that got
        // there says nothing of the hand
        holdTime = 2.0f;
        PlayerPanelInput.ResetWalkDismissTimer();
    }

    public void Hide()
    {
        holdTime = 0.0f;
        pinnedOpen = false;
        padRow = -1;
    }

    /// <param name="fromGamepad">Opened by the pad's trigger, which puts the panel on that trigger's side.</param>
    public void TogglePinnedOpen(bool fromGamepad = false)
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            if (ShouldDismissWithEscape())
            {
                Hide();
            }

            return;
        }

        bool opening = !pinnedOpen;
        if (opening)
        {
            ChooseSide(fromGamepad);
        }

        pinnedOpen = !pinnedOpen;
        holdTime = pinnedOpen ? 2.0f : 0.0f;
        padRow = -1;
        if (pinnedOpen && opening)
        {
            Inventory.HidePanel();
            Magic.HidePanel();
        }

        if (opening)
        {
            PlayerPanelInput.ResetWalkDismissTimer();
            TutorialManager.NotifyStatsToggled(true);
        }
    }

    public bool IsPinnedOpen()
    {
        return pinnedOpen;
    }

    /// <summary>Stats overlay is up (pinned, timed <see cref="Show"/>, or still lerping).</summary>
    public bool ShouldDismissWithEscape()
    {
        return pinnedOpen || holdTime > 0f || lerpIn > 0.002f;
    }

    /// <summary>GUI rect of the sliding stats panel in screen pixels (for outside-click dismiss).</summary>
    public Rect GetPanelGuiRectForOutsideClick()
    {
        if (lerpIn < 0.001f || background == null)
        {
            return default;
        }

        return UiScale.R(GetPanelRect());
    }

    // The panel is drawn without the outer row of pixels on its top, bottom and right, to take
    // less room (7 October 2026). The text keeps its place on the wood, so it is laid out from
    // where the uncut top would be.
    private const int CropTop = 1;
    private const int CropBottom = 1;
    private const int CropRight = 1;
    private const float ScaleX = 5;
    private const float ScaleY = 6;

    /// <summary>
    /// Picks the side the panel comes in from when the player opens it. From the pad it is the
    /// side of the trigger that opens it, the left one for a right-handed player. From the keyboard
    /// it is the right, where it leaves the timed spells and the mana flask in view. A panel still
    /// on screen stays where it is, and one shown by the game keeps the last side.
    /// </summary>
    private void ChooseSide(bool fromGamepad)
    {
        if (lerpIn > 0.002f)
        {
            return;
        }

        // from the side of the trigger Stats is on, so it comes out of the hand that pulled it; off a trigger, from the
        // off hand's side, as it always has (mod 320: the triggers can be rebound)
        string stats = GameBindings.PadPath(GameActions.PadWorld.Stats);
        bool offHandLeft = PlayerData.sData != null && !PlayerData.sData.leftHanded;
        onLeft = fromGamepad && (stats == "<Gamepad>/leftTrigger" || (stats != "<Gamepad>/rightTrigger" && offHandLeft));
    }

    /// <summary>The panel as drawn, on its side and sliding in from it, in reference pixels (UiScale).</summary>
    private Rect GetPanelRect()
    {
        float w = ScaleX * (background.width - CropRight);
        float h = ScaleY * (background.height - CropTop - CropBottom);
        float slide = lerpIn * (w + PlayerPanelState.PanelMargin);
        float x = onLeft ? slide - w : UiScale.Width - slide;
        return new Rect(x, PlayerPanelState.PanelMargin, w, h);
    }

    private bool statsAnalogTriggerWasHeld;

    public void Update()
    {
        sStatsPanel = this;
        StatsHelp.AnnounceMantras();

        if (!PlayerPanelState.ArePanelsAvailable)
        {
            help.Reset();
            if (ShouldDismissWithEscape())
            {
                Hide();
            }

            statsAnalogTriggerWasHeld = false;
            float voidLerpTarget = holdTime > 0.0f ? 1.0f : 0.0f;
            Inventory.SoundPanelSlide(ref slideTarget, voidLerpTarget);
            lerpIn = Utils.DampedApproachUnscaledTime(lerpIn, voidLerpTarget, 0.2f);
            if (holdTime > 0.0f)
            {
                holdTime -= Time.unscaledDeltaTime;
            }

            return;
        }

        if (pinnedOpen)
        {
            holdTime = 2.0f;
        }

        if (PlayerData.sData != null
            && PlayerPanelState.ArePanelsAvailable
            && !GameActions.PadWorld.MagicPanel.IsPressed())
        {
            // The trigger the weapon hand leaves free (GameActions.Refresh), on a threshold of its own.
            float v = GameActions.PadWorld.Stats.ReadValue<float>();
            bool held = v > 0.65f;
            bool edge = held && !statsAnalogTriggerWasHeld;
            statsAnalogTriggerWasHeld = held;
            // Only while nothing but the panels has the controls, as the sleep and Track: the game menu changes its
            // sections on the triggers, and pinned the stats behind it (fix 457). The trigger is still followed there,
            // so one held when the menu closes does not pin them then.
            PlayerObject player = PlayerObject.Player;
            bool free = player != null && (player.controlsDisabled & ~(EControlMask.Inventory | EControlMask.Magic)) == 0;
            if (edge && free)
            {
                TogglePinnedOpen(fromGamepad: true);
            }
        }
        else
        {
            statsAnalogTriggerWasHeld = false;
        }

        if (holdTime > 0.0f)
        {
            holdTime -= Time.unscaledDeltaTime;
        }

        float lerpTarget = holdTime > 0.0f ? 1.0f : 0.0f;
        Inventory.SoundPanelSlide(ref slideTarget, lerpTarget);
        lerpIn = Utils.DampedApproachUnscaledTime(lerpIn, lerpTarget, 0.2f);

        UpdatePadCursor();
        if (lerpIn < 0.001f)
        {
            // off the screen: nothing of the scroll is left to finish when the panel comes back
            help.Reset();
            return;
        }

        StatsHelp.EEntry entry = CurrentEntry();
        help.Update(entry == StatsHelp.EEntry.None ? -1 : (int)entry, panelClosing: lerpTarget == 0.0f);
    }

    /// <summary>
    /// The d-pad moves a cursor over the entries while the player keeps the panel open: the first press puts it on
    /// Strength, then up and down go from row to row and left and right between the two columns.
    /// </summary>
    private void UpdatePadCursor()
    {
        if (!pinnedOpen)
        {
            padRow = -1;
            return;
        }

        GameActions.CursorActions pad = GameActions.PadStats;
        int dRow = (pad.Down.WasPressedThisFrame() ? 1 : 0) - (pad.Up.WasPressedThisFrame() ? 1 : 0);
        int dColumn = (pad.Right.WasPressedThisFrame() ? 1 : 0) - (pad.Left.WasPressedThisFrame() ? 1 : 0);
        if (dRow == 0 && dColumn == 0)
        {
            return;
        }

        if (padRow < 0)
        {
            padRow = PadStartRow;
            padColumn = 0;
            return;
        }

        padRow = Mathf.Clamp(padRow + dRow, 0, padRows.Length - 1);
        padColumn = Mathf.Clamp(padColumn + dColumn, 0, padRows[padRow].Length - 1);
    }

    /// <summary>The entry the scroll is asked for: the pad's cursor on the pad, the pointer on the mouse.</summary>
    private StatsHelp.EEntry CurrentEntry()
    {
        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
        {
            if (padRow < 0)
            {
                return StatsHelp.EEntry.None;
            }

            StatsHelp.EEntry[] row = padRows[padRow];
            return row[Mathf.Min(padColumn, row.Length - 1)];
        }

        padRow = -1;
        return hoveredEntry;
    }

    /// <summary>Where an entry is on the panel, from its left and from where the top of the uncut texture would be.</summary>
    private static Rect EntryRect(StatsHelp.EEntry entry)
    {
        if (StatsHelp.IsSkill(entry))
        {
            int i = entry - StatsHelp.EEntry.FirstSkill;
            return new Rect(SkillsLeft + (SkillsColumnWidth + SkillsColumnGap) * (i / 10), 374 + 25 * (i % 10), SkillsColumnWidth, 25);
        }

        switch (entry)
        {
        case StatsHelp.EEntry.Class:
            return new Rect(33, 57, 168, 32);
        case StatsHelp.EEntry.Level:
            return new Rect(203, 57, 167, 32);
        case StatsHelp.EEntry.Strength:
        case StatsHelp.EEntry.Dexterity:
        case StatsHelp.EEntry.Intellect:
        case StatsHelp.EEntry.Vitality:
        case StatsHelp.EEntry.Mana:
        case StatsHelp.EEntry.Experience:
            int k = entry - StatsHelp.EEntry.Strength;
            return new Rect(33 + 187 * (k / 3), 97 + 30 * (k % 3), 150, 28);
        case StatsHelp.EEntry.Condition:
            return new Rect(30, 200, 365, 168);
        case StatsHelp.EEntry.SkillPoints:
            return new Rect(47, 635, 333, 28);
        default:
            return default;
        }
    }

    // A soft light behind the entry the scroll tells of, so the pad's cursor shows and the pointer's entry with it.
    private static Texture2D highlightTexture;
    private static readonly Color Highlight = new Color(1.0f, 0.86f, 0.55f, 0.11f);

    private void DrawEntryHighlight(StatsHelp.EEntry entry, float invPosition, float top)
    {
        if (entry == StatsHelp.EEntry.None)
        {
            return;
        }

        if (highlightTexture == null)
        {
            highlightTexture = new Texture2D(1, 1);
            highlightTexture.SetPixel(0, 0, Color.white);
            highlightTexture.Apply();
        }

        Rect r = EntryRect(entry);
        Color old = GUI.color;
        GUI.color = Highlight;
        GUI.DrawTexture(UiScale.R(invPosition + r.x - 4, top + r.y - 2, r.width + 8, r.height + 2), highlightTexture);
        GUI.color = old;
    }

    private static GUIStyle hintStyle;

    /// <summary>
    /// Under the panel, while the player keeps it open on the pad: the d-pad shows what each entry means. Nothing
    /// else on the panel says so.
    /// </summary>
    private void DrawPadHint(Rect panel)
    {
        if (!pinnedOpen || GameInput.LastActiveDevice != GameInputDevice.Gamepad || lerpIn < 0.95f)
        {
            return;
        }

        DrawShowDetailsHint(panel.x, panel.width, panel.yMax + 6, font, dPadIcon);
    }

    /// <summary>
    /// The d-pad's picture and "Show details", centred under a panel whose help scroll the d-pad brings: the stats
    /// panel's, and the rune panel's and the spell list's (mod 1940).
    /// </summary>
    public static void DrawShowDetailsHint(float panelX, float panelWidth, float y, Font font, Texture2D icon)
    {
        hintStyle ??= new GUIStyle { fontSize = 20, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
        hintStyle.font = font;
        const string text = "Show details";
        const float iconSize = 26;
        float textWidth = hintStyle.CalcSize(new GUIContent(text)).x;
        float x = panelX + (panelWidth - iconSize - 6 - textWidth) / 2;
        if (icon != null)
        {
            UiScale.DrawTexture(UiScale.R(x, y, iconSize, iconSize), icon);
        }

        Utils.DropShadowText(text, x + iconSize + 6, y, textWidth + 4, iconSize, hintStyle);
    }

    /// <summary>The entry under the pointer, on the panel as drawn now.</summary>
    private StatsHelp.EEntry EntryUnderPointer(float invPosition, float top)
    {
        if (Event.current == null || GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard || lerpIn < 0.95f)
        {
            return StatsHelp.EEntry.None;
        }

        Vector2 pointer = UiScale.ToRef(Event.current.mousePosition);
        for (StatsHelp.EEntry e = StatsHelp.EEntry.Class; e < StatsHelp.EEntry.FirstSkill + 20; ++e)
        {
            Rect r = EntryRect(e);
            if (r.width > 0 && new Rect(invPosition + r.x, top + r.y, r.width, r.height).Contains(pointer))
            {
                return e;
            }
        }

        return StatsHelp.EEntry.None;
    }

    // the poisoned vitality flask's own green: the colour most of its middle segments are drawn in (FLASKS.GR, images
    // 50-62, palette 0 with the remake's gamma), #50B438
    private const string PoisonColour = "50B438";

    private static string Bold(string text)
    {
        return "<b>" + text + "</b>";
    }

    public void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.Stats;

        if (PlayerObject.HudHidden)
        {
            return;
        }

        if (lerpIn > 0.001f)
        {
            GuiInput.RegisterBlockingRect(GetPanelGuiRectForOutsideClick());

            // draw the stats panel
            Texture2D tex = background; // was this: DataLoader.sDataLoader.panelsTex[2];

            Rect panel = GetPanelRect();
            float invPosition = panel.x;
            // where the top of the uncut texture would be: everything below is placed from it
            float top = panel.y - ScaleY * CropTop;

            GUIStyle style = new GUIStyle { fontSize = 30, font = font, fontStyle = FontStyle.Italic };

            GUIStyle rightStyle = new GUIStyle(style) { alignment = TextAnchor.UpperRight };
            
            UiScale.DrawTextureWithTexCoords(UiScale.R(panel), tex,
                new Rect(0, (float)CropBottom / tex.height, (float)(tex.width - CropRight) / tex.width,
                         (float)(tex.height - CropTop - CropBottom) / tex.height));

            style.alignment = TextAnchor.UpperCenter;
            // centred over the two columns of stats below, which run from 33 to 370
            GUI.Label(UiScale.R(invPosition + 33, top + 20, 337, style.fontSize), PlayerData.sData.playerName, UiScale.Style(style));
            style.alignment = TextAnchor.UpperLeft;
            GUI.Label(UiScale.R(invPosition + 33, top + 57, 170, style.fontSize), PlayerData.sData.playerClass.ToString(), UiScale.Style(style));
            string level = PlayerData.sData.charLevel < 4
                ? new [] { "1st", "2nd", "3rd" }[PlayerData.sData.charLevel - 1]
                : PlayerData.sData.charLevel.ToString() + "th"; 
            GUI.Label(UiScale.R(invPosition + 33, top + 57, 337, style.fontSize), level, UiScale.Style(rightStyle));

            style.fontSize = 24;
            rightStyle.fontSize = 24;
            style.normal.textColor = new Color32(50, 29, 18, 255);
            rightStyle.normal.textColor = style.normal.textColor;
            string[] stats = { "Strength", "Dexterity", "Intellect", "Vitality", "Mana", "Experience" };
            int experience = PlayerData.sData.xp / 20;
            string[] vals =
            {
                PlayerData.sData.strength.ToString(),
                PlayerData.sData.dexterity.ToString(),
                PlayerData.sData.intellect.ToString(),
                $"{PlayerData.sData.hp.ToString()}/{PlayerData.sData.vitality.ToString()}",
                $"{PlayerData.sData.mana.ToString()}/{PlayerData.sData.maxMana.ToString()}",
                experience.ToString()
            };
            for (int i = 0; i < 6; ++i)
            {
                Rect r = new Rect(invPosition + 33 + 187 * (i / 3), top + 97 + 30 * (i % 3), 150, style.fontSize);
                if (i == 5 && vals[i].Length > 2)
                {
                    GUI.Label(UiScale.R(r), "Exp.", UiScale.Style(style));
                }
                else
                {
                    GUI.Label(UiScale.R(r), stats[i], UiScale.Style(style));
                }
                GUI.Label(UiScale.R(r), vals[i], UiScale.Style(rightStyle));
            }

            // One sentence a line, as the strings' own line breaks have it, with what changes in bold.
            style.wordWrap = true;
            style.richText = true;
            int day = 1 + (int) (PlayerData.sData.gameTime / (24 * 60 * 60));
            string status = StringLoader.GetString(1, 91);
            status += Bold(StringLoader.GetString(1, 104 + (255 - PlayerData.sData.hunger) / 30));
            status += StringLoader.GetString(1, 103);
            status += Bold(StringLoader.GetString(1, 113 + Mathf.Min((30 - PlayerData.sData.fatigue) / 5, 5)));
            status += ".\n";
            status += StringLoader.GetString(1, 65);
            status += Bold(StringLoader.GetString(1, 410 + LevelLoader.sLevelLoader.loadedLevel));
            status += StringLoader.GetString(1, 66);
            if (day < 100)
            {
                status += StringLoader.GetString(1, 67);
                status += Bold(StringLoader.GetString(1, 410 + day));
                status += StringLoader.GetString(1, 68);
            }
            else
            {
                status += StringLoader.GetString(1, 69);
            }

            int thour = (int) (PlayerData.sData.gameTime % (24 * 60 * 60)) / (2 * 60 * 60);
            status += StringLoader.GetString(1, 70);
            status += Bold(StringLoader.GetString(1, 71 + thour)) + ".\n";

            if (PlayerData.sData.poison > 0)
            {
                // The original's scale, UW.EXE 0x262b7-0x262bf: 84 + (level - 1) / 3, so the levels
                // 1 to 15 take the five adverbs three each.
                // In green, the vitality flask's colour while poisoned: ours, the user's choice of 17 November 2026; the
                // original prints this line plain in the scroll, on a click on the flask (UW.EXE 0x261ff, flask_info, INTERACT.C).
                status += "<color=#" + PoisonColour + ">";
                status += StringLoader.GetString(1, 91);
                status += Bold(StringLoader.GetString(1, 84 + Mathf.Clamp((PlayerData.sData.poison - 1) / 3, 0, 4)));
                status += StringLoader.GetString(1, 92).TrimEnd('\r', '\n');
                status += "</color>\n";
            }

            status = status.Replace("\r", "");
            status = status.Replace("imprisonment", "captivity");
            status = status.TrimEnd('\n');

            // Size 20 and 365 wide keep the longest case - an uncountable day, a long time of day
            // and the poison - to seven lines, above the skills.
            style.fontSize = 20;
            style.fontStyle = FontStyle.Normal;
            GUI.Label(UiScale.R(invPosition + 30, top + 200, 365, 177), status, UiScale.Style(style));
            style.richText = false;

            style.fontSize = 24;
            style.fontStyle = PlayerData.sData.skillPoints > 0 ? FontStyle.Italic : FontStyle.Normal;
            // "Available skill points" is ours: the original shows no such line, nor any string for it
            GUI.Label(UiScale.R(invPosition + 47, top + 635, 333, style.fontSize), $"Available skill points {PlayerData.sData.skillPoints}", UiScale.Style(style));

            style.fontSize = 24;
            rightStyle.fontSize = 24;
            for (int i = 0; i < 20; ++i)
            {
                float x = SkillsLeft + (SkillsColumnWidth + SkillsColumnGap) * (i / 10);
                float y = top + 374 + 25 * (i % 10);
                
                style.fontStyle = PlayerData.sData.skill[i] > 0 ? FontStyle.Italic : FontStyle.Normal;
                rightStyle.fontStyle = style.fontStyle;
                style.normal.textColor = new Color(0.5f, 0.5f, 0.7f) * (1.0f + PlayerData.sData.skill[i] / 60.0f);
                rightStyle.normal.textColor = style.normal.textColor;

                GUI.Label(UiScale.R(invPosition + x, y, SkillsColumnWidth, style.fontSize), ((ESkill)i).ToString(), UiScale.Style(style));
                GUI.Label(UiScale.R(invPosition + x, y, SkillsColumnWidth, style.fontSize), PlayerData.sData.skill[i].ToString(), UiScale.Style(rightStyle));
            }

            // the scroll on the other side, and the light behind the entry it tells of (mod 1930)
            if (Event.current.type == EventType.Repaint)
            {
                hoveredEntry = EntryUnderPointer(invPosition, top);
            }

            StatsHelp.EEntry current = CurrentEntry();
            DrawPadHint(panel);
            DrawEntryHighlight(help.Shown >= 0 && help.Shown == (int)current ? current : StatsHelp.EEntry.None, invPosition, top);
            if (help.Shown >= 0)
            {
                // beside the panel, toward the middle of the screen
                StatsHelp.EEntry shown = (StatsHelp.EEntry)help.Shown;
                help.Draw(panel, rightOfAnchor: onLeft, font, StatsHelp.Heading(shown), StatsHelp.Tag(shown), StatsHelp.Text(shown));
            }
        }
        else
        {
            hoveredEntry = StatsHelp.EEntry.None;
        }
    }

    // The dark box of the skills runs from 30 to 385. The two columns were 20 from its left and 35 from its right; both
    // margins are now 15, and the columns take the room.
    private const float SkillsLeft = 30 + 15;
    private const float SkillsRight = 385 - 15;
    private const float SkillsColumnGap = 34;
    private const float SkillsColumnWidth = (SkillsRight - SkillsLeft - SkillsColumnGap) / 2;
}
