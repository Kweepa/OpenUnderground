using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// One scale for every panel drawn in raw pixels.
/// </summary>
/// <remarks>
/// The interface is laid out in the pixels of a 1920x1080 screen and drawn at one uniform scale,
/// so it keeps its shape on any monitor instead of stretching with the aspect ratio. 1920x1080 is
/// the size this project's interface is already drawn at: it is the default window size in the
/// project settings, and the in game panels are sized in raw pixels to suit it.
///
/// The scale has three ranges. From 1366x768 to 1920x1080 it is 1: the panels keep their size and
/// only move, anchored to the edges they hang from, so a small screen - a handheld's - does not get
/// small panels. Below 1366x768 everything shrinks together by the smaller of the two ratios, so
/// a Steam Deck (1280x800) and 1280x720 both get about 0.94. Above 1920x1080 everything grows
/// together until Max, past which the border grows instead of the interface, so a very large
/// display does not get a billboard. The scale is 1 at both ends of the middle range, so it never
/// jumps. Every layout therefore has to fit 1366x768 reference pixels. How much of the growth above
/// 1920x1080 the player wants is a preference, <see cref="GrowthPercent"/>: at 0 the panels keep
/// their 1920x1080 size on any larger screen, at 100 (the default) they grow as described.
///
/// A panel is written in reference pixels, measuring the screen with <see cref="Width"/> and
/// <see cref="Height"/> where it used Screen.width and Screen.height, and converts at the draw
/// call: <see cref="R(float, float, float, float)"/> for a rect, <see cref="Font"/> or
/// <see cref="Style"/> for text, <see cref="ToRef(Vector2)"/> for the pointer. The scale is
/// applied to each rect and each font size rather than through GUI.matrix, because IMGUI draws a
/// glyph at its font size and lets the matrix stretch it, which turns the text soft.
/// </remarks>
public static class UiScale
{
    /// <summary>
    /// The dark red of what hinders the player: the part of the sprint gauge tiredness takes, and the hunger and
    /// fatigue words of the stats panel that cost. The inventory's figures have a brighter one (Inventory).
    /// </summary>
    public static readonly Color HinderedRed = new Color(0.45f, 0.05f, 0.04f);

    public const float RefWidth = 1920f;
    public const float RefHeight = 1080f;
    public const float MinWidth = 1366f;
    public const float MinHeight = 768f;
    public const float Max = 2f;

    /// <summary>The preference behind <see cref="GrowthPercent"/>, an int from 0 to 100.</summary>
    public const string GrowthPrefsKey = "Options_InterfaceGrowth";
    public const int DefaultGrowthPercent = 100;

    // Factor is read hundreds of times a frame, so the preference is read once and kept; whoever
    // changes it goes through GrowthPercent, which keeps this in step.
    private static int growthPercent = -1;

    /// <summary>
    /// How much of the growth above 1920x1080 the interface takes, in percent: 0 keeps the panels at
    /// their 1920x1080 size on any larger screen, 100 lets them grow with it up to <see cref="Max"/>,
    /// and anything between grows them that share of the way. Below 1920x1080 it changes nothing.
    /// Setting it writes the preference and takes effect on the next frame.
    /// </summary>
    public static int GrowthPercent
    {
        get
        {
            if (growthPercent < 0)
            {
                growthPercent = Mathf.Clamp(PlayerPrefs.GetInt(GrowthPrefsKey, DefaultGrowthPercent), 0, 100);
            }
            return growthPercent;
        }
        set
        {
            growthPercent = Mathf.Clamp(value, 0, 100);
            PlayerPrefs.SetInt(GrowthPrefsKey, growthPercent);
        }
    }

    /// <summary>Screen pixels per reference pixel. See the remarks.</summary>
    public static float Factor
    {
        get
        {
            float below = Mathf.Min(Screen.width / MinWidth, Screen.height / MinHeight);
            if (below < 1f)
            {
                return below;
            }

            return Grown(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight));
        }
    }

    /// <summary>
    /// The share of <see cref="Factor"/> that the player's <see cref="GrowthPercent"/> leaves: 1 at
    /// 100, or on a screen no larger than 1920x1080; less on a larger screen when the growth is held
    /// back. For a page that sizes something by a measure of its own, such as the achievements grid
    /// by the screen's width, so that it is held back with the rest.
    /// </summary>
    public static float GrowthShare
    {
        get
        {
            float full = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 1f, Max);
            return Grown(full) / full;
        }
    }

    /// <summary>A ratio of the screen to 1920x1080 of 1 or more, as the interface takes it: capped at Max, then held back by the growth.</summary>
    private static float Grown(float ratio)
    {
        float full = Mathf.Clamp(ratio, 1f, Max);
        return 1f + (full - 1f) * GrowthPercent / 100f;
    }

    /// <summary>The screen's width in reference pixels: what Screen.width is to a panel laid out at 1920x1080.</summary>
    public static float Width => Screen.width / Factor;

    /// <summary>The screen's height in reference pixels.</summary>
    public static float Height => Screen.height / Factor;

    public static float S(float referencePixels)
    {
        return referencePixels * Factor;
    }

    public static Rect R(float x, float y, float width, float height)
    {
        float f = Factor;
        return new Rect(x * f, y * f, width * f, height * f);
    }

    public static Rect R(Rect reference)
    {
        return R(reference.x, reference.y, reference.width, reference.height);
    }

    /// <summary>A rect on screen back in reference pixels.</summary>
    public static Rect ToRef(Rect screen)
    {
        float f = Factor;
        return new Rect(screen.x / f, screen.y / f, screen.width / f, screen.height / f);
    }

    /// <summary>A point on screen, such as the pointer in GUI space, in reference pixels.</summary>
    public static Vector2 ToRef(Vector2 screen)
    {
        return screen / Factor;
    }

    /// <summary>A font size in reference pixels as it is drawn; never below 1, which IMGUI reads as the font's own size.</summary>
    public static int Font(float referenceSize)
    {
        return Mathf.Max(1, Mathf.RoundToInt(referenceSize * Factor));
    }

    private struct ScaledStyle
    {
        public GUIStyle Style;
        public float Factor;
    }

    // By source, then by size, since a panel often draws one style at two or three sizes in a frame.
    // Weak on the source: some panels make their styles anew every frame, and those copies must go
    // with them.
    private static readonly ConditionalWeakTable<GUIStyle, Dictionary<int, ScaledStyle>> scaledStyles =
        new ConditionalWeakTable<GUIStyle, Dictionary<int, ScaledStyle>>();

    /// <summary>
    /// A copy of <paramref name="style"/> with its font and padding scaled, for styles set in the
    /// inspector or shared between panels. Made once for each source and size, and again when the scale changes;
    /// the settings callers change from frame to frame - colour, alignment, wrapping, font style,
    /// padding - are copied on every call.
    /// </summary>
    public static GUIStyle Style(GUIStyle style)
    {
        int size = style.fontSize != 0 ? style.fontSize : style.font != null ? style.font.fontSize : 0;
        float f = Factor;
        Dictionary<int, ScaledStyle> bySize = scaledStyles.GetOrCreateValue(style);
        if (!bySize.TryGetValue(size, out ScaledStyle scaled) || scaled.Factor != f)
        {
            GUIStyle copy = new GUIStyle(style) { fontSize = size > 0 ? Font(size) : 0 };
            scaled = new ScaledStyle { Style = copy, Factor = f };
            bySize[size] = scaled;
        }

        GUIStyle s = scaled.Style;
        s.font = style.font;
        s.normal.textColor = style.normal.textColor;
        s.alignment = style.alignment;
        s.wordWrap = style.wordWrap;
        s.fontStyle = style.fontStyle;
        s.richText = style.richText;
        s.clipping = style.clipping;
        s.padding = Scaled(style.padding);
        s.contentOffset = style.contentOffset * f;
        return s;
    }

    // --- Pixel art at a scale that is not whole -------------------------------------------------
    //
    // The panels are the original's pixel art, point filtered: at 1920x1080 a texel is 3 x 3.6 screen
    // pixels, as it always was. Above that the texels come out of uneven sizes and their edges step,
    // which at 1440p and up reads as jagged. So above scale 1 a texture is drawn through a copy made
    // larger by repeating its texels, a whole number of times on each axis, with bilinear filtering:
    // the copy is stretched by EdgeSoftness or a little more, so each edge is softened over that many
    // screen pixels while the texels stay flat ("sharp bilinear"). At scale 1 and below - a handheld,
    // where the steps are a pixel and the user found the point filtering right - nothing changes.

    /// <summary>
    /// Screen pixels each edge of the pixel art is softened over, above scale 1, at the least: the copy's
    /// texels are repeated as often as leaves at least this much stretch. 1 was too little (30 October 2026).
    /// </summary>
    private const float EdgeSoftness = 1.5f;

    private const int MaxPrescale = 8;
    private const int MaxPrescaledSize = 2048;

    private struct Prescaled
    {
        public Texture2D Texture;
        public uint UpdateCount;
    }

    private static readonly ConditionalWeakTable<Texture2D, Dictionary<int, Prescaled>> prescaled =
        new ConditionalWeakTable<Texture2D, Dictionary<int, Prescaled>>();

    /// <summary>GUI.DrawTexture through <see cref="Sharp"/>.</summary>
    public static void DrawTexture(Rect screen, Texture texture, ScaleMode scaleMode = ScaleMode.StretchToFill, bool alphaBlend = true)
    {
        GUI.DrawTexture(screen, Sharp(texture, screen.width, screen.height), scaleMode, alphaBlend);
    }

    /// <summary>GUI.DrawTextureWithTexCoords through <see cref="Sharp"/>; the coordinates are the same on the copy.</summary>
    public static void DrawTextureWithTexCoords(Rect screen, Texture texture, Rect texCoords)
    {
        GUI.DrawTextureWithTexCoords(screen, Sharp(texture, screen.width / texCoords.width, screen.height / texCoords.height), texCoords);
    }

    /// <summary>
    /// The texture to draw a point filtered texture with when it is drawn width x height screen pixels whole: itself
    /// at scale 1 and below, above it a copy with its texels repeated (RepeatCount) and bilinear filtered. Textures that
    /// cannot be read, or are not point filtered, are drawn as they are.
    /// </summary>
    public static Texture Sharp(Texture texture, float width, float height)
    {
        if (!(texture is Texture2D picture) || Factor <= 1f || picture.filterMode != FilterMode.Point || PixelArt == EPixelArt.Sharp)
        {
            return texture;
        }

        // a picture imported without Read/Write, the stats panel's wood among them, through a copy that can be read: it
        // was drawn cut sharp above 1080p whatever the setting
        Texture2D source = Readable(picture);
        if (!source.isReadable)
        {
            return texture;
        }

        return PrescaledCopy(source, RepeatCount(width / source.width, source.width), RepeatCount(height / source.height, source.height));
    }

    /// <summary>The source with each texel repeated kx times across and ky down, bilinear filtered: made once, kept while the source is unchanged.</summary>
    private static Texture2D PrescaledCopy(Texture2D source, int kx, int ky)
    {
        int key = kx * (MaxPrescale + 1) + ky;

        Dictionary<int, Prescaled> byFactor = prescaled.GetOrCreateValue(source);
        if (byFactor.TryGetValue(key, out Prescaled copy) && copy.Texture != null && copy.UpdateCount == source.updateCount)
        {
            return copy.Texture;
        }

        if (copy.Texture != null)
        {
            Object.Destroy(copy.Texture);
        }
        copy = new Prescaled { Texture = Repeat(source, kx, ky), UpdateCount = source.updateCount };
        byFactor[key] = copy;
        return copy.Texture;
    }

    /// <summary>How often to repeat a texel on one axis: as often as leaves the copy stretched by EdgeSoftness at the least.</summary>
    private static int RepeatCount(float magnification, int size)
    {
        int k = Mathf.Clamp(Mathf.FloorToInt(magnification / EdgeSoftness), 1, MaxPrescale);
        while (k > 1 && size * k > MaxPrescaledSize)
        {
            --k;
        }
        return k;
    }

    /// <summary>
    /// The texture with each texel repeated kx times across and ky down, bilinear filtered. A clear texel takes the colour of an
    /// opaque neighbour first, still clear, so the filtering does not draw a dark fringe round the art.
    /// </summary>
    private static Texture2D Repeat(Texture2D source, int kx, int ky)
    {
        int w = source.width;
        int h = source.height;
        Color[] pixels = source.GetPixels();
        Color[] bled = (Color[])pixels.Clone();
        for (int y = 0; y < h; ++y)
        {
            for (int x = 0; x < w; ++x)
            {
                int i = y * w + x;
                if (pixels[i].a > 0f)
                {
                    continue;
                }
                int n = x > 0 && pixels[i - 1].a > 0f ? i - 1
                    : x < w - 1 && pixels[i + 1].a > 0f ? i + 1
                    : y > 0 && pixels[i - w].a > 0f ? i - w
                    : y < h - 1 && pixels[i + w].a > 0f ? i + w
                    : -1;
                if (n >= 0)
                {
                    bled[i] = new Color(pixels[n].r, pixels[n].g, pixels[n].b, 0f);
                }
            }
        }

        Color[] big = new Color[w * kx * h * ky];
        for (int y = 0; y < h * ky; ++y)
        {
            int row = (y / ky) * w;
            for (int x = 0; x < w * kx; ++x)
            {
                big[y * w * kx + x] = bled[row + x / kx];
            }
        }

        Texture2D copy = new Texture2D(w * kx, h * ky, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = source.wrapMode
        };
        copy.SetPixels(big);
        copy.Apply();
        return copy;
    }

    private static RectOffset Scaled(RectOffset o)
    {
        float f = Factor;
        return new RectOffset(Mathf.RoundToInt(o.left * f), Mathf.RoundToInt(o.right * f),
            Mathf.RoundToInt(o.top * f), Mathf.RoundToInt(o.bottom * f));
    }

    // --- The original's art softened: the spell icons and the panels ---------------------------------
    //
    // How much of it is softened is the player's choice, the setting Pixel art (mod 2100, Medium unless changed): Smooth all of what follows;
    // Medium the panels' rows blended without the soft outline, and the spell icons without it; Sharp nothing softened
    // anywhere, Sharp()'s edges above 1920x1080 included.

    /// <summary>The setting Pixel art, a place in <see cref="PixelArtNames"/>.</summary>
    public const string PixelArtKey = "Options_PixelArt";

    public enum EPixelArt
    {
        Smooth,
        Medium,
        Sharp
    }

    public static readonly string[] PixelArtNames = { "Smooth", "Medium", "Sharp" };

    /// <summary>The rows blended, the outlines cut sharp: the user's choice of 6 December 2026, in play.</summary>
    public const EPixelArt DefaultPixelArt = EPixelArt.Medium;

    // read hundreds of times a frame, as Factor is: read once, and kept in step by GameOptions.Apply()
    private static int pixelArt = -1;

    /// <summary>How much of the original's art is softened (see above). Setting it changes the copy kept, not the preference.</summary>
    public static EPixelArt PixelArt
    {
        get
        {
            if (pixelArt < 0)
            {
                pixelArt = Mathf.Clamp(PlayerPrefs.GetInt(PixelArtKey, (int)DefaultPixelArt), 0, PixelArtNames.Length - 1);
            }
            return (EPixelArt)pixelArt;
        }
        set
        {
            pixelArt = Mathf.Clamp((int)value, 0, PixelArtNames.Length - 1);
        }
    }
    //
    // The spell icons are drawn at whole scales with a soft edge (Magic.DrawIcon()). The panels draw the original's
    // pictures 3 reference pixels across and 3.6 down for each of their pixels: the original's pixel, 1.2 times as
    // tall as wide (320 x 200 on a 4:3 screen). A row cannot be 3.6 screen pixels, so drawn cut sharp the rows came
    // out 4 and 3 tall in turn; DrawArt() draws them as the icons are, then stretched (mod 2080).

    /// <summary>
    /// How far the edge of a softened picture is softened, in pixels of the screen at an interface scale of 1: the
    /// alpha of every pixel is the mean of the picture's within this distance of it, in a square. See <see cref="SoftCopy"/>.
    /// </summary>
    public const int SoftEdge = 1;

    /// <summary>The soft copies made so far, by scale and edge (64 x scale + edge) and then by the picture they come from.</summary>
    private static readonly Dictionary<int, Dictionary<Texture2D, Texture2D>> softCopies = new();

    /// <summary>
    /// A picture - a frame of a spell icon, a panel - enlarged scale times, each of its pixels a square of scale pixels, with its
    /// edge softened so it blends into the view behind it instead of standing out cut sharp: the alpha
    /// of each pixel is the mean of the enlarged icon's in the square of SoftEdge round it, so the
    /// outermost pixel of the icon is partly transparent and one more pixel all round, taking the
    /// colour of the icon beside it, faintly shows. The copy is SoftEdge pixels larger on every side
    /// than the icon at that scale, and drawn one texel to a pixel. Made the first time a picture is
    /// drawn at a scale, then kept. Null for a picture that cannot be read.
    /// </summary>
    public static Texture2D SoftCopy(Texture2D picture, int scale)
    {
        return SoftCopy(picture, scale, SoftEdge);
    }

    /// <summary>
    /// The same with the edge softened over edge pixels. At 0 the copy is the picture enlarged and nothing more: each
    /// pixel keeps its own alpha, and a clear pixel beside the picture takes its colour, still clear, so the filtering
    /// draws no dark fringe round it (the setting Pixel art at Medium).
    /// </summary>
    public static Texture2D SoftCopy(Texture2D picture, int scale, int edge)
    {
        if (picture == null || !picture.isReadable || scale < 1 || edge < 0 || edge > 63)
        {
            return null;
        }

        int key = 64 * scale + edge;
        if (!softCopies.TryGetValue(key, out Dictionary<Texture2D, Texture2D> byPicture))
        {
            byPicture = new Dictionary<Texture2D, Texture2D>();
            softCopies[key] = byPicture;
        }

        if (byPicture.TryGetValue(picture, out Texture2D made))
        {
            return made;
        }

        Color32[] source = picture.GetPixels32();
        int sourceWidth = picture.width;
        int width = picture.width * scale, height = picture.height * scale;
        int outWidth = width + 2 * edge, outHeight = height + 2 * edge;

        // the enlarged icon, -1 where it is transparent, else the index of its source pixel
        int SourceAt(int x, int y)
        {
            x -= edge;
            y -= edge;
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return -1;
            }

            int i = (y / scale) * sourceWidth + x / scale;
            return source[i].a > 0 ? i : -1;
        }

        // the alpha is counted in the square of edge round a pixel, the colour of one outside the picture taken from
        // the square of at least one
        int reach = Mathf.Max(edge, 1);
        int square = (2 * edge + 1) * (2 * edge + 1);
        Color32[] pixels = new Color32[outWidth * outHeight];
        for (int y = 0; y < outHeight; ++y)
        {
            for (int x = 0; x < outWidth; ++x)
            {
                int count = 0, alpha = 0, r = 0, g = 0, b = 0;
                for (int dy = -reach; dy <= reach; ++dy)
                {
                    for (int dx = -reach; dx <= reach; ++dx)
                    {
                        int i = SourceAt(x + dx, y + dy);
                        if (i >= 0)
                        {
                            ++count;
                            if (Mathf.Abs(dx) <= edge && Mathf.Abs(dy) <= edge)
                            {
                                alpha += source[i].a;
                            }
                            r += source[i].r;
                            g += source[i].g;
                            b += source[i].b;
                        }
                    }
                }

                // a pixel of the icon keeps its colour; one outside takes that of the icon beside it
                int own = SourceAt(x, y);
                Color32 colour = own >= 0 ? source[own]
                    : count > 0 ? new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 0)
                    : new Color32(0, 0, 0, 0);
                // the mean of the alpha round it: the share of the icon there, for an icon whole or clear; a picture
                // partly see-through, as the inventory's stone of the weight in hand with its shadow, keeps its own
                colour.a = edge > 0 ? (byte)(alpha / square) : colour.a;
                pixels[y * outWidth + x] = colour;
            }
        }

        // Bilinear: one texel to a pixel at a scale of the interface of 1 it draws them as they are,
        // and at any other scale it blends the pixels instead of cutting some wider than others.
        made = new Texture2D(outWidth, outHeight, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        made.SetPixels32(pixels);
        made.Apply();
        byPicture[picture] = made;
        return made;
    }

    /// <summary>
    /// The pixels of a texture, whether or not the import settings left it readable.
    /// </summary>
    /// <remarks>
    /// A texture imported with Read/Write off keeps no copy in memory, so GetPixels throws. The
    /// way round it that needs nothing new shipped is to draw it once into a render target and
    /// read that back, which is a copy and not a conversion: no shader, no material, no asset.
    /// It happens once per texture in a session. The read back needs no particular moment in the
    /// frame: what has to wait for the end of one is reading the screen, and this reads a render
    /// target of its own, made and made active two lines above.
    /// </remarks>
    public static Color[] ReadPixels(Texture2D source)
    {
        if (source.isReadable)
        {
            return source.GetPixels();
        }

        RenderTexture target = RenderTexture.GetTemporary(
            source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            Texture2D copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipChain: false);
            copy.ReadPixels(new Rect(0.0f, 0.0f, source.width, source.height), 0, 0);
            copy.Apply();
            Color[] pixels = copy.GetPixels();
            Object.Destroy(copy);
            return pixels;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    /// <summary>
    /// A picture of the original's art with its top left at x, y, scaleX reference pixels across and scaleY down for
    /// each of its pixels, drawn as the spell icons are: a copy enlarged by the whole part of the smaller scale, its
    /// outline softened by a pixel (SoftCopy()), stretched by what is left and filtered bilinear, its left on a
    /// whole screen pixel. At 3 x 3.6 and a scale of 1 the columns are whole and each row of the art is 3 screen rows of
    /// its own colour and one blended with the next, so the rows look alike; at any other scale the pixels blend the
    /// same way instead of coming out of uneven sizes. A picture that cannot be read is drawn as before.
    /// </summary>
    public static void DrawArt(float x, float y, Texture tex, float scaleX, float scaleY)
    {
        if (tex == null)
        {
            return;
        }

        int copyScale = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(scaleX, scaleY) + 0.001f));
        // Smooth softens the outline, Medium only blends; some fields hold a Texture, the cursors' for one; a Texture2D in fact
        int edge = PixelArt == EPixelArt.Smooth ? SoftEdge : 0;
        Texture2D soft = tex is Texture2D art && PixelArt != EPixelArt.Sharp ? SoftCopy(Readable(art), copyScale, edge) : null;
        if (soft == null)
        {
            DrawTexture(R(x, y, scaleX * tex.width, scaleY * tex.height), tex);
            return;
        }

        // the copy is edge larger on every side, and stretched by what the whole scale left
        float stretchX = scaleX / copyScale, stretchY = scaleY / copyScale;
        Rect r = R(x - edge * stretchX, y - edge * stretchY,
            soft.width * stretchX, soft.height * stretchY);
        r.x = Mathf.Round(r.x);
        GUI.DrawTexture(r, soft);
    }

    private static readonly Dictionary<Texture2D, Texture2D> readableCopies = new Dictionary<Texture2D, Texture2D>();

    /// <summary>
    /// The texture itself if it can be read, else a copy that can, made once (ReadPixels()): the cursors and the
    /// inventory's crack patch are imported without Read/Write, and SoftCopy() reads its source.
    /// </summary>
    private static Texture2D Readable(Texture2D tex)
    {
        if (tex.isReadable)
        {
            return tex;
        }

        if (!readableCopies.TryGetValue(tex, out Texture2D copy))
        {
            copy = null;
            try
            {
                Color[] pixels = ReadPixels(tex);
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, mipChain: false)
                {
                    name = tex.name + " (readable)",
                    filterMode = tex.filterMode,
                    wrapMode = tex.wrapMode
                };
                copy.SetPixels(pixels);
                copy.Apply();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[UiScale] {tex.name} cannot be read, drawn as it is: {e.Message}");
            }

            readableCopies[tex] = copy;
        }

        return copy != null ? copy : tex;
    }

    // --- The original's art drawn on the whole screen, scaled from 320 x 200 on each axis (mod 2100, fix 726) ----------
    //
    // The map, the title screens and character creation scale the original's 320 x 200 screen by the window's width and
    // height apart: at 1920 x 1080 6 across and 5.4 down, so drawn cut sharp their rows come out 6 and 5 tall in turn.
    // At Medium and Smooth they are drawn through a copy enlarged by the whole part of the scale on each axis, the rest
    // stretched and filtered, as DrawArt() does the panels: each row looks the same height. At Sharp, cut sharp.

    /// <summary>
    /// A place that draws a picture as large as the screen, the map's page or the title's, with the texture it draws
    /// it through: the picture enlarged by whole steps on the graphics card, made again when the picture or its frame
    /// changes. One for each place, so a picture of 64 frames, the title's, costs one texture and not 64.
    /// </summary>
    public sealed class PixelArtCanvas
    {
        private RenderTexture target;
        private Texture drawn;
        private uint drawnUpdate;

        internal Texture Enlarged(Texture2D source, int kx, int ky)
        {
            int w = source.width * kx, h = source.height * ky;
            if (target == null || target.width != w || target.height != h)
            {
                if (target != null)
                {
                    target.Release();
                    Object.Destroy(target);
                }
                target = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                drawn = null;
            }

            if (drawn != source || drawnUpdate != source.updateCount || !target.IsCreated())
            {
                // the source is point filtered, so a whole number of steps copies each texel into a block
                RenderTexture previous = RenderTexture.active;
                Graphics.Blit(source, target);
                RenderTexture.active = previous;
                drawn = source;
                drawnUpdate = source.updateCount;
            }

            return target;
        }

        /// <summary>Frees the enlarged copy, for a place that goes away (a cutscene at its end); the next draw makes it again.</summary>
        internal void Release()
        {
            if (target != null)
            {
                target.Release();
                Object.Destroy(target);
                target = null;
            }
            drawn = null;
        }
    }

    // a canvas may be larger than the copies kept in memory: the title at 4K is 320 x 12 across
    private const int MaxCanvasScale = 16;

    /// <summary>
    /// The texture to draw a picture of the original's art with, drawn width x height screen pixels whole (for
    /// coordinates that show a part of it, the whole picture's size at that scale), at the setting Pixel art: at Sharp,
    /// or where both scales are whole, the picture itself, cut sharp; at Medium and Smooth a copy enlarged by the whole
    /// part of each scale and filtered, through canvas for a picture as large as the screen, else kept in memory. A
    /// picture that is not point filtered is drawn as it is.
    /// </summary>
    public static Texture PixelArtTexture(Texture texture, float width, float height, PixelArtCanvas canvas = null)
    {
        if (PixelArt == EPixelArt.Sharp || !(texture is Texture2D source) || source.filterMode != FilterMode.Point
            || source.width <= 0 || source.height <= 0)
        {
            return texture;
        }

        float sx = width / source.width, sy = height / source.height;
        int kx = Mathf.Max(1, Mathf.FloorToInt(sx + 0.001f));
        int ky = Mathf.Max(1, Mathf.FloorToInt(sy + 0.001f));
        if (Mathf.Abs(sx - kx) < 0.001f && Mathf.Abs(sy - ky) < 0.001f)
        {
            return texture;
        }

        if (canvas != null)
        {
            return canvas.Enlarged(source, Mathf.Min(kx, MaxCanvasScale), Mathf.Min(ky, MaxCanvasScale));
        }

        kx = Mathf.Min(kx, MaxPrescale);
        ky = Mathf.Min(ky, MaxPrescale);
        while (kx > 1 && source.width * kx > MaxPrescaledSize)
        {
            --kx;
        }
        while (ky > 1 && source.height * ky > MaxPrescaledSize)
        {
            --ky;
        }
        return PrescaledCopy(Readable(source), kx, ky);
    }
}
