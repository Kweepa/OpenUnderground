using UnityEngine;

/// <summary>
/// A scroll that tells what something on a panel means: beside the panel, on the side toward the middle of the
/// screen, level with its top, and only as long as its text. It unrolls when an entry is pointed at, rolls up or
/// down to the length of the next entry's text, and rolls up and fades when the pointer leaves. Made for the stats
/// panel (mod 1930), and meant for the spell list and the rune panel as well, so the three tell their entries
/// alike.
/// </summary>
/// <remarks>
/// The paper is the blank map's parchment, BLNKMAP.BYT, as the spell list's sheet is: its left edge, and the same
/// edge turned round for the right, in the parchment's tone (<see cref="Parchment"/>). The two rolls are the same
/// paper wound up, shaded as cylinders, so its torn edges go round them; the two are alike. Nothing of the original's
/// art is shipped.
/// </remarks>
public class HelpScroll
{
    // In the sheet's pixels, drawn at the spell list's scale (5 x 6 reference pixels each).
    private const int PaperWidth = SpellListPanel.SheetWidth;
    private const int MaxPaperRows = 150;
    private const int RollRows = 6;
    // The blank map's torn border and the darker band inside it are about ten pixels deep.
    private const int EdgeDepth = 12;
    // The first row of the map the parchment is cut from: below its torn top. The cut runs to row 174, clear of
    // its torn bottom.
    private const int FirstMapRow = 18;
    private const int SourceRows = RollRows + MaxPaperRows;

    // A roll's shading, row by row from its top: the light comes from above.
    private static readonly float[] RollShade = { 0.62f, 0.88f, 1.08f, 1.02f, 0.84f, 0.6f };


    private static float ScaleX => SpellListPanel.ScaleX;
    private static float ScaleY => SpellListPanel.ScaleY;

    // The text's margins on the paper, in reference pixels, inside the torn edges and clear of the rolls.
    private const float TextLeft = 40;
    private const float TextRight = 34;
    private const float TextTop = 10;
    private const float TextBottom = 14;
    // Between the scroll and the panel it tells of.
    private const float Gap = 8;
    // The bottom roll's shadow on the paper is kept inside the torn edges.
    private const float ShadowInset = 40;

    // The sizes: the heading, the tag under it, and the text, which is the size of the stats panel's own lines of
    // the player's condition. The tag, in italics, is as large as the text (the user, 4 December 2026), and may run
    // to several lines: a spell's circle, Mana and kind each have one (mod 1940).
    private const int HeadingSize = 24;
    private const int TextSize = 20;
    private const int TagSize = TextSize;

    // How long the scroll stays once the pointer has left the entries, so that crossing a gap between two does not
    // roll it up; how long it takes to unroll to a new length, and to fade in; rolling up and fading out take half
    // as long. It opens at once: a pause before it was too slow (the user, 4 December 2026).
    private const float LeaveDelay = 0.4f;
    private const float RollTime = 0.35f;
    private const float FadeTime = 0.12f;

    private int shown = -1;
    private float leaveTimer;
    private bool closing;
    // the paper unrolled, in reference pixels, from the top roll's middle to the bottom roll's middle
    private float paperHeight;
    // how long the shown text wants the paper, measured when it is drawn
    private float wantedHeight;
    private float alpha;
    // the last key whose text did not fit, logged once
    private int loggedCut = -1;

    private static Color[] source;
    private static int sourceVersion = -1;
    private static Texture2D paperTexture;
    private static Texture2D rollTexture;
    private static Texture2D plainTexture;

    private GUIStyle headingStyle;
    private GUIStyle tagStyle;
    private GUIStyle textStyle;

    private static float MinPaperHeight => RollRows * ScaleY;

    /// <summary>The key of what the scroll shows, or is leaving with; -1 for nothing.</summary>
    public int Shown => shown;

    /// <summary>
    /// Follows what is pointed at, once a frame: a new key at once, none only after <see cref="LeaveDelay"/>;
    /// <paramref name="panelClosing"/> rolls the scroll up with its panel.
    /// </summary>
    public void Update(int key, bool panelClosing)
    {
        closing = panelClosing;
        if (panelClosing)
        {
            leaveTimer = 0;
        }
        else if (key >= 0)
        {
            shown = key;
            leaveTimer = LeaveDelay;
        }
        else if (leaveTimer > 0)
        {
            leaveTimer -= Time.unscaledDeltaTime;
        }

        if (shown < 0)
        {
            return;
        }

        bool wanted = Wanted;
        float target = wanted && wantedHeight > 0 ? wantedHeight : MinPaperHeight;
        paperHeight = Utils.DampedApproachUnscaledTime(paperHeight, target, target >= paperHeight ? RollTime : RollTime / 2);
        bool show = wanted || paperHeight > MinPaperHeight + 2;
        alpha = Mathf.MoveTowards(alpha, show ? 1 : 0, Time.unscaledDeltaTime / (show ? FadeTime : FadeTime / 2));
        if (!show && alpha <= 0)
        {
            Reset();
        }
    }

    /// <summary>Gone at once, with nothing left to finish: when the panel it belongs to is off the screen.</summary>
    public void Reset()
    {
        shown = -1;
        leaveTimer = 0;
        alpha = 0;
        wantedHeight = 0;
        paperHeight = MinPaperHeight;
    }

    private bool Wanted => leaveTimer > 0 && shown >= 0 && !closing;

    /// <summary>
    /// Draws the scroll beside <paramref name="anchor"/>, the panel as drawn in reference pixels: to its right or to
    /// its left, its top level with the panel's.
    /// </summary>
    public void Draw(Rect anchor, bool rightOfAnchor, Font font, string heading, string tag, string body)
    {
        if (shown < 0 || alpha <= 0)
        {
            return;
        }

        EnsureTextures();
        EnsureStyles(font);

        float width = PaperWidth * ScaleX;
        float rollHeight = RollRows * ScaleY;
        float x = rightOfAnchor ? anchor.xMax + Gap : anchor.x - Gap - width;
        float top = anchor.y;
        float paperTop = top + rollHeight / 2;
        // never below the screen's bottom: at 1366 x 768 and under, the screen is only 768 reference pixels high, and a
        // long text would carry the bottom roll off it (mod 2060); the text is then cut where the paper ends, and logged
        float maxPaper = Mathf.Min(MaxPaperRows * ScaleY, UiScale.Height - PlayerPanelState.PanelMargin - top - rollHeight);

        // how long the text wants the paper, measured as it is drawn: at the screen's scale the font is a whole size
        // near the reference one (27 for 20 at 2560 x 1440), so it does not wrap or stand exactly as that one does,
        // and the longest text, Missile's, ran under the bottom roll
        float f = UiScale.Factor;
        float textWidth = width - TextLeft - TextRight;
        float headingHeight = UiScale.Style(headingStyle).CalcSize(new GUIContent(heading)).y / f;
        float tagHeight = tag != null ? UiScale.Style(tagStyle).CalcSize(new GUIContent(tag)).y / f : 0;
        float bodyHeight = UiScale.Style(textStyle).CalcHeight(new GUIContent(body), textWidth * f) / f;
        float fullHeight = rollHeight / 2 + TextTop + headingHeight + tagHeight + 0.5f * TextSize + bodyHeight + TextBottom + rollHeight / 2;
        wantedHeight = Mathf.Min(maxPaper, fullHeight);
        if (fullHeight > maxPaper && loggedCut != shown)
        {
            loggedCut = shown;
            Debug.Log($"[HelpScroll] text cut: '{heading}' wants {fullHeight:F0} reference pixels of paper, the screen leaves {maxPaper:F0}");
        }

        Color oldColour = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        GuiInput.RegisterBlockingRect(UiScale.R(x, top, width, paperHeight + rollHeight));

        // the paper unrolled so far, from its top
        float shownRows = paperHeight / ScaleY;
        UiScale.DrawTextureWithTexCoords(UiScale.R(x, paperTop, width, paperHeight), paperTexture,
            new Rect(0, 1 - shownRows / MaxPaperRows, 1, shownRows / MaxPaperRows));

        // the text, cut where the paper ends
        GUI.BeginGroup(UiScale.R(x, paperTop, width, paperHeight));
        float y = rollHeight / 2 + TextTop;
        GUI.Label(UiScale.R(TextLeft, y, textWidth, headingHeight), heading, UiScale.Style(headingStyle));
        y += headingHeight;
        if (tag != null)
        {
            GUI.Label(UiScale.R(TextLeft, y, textWidth, tagHeight), tag, UiScale.Style(tagStyle));
            y += tagHeight;
        }

        y += 0.5f * TextSize;
        GUI.Label(UiScale.R(TextLeft, y, textWidth, bodyHeight + TextSize), body, UiScale.Style(textStyle));
        GUI.EndGroup();

        // the bottom roll's soft shadow on the paper, then the two rolls, alike: the user's choice of 4 December 2026,
        // after a bottom roll whose torn edges followed the paper unrolled, and one with a wider paper wound under it
        float bottomRollY = paperTop + paperHeight - rollHeight / 2;
        GUI.color = new Color(0, 0, 0, 0.22f * alpha);
        GUI.DrawTexture(UiScale.R(x + ShadowInset, bottomRollY - 3, width - 2 * ShadowInset, 3), plainTexture);
        GUI.color = new Color(1, 1, 1, alpha);
        UiScale.DrawTexture(UiScale.R(x, bottomRollY, width, rollHeight), rollTexture);
        UiScale.DrawTexture(UiScale.R(x, top, width, rollHeight), rollTexture);

        GUI.color = oldColour;
    }

    private void EnsureStyles(Font font)
    {
        if (headingStyle == null)
        {
            headingStyle = new GUIStyle { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            tagStyle = new GUIStyle { fontStyle = FontStyle.Italic, wordWrap = false, clipping = TextClipping.Clip };
            textStyle = new GUIStyle { fontStyle = FontStyle.Normal, wordWrap = true, richText = true };
        }

        headingStyle.font = tagStyle.font = textStyle.font = font;
        headingStyle.normal.textColor = tagStyle.normal.textColor = textStyle.normal.textColor = SpellListPanel.Ink;
        headingStyle.fontSize = HeadingSize;
        tagStyle.fontSize = TagSize;
        textStyle.fontSize = TextSize;
    }

    /// <summary>
    /// Cuts the parchment out of the blank map, in the tone in force: the map's left edge, and the same edge turned
    /// round for the right; colour 3, outside the torn edge, clear. Its first rows are the rolls, then the paper.
    /// </summary>
    private static void EnsureTextures()
    {
        if (sourceVersion == Parchment.Version && paperTexture != null)
        {
            return;
        }

        byte[] map = SpellListPanel.ReadBlankMap();
        Color[] palette = SpellListPanel.BlankMapPalette;
        source = new Color[PaperWidth * SourceRows];
        for (int y = 0; y < SourceRows; ++y)
        {
            int mapY = FirstMapRow + y;
            for (int x = 0; x < PaperWidth; ++x)
            {
                int mapX = x < PaperWidth - EdgeDepth ? x : PaperWidth - 1 - x;
                int index = map[mapY * SpellListPanel.MapWidth + mapX];
                Color c = Parchment.Shift(palette[index]);
                c.a = index == SpellListPanel.OutsideColour ? 0 : 1;
                source[y * PaperWidth + x] = c;
            }
        }

        Color[] paper = new Color[PaperWidth * MaxPaperRows];
        for (int y = 0; y < MaxPaperRows; ++y)
        {
            // Unity's rows run from the bottom
            System.Array.Copy(source, (RollRows + y) * PaperWidth, paper, (MaxPaperRows - 1 - y) * PaperWidth, PaperWidth);
        }

        paperTexture = MakeTexture(PaperWidth, MaxPaperRows, paper);
        rollTexture = MakeTexture(PaperWidth, RollRows, Roll(0));
        plainTexture = MakeTexture(1, 1, new[] { Color.white });
        sourceVersion = Parchment.Version;
    }

    /// <summary>A roll: <see cref="RollRows"/> rows of the parchment from a row of the cut, shaded as a cylinder.</summary>
    private static Color[] Roll(int firstRow)
    {
        Color[] roll = new Color[PaperWidth * RollRows];
        for (int y = 0; y < RollRows; ++y)
        {
            int row = Mathf.Min(firstRow + y, SourceRows - 1);
            float shade = RollShade[y];
            for (int x = 0; x < PaperWidth; ++x)
            {
                Color c = source[row * PaperWidth + x];
                roll[(RollRows - 1 - y) * PaperWidth + x] = new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade), c.a);
            }
        }

        return roll;
    }

    private static Texture2D MakeTexture(int width, int height, Color[] pixels)
    {
        Texture2D tex = new(width, height, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }
}
