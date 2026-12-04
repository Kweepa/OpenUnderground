using UnityEngine;

/// <summary>
/// The colour of the blank map's parchment, BLNKMAP.BYT, wherever the game draws it: the map, the spell list and
/// the help scroll. Every pixel is moved by the same amount, so the paper's grain and its torn edges stay as they
/// are and only its overall tone changes: from the parchment's own mean to <see cref="Target"/>.
/// </summary>
/// <remarks>
/// Made lighter than the original's on the user's request of 4 December 2026, so the dark text on it reads
/// better. Whoever builds a texture from the parchment rebuilds it when <see cref="Version"/> changes.
/// </remarks>
public static class Parchment
{
    // The parchment's mean, measured on its plain middle once the data is loaded.
    private static bool measured;
    private static Color mean;

    // The tone the user chose in play with a picker, 4 December 2026, #815D44.
    private static readonly Color DefaultTone = new Color32(0x81, 0x5d, 0x44, 0xff);

    private static bool targetSet;
    private static Color target;

    /// <summary>Counts the changes of <see cref="Target"/>, for the textures made from the parchment.</summary>
    public static int Version { get; private set; }

    /// <summary>The parchment's tone: its mean colour once moved.</summary>
    public static Color Target
    {
        get
        {
            Measure();
            return targetSet ? target : DefaultTone;
        }
        set
        {
            target = value;
            targetSet = true;
            ++Version;
        }
    }

    /// <summary>The parchment's own mean colour.</summary>
    public static Color Mean
    {
        get
        {
            Measure();
            return mean;
        }
    }

    /// <summary>A colour of the parchment, moved to the tone in force; its alpha is kept.</summary>
    public static Color Shift(Color c)
    {
        Color t = Target;
        Color m = mean;
        return new Color(Mathf.Clamp01(c.r + t.r - m.r), Mathf.Clamp01(c.g + t.g - m.g), Mathf.Clamp01(c.b + t.b - m.b), c.a);
    }

    /// <summary>The mean of the map's plain middle, clear of its torn edges and of its buttons on the right.</summary>
    private static void Measure()
    {
        if (measured || DataLoader.sDataLoader == null)
        {
            return;
        }

        byte[] map = SpellListPanel.ReadBlankMap();
        Color[] palette = SpellListPanel.BlankMapPalette;
        float r = 0, g = 0, b = 0;
        int n = 0;
        for (int y = 30; y < 170; ++y)
        {
            for (int x = 20; x < 200; ++x)
            {
                Color c = palette[map[y * SpellListPanel.MapWidth + x]];
                r += c.r;
                g += c.g;
                b += c.b;
                ++n;
            }
        }

        mean = new Color(r / n, g / n, b / n, 1);
        measured = true;
    }
}
