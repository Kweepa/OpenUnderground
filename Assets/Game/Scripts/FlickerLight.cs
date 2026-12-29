using UnityEngine;

/// <summary>
/// The player's light. It follows the original's light level, 0 to 7, and fades as the original's does: flat near
/// the eye, then a straight line down to black, by distance alone.
/// </summary>
/// <remarks>
/// The original has no light that falls off. It shades every vertex and object by its distance from the eye d, in
/// eighths of a tile: shade = min(15, max(0, (d * w1 >> 6) + w3) + w2), 0 the texture's own colour and 15 black, with
/// w1, w2 and w3 the light level's row of SHADES.DAT (UW.EXE 0x81010, set_light, LIGHTING.C; 0xa9a0, 0x3065b). On
/// screenshots of it at all seven levels the floors are within a few hundredths of this; the walls and the ceilings
/// fade more slowly, seen up to a tile further.
/// The fade is made in DeferredShadingPlayerLight.shader, on this light only, so that the lights of others
/// (DynamicLights, campfires, lava) are seen from as far as they shine, which a fog to black would hide.
/// </remarks>
public class FlickerLight : MonoBehaviour
{
    /// <summary>How one light level looks. Distances in tiles from the eye.</summary>
    private readonly struct Reach
    {
        public readonly float bright;   // the brightness near the eye, 1 the texture's own colour
        public readonly float flat;     // how far it stays so
        public readonly float black;    // where nothing is seen any more
        public readonly float stretch;  // how much further than there it goes here
        public readonly float walls;    // the same on the walls and the doors
        public readonly float gain;     // what the brightness is multiplied by here
        public readonly float sheen;    // how much of the grey sheen of Unity's lights it lays on things, 0 to 1

        public Reach(float bright, float flat, float black, float stretch, float walls, float gain, float sheen)
        {
            this.bright = bright;
            this.flat = flat;
            this.black = black;
            this.stretch = stretch;
            this.walls = walls;
            this.gain = gain;
            this.sheen = sheen;
        }
    }

    // From SHADES.DAT, the whole-number steps of the shade taken at their middle: bright = 1 - w2 / 15, flat =
    // (0.5 - w3) * 8 / w1, black = (15.5 - w2 - w3) * 8 / w1.
    // The stretches put the last things seen where they are on screenshots of the original, whose walls are seen up to a
    // tile further than its floors: with one for all, either the walls went dark too soon or the floors, and the
    // creatures with them, too late. Daylight has one, already right.
    // The gain and the sheen are the user's choice on screenshots beside the original's and the game's before, 22 and 23
    // December 2026. The gain gives back what the angle and the ambient occlusion of the post-processing take: with it, by
    // a torch what is close by was too bright, so only Daylight has it whole and Night Vision a part. The sheen is the
    // grey Unity's own shading lays on everything, as the game had it: most of it up to the torch, for dull colours, then less
    // with each light, to 30%: with none, Daylight's colours were too strong.
    private static readonly Reach[] reaches =
    {
        new Reach(0.667f, 0.50f, 1.93f, 1.2f, 1.4f, 1.0f, 0.72f),     // 0: nothing lit
        new Reach(0.733f, 0.61f, 2.52f, 1.2f, 1.4f, 1.0f, 0.72f),     // 1: a candle
        new Reach(0.867f, 0.51f, 3.18f, 1.2f, 1.4f, 1.0f, 0.72f),     // 2: a torch
        new Reach(0.933f, 0.13f, 3.87f, 1.2f, 1.4f, 1.0f, 0.58f),     // 3: a taper, the Light spell
        new Reach(1.0f, 0.14f, 4.43f, 1.2f, 1.4f, 1.0f, 0.44f),       // 4: a lantern
        new Reach(1.0f, 0.19f, 5.90f, 1.15f, 1.3f, 1.2f, 0.3f),       // 5: Night Vision
        new Reach(1.0f, 0.22f, 6.89f, 1.15f, 1.15f, 1.3f, 0.3f),      // 6: Daylight, Roaming Sight
        new Reach(1.0f, 0.22f, 6.89f, 1.15f, 1.15f, 1.3f, 0.3f),      // 7: not used
    };

    /// <summary>What gives the light, where the original has only a level.</summary>
    private readonly struct Source
    {
        public readonly Color tint;     // multiplies the colours, about 1 on average, so that the view stays as bright
        public readonly bool pool;      // whether it throws a pool of light round the player
        public readonly float flicker;  // how much the pool flickers
        public readonly float colour;   // how much of the colours is seen, 1 all, 0 only greys

        public Source(Color tint, bool pool, float flicker = 0.0f, float colour = 1.0f)
        {
            this.tint = tint;
            this.pool = pool;
            this.flicker = flicker;
            this.colour = colour;
        }
    }

    // Ours, the user's choice of 23 December 2026: the original shades evenly round the eye, colours nothing and does not
    // flicker. A light throws a pool with an edge round the player, and only the pool flickers: when all the light did, it
    // tired the eyes. A candle is yellow, a torch orange, the taper between; the taper and the lantern burn steadier, and
    // what is cast is white and still. The dark and Night Vision have no light to throw, and the eye of Roaming Sight none.
    private static readonly Source even = new Source(Color.white, false);
    private static readonly Source spell = new Source(Color.white, true);
    private static readonly Source candle = new Source(new Color(1.14f, 1.055f, 0.805f), true, 0.04f);
    private static readonly Source torch = new Source(new Color(1.19f, 1.02f, 0.79f), true, 0.06f);
    private static readonly Source taper = new Source(new Color(1.155f, 1.045f, 0.80f), true, 0.015f);
    private static readonly Source lantern = new Source(Color.white, true, 0.01f);
    // In the dark the eye barely sees colours.
    private static readonly Source dark = new Source(Color.white, false, 0.0f, 0.35f);

    // The pool: how much brighter it is at its middle; the brightness it may reach, 1 being the texture's own colour; the
    // distance from the light, in tiles, at which it is half as strong and the one at which it ends.
    private const float PoolStrength = 3.0f;
    private const float PoolLimit = 2.0f;
    private const float PoolHalf = 1.0f;
    private const float PoolEnd = 2.0f;

    // How much a flicker takes from the pool's strength and from its width, times the source's share.
    private const float FlickerStrength = 3.0f;
    private const float FlickerWidth = 1.5f;

    private const int roamingSightLevel = 6;    // UW.EXE 0x7e78d

    // Level 9, the Ethereal Void, has no darkness: the original draws it unshaded (process_grid, GRIDDB.C). It keeps
    // Kweepa's light, the same whatever the player carries.
    private const int voidLevel = 9;
    private const float voidRange = 32.0f;
    private const float voidIntensity = 3.0f;

    // How much the angle of a surface to the light darkens it, 0 to 1. Not at all in the original, but with none the
    // models here look like cut-outs: the user's choice on screenshots at 0, 25, 50 and 100%, 22 December 2026.
    private const float AngleShading = 0.35f;

    // How soft the edges of its shadows are: the radius of what burns, in metres. The nearer to the light a thing is, the
    // wider the edge of its shadow, as with a real flame; 0 makes them sharp. Bigger than a torch's flame, so
    // that the shadow of a corner the player walks past does not sweep over the room as a hard line.
    // 0.15 as Kweepa wrote it, kept for his own shadow, the kind Fine of Avatar's light shadows; half as much again for
    // the kind Soft, by the user's eye, 27 December 2026, with a key that widened and narrowed the edges as he played.
    private const float ShadowSoftness = 0.225f;
    private const float ShadowSoftnessAsWritten = 0.15f;

    /// <summary>
    /// The smoothness of the materials of walls and doors, by which the shader tells them from the rest: a whole number
    /// of 255ths, as the smoothness is kept while drawing, and too little to be seen.
    /// </summary>
    public const float WallSmoothness = 2.0f / 255.0f;

    // The end of the line to black is rounded over this share of its length each way, or it is seen as an edge.
    private const float Softness = 0.2f;

    // The share of grey in what Unity's lights showed before, measured on screenshots of floors and ceilings: 0.55 to 0.62.
    private const float FullSheen = 0.6f;

    // What the shader does not draw, the see-through things, is lit by Unity's own fall-off, at about this strength.
    private const float seeThroughIntensity = 2.0f;

    private static readonly int playerLightId = Shader.PropertyToID("_PlayerLight");
    private static readonly int playerLightWallsId = Shader.PropertyToID("_PlayerLightWalls");
    private static readonly int playerLightPoolId = Shader.PropertyToID("_PlayerLightPool");
    private static readonly int playerLightTintId = Shader.PropertyToID("_PlayerLightTint");
    private static readonly int playerLightShadeId = Shader.PropertyToID("_PlayerLightShade");
    private static readonly int playerLightSizeId = Shader.PropertyToID("_PlayerLightSize");

    /// <summary>
    /// The light the player sees by: his own, or the eye's under Roaming Sight. For what is lit by hand (MistCloud).
    /// </summary>
    public static Light LightInUse { get; private set; }

    private Light cachedLight;
    private float timeToNextFlicker;
    private float flickerNow;       // 0 the pool at its fullest, 1 at its least
    private float flickerNext;
    private Vector3 homePosition;
    private bool highLight;

    // Where the light is, from the eye (mod 2310, and the user's places of 23 December 2026, tried one by one in play).
    // On the eye its shadows fall behind what casts them and cannot be seen, so a light that is held is at its hand:
    // 35 cm to the side it is carried on, the left or the right shoulder or hand, 29 cm above the eye and 30 cm ahead,
    // as a torch is held up. The Light spell and Daylight shine from the middle, as high and as far ahead; so do two
    // lights as bright as each other, one on each side. The dark and Night Vision, which cast no shadow, are on the eye.
    private const float HandAside = 0.35f;
    private static readonly Vector3 heldAhead = new Vector3(0.0f, 0.29f, 0.3f);

    // The hand is 46 cm from the middle of a body 30 cm wide, so against a wall the light was a few centimetres off it,
    // or behind it: the wall went dark, lit along its face or from its back (the user, 23 December 2026). The light
    // goes out from the eye towards its place only as far as it keeps this clear of everything, the width of the body.
    private const float HandClearance = 0.3f;

    // How fast the light goes out to its place once there is room, in lengths of that way a second; it comes in at once.
    private const float HandOutSpeed = 4.0f;

    private int handBlockers;
    private Vector3 heldPlace;      // where the light was going, from the eye
    private float handOut;          // how far out from the eye the light is, 0 to 1

    void Start()
    {
        cachedLight = GetComponent<Light>();
        homePosition = transform.localPosition;
        // of the two, the one at the eye; the one at the feet casts no shadows, and is on only in the Void
        highLight = homePosition.y > 1.0f;
        handBlockers = LayerMask.GetMask("Default", "Environment", "Ceiling", "Objects", "Characters");
    }

    private static bool InVoid => LevelLoader.sLevelLoader.loadedLevel == voidLevel;

    /// <summary>How far the player's light reaches, in metres: past it all is black but the walls and what others light.</summary>
    public static float PlayerLightReach()
    {
        if (InVoid)
        {
            return voidRange;
        }
        Reach reach = reaches[PlayerObject.ViewLightLevel()];
        return End(reach, reach.stretch) * LevelLoader.xzScale;
    }

    // Where the rounded line ends in black, in tiles.
    private static float End(Reach reach, float stretch)
    {
        return reach.flat + (reach.black * stretch - reach.flat) * (1.0f + Softness);
    }

    void Update()
    {
        if (cachedLight == null)
        {
            return;
        }

        if (highLight)
        {
            LightShadows shadows = DynamicLights.PlayerShadows();
            if (cachedLight.shadows != shadows)
            {
                cachedLight.shadows = shadows;
                DynamicLights.ShadowSettings(cachedLight);
            }
            // the Void keeps Kweepa's light where he put it
            transform.localPosition = InVoid ? homePosition : HeldPosition();
        }

        if (InVoid)
        {
            cachedLight.enabled = true;
            cachedLight.range = voidRange;
            cachedLight.color = Color.white;
            // * 0.5 because there are two lights
            cachedLight.intensity = 0.5f * voidIntensity;
            if (highLight)
            {
                Shader.SetGlobalVector(playerLightId, Vector4.zero);
            }
            return;
        }

        if (!highLight)
        {
            cachedLight.enabled = false;
            return;
        }

        // under Roaming Sight the eye is elsewhere, and so is the light
        Light roaming = Magic.sMagic != null ? Magic.sMagic.RoamingSightLight : null;
        cachedLight.enabled = roaming == null;
        int level = roaming != null ? roamingSightLevel : PlayerObject.ViewLightLevel();
        LightInUse = roaming != null ? roaming : cachedLight;
        Shade(LightInUse, reaches[level],
            roaming != null ? even : SourceOf(level));
    }

    /// <summary>
    /// Where the light is, from the eye: nowhere but on it in the dark and under Night Vision; to the side of the
    /// brightest light the player carries lit; in the middle for a spell's light, or for two as bright on both sides.
    /// </summary>
    private static Vector3 PlaceOfLight()
    {
        if (Inventory.sInv == null || Magic.sMagic == null || Magic.sMagic.IsSpellActive(Magic.ESpell.NightVision))
        {
            return Vector3.zero;
        }

        int left = 0, right = 0;
        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            if (Inventory.sInv.invSlotContents[(int)slot] is LightSource worn && worn.IsLit())
            {
                if (slot is EInvSlot.RightShoulder or EInvSlot.RightHand)
                {
                    right = Mathf.Max(right, worn.Brightness);
                }
                else
                {
                    left = Mathf.Max(left, worn.Brightness);
                }
            }
        }

        int level = PlayerObject.PlayerLightLevel();
        if (level <= 0)
        {
            return Vector3.zero;
        }
        // a spell brighter than what is carried gives the light; as bright, the carried one does (SourceOf())
        if (Mathf.Max(left, right) < level || left == right)
        {
            return heldAhead;
        }
        return heldAhead + (right > left ? HandAside : -HandAside) * Vector3.right;
    }

    /// <summary>
    /// The light's place in the player's space: <see cref="PlaceOfLight"/>, or as far towards it from the eye as a
    /// ball of <see cref="HandClearance"/> goes without touching a wall, a ceiling, a door or a creature.
    /// </summary>
    private Vector3 HeldPosition()
    {
        Transform body = transform.parent;
        PlayerObject player = PlayerObject.Player;
        if (body == null || player == null)
        {
            return homePosition;
        }

        Vector3 eye = new Vector3(0.0f, player.cameraOffset, 0.0f);
        Vector3 place = PlaceOfLight();
        if (place != heldPlace)
        {
            // a light lit, put out or changed hands: out again from the eye
            heldPlace = place;
            handOut = 0.0f;
        }
        if (place == Vector3.zero)
        {
            return eye;
        }

        Vector3 from = body.TransformPoint(eye);
        Vector3 way = body.TransformPoint(eye + place) - from;
        float length = way.magnitude;
        float free = 1.0f;
        if (length < 1e-4f || Physics.CheckSphere(from, HandClearance, handBlockers, QueryTriggerInteraction.Ignore))
        {
            free = 0.0f;
        }
        else if (Physics.SphereCast(from, HandClearance, way / length, out RaycastHit hit, length, handBlockers,
            QueryTriggerInteraction.Ignore))
        {
            free = hit.distance / length;
        }

        handOut = free < handOut ? free : Mathf.MoveTowards(handOut, free, HandOutSpeed * Time.deltaTime);
        return eye + place * handOut;
    }

    /// <summary>What gives the light of this level. The taper and the Light spell share theirs.</summary>
    private static Source SourceOf(int level)
    {
        return level switch
        {
            0 => dark,
            1 => candle,
            2 => torch,
            3 => TaperLit() ? taper : spell,
            4 => lantern,
            6 => spell,
            _ => even,
        };
    }

    private static bool TaperLit()
    {
        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            if (Inventory.sInv.invSlotContents[(int)slot] is LightSource worn && worn.type == EObjectType.Taper && worn.IsLit())
            {
                return true;
            }
        }
        return false;
    }

    private void Shade(Light light, Reach reach, Source source)
    {
        float flat = reach.flat * LevelLoader.xzScale;
        float black = reach.black * reach.stretch * LevelLoader.xzScale;
        float blackWalls = reach.black * reach.walls * LevelLoader.xzScale;

        // Unity draws nothing past the range, and the light can be half a metre off the eye. The odd centimetres keep
        // it apart from every other light's range, by which the shader tells this light.
        light.range = End(reach, reach.walls) * LevelLoader.xzScale + 1.0137f;
        light.intensity = seeThroughIntensity * reach.bright;
        light.color = source.tint;
        Shader.SetGlobalVector(playerLightId, new Vector4(reach.bright, flat, 1.0f / (black - flat), light.range));
        Shader.SetGlobalFloat(playerLightWallsId, 1.0f / (blackWalls - flat));
        Shader.SetGlobalFloat(playerLightSizeId,
            DynamicLights.AvatarShadows == DynamicLights.EShadowKind.Fine ? ShadowSoftnessAsWritten : ShadowSoftness);
        SetPool(source);
        Shader.SetGlobalVector(playerLightTintId, new Vector4(source.tint.r, source.tint.g, source.tint.b, source.colour));
        Shader.SetGlobalVector(playerLightShadeId, new Vector4(AngleShading, reach.gain, Softness, FullSheen * reach.sheen));
    }

    private void SetPool(Source source)
    {
        if (!source.pool)
        {
            Shader.SetGlobalVector(playerLightPoolId, new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
            return;
        }

        timeToNextFlicker -= Time.deltaTime;
        if (timeToNextFlicker < 0.0f)
        {
            flickerNext = Random.value;
            timeToNextFlicker = Random.Range(0.02f, 0.1f);
        }
        // it runs after the next value rather than jump to it: the pool's edge would shake
        flickerNow = Mathf.Lerp(flickerNow, flickerNext, 1.0f - Mathf.Exp(-20.0f * Time.deltaTime));

        float dip = source.flicker * flickerNow;
        float half = PoolHalf * LevelLoader.xzScale;
        float end = PoolEnd * (1.0f - FlickerWidth * dip) * LevelLoader.xzScale;
        Shader.SetGlobalVector(playerLightPoolId,
            new Vector4(PoolStrength * (1.0f - FlickerStrength * dip), 1.0f / (half * half), 1.0f / end, PoolLimit));
    }
}
