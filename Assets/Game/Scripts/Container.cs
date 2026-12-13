using UnityEngine;

public class Container : UUObject
{
    /// <summary>A bag opens; the rune bag opens the magic panel instead (Inventory.OpenBagAt()).</summary>
    public override string GetLookText()
    {
        return type == EObjectType.RuneBag ? "Magic panel" : "Open";
    }

    /// <summary>The urn's picture is drawn smaller (SmallUrn()); every other container keeps the original's.</summary>
    public override Texture2D GetInventoryTex()
    {
        Texture2D tex = base.GetInventoryTex();
        return type == EObjectType.Urn ? SmallUrn(tex) : tex;
    }

    // The urn redrawn 12 pixels wide and 11 high from the original's 16 by 13 (OBJECTS.GR 140), so that in the pack it
    // no longer looks bigger than the box (the user's choice, 13 December 2026). One letter a pixel, '.' none; each
    // letter takes its colour from a pixel of the original's picture (UrnColourAt), so the palette stays the game's.
    private static readonly string[] UrnPicture =
    {
        "....aaaa....",
        "...abcdba...",
        "..abeffbga..",
        ".abaaheaaba.",
        "abeeaaaabiba",
        "abejebbfkgba",
        "abhjjebfkgia",
        "afehhebbkgfa",
        ".abeeeebkba.",
        "..afbbkkfa..",
        "...aaaaaa...",
    };

    // Where in the original's picture each letter's colour is, column and row counted from its top left: letter a at
    // UrnColourX[0], UrnColourY[0], b at the second, and so on.
    private const string UrnLetters = "abcdefghijk";
    private static readonly int[] UrnColourX = { 0, 1, 6, 7, 5, 7, 11, 6, 11, 4, 9 };
    private static readonly int[] UrnColourY = { 7, 7, 3, 3, 4, 4, 4, 5, 6, 7, 7 };

    // The picture's place in the 16 x 16 frame: centred, and on the original's bottom row, 14.
    private const int UrnLeft = 2;
    private const int UrnTop = 4;

    private static Texture2D smallUrnSource;
    private static Texture2D smallUrn;

    private static Texture2D SmallUrn(Texture2D source)
    {
        if (source == null || source == smallUrnSource)
        {
            return source == null ? null : smallUrn;
        }

        smallUrnSource = source;
        smallUrn = source;
        int w = source.width;
        int h = source.height;
        if (w < 16 || h < 16)
        {
            return smallUrn;
        }

        // a texture's rows run from the bottom
        Color[] colours = new Color[UrnLetters.Length];
        for (int i = 0; i < UrnLetters.Length; ++i)
        {
            colours[i] = source.GetPixel(UrnColourX[i], h - 1 - UrnColourY[i]);
        }

        Color[] pixels = new Color[w * h];
        for (int y = 0; y < UrnPicture.Length; ++y)
        {
            string row = UrnPicture[y];
            for (int x = 0; x < row.Length; ++x)
            {
                if (row[x] != '.')
                {
                    pixels[(h - 1 - (UrnTop + y)) * w + UrnLeft + x] = colours[UrnLetters.IndexOf(row[x])];
                }
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
        {
            name = "small urn",
            filterMode = source.filterMode,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels(pixels);
        tex.Apply();
        smallUrn = tex;
        return smallUrn;
    }
}
