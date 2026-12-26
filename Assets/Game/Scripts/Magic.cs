using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// How long a timed spell of the original lasts: a class in the top two bits of its parameter, which
/// UW.EXE 0x2b109 (set_curmagic, PLAYTIME.C) turns into world ticks, 2d3, 2d8 + 6 or 3d20 + 24
/// (fix 206). A tick is PlayerObject.WorldTickSeconds.
/// </summary>
public enum ESpellLength
{
    None,
    Short,
    Medium,
    Long,
}

public struct SSpell
{
    public SSpell(string _runes, string _name, int _cost, int _icon, int _duration, int _stringIndex,
                  int _itemIndex = -1, int _circle = 0, ESpellLength _length = ESpellLength.None)
    {
        runes = _runes;
        name = _name;
        cost = _cost;
        icon = _icon;
        length = _length;
        duration = _length != ESpellLength.None ? Mathf.RoundToInt(MeanSeconds(_length)) : _duration;
        stringIndex = _stringIndex;
        itemIndex = _itemIndex;
        circle = _circle > 0 ? _circle
            : _stringIndex >= 256 && _stringIndex < 256 + 8 * 6 ? (_stringIndex - 256) / 6 + 1
            : _cost / 3;
    }

    /// <summary>
    /// The circle: what the caster's level must reach, and what sets the casting roll, a backfire's
    /// strength and the wait before the next cast. A number of its own, apart from the mana: in the
    /// original both come from the spell's place, the circle index / 6 + 1 and the mana three times
    /// that (UW.EXE 0x78ec8 (player_cast, RUNES.C)), and the 48 rune spells are named in block 6 in
    /// that order, six a circle from 256, so the circle is read from the name's index. A spell given
    /// a circle of its own keeps it; one not cast from the runes - an item's, a trap's - has none in
    /// the original and takes the cost / 3 it always had.
    /// </summary>
    public readonly int circle;

    public readonly string runes;
    public string name;
    public readonly int cost;
    public readonly int icon;
    /// <summary>
    /// The seconds a timed spell lasts on average, 0 for a spell that does not last: its class's mean
    /// (MeanSeconds()) for a spell of the original, the remake's own number for one it has not (Poison
    /// Resistance).
    /// </summary>
    public readonly int duration;

    /// <summary>The original's duration class of a timed spell; None for an instant one and for Poison Resistance.</summary>
    public readonly ESpellLength length;

    /// <summary>The ticks of a cast, rolled as UW.EXE 0x2b109 rolls them.</summary>
    public static int RollTicks(ESpellLength length)
    {
        return length switch
        {
            ESpellLength.Short => Utils.DiceRoll(3, 2),
            ESpellLength.Medium => Utils.DiceRoll(8, 2) + 6,
            ESpellLength.Long => Utils.DiceRoll(20, 3) + 24,
            _ => 0,
        };
    }

    /// <summary>
    /// The seconds a cast of L ticks lasts. The world tick takes one off every spell and ends one found
    /// at 1 (UW.EXE 0x2acbd, duration_check, PLAYTIME.C), and a cast falls anywhere between two ticks,
    /// so L ticks last from WorldTickSeconds * (L - 1) to WorldTickSeconds * L.
    /// </summary>
    public static float SecondsOfTicks(int ticks)
    {
        return PlayerObject.WorldTickSeconds * (ticks - Random.value);
    }

    /// <summary>The mean seconds of a class: 2d3 ticks 73.5 s, 2d8 + 6 ticks 304.5 s, 3d20 + 24 ticks 1155 s.</summary>
    public static float MeanSeconds(ESpellLength length)
    {
        float meanTicks = length switch
        {
            ESpellLength.Short => 4.0f,
            ESpellLength.Medium => 15.0f,
            ESpellLength.Long => 55.5f,
            _ => 0.5f,
        };
        return PlayerObject.WorldTickSeconds * (meanTicks - 0.5f);
    }
    /// <summary>Block 6 index in STRINGS.PAK for this spell's display / enchantment name.</summary>
    public readonly int stringIndex;

    /// <summary>
    /// The same spell's index in block 6's lower table, which is the one an item carries:
    /// kind * 16 + parameter, taken from the original's own spell table at UW.EXE 0x59ef0.
    /// -1 for the six entries that are not spells there at all - Cursed, the two Regenerations,
    /// Poison Resistance and the two Magic Protections - whose stringIndex is already a number
    /// from that lower table.
    /// </summary>
    public readonly int itemIndex;
}

[System.Serializable]
public class SActiveSpell
{
    public int spell;
    public float time;
    /// <summary>The time the spell started with, which its bar is measured against. Zero in a
    /// save from before it was kept: the bar then falls back to the spell's duration.</summary>
    public float fullTime;
}

[System.Serializable]
public class MagicSaveData
{
    /// <summary>When the last world tick ran, by PlayerData.gameTime (Magic.WorldTick()). An older save has
    /// lastCheckedPermanentSpells instead, not read: the tick then starts at the load.</summary>
    public double lastWorldTick;
    /// <summary>The world ticks run so far (Magic.WorldTick()); 0 in an older save, which only moves the phase.</summary>
    public int worldTicks;
    /// <summary>Level 7 has taken the mana (Magic.UpdateLevel7Drain()); false in an older save, where the drain starts on the level.</summary>
    public bool level7Drained;
    /// <summary>The mana maximum level 7 keeps while it drains, given back when the player leaves or breaks the orb.</summary>
    public int level7SavedMaxMana;
    public List<SActiveSpell> activeSpells = new List<SActiveSpell>();
    /// <summary>Parallel to Magic.castSpells (spell cast tracking / achievements). Null in older saves.</summary>
    public bool[] castSpells;

    /// <summary>Parallel to Magic.learnedSpells: the spells the manual leaves out that the player has
    /// read in the game. Null in older saves, where only the spells already cast are on the list.</summary>
    public bool[] learnedSpells;

    /// <summary>
    /// The seconds still to wait before the runes cast again, and before an item (potion, scroll, wand,
    /// enchanted food) casts again. 0 in older saves.
    /// </summary>
    public float castWait;
    public float itemSpellWait;

    /// <summary>
    /// Runes laid out on the shelf, ready to cast. Null in older saves, in which case the shelf
    /// comes back empty, exactly as it always did. Named differently from Magic.spellInProgress
    /// on purpose, so it is obvious at a glance whether a line is reading the live shelf or its
    /// serialised copy; "rune shelf" is the manual's own term for it.
    /// </summary>
    public int[] runeShelf;
}

[DefaultExecutionOrder(-150)]
public class Magic : MonoBehaviour
{
    public Texture cursor;
    public Font font;
    /// <summary>The runes of the spell list: Britannian Runes I, whose capitals are the runes.</summary>
    public Font runeFont;
    public Texture2D aButton;
    public Texture2D bButton;
    public Texture2D xButton;
    public Texture2D flask;
    // For SpellIcons: masks and pixels drawn for the icons the original does not have.
    public Texture2D sphereIconMask;
    public Texture2D sphereIconBorder;
    public Texture2D poisonResistanceIconOverlay;
    public Texture2D magicProtectionIconSpark;
    public Texture2D regenerationIconFrames;
    public AudioClip defaultCastSound;
    public UUObject runeOfWarding;
    public GameObject sheetLightningParticle;
    public GameObject flameWindParticle;

    public AudioClip[] runeClipsFemale;
    public AudioClip[] runeClipsMale;

    public AudioClip moveToEmpty;
    public AudioClip moveToRune; 
    public AudioClip clearSpell;
    public AudioClip castFailed;

    public float roamingSightMouseSensitivity = 2.0f;

    /// <summary>Roaming Sight's top turn on the pad, degrees a second: 45, and 40% more (the user's, 11 November 2026).</summary>
    private const float RoamingSightTurnRate = 45.0f * 1.4f;

    // A stick's value comes through the Input System's dead zone, 0.125 to 0.925 of the travel. The curve gives half the
    // top speed at 30% of the travel and the whole at its end; the keys' 0 and 1 are left as they are. It replaced
    // Utils.DeadZone(), a second dead zone on top of the first, under which 30% of the travel gave 2% of the speed.
    private static readonly float RoamingSightExponent = Mathf.Log(0.5f) / Mathf.Log((0.3f - 0.125f) / (0.925f - 0.125f));

    /// <summary>A stick's or a key's value to Roaming Sight's share of its top speed (the user's, 11 November 2026).</summary>
    private static float RoamingSightCurve(float value) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), RoamingSightExponent);

    public static Magic sMagic;

    private float lerpIn;
    private float slideTarget;
    private float holdTime;
    private int index;

    /// <summary>On the gamepad, the active spell the panel's cursor is on, or -1 when it is on the
    /// runes. D-pad down from the bottom row of runes reaches the active spells.</summary>
    private int activeSpellCursor = -1;

    /// <summary>
    /// On the gamepad, the spell of the spell list the cursor is on, as an index of the spells, or -1 when it is on
    /// the runes: d-pad right from the runes' right column reaches the list, and left from its left column comes back
    /// (mod 1940).
    /// </summary>
    private int listCursor = -1;

    // The cursor shows a rune's scroll only once the d-pad has moved it, not as the panel opens to cast.
    private bool padMovedThisOpening;

    // The scrolls that tell what a spell of the list and a rune of the panel mean (mod 1940): the spell's to the left
    // of the list, the rune's to the right of the panel, both toward the middle of the screen.
    private readonly HelpScroll spellHelp = new();
    private readonly HelpScroll runeHelp = new();
    // the known spell under the pointer on the list, at the last repaint; -1 for none
    private int hoveredListSpell = -1;

    // How long each flask still bubbles, the mana's and the vitality's, and the points each showed last.
    private float manaBubbleTime;
    private float vitalityBubbleTime;
    private int lastMana = -1;
    private int lastHp = -1;

    private Texture2D flaskCopy;
    private Texture2D flaskBase;

    /// <summary>The rune shelf as the original draws it, cut out of its screen. See <see cref="GetRuneShelf"/>.</summary>
    private Texture2D runeShelf;

    // The original's shelf is no image of its own: it is part of MAIN.BYT, the 320 x 200 screen
    // behind the view, right of the compass. The piece cut out, in that screen's pixels, is the
    // recess, x 175-218 and y 137-152, without the frame around it.
    private static readonly RectInt RuneShelfSource = new(175, 137, 44, 16);

    // The runes are the stones of their images, which are 16 x 16 with the stone in the top-left
    // 14 x 14, drawn the size they have in the magic panel, 3 by 3.6, and laid with one shelf
    // pixel at its edges. The height, 1 + 14 + 1, is the shelf's own; across, the 44 pixels are
    // stretched to about 45 so the stones fit with a gap between them. The layout is in whole
    // screen pixels, or the two gaps come out a pixel apart.
    private const int RuneStone = 14;
    private const int RuneShelfGapPixels = 1;
    private const int RuneShelfEdgeX = 3;
    private const int RuneShelfEdgeY = 4;
    private const int RuneOnShelfWidth = 3 * RuneStone;
    private const int RuneOnShelfHeight = HudRowHeight - 2 * RuneShelfEdgeY;
    private const float RuneShelfWidth
        = 2 * RuneShelfEdgeX + MaxRunesOnShelf * RuneOnShelfWidth + (MaxRunesOnShelf - 1) * RuneShelfGapPixels;

    // The row at the bottom left: the mana flask, the rune shelf beside it, then the worn spells,
    // smaller over the stamina gauge; the timed spells stack above the shelf. The row is 16 pixels
    // of the shelf at 3.6, rounded, and stands as far from the bottom edge as the panels from the
    // top.
    private const float FlaskWidth = 3 * 24;
    private const float HudRowX = PlayerPanelState.PanelMargin + FlaskWidth + 10;
    private const int HudRowHeight = 58;
    private const float HudRowFromBottom = PlayerPanelState.PanelMargin + HudRowHeight;

    // The time left on a timed spell and the stamina are drawn the same way, as gauges: a white
    // line 5 tall over a dark track as long as a full one, so the part spent shows, both on a black
    // line one pixel tall for contrast on a bright floor. A timed spell's is 150 long at full time.
    private const int GaugeHeight = 5;
    private const int GaugeShadow = 1;
    private const float SpellGaugeWidth = 150;
    private static readonly Color GaugeTrackColor = new(0.25f, 0.25f, 0.25f, 0.8f);

    // The stamina gauge is centred at the bottom of the screen, standing on the bottom of the row.
    // The white is as long as the seconds of sprint left, the track as the seconds of a full bar,
    // and at Acrobat 30 a full bar is three times a timed spell's at full time. The white shrinks
    // towards the centre, so the bar empties from both ends. It shows only once a sprint has spent
    // some stamina, stays while the bar fills back up, and once full it fades out after a second.
    // A worn spell that would reach down onto it is drawn at WornIconSmallScale, centred in the
    // part of the row above it, which ends four pixels over it: at 1366 wide and Acrobat 30 the
    // gauge reaches under the fourth.
    private const float StaminaGaugeFullWidth = 3 * SpellGaugeWidth;
    private const int StaminaGaugeGap = 4;
    private const int RowAboveGaugeHeight = HudRowHeight - StaminaGaugeGap - GaugeHeight - GaugeShadow;

    // The spell icons are drawn at whole scales of the 16 x 18 cells of SPELLS.GR, so every pixel of
    // an icon is as big as the next: three times for the worn and the timed spells, a 48 x 54 box
    // centred where the row's 58 and the timed spell's 64 were; twice, 32 x 36, for a worn spell over
    // the stamina gauge. SpellIcons trims each icon to what it draws; it is centred in its box at the
    // same scale, not enlarged, so a small one stays small.
    private const int IconCellWidth = 16;
    private const int IconCellHeight = 18;
    private const int SpellIconScale = 3;
    private const int WornIconSmallScale = 2;
    private const int TimedIconSlot = 64;
    private const float StaminaGaugeHoldSeconds = 1.0f;
    private const float StaminaGaugeFadeSeconds = 0.5f;

    /// <summary>Time.time of the last frame the stamina bar was not full; the gauge fades out from it.</summary>
    private float staminaLastNotFullTime = float.NegativeInfinity;

    /// <summary>Top of the bottom row in reference pixels (UiScale), for whatever has to keep clear of it: the messages.</summary>
    public static float HudRowTop => UiScale.Height - HudRowFromBottom;

    /// <summary>Top of the magic panel; every place on it is measured from here.</summary>
    private const float PanelTop = PlayerPanelState.PanelMargin;

    /// <summary>Runes laid out on the shelf, ready to cast. Persisted via MagicSaveData.runeShelf.</summary>
    private readonly List<int> spellInProgress = new();

    /// <summary>Runes the shelf holds. Three, as in the original.</summary>
    private const int MaxRunesOnShelf = 3;

    /// <summary>Runes are being typed: Enter started it, Enter or Esc ends it. See HandleRuneTypingGui().</summary>
    private bool typingRunes;

    /// <summary>
    /// Typing has ended but the game's keys are still held back, until the Enter or Esc that ended
    /// it is up. The key reaches OnGUI a frame before the Input System reports it pressed, so
    /// giving the keys back at once let the panels read the same Esc and close the magic panel.
    /// </summary>
    private bool typingKeysHeld;

    /// <summary>The runes laid out, drawn under the magic panel, centred on it however many there are.</summary>
    private const float PanelShelfSlot = 48;
    private float PanelShelfX => (3 * 83 - spellInProgress.Count * PanelShelfSlot) / 2;
    private bool castASpellWithTheseRunes;

    private bool wasExploringMagic;

    /// <summary>Grid rune under the mouse (mouse/keyboard mode); -1 if none.</summary>
    private int magicGridHoverRuneIndex = -1;

    private float timeBeforeCanCastAgain;

    /// <summary>
    /// The items' own wait, apart from the runes': a potion, scroll, wand or enchanted food used from the
    /// pack casts at most once every 0x2FD clock units, 765/256 of a second, and the runes neither start it
    /// nor wait for it. UW.EXE 0x384e4 (checkSpell, USEITEMS.C). Saved, as the runes' wait is: the
    /// original zeroes both on a restore (UW.EXE 0x750ac, reset_game, UWEDIT.C), and a save and a load
    /// would skip the wait.
    /// </summary>
    private float timeBeforeItemSpellAgain;

    public const float ItemSpellWait = 765.0f / 256.0f;

    /// <summary>The readied spell's cursor in grey, for a wand not ready to fire again: target circle, then blue star.</summary>
    private readonly Texture2D[] greyPrimedCursorTex = new Texture2D[2];

    /// <summary>
    /// How often a held cast key or button tries again: the original's every held key, no sooner than 30
    /// ticks of its 256 Hz clock after the last (UW.EXE 0x1e4af (do_keyarray_input, MOUSE.C)), F8 among
    /// them, which casts whenever the wait after the last cast has passed (UW.EXE 0x78dd9 (try_cast,
    /// RUNES.C)). Here the tries stop at the first spell that goes off, cast or backfired: one press, one
    /// spell (the user's rule of 17 November 2026); a failed roll and the wait are tried again.
    /// </summary>
    private const float CastKeyRepeatSeconds = 30.0f / 256.0f;

    // When a held cast key, and the pad's cast button, try next (CastKeyRepeatSeconds), and whether each
    // is held from a press taken here that has not yet cast: a key held down through a screen that had it,
    // the map or a conversation, does not cast.
    private float castKeyRepeatAt;
    private bool castKeyHeld;
    private float padCastRepeatAt;
    private bool padCastHeld;

    // The rune-typing keys taken and not yet up, whose repeated KeyDown is ignored (HandleRuneTypingGui()).
    private readonly HashSet<KeyCode> heldTypingKeys = new();

    /// <summary>Spell index after successful rune cast (mouse/keyboard); mana applied on aim confirm.</summary>
    private int mousePrimedSpellIndex = -1;

    private bool mousePrimedSpellWasCritical;

    /// <summary>Wand that primed the spell; charge consumed on aim confirm (null for rune cast).</summary>
    private Wand mousePrimedWand;

    /// <summary>The potion of Poison waiting to be thrown (TryReadyPoisonPotion()); used up when it is.</summary>
    private Potion mousePrimedPotion;

    /// <summary>A spell readied by reading a scroll: paid for by the scroll, used up at the reading (TryReadyScrollSpell()).</summary>
    private bool mousePrimedFromScroll;

    /// <summary>Ignore the LMB press that primed the spell (and IMGUI/Input System frame skew) until release.</summary>
    private bool suppressMousePrimedAimUntilPrimaryReleased;

    /// <summary>The frame a spell was readied with the mouse: the right click that readied it from a wand does not put it away.</summary>
    private int mousePrimedFrame = -1;

    /// <summary>After a primed cast LMB, block <see cref="Interaction"/> press/release look for the full click.</summary>
    private bool suppressWorldMousePrimaryUntilReleased;

    /// <summary>Keep <see cref="suppressWorldMousePrimaryUntilReleased"/> through the release frame (cleared in Update on the following frame).</summary>
    private bool suppressWorldMousePrimaryClearAfterReleaseFrame;

    public bool SuppressWorldMousePrimaryUntilPrimaryReleased => suppressWorldMousePrimaryUntilReleased;

    /// <summary>
    /// True when the spell waiting for its target was readied on the pad: the attack trigger casts it at the
    /// crosshair and the cancel button puts it away (<see cref="UpdatePadPrimedSpellAiming"/>). Set when it is
    /// readied, from the device in use; a spell readied on one device is put away on the other.
    /// </summary>
    private bool primedOnPad;

    /// <summary>The frame the pad's cancel button put a waiting spell away, so it does nothing else that frame.</summary>
    private int padPrimedCancelFrame = -1;

    /// <summary>True while a mouse-primed spell awaits aim confirm (magic panel may be closed).</summary>
    public bool HasMousePrimedSpellAwaitingAim => mousePrimedSpellIndex >= 0 && !primedOnPad;

    /// <summary>True while a spell readied on the pad waits for the attack trigger, or for an item.</summary>
    public bool HasPadPrimedSpellAwaitingAim => mousePrimedSpellIndex >= 0 && primedOnPad;

    /// <summary>True while Name Enchantment, readied on the pad, waits: the pack's select button names the item picked.</summary>
    public bool PadPrimedSpellTakesAnItem => HasPadPrimedSpellAwaitingAim && spells[mousePrimedSpellIndex].runes == "OWY";

    /// <summary>True on the frame the pad's cancel button put a waiting spell away.</summary>
    public bool PadPrimedSpellCancelledThisFrame => padPrimedCancelFrame == Time.frameCount;

    /// <summary>
    /// True when the pad's cancel button, pressed this frame, is about to put a readied spell away in LateUpdate():
    /// for a reader that runs before it, so the press does nothing else.
    /// </summary>
    public bool PadCancelPutsSpellAwayThisFrame =>
        HasPadPrimedSpellAwaitingAim
        && GameInput.LastActiveDevice == GameInputDevice.Gamepad
        && !ShouldPauseMousePrimedSpellAimingForModalUi()
        && PadCancelPressedThisFrame();

    /// <summary>
    /// The button that puts a readied spell away on the pad: the inventory's Back with the inventory open, the
    /// walking Cancel with no panel - each page's own, so a rebound button does what its page says. The magic
    /// panel's Clear keeps clearing the runes, and the spell waits.
    /// </summary>
    private static bool PadCancelPressedThisFrame()
    {
        if (PlayerPanelState.IsEffectivelyExploringInventory)
        {
            // in a bag Back leaves the bag first (fix 463)
            return GameActions.PadInventory.Back.WasPressedThisFrame() && !(Inventory.sInv != null && Inventory.sInv.PadBackLeavesABag);
        }

        if (PlayerPanelState.IsEffectivelyExploringMagic)
        {
            return false;
        }

        return GameActions.PadWorld.Cancel.WasPressedThisFrame();
    }

    /// <summary>True when the player owns the runes for a first-circle spell and has at least 3 mana.</summary>
    public bool CanBuildFirstCircleSpell()
    {
        if (PlayerData.sData == null || PlayerData.sData.mana < 3)
        {
            return false;
        }

        for (int i = 0; i < spells.Count; i++)
        {
            if (spells[i].circle != 1)
            {
                continue;
            }

            if (HasAllRunesForSpell(spells[i].runes))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasAllRunesForSpell(string runes)
    {
        for (int r = 0; r < runes.Length; r++)
        {
            if (!HasRuneLetter(runes[r]))
            {
                return false;
            }
        }

        return true;
    }

    private bool HasRuneLetter(char c)
    {
        for (int i = 0; i < hasRunestone.Length; i++)
        {
            if (!hasRunestone[i])
            {
                continue;
            }

            char rune = (char)('A' + i + (i == 23 ? 1 : 0));
            if (rune == c)
            {
                return true;
            }
        }

        return false;
    }

    private readonly Collider[] cachedColliders = new Collider[32];
    
    private WeaponBase hiddenWeapon;

    public enum ESpell
    {
        CreateFood,
        Leap,
        Light,
        MagicArrow,
        ResistBlows,
        Stealth,

        CreateFear,
        Curse,
        DetectMonster,
        LesserHeal,
        RuneOfWarding,
        SlowFall,

        Conceal,
        Lightning,
        NightVision,
        TimeWarp,
        StrengthenDoor,
        ThickSkin,

        Flameproof,
        Heal,
        Poison,
        RemoveTrap,
        WaterWalk,

        CurePoison,
        Fireball,
        Levitate,
        MissileProtection,
        NameEnchantment,
        Open,
        SmiteUndead,

        Daylight,
        GateTravel,
        GreaterHeal,
        Paralyze,
        SheetLightning,
        Telekinesis,

        Ally,
        Fly,
        Invisibility,
        Confusion,
        Reveal,
        SummonMonster,

        Armageddon,
        FlameWind,
        FreezeTime,
        IronFlesh,
        RoamingSight,
        Tremor,

        Cursed,
        ManaRegeneration,
        Regeneration,
        PoisonResistance,
        Acid,

        // after Acid, so that no spell already in a save changes its number
        MagicProtection,
        GreaterMagicProtection,
        // after them, for the same reason (fix 188)
        MassParalyze,
        LocalTeleport
    }

    [EnumNamedArray(typeof(ESpell))]
    public AudioClip[] castSpellSound;

    public AudioClip primeSpellSound;

    // STRINGS.PAK block 6 indices used for enchantment matching (language-stable).
    // public const int StringIndexMagicLantern = 4; // not read any more: ResolveWornEffect() decodes kind 0
    public const int StringIndexPoisonResistance = 55;
    public const int StringIndexMagicProtection = 56;
    public const int StringIndexGreaterMagicProtection = 57;
    public const int StringIndexCursed = 144;
    public const int StringIndexRegeneration = 190;
    public const int StringIndexManaRegeneration = 191;
    public const int StringIndexTheFrog = 211;
    public const int StringIndexHallucination = 213;
    public const int StringIndexManaBoost = 307;
    public const int StringIndexRestoreMana = 308;

    private static readonly List<SSpell> spells = new()
    {
        // A timed spell lasts as its class in the original's spell table says (ESpellLength; UW.EXE 0x59ef0,
        // spells[], SPELLS.C, and UW.EXE 0x2b109, set_curmagic, PLAYTIME.C), not a number of seconds of the
        // remake's: fix 206.

        // first circle — stringIndex from block 6 castable range (256+)
        new SSpell("IMY", "Create Food", 3, -1, 0, 259, 129), // done
        new SSpell("UP", "Leap", 3, 0, 0, 261, 17, _length: ESpellLength.Short), // done; first circle as in UW.EXE 0x78ec8 (player_cast, RUNES.C): was 6
        new SSpell("IL", "Light", 3, 17, 0, 256, 3, _length: ESpellLength.Long), // done
        new SSpell("OJ", "Magic Arrow", 3, -1, 0, 258, 81), // done
        new SSpell("BIS", "Resist Blows", 3, 15, 0, 257, 34, _length: ESpellLength.Short), // done
        new SSpell("SH", "Stealth", 3, 6, 0, 260, 50, _length: ESpellLength.Short), // done (quiet)

        // second circle
        new SSpell("QC", "Create Fear", 6, -1, 0, 266, 113), // done (PAK: Cause Fear)
        // Curse wards the caster: 3 off every creature's swing at him, on each body part, for 2d3 ticks (CurseWard()), second
        // circle and 6 mana as in the original (UW.EXE 0x78ec8, player_cast, RUNES.C; fixes 171 and 712). It was a curse on the
        // creatures ahead at the eighth circle and 24 mana, the remake's own.
        new SSpell("AS", "Curse", 6, 5, 0, 262, 49, _length: ESpellLength.Short),
        new SSpell("WM", "Detect Monster", 6, -1, 0, 265, 177), // done
        new SSpell("IBM", "Lesser Heal", 6, -1, 0, 264, 66), // done
        new SSpell("IJ", "Rune of Warding", 6, -1, 0, 267, 131), // done
        new SSpell("RDP", "Slow Fall", 6, 1, 0, 263, 18, _length: ESpellLength.Short), // done

        // third circle
        new SSpell("BSL", "Conceal", 9, 7, 0, 269, 51, _length: ESpellLength.Short), // done (can't be seen)
        new SSpell("OG", "Lightning", 9, -1, 0, 271, 82), // done (PAK: Electrical Bolt)
        new SSpell("QL", "Night Vision", 9, 12, 0, 270, 5, _length: ESpellLength.Long), // done
        new SSpell("RTP", TimeWarpName, 9, 13, 0, StringIndexTimeWarp, 176, _length: ESpellLength.Short), // the original's Speed: see WorldTime
        new SSpell("SJ", "Strengthen Door", 9, -1, 0, 272, 178), // spikes the door: Door.Spike()
        new SSpell("IS", "Thick Skin", 9, 16, 0, 273, 35, _length: ESpellLength.Medium), // done; third circle, UW.EXE 0x78ec8: was 12

        // fourth circle
        new SSpell("SF", "Flameproof", 12, 10, 0, 278, 54, _length: ESpellLength.Medium), // done
        new SSpell("IM", "Heal", 12, -1, 0, 275, 68), // done
        new SSpell("NM", "Poison", 12, -1, 0, 277, 116), // done  
        new SSpell("AJ", "Remove Trap", 12, -1, 0, 279, 179), // done
        new SSpell("YP", "Water Walk", 12, 3, 0, 274, 20, _length: ESpellLength.Medium), // done; fourth circle, UW.EXE 0x78ec8: was 9

        // fifth circle
        new SSpell("AN", "Cure Poison", 15, -1, 0, 285, 182), // done
        new SSpell("PF", "Fireball", 15, -1, 0, 280, 83), // done
        new SSpell("HP", "Levitate", 12, 2, 0, 276, 19, _length: ESpellLength.Short), // done; fourth circle as the manual says and UW.EXE 0x78ec8 (player_cast, RUNES.C), was 15; left here, since a spell's place in this list is its number in the saves
        new SSpell("GSP", "Missile Protection", 15, 9, 0, 283, 53, _length: ESpellLength.Short), // done
        new SSpell("OWY", "Name Enchantment", 15, -1, 0, 282, 180), // done
        new SSpell("EY", "Open", 15, -1, 0, 284, 181), // done
        new SSpell("ACM", "Smite Undead", 15, -1, 0, 281, 114), // done

        // sixth circle
        new SSpell("VIL", "Daylight", 18, 20, 0, 290, 6, _length: ESpellLength.Long), // done
        new SSpell("VRP", "Gate Travel", 18, -1, 0, 288, 186), // done
        new SSpell("VIM", "Greater Heal", 18, -1, 0, 286, 79), // done
        new SSpell("AEP", "Paralyze", 18, -1, 0, 289, 117), // done
        new SSpell("VOG", "Sheet Lightning", 18, -1, 0, 287, 98),
        new SSpell("OPY", "Telekinesis", 18, 14, 0, 291, 184, _length: ESpellLength.Short), // done

        // seventh circle
        new SSpell("IMR", "Ally", 21, -1, 0, 293, 115), // done
        new SSpell("VHP", "Fly", 21, 4, 0, 292, 21, _length: ESpellLength.Short), // done
        new SSpell("VSL", "Invisibility", 21, 8, 0, 295, 52, _length: ESpellLength.Medium), // done (can't be seen; creatures still hear: UW.EXE 0x7e31d, parse_spells, PLAYDATA.C)
        new SSpell("VAW", "Confusion", 21, -1, 0, 296, 99),
        new SSpell("OAQ", "Reveal", 21, -1, 0, 297, 97), // done
        new SSpell("KM", "Summon Monster", 21, -1, 0, 294, 132), // seventh circle, UW.EXE 0x78ec8 (player_cast, RUNES.C)

        // eighth circle
        new SSpell("VKC", "Armageddon", 24, -1, 0, 303, 188), // done
        new SSpell("FH", "Flame Wind", 24, -1, 0, 301, 100), // explosions in an area
        new SSpell("AT", "Freeze Time", 24, 11, 0, 302, 187, _length: ESpellLength.Short), // done
        new SSpell("IVS", "Iron Flesh", 24, 18, 0, 298, 37, _length: ESpellLength.Medium), // done
        new SSpell("OPW", "Roaming Sight", 24, 19, 0, 300, 183, _length: ESpellLength.Short), // done
        new SSpell("VPY", "Tremor", 24, -1, 0, 299, 185), // done

        // uncastable - get from rings, crowns, etc (low-table / special block 6 indices)
        new SSpell("", "Cursed", 0, SpellIcons.Cursed, 0, StringIndexCursed),
        new SSpell("", "Mana Regeneration", 0, SpellIcons.ManaRegeneration, 0, StringIndexManaRegeneration),
        new SSpell("", "Regeneration", 0, SpellIcons.Regeneration, 0, StringIndexRegeneration),
        // Worn, and from the potion that debris can give, which lasts five minutes - about the middle of
        // the original's Flameproof, so it covers most of a poisoning. The original has no such potion.
        new SSpell("", "Poison Resistance", 0, SpellIcons.PoisonResistance, 300, StringIndexPoisonResistance),
        new SSpell("ZZZ", "Acid", 0, -1, 0, 305, 84),
        new SSpell("", "Magic Protection", 0, SpellIcons.MagicProtection, 0, StringIndexMagicProtection),
        new SSpell("", "Greater Magic Protection", 0, SpellIcons.MagicProtection, 0, StringIndexGreaterMagicProtection),
        // The two of the original's table the remake had not (fix 188): no rune casts them, and no item in the game
        // carries them, but a campaign of its own could (spells 48 and 50, block 6 at 304 and 306, an item's number
        // kind * 16 + parameter: class 6 minor 5, class 11 minor 13). Their runes are no runes, like Acid's.
        new SSpell("ZMP", "Mass Paralyze", 0, -1, 0, 304, 101),
        new SSpell("ZLT", "Local Teleport", 0, -1, 0, 306, 189)
    };

    /// <summary>
    /// Takes the spell names from STRINGS.PAK block 6, so the spell list reads in whatever
    /// language the strings file is in. Nothing keys off these names any more - enchantments are
    /// matched by number now - so this is purely what the player sees.
    /// </summary>
    public static void BindSpellNamesFromStrings()
    {
        for (int i = 0; i < spells.Count; ++i)
        {
            SSpell spell = spells[i];
            spell.name = i == (int)ESpell.TimeWarp ? TimeWarpName : StringLoader.GetString(6, spell.stringIndex);
            spells[i] = spell;
        }
    }

    /// <summary>
    /// The name of the original's Speed (block 6, 268; *Haste* among the active spells, 397), ours, the user's choice of
    /// 14 December 2026 (fix 561): the spell slows the creatures and every missile and leaves the player as he is
    /// (WorldTime), and *Speed* read as the player's own. In English whatever the strings file's language.
    /// </summary>
    public const string TimeWarpName = "Time Warp";

    /// <summary>The original's Speed in block 6, which the runes cast and a potion of the debris' loot carries (DebrisLootTables).</summary>
    public const int StringIndexTimeWarp = 268;

    private readonly List<SActiveSpell> activeSpells = new();

    private class SPermanentSpell
    {
        public ESpell spell;
        public UUObject obj;
    }

    private readonly List<SPermanentSpell> permanentSpells = new();

    /// <summary>
    /// Set where the original rebuilds the worn effects from nothing (UW.EXE 0x7e444 (FixPlayerEquips, PLAYDATA.C)):
    /// an item put on or taken off, a timed spell begun or ended, a sleep, a load, and any change in what the pack, the
    /// paperdoll or the cursor holds (WatchArrangement()). Served once a frame by BiteOfCursedItems().
    /// </summary>
    private bool equipmentRebuilt;

    /// <summary>The fingerprint of the carried things last seen with a Cursed item worn, and its open bag.</summary>
    private int arrangementStamp;
    private object arrangementOpenList;
    private UUObject arrangementCursor;
    private bool arrangementWatched;

    public readonly bool[] castSpells = new bool[spells.Count];

    /// <summary>
    /// The spells the manual leaves out that the player has read in the game; see
    /// <see cref="LearnSpellsFromText"/>. With the manual's and the ones cast, they make the spell list.
    /// </summary>
    public readonly bool[] learnedSpells = new bool[spells.Count];

    /// <summary>
    /// The one spell of each circle the manual does not list (its pages 28-29 give five of the six):
    /// the player has to find these in the game.
    /// </summary>
    private static readonly ESpell[] spellsNotInTheManual =
    {
        ESpell.Leap, ESpell.Curse, ESpell.ThickSkin, ESpell.WaterWalk,
        ESpell.SmiteUndead, ESpell.SheetLightning, ESpell.SummonMonster, ESpell.Armageddon
    };

    /// <summary>A text of STRINGS.PAK, by block and string, and the spell whose runes it gives.</summary>
    private readonly struct SpellText
    {
        public readonly int block;
        public readonly int index;
        public readonly ESpell spell;

        public SpellText(int block, int index, ESpell spell)
        {
            this.block = block;
            this.index = index;
            this.spell = spell;
        }
    }

    /// <summary>
    /// The texts of the game that give the runes of a spell the manual leaves out, as STRINGS.PAK
    /// block and string: block 3 holds the books and scrolls, 0x0e00 plus a conversation's number its
    /// lines. Read or heard, they put the spell on the list. Curse, Thick Skin and Summon Monster
    /// have none - no text in the strings file names their runes (searched for each rune pair in every
    /// block) - so they go on the list when they are first cast.
    /// </summary>
    private static readonly SpellText[] spellTexts =
    {
        new(3, 4, ESpell.Leap), // "Uus Por for large jumps"
        new(3, 196, ESpell.Leap), // "In Lor, Bet In Sanct, Ort Jux, In Mani Ylem, Sanct Hur, Uus Por, ..."
        new(3, 69, ESpell.WaterWalk), // "... For walk water, Ylem Por do."
        new(3, 132, ESpell.SmiteUndead), // "An Corp Mani deals great blows to undead."
        new(0x0e19, 15, ESpell.SheetLightning), // "... it is cast by using the Vas, Ort and Grav runestones."
        new(0x0e19, 37, ESpell.SheetLightning), // the same, asked again
        new(0x0f3a, 10, ESpell.Armageddon), // "... the spell Vas Kal Corp will bring an end to life ..."
    };

    /// <summary>Puts on the spell list any spell whose runes the text just read or heard gives.</summary>
    public static void LearnSpellsFromText(int block, int index)
    {
        if (sMagic == null)
        {
            return;
        }

        foreach (SpellText text in spellTexts)
        {
            if (text.block == block && text.index == index)
            {
                sMagic.AddToSpellList((int)text.spell);
            }
        }
    }

    /// <summary>
    /// Whether a spell is on the spell list: one of the 48 that can be cast, and either in the manual,
    /// read in the game or already cast.
    /// </summary>
    private bool IsOnSpellList(int i)
    {
        if (!IsCastableSpell(i))
        {
            return false;
        }

        return System.Array.IndexOf(spellsNotInTheManual, (ESpell)i) < 0 || learnedSpells[i] || castSpells[i];
    }

    /// <summary>The eight circles of six: block 6 names them from 256, six to a circle.</summary>
    private static bool IsCastableSpell(int i) => spells[i].stringIndex >= 256 && spells[i].stringIndex < 256 + 8 * 6;

    /// <summary>
    /// A spell's circle as the manual gives it, the grouping of block 6, six names to a circle, the same as
    /// <see cref="SSpell.circle"/> for every spell the runes cast.
    /// </summary>
    private static int SpellListCircle(int i) => (spells[i].stringIndex - 256) / 6 + 1;

    /// <summary>Made on the first draw, never in the constructor: see the styles in <see cref="SpellListPanel"/>.</summary>
    private SpellListPanel spellListPanel;
    private List<SpellListPanel.Entry> spellListEntries;
    private ulong spellListMask;

    /// <summary>
    /// Names too long for the spell list's columns, and the short form the list writes instead; the
    /// rest of the game keeps the full name. Matched on the name from the strings file, so the table
    /// holds every language's: a translation adds its own long names here. A name with no short form
    /// is written smaller to fit, down to SpellListPanel's smallest size, and cut short beyond it.
    /// </summary>
    private static readonly Dictionary<string, string> spellListShortNames = new()
    {
        { "Name Enchantment", "Name Enchant." },
    };

    /// <summary>
    /// The spell list's entries, all 48 spells that can be cast with whether each is known, by circle
    /// and then by name; built again when a spell joins the list.
    /// </summary>
    private List<SpellListPanel.Entry> GetSpellListEntries()
    {
        ulong mask = 0;
        for (int i = 0; i < spells.Count && i < 64; ++i)
        {
            if (IsOnSpellList(i))
            {
                mask |= 1UL << i;
            }
        }

        if (spellListEntries != null && mask == spellListMask)
        {
            MarkWhatCanBeCast(spellListEntries);
            return spellListEntries;
        }

        spellListMask = mask;
        spellListEntries = new List<SpellListPanel.Entry>();
        for (int i = 0; i < spells.Count && i < 64; ++i)
        {
            if (IsCastableSpell(i))
            {
                spellListEntries.Add(new SpellListPanel.Entry
                {
                    circle = SpellListCircle(i), runes = spells[i].runes, spell = i,
                    name = spellListShortNames.TryGetValue(spells[i].name, out string shortName) ? shortName : spells[i].name,
                    known = (mask & (1UL << i)) != 0
                });
            }
        }

        spellListEntries.Sort((a, b) => a.circle != b.circle
            ? a.circle.CompareTo(b.circle)
            : string.CompareOrdinal(a.name, b.name));
        MarkWhatCanBeCast(spellListEntries);
        return spellListEntries;
    }

    /// <summary>
    /// Marks the entries that can be cast now, at every draw, since a rune stowed or taken out or a
    /// level gained changes it without changing the list: every rune in the rune bag, as the magic
    /// panel shows them, and a circle the caster's level allows, by the cast's own test (the circle
    /// from the cost, not the list's), which the mana cheat lifts there too. Mana is not looked at.
    /// </summary>
    private void MarkWhatCanBeCast(List<SpellListPanel.Entry> entries)
    {
        bool levelLifted = Cheats.sCheats != null && Cheats.sCheats.castWithoutMana;
        int maxCircle = PlayerData.sData != null ? (PlayerData.sData.charLevel + 1) / 2 : 0;
        for (int k = 0; k < entries.Count; ++k)
        {
            SpellListPanel.Entry entry = entries[k];
            entry.canCast = HasAllRunesForSpell(entry.runes) && (levelLifted || spells[entry.spell].circle <= maxCircle);
            entries[k] = entry;
        }
    }

    /// <summary>Spells that have just joined the list, to be told once no conversation is running.</summary>
    private readonly List<int> spellListAnnouncements = new();

    /// <summary>
    /// Marks a spell as learned. One that was not on the list yet is announced: after the text that
    /// taught it, or after the cast.
    /// </summary>
    private void AddToSpellList(int i)
    {
        bool wasOnList = IsOnSpellList(i);
        learnedSpells[i] = true;
        if (!wasOnList && IsOnSpellList(i))
        {
            spellListAnnouncements.Add(i);
        }
    }

    /// <summary>
    /// Tells the spells that joined the list. In a conversation the lines are shown one by one with a
    /// pause, so a message added at once would come before the line that taught the spell; it waits
    /// for the conversation to end.
    /// </summary>
    private void AnnounceSpellListAdditions()
    {
        if (spellListAnnouncements.Count == 0 || Conversations.runningConversation != null)
        {
            return;
        }

        foreach (int i in spellListAnnouncements)
        {
            Messages.Add($"{spells[i].name} has been added to your spell list.");
        }

        spellListAnnouncements.Clear();
    }

    /// <summary>
    /// Follows what the help scrolls are asked for, once a frame (mod 1940): the pad's cursor on the pad, the pointer
    /// on the mouse. One scroll at a time: the one asked for makes the other roll up.
    /// </summary>
    private void UpdateHelpScrolls(bool closing)
    {
        if (lerpIn < 0.001f)
        {
            // off the screen: nothing of the scrolls is left to finish when the panel comes back
            spellHelp.Reset();
            runeHelp.Reset();
            hoveredListSpell = -1;
            return;
        }

        int spell = -1;
        int rune = -1;
        if (!MapScreen.IsMapScreenVisible())
        {
            if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                if (listCursor >= 0)
                {
                    spell = listCursor;
                }
                else if (padMovedThisOpening && activeSpellCursor < 0 && hasRunestone[index])
                {
                    rune = index;
                }
            }
            else
            {
                spell = hoveredListSpell;
                rune = magicGridHoverRuneIndex >= 0 && hasRunestone[magicGridHoverRuneIndex] ? magicGridHoverRuneIndex : -1;
            }
        }

        spellHelp.Update(spell, closing || rune >= 0);
        runeHelp.Update(rune, closing || spell >= 0);
    }

    /// <summary>
    /// The pointer's spell on the list, the light behind the spell told of, and the two scrolls: the spell's left of
    /// the list, the rune's right of the panel, both level with their tops.
    /// </summary>
    private void DrawHelpScrolls(float invPosition)
    {
        if (Event.current.type == EventType.Repaint)
        {
            hoveredListSpell = GameInput.LastActiveDevice != GameInputDevice.Gamepad && !MapScreen.IsMapScreenVisible()
                ? spellListPanel.SpellAt(UiScale.ToRef(GuiInput.MousePositionGuiSpace))
                : -1;
        }

        int shownSpell = spellHelp.Shown;
        int current = GameInput.LastActiveDevice == GameInputDevice.Gamepad ? listCursor : hoveredListSpell;
        spellListPanel.DrawHighlight(shownSpell >= 0 && shownSpell == current ? shownSpell : -1);
        if (shownSpell >= 0 && shownSpell < spells.Count)
        {
            SSpell spell = spells[shownSpell];
            bool cast = castSpells[shownSpell];
            spellHelp.Draw(SpellListPanel.GetRect(lerpIn), rightOfAnchor: false, font, spell.name,
                SpellHelp.Tag(spell.stringIndex, SpellListPanel.CircleHeading(SpellListCircle(shownSpell)), spell.cost, spell.duration, cast),
                SpellHelp.Text(spell.stringIndex, cast, WhyCannotCast(shownSpell)));
        }

        // on the pad, under the rune panel and under the list: the d-pad brings the scrolls, as on the stats panel
        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad && lerpIn > 0.95f)
        {
            Texture2D dPad = StatsPanel.sStatsPanel != null ? StatsPanel.sStatsPanel.dPadIcon : null;
            Texture2D runePanel = DataLoader.sDataLoader.panelsTex[1];
            StatsPanel.DrawShowDetailsHint(invPosition, 3 * runePanel.width, PanelTop + RunePanelHintTop, font, dPad);
            Rect list = SpellListPanel.GetRect(lerpIn);
            StatsPanel.DrawShowDetailsHint(list.x, list.width, list.yMax + 6, font, dPad);
        }

        int shownRune = runeHelp.Shown;
        if (shownRune >= 0 && shownRune < runeShortNames.Length)
        {
            Texture2D panel = DataLoader.sDataLoader.panelsTex[1];
            runeHelp.Draw(new Rect(invPosition, PanelTop, 3 * panel.width, 3.6f * panel.height), rightOfAnchor: true, font,
                runeShortNames[shownRune], SpellHelp.RuneMeaning(shownRune), RuneHelpText(shownRune));
        }
    }

    // The rune panel's "Show details" hint, below the pad's Select and Cast hints (at PanelTop + 484, 24 tall), inside
    // the panel's area for an outside click (GetPanelGuiRectForOutsideClick(), down to 484 + 70).
    private const float RunePanelHintTop = 484 + 34;

    /// <summary>The rune's letter in a spell's runes: An is A, and Ylem, the last, is Y.</summary>
    private static char RuneLetter(int rune) => (char)('A' + rune + (rune == 23 ? 1 : 0));

    private static int RuneFromLetter(char letter) => letter == 'Y' ? 23 : letter - 'A';

    /// <summary>A spell's runes as words, "An Nox".</summary>
    private static string RuneWords(string runes)
    {
        var words = new List<string>();
        foreach (char c in runes)
        {
            int rune = RuneFromLetter(c);
            words.Add(rune >= 0 && rune < runeShortNames.Length ? runeShortNames[rune] : c.ToString());
        }

        return string.Join(" ", words);
    }

    /// <summary>
    /// Why a known spell cannot be cast now, as the list fades it (<see cref="MarkWhatCanBeCast"/>): the runes missing
    /// from the bag, the level its circle needs; null when it can.
    /// </summary>
    private string WhyCannotCast(int i)
    {
        var missing = new List<string>();
        foreach (char c in spells[i].runes)
        {
            if (!HasRuneLetter(c))
            {
                int rune = RuneFromLetter(c);
                string name = rune >= 0 && rune < runeShortNames.Length ? runeShortNames[rune] : c.ToString();
                if (!missing.Contains(name))
                {
                    missing.Add(name);
                }
            }
        }

        string why = null;
        if (missing.Count == 1)
        {
            why = $"You lack the rune {missing[0]}.";
        }
        else if (missing.Count > 1)
        {
            why = $"You lack the runes {string.Join(", ", missing.GetRange(0, missing.Count - 1))} and {missing[missing.Count - 1]}.";
        }

        bool levelLifted = Cheats.sCheats != null && Cheats.sCheats.castWithoutMana;
        int maxCircle = PlayerData.sData != null ? (PlayerData.sData.charLevel + 1) / 2 : 0;
        if (!levelLifted && spells[i].circle > maxCircle)
        {
            string level = $"It needs level {2 * spells[i].circle - 1}.";
            why = why != null ? why + "\n" + level : level;
        }

        return why;
    }

    /// <summary>The known spells that use a rune, each with its runes, in the list's order.</summary>
    private string RuneHelpText(int rune)
    {
        char letter = RuneLetter(rune);
        var lines = new List<string>();
        foreach (SpellListPanel.Entry entry in GetSpellListEntries())
        {
            if (entry.known && entry.runes.IndexOf(letter) >= 0)
            {
                lines.Add($"<b>{spells[entry.spell].name}</b>: {RuneWords(entry.runes)}");
            }
        }

        return lines.Count == 0
            ? "None of the spells you know uses it yet."
            : "Used in spells:\n" + string.Join("\n", lines);
    }

    /// <summary>Whether a point is on the spell list, which belongs to the magic panel for an outside click.</summary>
    public bool SpellListContains(Vector2 guiPoint)
    {
        return lerpIn >= 0.02f && UiScale.R(SpellListPanel.GetRect(lerpIn)).Contains(guiPoint);
    }


    // similar spells with duration
    private static readonly string[][] similarSpells =
    {
        new[] { "IVS", "IS", "BIS" }, // shield
        new[] { "VSL", "BSL", "SH" }, // stealth
        new[] { "VHP", "HP", "RDP" }, // float 
        new[] { "VIL", "IL" }, // light
        new[] { "RTP", "AT" }, // time
    };

    private static readonly string[] runeShortNames =
    {
        "An", "Bet", "Corp", "Des", "Ex", "Flam", "Grav", "Hur", "In", "Jux", "Kal", "Lor",
        "Mani", "Nox", "Ort", "Por", "Quas", "Rel", "Sanct", "Tym", "Uus", "Vas", "Wis", "Ylem"
    };

    private void ClearRunestones()
    {
        for (int i = 0; i < 24; ++i)
        {
            hasRunestone[i] = false;
        }
    }

    public static void AddRunestone(EObjectType rune)
    {
        // this is solely to allow the runestone to update an open magic panel
        if (sMagic == null)
            return;
        int i = rune - EObjectType.RunestoneAn;
        if ((uint)i < 24u)
        {
            bool wasNew = !sMagic.hasRunestone[i];
            sMagic.hasRunestone[i] = true;
            if (wasNew)
            {
                TutorialManager.NotifyRunestoneStowed();
            }
        }
    }

    public bool IsSpellActive(ESpell spell)
    {
        foreach (SActiveSpell s in activeSpells)
        {
            if ((ESpell)s.spell == spell)
            {
                return true;
            }
        }

        foreach (SPermanentSpell s in permanentSpells)
        {
            if (s.spell == spell)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the player has been told what the item lending this spell does. An enchanted item
    /// works from the moment it is worn, but only a critical Lore result names the enchantment
    /// (see <see cref="UUObject.GetIdentifiedName"/>), and until then nothing on screen may read
    /// it out for him.
    /// </summary>
    private static bool IsPermanentSpellKnown(SPermanentSpell s)
    {
        return s.obj != null && s.obj.loreResult >= Skills.ESkillTestResult.CriticalSuccess;
    }

    /// <summary>
    /// <see cref="IsSpellActive"/> as the player knows it: a spell coming from an item he has not
    /// identified is left out. For what the panel shows only - everything that resolves a rule
    /// calls <see cref="IsSpellActive"/>, so the spell goes on working either way.
    /// </summary>
    public bool IsSpellKnownActive(ESpell spell)
    {
        foreach (SActiveSpell s in activeSpells)
        {
            if ((ESpell)s.spell == spell)
            {
                return true;
            }
        }

        foreach (SPermanentSpell s in permanentSpells)
        {
            if (s.spell == spell && IsPermanentSpellKnown(s))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The lasting effect an enchantment number gives while its item is worn, or 0 for none.
    /// </summary>
    /// <remarks>
    /// Decoded, not matched by name. See <see cref="Enchantment"/> for why the name cannot do
    /// this job. UW.EXE 0x7e007 is the applicator these kinds index into.
    /// </remarks>
    private static ESpell ResolveWornEffect(int enchantmentNumber)
    {
        int kind = Enchantment.KindOf(enchantmentNumber);
        int parameter = Enchantment.ParameterOf(enchantmentNumber);

        switch (kind)
        {
        case Enchantment.KindLight:
            // The original has one case here and eight brightness levels in the parameter, and its
            // Night Vision and Daylight spells are levels 5 and 6 of it. This engine has those two
            // as spells of their own, so they map to them. Sunlight, level 7, is brighter still
            // and gets Daylight, the brightest there is. The three below Light - darkness, a
            // burning match, a candle - are dimmer than the torch you are probably carrying and
            // are left alone.
            switch (parameter)
            {
            case 3: return ESpell.Light;
            case 4: return ESpell.Light;
            case 5: return ESpell.NightVision;
            case 6: return ESpell.Daylight;
            case 7: return ESpell.Daylight;
            }
            return 0;

        case Enchantment.KindMovement:
            switch (parameter)
            {
            case 1: return ESpell.Leap;
            case 2: return ESpell.SlowFall;
            case 3: return ESpell.Levitate;
            case 4: return ESpell.WaterWalk;
            case 5: return ESpell.Fly;
            }
            return 0;

        case Enchantment.KindSoakDamage:
            switch (parameter)
            {
            case 2: return ESpell.ResistBlows;
            case 3: return ESpell.ThickSkin;
            case 5: return ESpell.IronFlesh;
            }
            return 0;

        case Enchantment.KindWard:
            switch (parameter)
            {
            case 2: return ESpell.Stealth;
            case 3: return ESpell.Conceal;
            case 4: return ESpell.Invisibility;

            // Parameters 5 to 9 are the five resistances: the original ORs DS:0x1b00[parameter]
            // into the player's resistances, 0x40, 0x08, 0x10, 0x01 and 0x02 (UW.EXE 0x7e007,
            // case 3). See GetResistances().
            case 5: return ESpell.MissileProtection;
            case 6: return ESpell.Flameproof;
            case 7: return ESpell.PoisonResistance;
            case 8: return ESpell.MagicProtection;
            case 9: return ESpell.GreaterMagicProtection;
            }
            // Parameter 1 is Curse, which the original adds to the protection of every body part
            // rather than making it an effect. Left alone here on purpose.
            return 0;

        case Enchantment.KindCursed:
            // Every one of the sixteen grades. Testing a single number would leave the crowns on
            // level 7 uncursed, because they carry 149 and 150 rather than 144.
            return ESpell.Cursed;

        case Enchantment.KindRegeneration:
            switch (parameter)
            {
            case 14: return ESpell.Regeneration;
            case 15: return ESpell.ManaRegeneration;
            }
            return 0;
        }

        return 0;
    }

    /// <summary>
    /// The player's resistances, in the bits of <see cref="Resistance"/>: the player's own row of
    /// the original's resistance table, object type 127, which it rebuilds from nothing out of the
    /// spells in force and the enchanted items worn (UW.EXE 0x7e444, 0x7dea4, case 3 of 0x7e007).
    /// Flameproof and Missile Protection come cast or worn, Poison Resistance and the two Magic
    /// Protections only worn.
    /// </summary>
    /// <remarks>
    /// With <see cref="PlayerInput.PartialResistances"/> on, Flameproof and Poison Resistance are
    /// not in the byte: they cut their damage instead of stopping it (<see cref="Resistance"/>).
    /// </remarks>
    public int GetResistances()
    {
        int resistances = 0;
        bool partial = PlayerInput.PartialResistances;
        if (IsSpellActive(ESpell.MissileProtection))
        {
            resistances |= Resistance.Missile;
        }
        if (!partial && IsSpellActive(ESpell.Flameproof))
        {
            resistances |= Resistance.Fire;
        }
        if (!partial && IsSpellActive(ESpell.PoisonResistance))
        {
            resistances |= Resistance.Poison;
        }

        // Ours: the stronger wins. In the original the two bits add up to 3, and Magic Protection
        // worn with Greater Magic Protection stops every magic hit; here it stays two in three.
        if (IsSpellActive(ESpell.GreaterMagicProtection))
        {
            resistances |= Resistance.MagicGreater;
        }
        else if (IsSpellActive(ESpell.MagicProtection))
        {
            resistances |= Resistance.MagicLesser;
        }

        return resistances;
    }

    /// <summary>
    /// What an item's enchantment soaks on every body part when it is one of the shield spells, Resist Blows,
    /// Thick Skin and Iron Flesh: 1, 2 or 3, as for the player (<see cref="GetSpellArmourValue"/>); 0 for any
    /// other, and 0 with the option turned off, as for the player (<see cref="PlayerInput.ShieldSpellsSoak"/>). For
    /// a creature's worn gear (Critter.GetWornGear()), which takes no other worn effect.
    /// </summary>
    public static int GetWornSoakValue(int enchantmentNumber)
    {
        if (!PlayerInput.ShieldSpellsSoak)
        {
            return 0;
        }

        ESpell spell = ResolveWornEffect(enchantmentNumber);
        return spell is ESpell.ResistBlows or ESpell.ThickSkin or ESpell.IronFlesh ? GetSpellArmourValue((int)spell) : 0;
    }

    /// <summary>
    /// The resistance bit an item's enchantment gives when it is one of the five resistances (<see cref="Resistance"/>):
    /// Missile Protection, Flameproof, Poison Resistance, Magic Protection and Greater Magic Protection; 0 for any
    /// other. For a creature's worn gear (Critter.GetWornGear()).
    /// </summary>
    public static int GetWornResistance(int enchantmentNumber)
    {
        return ResolveWornEffect(enchantmentNumber) switch
        {
            ESpell.MissileProtection => Resistance.Missile,
            ESpell.Flameproof => Resistance.Fire,
            ESpell.PoisonResistance => Resistance.Poison,
            ESpell.MagicProtection => Resistance.MagicLesser,
            ESpell.GreaterMagicProtection => Resistance.MagicGreater,
            _ => 0
        };
    }

    public void EquipEnchantedItem(UUObject obj)
    {
        EquipmentRebuilt();
        ESpell resolved = ResolveWornEffect(obj.enchantmentNumber);
        if (resolved == 0)
        {
            return;
        }

        SPermanentSpell permanentSpell = new() { spell = resolved, obj = obj };
        permanentSpells.Add(permanentSpell);
        SyncNightVisionGrading(resolved);
    }

    public void UnequipEnchantedItem(UUObject obj)
    {
        EquipmentRebuilt();
        for (int i = 0; i < permanentSpells.Count; ++i)
        {
            if (permanentSpells[i].obj == obj)
            {
                ESpell removed = permanentSpells[i].spell;
                permanentSpells.RemoveAt(i);
                SyncNightVisionGrading(removed);
                break;
            }
        }
    }

    /// <summary>The worn effects are rebuilt this frame: see <see cref="equipmentRebuilt"/>.</summary>
    public void EquipmentRebuilt()
    {
        equipmentRebuilt = true;
    }

    /// <summary>
    /// A worn Cursed item, kind 9, bites at every rebuild of the worn effects: its parameter in d8 off the hit points,
    /// never below 3, nothing at 3 or less, and a red flash; the crowns carry 5, the jeweled shield 6. It changes
    /// nothing else. UW.EXE 0x7e007 (player_affected_by, PLAYDATA.C) calls UW.EXE 0x34813 (backfire, SPELLS.C) for
    /// each worn item of kind 9 (fix 353; the remake halved defence and damage instead).
    /// </summary>
    private void BiteOfCursedItems()
    {
        WatchArrangement();
        if (!equipmentRebuilt)
        {
            return;
        }

        equipmentRebuilt = false;
        foreach (SPermanentSpell s in permanentSpells)
        {
            if (s.spell == ESpell.Cursed && s.obj != null)
            {
                PlayerObject.Player.CursedBite(Enchantment.ParameterOf(s.obj.enchantmentNumber));
            }
        }
    }

    /// <summary>
    /// While a Cursed item is worn, a change in where the carried things lie is a rebuild: the original rebuilds at
    /// every move in the pack and the paperdoll, at every pick-up onto the cursor and every put-down into the pack
    /// (UW.EXE 0x7e444 (FixPlayerEquips, PLAYDATA.C), called from INVDATA.C, INVPANEL.C and BAGS.C). Opening another
    /// bag, or dropping the cursor's object into the world, is not one.
    /// </summary>
    private void WatchArrangement()
    {
        if (Inventory.sInv == null || !IsSpellActive(ESpell.Cursed))
        {
            arrangementWatched = false;
            return;
        }

        int stamp = Inventory.sInv.ArrangementStamp(out object openList);
        UUObject cursor = Inventory.sInv.mouseCursorCarriedPortable;
        if (arrangementWatched && openList == arrangementOpenList
            && (stamp != arrangementStamp || cursor != null && cursor != arrangementCursor))
        {
            EquipmentRebuilt();
        }

        arrangementWatched = true;
        arrangementStamp = stamp;
        arrangementOpenList = openList;
        arrangementCursor = cursor;
    }

    /// <summary>
    /// The night vision greyscale follows the spell. A cast turns it on in TryCast() and off in
    /// RemoveSpell(), which only see cast spells, so an item that lends Night Vision sets it here
    /// when it is put on or taken off. A load re-equips every item after clearing the permanent
    /// spells, so this also covers a load.
    /// The original leaves lava and water in colour (MONO.DAT); here all is grey, the user's choice of 22 December
    /// 2026: colours make no sense to eyes that see in the dark.
    /// </summary>
    private void SyncNightVisionGrading(ESpell changed)
    {
        if (changed != ESpell.NightVision || PlayerObject.Player == null)
        {
            return;
        }

        PostProcessVolume vol = PlayerObject.Player.GetComponentInChildren<PostProcessVolume>();
        if (vol != null && vol.profile.TryGetSettings(out ColorGrading colorGrading))
        {
            colorGrading.enabled.Override(IsSpellActive(ESpell.NightVision));
        }
    }

    /// <summary>
    /// Clears runtime-only enchanted-item spell entries. Not serialized; must be reset when inventory
    /// is torn down without calling <see cref="UnequipEnchantedItem"/> (e.g. save load).
    /// </summary>
    public void ClearPermanentSpells()
    {
        permanentSpells.Clear();
    }

    /// <summary>
    /// What a shield spell takes off a blow that lands, on every body part: 1, 2 and 3.
    /// </summary>
    /// <remarks>
    /// The original's data gives the three of them effect 2 with parameters 2, 3 and 5 (the spell
    /// table at UW.EXE 0x59ef0), but in the game they add nothing. 0x7e007 keeps the value in bits
    /// 4-7 of a word, and 0x7e31d reads bits 8-11 of it after shifting the word by four, so the
    /// armour gets 0, 0 and 0. A cast of Iron Flesh in the original, against a creature, confirmed
    /// it. Maybe the developers noticed that the values were too strong - at 2, a first-circle spell
    /// stops most bites on the first level - so this takes a middle way: 1, 2 and 3.
    /// The remake first answered 10, 15 and 20 and spent them on the to-hit roll, which made two
    /// swings in three miss under Iron Flesh.
    /// </remarks>
    private static int GetSpellArmourValue(int spell)
    {
        switch (spells[spell].runes)
        {
        case "BIS":
            return 1;
        case "IS":
            return 2;
        case "IVS":
            return 3;
        }

        return 0;
    }

    /// <summary>
    /// The damage a shield spell soaks, on every body part alike. Only the largest of the active
    /// ones counts, as in the original, which keeps the largest parameter (UW.EXE 0x7e028) and means
    /// to add it to all four armour bytes (0x7e31d) - it adds 0, see GetSpellArmourValue().
    /// <see cref="Inventory.GetArmourByBodyPart"/> is where it is spent, not
    /// <see cref="PlayerObject.GetDefence()"/>.
    /// </summary>
    public int GetSpellArmourScore()
    {
        return GetSpellArmourScore(false);
    }

    /// <summary>
    /// The shield spells the player knows he is under, for the panel: one cast by an item he has
    /// not identified protects him just the same, it simply is not part of the figure yet. The
    /// worn pieces follow the same rule through <see cref="UUObject.GetKnownDefence"/>.
    /// </summary>
    public int GetKnownSpellArmourScore()
    {
        return GetSpellArmourScore(true);
    }

    private int GetSpellArmourScore(bool asKnown)
    {
        // turned off, the shield spells soak nothing, cast or worn, as in the original
        if (!PlayerInput.ShieldSpellsSoak)
        {
            return 0;
        }

        // the shield spells are one family, so the strongest wins - they never add up
        int armour = 0;
        foreach (SActiveSpell s in activeSpells)
        {
            armour = Mathf.Max(armour, GetSpellArmourValue(s.spell));
        }

        // enchanted items worn are held in permanentSpells, not activeSpells,
        // so they have to be counted here too - see IsSpellActive()
        foreach (SPermanentSpell s in permanentSpells)
        {
            if (asKnown && !IsPermanentSpellKnown(s))
            {
                continue;
            }

            armour = Mathf.Max(armour, GetSpellArmourValue((int)s.spell));
        }

        return armour;
    }

    public readonly bool[] hasRunestone = new bool[24];

    private bool fixedAlpha;

    private static readonly int[] flaskOffsets = { 2, 2, 2, 2, 2, 1, 1, 1, 2, 2, 2, 2, 0 };

    // The share of the points, in thousandths of the maximum, from which a flask draws its first n
    // pictures. Up to the seventh it follows the liquid in the flask. The liquid is drawn seen from
    // above: each picture has a bright line, the glass at the front of the liquid's surface, and what is
    // above the line is the surface seen at an angle, not depth. So a picture's level is its bright
    // line, and its liquid the flask's inside from that line down, in pixels of FLASKS.GR counted on the
    // pictures laid over one another as DrawFlask() lays them: 22, 38, 58, 102, 148, 194, 238, 274, 301,
    // 317, 326, 332 and 338 for the thirteen. A picture is drawn from the share of points halfway
    // between its liquid and that of the one before; the first from its own, so that the last point or
    // two show an empty flask. From the eighth on, the shoulder and the neck, the shares are the user's,
    // set by eye in play: by the liquid alone the neck's last three pictures were worth 4, 2 and 2
    // points of a hundred, too quick to read. The health, mana and poison flasks have the same shape.
    private static readonly int[] flaskFrom = { 0, 65, 89, 142, 237, 370, 506, 640, 750, 840, 900, 940, 970, 1000 };

    /// <summary>
    /// How many of a flask's thirteen pictures to draw for value points of max: the highest level
    /// whose share of the points (flaskFrom) is reached, so that half the points show about half the
    /// liquid. A choice of ours (the user's, 26 December 2026): the original fills by height, a twelfth
    /// of the points to a picture (UW.EXE 0x31f7f (set_screen_frame, PANELS.C)), and since the flask is
    /// a round bottle with a thin neck, the height says little: with half the points the body was
    /// still full to where it narrows. The flask is full only at the maximum, as it was.
    /// </summary>
    private static int FlaskSegments(int value, int max)
    {
        int full = flaskFrom.Length - 1;
        if (value <= 0 || max <= 0)
        {
            return 0;
        }
        if (value >= max)
        {
            return full;
        }
        int segs = 0;
        while (segs < full - 1 && 1000L * value >= (long)flaskFrom[segs + 1] * max)
        {
            ++segs;
        }
        return segs;
    }

    private void ScrubUpFlaskTextures()
    {
        // remove background pixels from fluid textures
        // set the alpha on the flask texture depending on the brightness
        if (!fixedAlpha
            && DataLoader.sDataLoader
            && DataLoader.sDataLoader.flasksTex != null
            && DataLoader.sDataLoader.flasksTex.Length > 0)
        {
            for (int i = 0; i < DataLoader.sDataLoader.flasksTex.Length; ++i)
            {
                Texture2D tex = DataLoader.sDataLoader.flasksTex[i];
                Color[] pix = tex.GetPixels();
                for (int j = 0; j < pix.Length; ++j)
                {
                    if (pix[j].a > 0)
                    {
                        if (i < 25)
                        {
                            // health - red
                            if (pix[j].r <= pix[j].b)
                            {
                                pix[j].a = 0;
                            }
                        }
                        else if (i < 50)
                        {
                            // mana - blue
                            if (pix[j].r >= pix[j].b / 2)
                            {
                                pix[j].a = 0;
                            }
                        }
                        else if (i < 75)
                        {
                            // pizen - green                            
                            if (pix[j].r >= 0.6f * pix[j].g)
                            {
                                pix[j].a = 0;
                            }
                        }
                        else
                        {
                            // flasks
                            if (!(pix[j].b > pix[j].r || pix[j].r > 0.5f))
                            {
                                pix[j].a = 0;
                            }
                            else
                            {
                                pix[j].a = 0.5f * (pix[j].r + pix[j].g + pix[j].b);
                            }
                        }
                    }
                }

                tex.SetPixels(pix);
                tex.Apply();
            }

            fixedAlpha = true;
        }
    }

    public static void ShowPanel()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        sMagic.holdTime = 2.0f;
    }

    public static void HidePanel()
    {
        sMagic.holdTime = 0.0f;
        if (PlayerPanelState.ActivePanel == EPlayerPanel.Magic)
            PlayerPanelState.SetPanel(EPlayerPanel.None);
    }

    /// <summary>GUI rect of the sliding magic panel in screen pixels (for outside-click dismiss).</summary>
    public Rect GetPanelGuiRectForOutsideClick()
    {
        if (lerpIn < 0.02f)
            return default;
        const float kExtendedInvPosition = 16f + 4f * 60f;
        float invPosition = lerpIn * kExtendedInvPosition - kExtendedInvPosition + PlayerPanelState.PanelMargin;
        Texture2D tex = DataLoader.sDataLoader.panelsTex[1];
        float w = 3 * tex.width;
        float bottom = Mathf.Max(PanelTop + 3.6f * tex.height, PanelTop + 484f + 70f);
        return UiScale.R(invPosition, PanelTop, w, bottom - PanelTop);
    }

    public void Start()
    {
        SpellIcons.Build(sphereIconMask, sphereIconBorder, poisonResistanceIconOverlay, magicProtectionIconSpark,
                         regenerationIconFrames);

        if (flask != null)
        {
            flaskCopy = new Texture2D(flask.width, flask.height);
            flaskBase = new Texture2D(flask.width, flask.height);

            Color[] mask = flask.GetPixels();
            Color[] pix = DataLoader.sDataLoader.flasksTex[75].GetPixels();
            Color[] basePix = DataLoader.sDataLoader.flasksTex[76].GetPixels();
            for (int j = 0; j < pix.Length; ++j)
            {
                if (pix[j].b >= pix[j].g)
                {
                    pix[j].a = pix[j].b;
                }
                pix[j].a *= mask[j].a;

                if (basePix[j].r <= basePix[j].b)
                {
                    basePix[j].a = 0;
                }
            }

            flaskCopy.filterMode = FilterMode.Point;
            flaskCopy.wrapMode = TextureWrapMode.Clamp;
            flaskCopy.SetPixels(pix);
            flaskCopy.Apply();

            flaskBase.filterMode = FilterMode.Point;
            flaskBase.wrapMode = TextureWrapMode.Clamp;
            flaskBase.SetPixels(basePix);
            flaskBase.Apply();
        }


        sMagic = this;
    }

    public void OnDestroy()
    {
        ClearMousePrimedSpellIfAny();
    }

    // When the last world tick ran, by PlayerData.gameTime (WorldTick()).
    private double lastWorldTick;
    // false until the mark is set: on a new game it starts at the clock, 19:00, not at 0 (LoadFromData() sets it on a load)
    private bool marksSet;
    // The world ticks run so far, whose count says when the third and the twenty-fourth come round.
    private int worldTicks;

    /// <summary>
    /// The regenerations of the original's world tick, every PlayerObject.WorldTickSeconds of game time (UW.EXE
    /// 0x2acbd, duration_check, PLAYTIME.C): on each, a point of hit points and of mana for each worn Regeneration
    /// and Mana Regeneration; on every third, a Mana roll against 10, a point of mana on a success and two on a
    /// critical one; on every twenty-fourth, a Strength roll against 15, a hit point on a success (fix 91). The
    /// remake had a mana of 1-5 + Mana / 6 + level / 5 every five minutes, and no hit points.
    /// </summary>
    private void WorldTick()
    {
        ++worldTicks;
        foreach (SPermanentSpell spell in permanentSpells)
        {
            switch (spell.spell)
            {
            case ESpell.Regeneration:
                PlayerObject.Player.RestoreHealth(1);
                break;
            case ESpell.ManaRegeneration:
                RestoreMana(1);
                break;
            }
        }

        if (worldTicks % 3 == 0)
        {
            Skills.ESkillTestResult mana = Skills.GetResult(Skills.GetSkill(ESkill.Mana), 10);
            if (mana >= Skills.ESkillTestResult.Success)
            {
                RestoreMana(mana == Skills.ESkillTestResult.CriticalSuccess ? 2 : 1);
            }
        }

        if (worldTicks % 24 == 0 && PlayerData.sData.hp < PlayerData.sData.vitality
            && Skills.GetResult(PlayerData.sData.strength, 15) >= Skills.ESkillTestResult.Success)
        {
            PlayerObject.Player.RestoreHealth(1);
        }
    }

    /// <summary>
    /// The game clock jumps: a sleep, an incense vision, a repair at the anvil. The original runs no world tick
    /// for the time skipped - UW.EXE 0x81f8f (player_sleep, SKILLS.C) adds the hours to the clock and does its
    /// own accounting, and only the play screen runs the tick, on real seconds (duration_check, PLAYTIME.C) -
    /// so the jump pays no regeneration of the world tick: its mark moves with the clock.
    /// </summary>
    public static void SkipTime(double seconds)
    {
        PlayerData.sData.gameTime += seconds;
        if (sMagic != null)
        {
            sMagic.lastWorldTick += seconds;
        }
    }

    private void PlayMoveSound()
    {
        Utils.PlayClip2d(moveToEmpty);
    }

    /// <summary>The rune cursor's d-pad, or its arrow key unless the keyboard is typing runes.</summary>
    public void RestoreMana(int mana)
    {
        if (!PlayerData.sData.dead)
        {
            PlayerData.sData.mana = Mathf.Min(PlayerData.sData.mana + mana, PlayerData.sData.maxMana);
            manaBubbleTime = 2.0f;
        }
    }

    /// <summary>The bodies in flight at the world's pace: held under Freeze Time, at half under Time Warp (WorldTime).</summary>
    private void FixedUpdate()
    {
        WorldTime.StepBodies(IsSpellActive(ESpell.FreezeTime) ? 0.0f
            : IsSpellActive(ESpell.TimeWarp) ? WorldTime.TimeWarpScale : 1.0f);
    }

    public void Update()
    {
        WorldTime.Tick(IsSpellActive(ESpell.TimeWarp));
        AnnounceSpellListAdditions();
        BiteOfCursedItems();

        if (suppressWorldMousePrimaryUntilReleased)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                suppressWorldMousePrimaryUntilReleased = false;
                suppressWorldMousePrimaryClearAfterReleaseFrame = false;
            }
            else if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
            {
                // Stay suppressed through the release frame so Interaction LateUpdate skips short-click look.
                if (suppressWorldMousePrimaryClearAfterReleaseFrame)
                {
                    suppressWorldMousePrimaryUntilReleased = false;
                    suppressWorldMousePrimaryClearAfterReleaseFrame = false;
                }
                else
                {
                    suppressWorldMousePrimaryClearAfterReleaseFrame = true;
                }
            }
        }

        // a spell readied with the mouse is aimed with the mouse, one readied on the pad with the pad
        if (mousePrimedSpellIndex >= 0 && primedOnPad != (GameInput.LastActiveDevice == GameInputDevice.Gamepad))
        {
            ClearMousePrimedSpellIfAny();
        }

        bool exploring
            = PlayerPanelState.IsEffectivelyExploringMagic
            && Conversations.runningConversation == null
            && (PlayerObject.Player.controlsDisabled & (EControlMask.SaveLoad | EControlMask.Map)) == 0;

        PlayerObject.DisableControls(EControlMask.Magic, exploring);

        if (exploring && !wasExploringMagic)
            RefreshRunestones();
        if (wasExploringMagic && !exploring)
        {
            holdTime = 0.0f;
        }
        wasExploringMagic = exploring;
        if (!exploring || GameInput.LastActiveDevice != GameInputDevice.Gamepad)
        {
            activeSpellCursor = -1;
            listCursor = -1;
        }
        if (!exploring)
        {
            padMovedThisOpening = false;
        }
        activeSpellCursor = Mathf.Min(activeSpellCursor, activeSpells.Count - 1);

        // Typing ends with the panel, however it went away, and when a text entry takes the
        // keyboard: that one holds the keyboard mask itself, so it is left set for it.
        if (typingRunes || typingKeysHeld)
        {
            bool textEntryOpen = KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible();
            if (textEntryOpen)
            {
                typingRunes = false;
                typingKeysHeld = false;
            }
            else if (typingRunes && !exploring)
            {
                StopTypingRunes();
            }

            if (typingKeysHeld)
            {
                ReleaseTypingKeys();
            }
        }

        if (!marksSet)
        {
            lastWorldTick = PlayerData.sData.gameTime;
            marksSet = true;
        }

        if (PlayerData.sData.gameTime > lastWorldTick + PlayerObject.WorldTickSeconds)
        {
            lastWorldTick += PlayerObject.WorldTickSeconds;
            WorldTick();
        }

        UpdateLevel7Drain();

        if (timeBeforeCanCastAgain > 0.0f)
        {
            timeBeforeCanCastAgain -= Time.deltaTime;
        }

        if (timeBeforeItemSpellAgain > 0.0f)
        {
            timeBeforeItemSpellAgain -= Time.deltaTime;
        }

        if (mousePrimedSpellIndex >= 0 && !ReferenceEquals(mousePrimedWand, null))
        {
            // grey while the wand cannot fire, in colour again once it can
            ApplyPrimedSpellCursorTexture();
        }

        if (exploring)
        {
            holdTime = 2.0f;
            // the stats panel on the right fits beside this one; on the left it would cover it
            if (StatsPanel.sStatsPanel != null && StatsPanel.sStatsPanel.IsOnLeft)
            {
                StatsPanel.sStatsPanel.Hide();
            }

            int column = index % 4;
            // the d-pad only: on the keyboard the cursor could not be seen, nor used (mod 1180)
            bool padLeft = GameActions.PadMagic.Left.WasPressedThisFrame();
            bool padRight = GameActions.PadMagic.Right.WasPressedThisFrame();
            bool padUp = GameActions.PadMagic.Up.WasPressedThisFrame();
            bool padDown = GameActions.PadMagic.Down.WasPressedThisFrame();
            if ((padLeft || padRight || padUp || padDown) && GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                padMovedThisOpening = true;
            }

            // On the spell list the d-pad goes from spell to spell; left from its left column comes back to the runes.
            if (listCursor >= 0)
            {
                int dColumn = (padRight ? 1 : 0) - (padLeft ? 1 : 0);
                int dRow = (padDown ? 1 : 0) - (padUp ? 1 : 0);
                if (dColumn != 0 || dRow != 0)
                {
                    int next = spellListPanel != null ? spellListPanel.Step(listCursor, dColumn, dRow) : -1;
                    if (next >= 0)
                    {
                        listCursor = next;
                        PlayMoveSound();
                    }
                    else if (dColumn < 0)
                    {
                        listCursor = -1;
                        PlayMoveSound();
                    }
                }
            }
            // The active spells are stacked upwards below the panel, the last one on top, so the
            // cursor steps down onto the top one and back up onto the runes.
            else if (activeSpellCursor >= 0)
            {
                if (padDown && activeSpellCursor > 0)
                {
                    --activeSpellCursor;
                    PlayMoveSound();
                }
                else if (padUp)
                {
                    activeSpellCursor = activeSpellCursor < activeSpells.Count - 1 ? activeSpellCursor + 1 : -1;
                    PlayMoveSound();
                }
            }
            else if (padDown && index >= 20 && activeSpells.Count > 0
                     && GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                activeSpellCursor = activeSpells.Count - 1;
                PlayMoveSound();
            }
            else if (padLeft && column > 0)
            {
                --index;
                PlayMoveSound();
            }
            else if (padRight && column < 3)
            {
                ++index;
                PlayMoveSound();
            }
            else if (padRight && GameInput.LastActiveDevice == GameInputDevice.Gamepad && spellListPanel != null)
            {
                // from the runes' right column onto the spell list, at the top of its first column
                int first = spellListPanel.Step(-1, 0, 0);
                if (first >= 0)
                {
                    listCursor = first;
                    PlayMoveSound();
                }
            }
            else if (padUp && index > 3)
            {
                index -= 4;
                PlayMoveSound();
            }
            else if (padDown && index < 20)
            {
                index += 4;
                PlayMoveSound();
            }

            if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                if (GameActions.PadMagic.Select.WasPressedThisFrame())
                {
                    if (activeSpellCursor >= 0)
                    {
                        DispelSpell(activeSpellCursor);
                        activeSpellCursor = Mathf.Min(activeSpellCursor, activeSpells.Count - 1);
                    }
                    else if (listCursor < 0 && hasRunestone[index])
                    {
                        LayOnShelf(index);
                    }
                }

                if (GameActions.PadMagic.Clear.WasPressedThisFrame())
                {
                    spellInProgress.Clear();
                    Utils.PlayClip2d(clearSpell);
                }

                // As the cast key: held, it tries again until a spell goes off (CastKeyRepeatSeconds).
                if (!GameActions.PadMagic.Cast.IsPressed())
                {
                    padCastHeld = false;
                }
                if (GameActions.PadMagic.Cast.WasPressedThisFrame() && spellInProgress.Count > 1)
                {
                    padCastHeld = !TryCastFromSpellRunes();
                    padCastRepeatAt = Time.time + CastKeyRepeatSeconds;
                }
                else if (padCastHeld && Time.time >= padCastRepeatAt)
                {
                    padCastHeld = !TryCastFromSpellRunes(repeat: true);
                    padCastRepeatAt = Time.time + CastKeyRepeatSeconds;
                }
            }
            else
            {
                padCastHeld = false;
            }
        }
        else
        {
            padCastHeld = false;
        }

        // With the panel open as well as closed. C is the cast key, and the panel that shows the
        // runes about to be cast was the one place it did nothing - so laying a spell out and
        // pressing C, which is the obvious thing to do, cast nothing at all. A successful cast
        // puts the panel away by itself, so one press casts and closes. Not while anything else
        // has the player: the options menu, which pauses the game, a conversation, the map, a
        // dialog, sleep. The two panels and Roaming Sight are the masks that leave C free.
        // Held, it tries again as the original's F8 does until a spell goes off (CastKeyRepeatSeconds);
        // Enter never repeats a cast (HandleRuneTypingGui()).
        const EControlMask castKeyFree = EControlMask.Magic | EControlMask.Inventory | EControlMask.RoamingSight;
        bool castKeyFreeNow = (PlayerObject.Player.controlsDisabled & ~castKeyFree) == 0
                              && !GameInput.IsGameplayKeyboardInputBlocked();
        if (!castKeyFreeNow || !GameActions.KeysWorld.Cast.IsPressed())
        {
            castKeyHeld = false;
        }
        if (castKeyFreeNow)
        {
            if (GameInput.KeyPressedThisFrame(GameActions.KeysWorld.Cast))
            {
                castKeyHeld = !TryCastFromSpellRunes();
                castKeyRepeatAt = Time.time + CastKeyRepeatSeconds;
            }
            else if (castKeyHeld && Time.time >= castKeyRepeatAt)
            {
                castKeyHeld = !TryCastFromSpellRunes(repeat: true);
                castKeyRepeatAt = Time.time + CastKeyRepeatSeconds;
            }
        }

        if (holdTime > 0.0f)
        {
            holdTime -= Time.unscaledDeltaTime;
        }

        float lerpTarget = holdTime > 0.0f ? 1.0f : 0.0f;
        Inventory.SoundPanelSlide(ref slideTarget, lerpTarget);
        lerpIn = Utils.DampedApproachUnscaledTime(lerpIn, lerpTarget, 0.2f);
        UpdateHelpScrolls(closing: lerpTarget == 0.0f);

        for (int i = activeSpells.Count - 1; i >= 0; --i)
        {
            activeSpells[i].time -= Time.deltaTime;
            if (activeSpells[i].time < 0.0f)
            {
                EndSpell(i);
            }
        }

        UpdateFlaskBubbles();
    }

    /// <summary>
    /// A flask bubbles when its points change, up or down: the mana spent, regained or lost, the hit points
    /// healed or taken. Ours, the user's choice of 15 December 2026, now that both come back a point at a
    /// time (WorldTick()): the bubble tells the player it happened. The original bubbles a flask at random,
    /// one in twenty every quarter of a second for one of the two, and only one less than about half full
    /// (UW.EXE update_screen and adjust_flasks, PANELS.C); the remake bubbled both every three to five seconds.
    /// </summary>
    private void UpdateFlaskBubbles()
    {
        if (PlayerData.sData != null)
        {
            if (PlayerData.sData.mana != lastMana)
            {
                if (lastMana >= 0)
                {
                    manaBubbleTime = Mathf.Max(manaBubbleTime, 2.0f);
                }
                lastMana = PlayerData.sData.mana;
            }

            if (PlayerData.sData.hp != lastHp)
            {
                if (lastHp >= 0)
                {
                    vitalityBubbleTime = Mathf.Max(vitalityBubbleTime, 2.0f);
                }
                lastHp = PlayerData.sData.hp;
            }
        }

        if (manaBubbleTime > 0.0f)
        {
            manaBubbleTime -= Time.deltaTime;
        }

        if (vitalityBubbleTime > 0.0f)
        {
            vitalityBubbleTime -= Time.deltaTime;
        }
    }

    private void LateUpdate()
    {
        // Before Interaction's LateUpdate. GuiInput.BlocksPointer() sees the panels the last frame's OnGUI drew, the magic
        // panel among them: OnGUI runs after every LateUpdate.
        UpdateMousePrimedSpellAiming();
    }

    /// <summary>
    /// Whether the player carries a rune bag, anywhere in the pack. The magic panel lays out what
    /// is in it, so without one the panel does not open. The runestone cheat counts as a bag.
    /// </summary>
    public static bool HasRuneBag()
    {
        return (Inventory.sInv != null && Inventory.sInv.FindObjectInInventory(EObjectType.RuneBag) != null)
               || (Cheats.sCheats != null && Cheats.sCheats.giveRunestones);
    }

    private void RefreshRunestones()
    {
        UUObject runebag = Inventory.sInv.FindObjectInInventory(EObjectType.RuneBag);
        for (int i = 0; i < 24; ++i)
        {
            hasRunestone[i] = false;
            if (Cheats.sCheats.giveRunestones)
            {
                hasRunestone[i] = true;
            }
            else if (runebag != null)
            {
                hasRunestone[i] = Inventory.sInv.FindObjectInInventoryRecursive(runebag.contents, EObjectType.RunestoneAn + i);
            }
        }
    }

    private static bool SpellUsesMousePrimedAiming(string runes)
    {
        switch (runes)
        {
        case "OJ":
        case "OG":
        case "PF":
        case "ZZZ":
        case "OWY":
        case "SJ":
        case "EY":
        case "AJ":
            return true;
        default:
            return false;
        }
    }

    /// <summary>
    /// The object spells that wait for an object within reach, as the original's object cursor does (UW.EXE 0x359e5,
    /// xt_spells, and 0x35900, obj_spells, SPELLS.C): Name Enchantment and Remove Trap. A click on nothing, or on an
    /// object out of reach, keeps the blue star waiting and costs nothing (fixes 663, 721).
    /// </summary>
    private static bool ObjectSpellWaitsForTarget(string runes) => runes is "OWY" or "AJ";

    /// <summary>
    /// The object an object spell takes: along <paramref name="aimDirection"/> from the eye, or with none the one at the
    /// crosshair; null for none, or for one out of the hand's reach (Telekinesis counted), which <paramref name="say"/>
    /// tells: *You cannot reach that.*, the original's (block 1, 94), and for Name Enchantment a line of ours on a miss.
    /// </summary>
    private UUObject ObjectSpellTarget(string runes, Vector3? aimDirection, bool say)
    {
        UUObject target;
        if (aimDirection.HasValue)
        {
            Camera c = PlayerObject.Player.mainCamera;
            Vector3 d = aimDirection.Value.sqrMagnitude < 1e-8f ? c.transform.forward : aimDirection.Value.normalized;
            TryGetBestUuObjectAlongAimRay(c.transform.position, d, out target, out _);
        }
        else
        {
            target = Interaction.sInt.centeredObject;
        }

        if (target == null)
        {
            if (say && runes == "OWY")
            {
                Messages.Add(aimDirection.HasValue ? "You must click on an item to identify." : "You must be looking at an item to identify.");
            }
            return null;
        }

        if (!Interaction.sInt.IsWithinUseReach(target))
        {
            if (say)
            {
                Messages.Add(1, 94); // you cannot reach that
            }
            return null;
        }

        return target;
    }

    /// <summary>
    /// Casting Name Enchantment opens the pack, where nearly every use of it lies: ours, the user's request of 18 December
    /// 2026 (fix 721). The blue star still takes an object in the world within reach.
    /// </summary>
    private static void OpenPackForNaming(string runes)
    {
        if (runes == "OWY")
        {
            PlayerPanelInput.OpenInventoryPanel();
        }
    }

    private static bool SpellKeepsWandPrimedAfterAimConfirm(string runes)
    {
        switch (runes)
        {
        case "OJ":
        case "OG":
        case "PF":
        case "ZZZ":
            return true;
        default:
            return false;
        }
    }

    /// <summary>
    /// Esc with a spell waiting for its target puts the spell away, as a right click does
    /// (<see cref="TryCancelMousePrimedSpellOnSecondaryClick"/>). False when no spell was waiting.
    /// </summary>
    public bool TryCancelMousePrimedSpell()
    {
        if (mousePrimedSpellIndex < 0)
        {
            return false;
        }

        ClearMousePrimedSpellIfAny();
        return true;
    }

    private void ClearMousePrimedSpellIfAny()
    {
        if (mousePrimedSpellIndex < 0)
        {
            return;
        }

        mousePrimedSpellIndex = -1;
        mousePrimedSpellWasCritical = false;
        mousePrimedWand = null;
        mousePrimedPotion = null;
        mousePrimedFromScroll = false;
        primedOnPad = false;
        suppressMousePrimedAimUntilPrimaryReleased = false;
        suppressWorldMousePrimaryUntilReleased = false;
        suppressWorldMousePrimaryClearAfterReleaseFrame = false;
        SoftwareCursorOverlay.DefaultTextureOverride = null;
    }

    /// <summary>
    /// Finds the spell an enchantment number names. Block 6 names a spell in two places, and an
    /// item carries whichever fits it: a scroll, potion or wand carries the spell name from 256,
    /// while something that is simply consumed carries the lower table's kind * 16 + parameter -
    /// the enchanted loaf on level 8 is 182, which is Cure Poison. Both numbers are unique and
    /// both point at the same spell, so either one answers. This replaces matching the printed
    /// name, which only held while a single strings file was loaded.
    /// </summary>
    private static bool TryFindSpellIndexFromNumber(int enchantmentNumber, out int spellIndex)
    {
        spellIndex = -1;
        if (enchantmentNumber < 0)
        {
            return false;
        }

        for (int i = 0; i < spells.Count; ++i)
        {
            if (spells[i].stringIndex == enchantmentNumber || spells[i].itemIndex == enchantmentNumber)
            {
                spellIndex = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The block 6 number of the spell whose name is <paramref name="savedName"/>, or
    /// <see cref="Enchantment.None"/>. For an object from an older save whose name is all that is
    /// left of its enchantment. The names are the ones bound from the strings file in use.
    /// </summary>
    public static int FindSpellNumberByName(string savedName)
    {
        if (string.IsNullOrEmpty(savedName))
        {
            return Enchantment.None;
        }

        for (int i = 0; i < spells.Count; ++i)
        {
            if (spells[i].name == savedName)
            {
                return spells[i].stringIndex;
            }
        }

        return Enchantment.None;
    }

    /// <summary>Casts the spell an enchantment number names, as a scroll or a potion does.</summary>
    public bool TryCastEnchantment(int enchantmentNumber, bool anonymous = false)
    {
        return TryFindSpellIndexFromNumber(enchantmentNumber, out int spellIndex)
               && TryCast(spellIndex, anonymous);
    }

    /// <summary>
    /// Casts the spell a saved name names, for an object that has a name but no number. Only
    /// UUObject.UseEnchantedScrollOrPotion() calls this, as a last resort, and nothing built from
    /// the level data needs it. A potion from an older save does not come here: Potion recovers
    /// its number from the saved name, which matters because Mana Boost and Restore Mana are not
    /// in the spell list and could not be found here.
    /// </summary>
    public bool TryCastEnchantmentFromSavedName(string savedName, bool anonymous = false)
    {
        if (string.IsNullOrEmpty(savedName))
        {
            return false;
        }

        for (int i = 0; i < spells.Count; ++i)
        {
            if (spells[i].name == savedName)
            {
                return TryCast(i, anonymous);
            }
        }

        return false;
    }

    /// <summary>The cursor of a launched spell: the red and white target circle of CURSORS.GR.</summary>
    private const int MissileSpellCursor = 9;

    /// <summary>The cursor of a spell cast on an object: the blue star of CURSORS.GR.</summary>
    private const int ObjectSpellCursor = 10;

    /// <summary>
    /// The cursor a readied spell waits with, as the original's: the blue star for the spells cast on an
    /// object - Open, Strengthen Door, Name Enchantment, and Remove Trap were it readied (UW.EXE 0x359e5,
    /// xt_spells, SPELLS.C) - and the target circle for the launched ones (UW.EXE 0x34418, do_spell,
    /// SPELLS.C).
    /// </summary>
    private static int PrimedSpellCursor(string runes)
    {
        switch (runes)
        {
        case "EY":
        case "SJ":
        case "OWY":
        case "AJ":
            return ObjectSpellCursor;
        default:
            return MissileSpellCursor;
        }
    }

    private void ApplyPrimedSpellCursorTexture()
    {
        DataLoader dl = DataLoader.sDataLoader;
        int index = mousePrimedSpellIndex >= 0 && mousePrimedSpellIndex < spells.Count
            ? PrimedSpellCursor(spells[mousePrimedSpellIndex].runes)
            : MissileSpellCursor;
        if (dl != null && dl.cursorTex != null && dl.cursorTex.Length > index && dl.cursorTex[index] != null)
        {
            bool wandWaiting = (!ReferenceEquals(mousePrimedWand, null) || !ReferenceEquals(mousePrimedPotion, null)) && !ItemSpellReady;
            SoftwareCursorOverlay.DefaultTextureOverride = wandWaiting ? GreyPrimedCursor(index, dl.cursorTex[index]) : dl.cursorTex[index];
        }
        else
        {
            SoftwareCursorOverlay.DefaultTextureOverride = null;
        }
    }

    /// <summary>A readied spell's cursor in grey, its transparent pixels kept, made once for each cursor.</summary>
    private Texture2D GreyPrimedCursor(int index, Texture2D source)
    {
        int slot = index == ObjectSpellCursor ? 1 : 0;
        if (greyPrimedCursorTex[slot] == null)
        {
            Color[] pixels = source.GetPixels();
            for (int p = 0; p < pixels.Length; ++p)
            {
                Color c = pixels[p];
                float grey = 0.8f * (0.299f * c.r + 0.587f * c.g + 0.114f * c.b);
                pixels[p] = new Color(grey, grey, grey, c.a);
            }

            greyPrimedCursorTex[slot] = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                filterMode = source.filterMode,
                wrapMode = source.wrapMode
            };
            greyPrimedCursorTex[slot].SetPixels(pixels);
            greyPrimedCursorTex[slot].Apply();
        }

        return greyPrimedCursorTex[slot];
    }

    /// <summary>Whether an item used now would cast: the items' wait is over.</summary>
    public bool ItemSpellReady => timeBeforeItemSpellAgain <= 0.0f;

    public enum EItemSpell
    {
        /// <summary>The spell goes off.</summary>
        Cast,
        /// <summary>Too soon after the last item's spell: nothing is cast, and a wand keeps its charge.</summary>
        TooSoon,
        /// <summary>Magic is forbidden where the player stands: nothing is cast, and the use is spent all the same.</summary>
        Forbidden
    }

    /// <summary>
    /// The gate of every spell from an item used from the pack, as the original's: too soon after the last
    /// one it plays the refusal sound and casts nothing; otherwise the wait starts at once, even when the
    /// place then refuses the spell, which spends the use. UW.EXE 0x384e4 (checkSpell, USEITEMS.C) then
    /// UW.EXE 0x34418 (do_spell, SPELLS.C), the player being the caster. The original prints nothing in
    /// either case, and plays nothing where the place refuses; the lines and that sound are ours, as the
    /// runes' line is (mod 51): too soon, a potion, a scroll or food is used up all the same, so it says
    /// the magic was wasted, and a wand, which keeps its charge, that it is not ready; where magic is
    /// forbidden the use is lost, and it says so.
    /// </summary>
    public EItemSpell BeginItemSpell(bool itemKept)
    {
        if (!ItemSpellReady)
        {
            Messages.Add(itemKept ? "You are not ready to use that yet." : "The magic is wasted: you were not ready to use that yet.");
            PlayRefusalSound();
            return EItemSpell.TooSoon;
        }

        timeBeforeItemSpellAgain = ItemSpellWait;
        if (IsMagicForbiddenAt(PlayerObject.Player.transform.position))
        {
            Messages.Add("The magic is wasted.");
            PlayRefusalSound();
            return EItemSpell.Forbidden;
        }

        return EItemSpell.Cast;
    }

    /// <summary>
    /// The refusal sound of a cast or an item's spell, 1.875 times as loud as its clip: at the clip's own
    /// level it is lost under the message chime of the same frame (the user's choice, 28 November 2026,
    /// half again and then a quarter more).
    /// </summary>
    private void PlayRefusalSound()
    {
        Utils.PlayClip2dWithGain(castFailed, 1.875f);
    }

    /// <summary>
    /// Whether a spell cast by someone standing at the position is refused: on a tile that forbids magic,
    /// or anywhere on level 9. UW.EXE 0x34418 (do_spell, SPELLS.C) asks both of a mobile caster, the
    /// player or a creature, on its own tile, through UW.EXE 0x343a4 (anti_magic_p, SPELLS.C).
    /// </summary>
    public static bool IsMagicForbiddenAt(Vector3 position)
    {
        if (LevelLoader.sLevelLoader != null && LevelLoader.sLevelLoader.loadedLevel == 9)
        {
            return true;
        }

        Vector2Int tile = Critter.TileOf(position);
        Tile here = LevelLoader.GetTile(tile.x, tile.y);
        return here != null && here.NoMagic;
    }

    /// <summary>
    /// A rune cast that the place refuses after the roll: the mana is paid, but for a missile spell, which
    /// pays only on release; the wait starts; then "Casting was not successful." with the refusal sound.
    /// UW.EXE 0x78ec8 (player_cast, RUNES.C) and UW.EXE 0x78ea5 (fail_spell, RUNES.C).
    /// </summary>
    private void RefuseCastHere(int i, bool backfire)
    {
        if (backfire || GetSpellMissile(spells[i].runes) == 0)
        {
            PayMana(spells[i].cost);
        }

        timeBeforeCanCastAgain = (float)spells[i].circle / PlayerData.sData.charLevel;
        Messages.Add(1, 213);
        PlayRefusalSound();
    }

    private void BeginMousePrimedSpell(int spellIndex, bool criticalSuccess, Wand wandOrNull)
    {
        ClearMousePrimedSpellIfAny();
        mousePrimedSpellIndex = spellIndex;
        mousePrimedSpellWasCritical = criticalSuccess;
        mousePrimedWand = wandOrNull;
        primedOnPad = GameInput.LastActiveDevice == GameInputDevice.Gamepad;
        suppressMousePrimedAimUntilPrimaryReleased = true;
        mousePrimedFrame = Time.frameCount;
        ApplyPrimedSpellCursorTexture();
        Utils.PlayClip2d(primeSpellSound);
        OpenPackForNaming(spells[spellIndex].runes);
    }

    /// <summary>
    /// Returns true when the spell is deferred for mouse aim (no mana spent yet). On the pad only Name
    /// Enchantment waits, for an item in the pack or the crosshair; every other spell goes off at once at the
    /// crosshair, which the pad aims at anyway.
    /// </summary>
    private bool TryBeginMousePrimedSpellAfterRuneSuccess(int spellIndex, bool criticalSuccess)
    {
        if (GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard && spells[spellIndex].runes != "OWY")
        {
            return false;
        }

        if (!SpellUsesMousePrimedAiming(spells[spellIndex].runes))
        {
            return false;
        }

        BeginMousePrimedSpell(spellIndex, criticalSuccess, null);

        return true;
    }

    /// <summary>
    /// Prime a wand spell for aim (charge not consumed until aim confirm): with the mouse a click aims it, on the
    /// pad the attack trigger casts it at the crosshair (mod 800). A missile wand stays ready for the next shot.
    /// </summary>
    public bool TryBeginMousePrimedSpellFromWand(Wand wand)
    {
        if (wand == null)
        {
            return false;
        }

        if (!TryFindSpellIndexFromNumber(wand.enchantmentNumber, out int spellIndex))
        {
            return false;
        }

        if (!SpellUsesMousePrimedAiming(spells[spellIndex].runes))
        {
            return false;
        }

        BeginMousePrimedSpell(spellIndex, false, wand);

        return true;
    }

    /// <summary>
    /// Reading a scroll whose spell is aimed readies it, as the runes and a wand do: the red circle for a missile, the
    /// blue star for an object spell. The scroll is used up at the reading, and the spell costs nothing more, as the
    /// original casts a scroll's spell with the reader as the caster and its missile leaves on the click (UW.EXE
    /// 0x37f88, UseBook, USEITEMS.C; 0x34418, do_spell, SPELLS.C; fix 767: the scroll of Fireball of level 4 went off
    /// at once along the view). False for a scroll whose spell is not aimed, which is cast at once as before.
    /// </summary>
    public bool TryReadyScrollSpell(UUObject scroll)
    {
        if (scroll == null || !TryFindSpellIndexFromNumber(scroll.enchantmentNumber, out int spellIndex)
            || !SpellUsesMousePrimedAiming(spells[spellIndex].runes))
        {
            return false;
        }

        // the items' wait, as any scroll's; too soon or where magic is forbidden the scroll goes for nothing, as before
        if (BeginItemSpell(false) == EItemSpell.Cast)
        {
            BeginMousePrimedSpell(spellIndex, false, null);
            mousePrimedFromScroll = true;
        }
        return true;
    }

    /// <summary>
    /// Readies a potion of Poison to be thrown: the red circle waits, as for a missile wand, and the click throws the
    /// flask at the creature it falls on (FinalizeMousePrimedSpell()). Ours, the user's choice of 16 December 2026
    /// (fix 604): the original's potion casts the spell from the drinker, on the first creature of the square ahead.
    /// </summary>
    public bool TryReadyPoisonPotion(Potion potion)
    {
        if (potion == null)
        {
            return false;
        }

        BeginMousePrimedSpell((int)ESpell.Poison, false, null);
        mousePrimedPotion = potion;
        ApplyPrimedSpellCursorTexture();
        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
        {
            // on the pad it goes at once, at the creature under the crosshair or else the one in front (the user's
            // rule of 16 December 2026: the pad has no cursor to aim, and its button was taken by the pack)
            if (!ItemSpellReady)
            {
                BeginItemSpell(true);
            }
            else
            {
                ThrowPrimedPoisonPotion(null, onPad: true);
                if (mousePrimedPotion != null)
                {
                    Messages.Add("There is no creature to throw it at.");
                }
            }
            ClearMousePrimedSpellIfAny();
        }
        return true;
    }

    /// <summary>
    /// The throw of a potion of Poison readied by TryReadyPoisonPotion(): on a creature within reach and in sight it
    /// goes, with the items' wait, and the potion is used up; on anything else the circle keeps waiting.
    /// </summary>
    private void ThrowPrimedPoisonPotion(Vector3? worldAimDirection, bool onPad)
    {
        Potion potion = mousePrimedPotion;
        if (!potion || Inventory.sInv == null || !Inventory.sInv.Carries(potion))
        {
            ClearMousePrimedSpellIfAny();
            return;
        }

        suppressWorldMousePrimaryUntilReleased = !onPad;
        if (!ItemSpellReady)
        {
            BeginItemSpell(true);
            suppressMousePrimedAimUntilPrimaryReleased = true;
            return;
        }

        Critter target = CritterAimedAt(worldAimDirection ?? PlayerObject.Player.mainCamera.transform.forward);
        if (target == null && onPad)
        {
            target = CritterInFront();
        }
        if (target == null)
        {
            suppressMousePrimedAimUntilPrimaryReleased = true;
            return;
        }

        ClearMousePrimedSpellIfAny();
        Utils.PlayClip2d(Inventory.sInv.throwClip);
        Messages.Add("You throw the flask.");
        EItemSpell gate = BeginItemSpell(false);
        Utils.DestroyItem(potion);
        if (gate == EItemSpell.Cast)
        {
            PoisonCritter(target);
        }
    }

    private void FinalizeMousePrimedSpell(Vector3? worldAimDirection, UUObject nameEnchantInventoryItem)
    {
        int i = mousePrimedSpellIndex;
        if (i < 0)
        {
            return;
        }

        if (!ReferenceEquals(mousePrimedPotion, null))
        {
            ThrowPrimedPoisonPotion(worldAimDirection, primedOnPad);
            return;
        }

        bool crit = mousePrimedSpellWasCritical;
        Wand primedWand = mousePrimedWand;
        // what the mouse needs guarded after its click, the pad does not: its press is not a click
        bool onPad = primedOnPad;
        // a wand destroyed since it was readied compares as null, and must not fall through to the runes' path (fix 462)
        bool fromWand = !ReferenceEquals(primedWand, null);
        bool keepWandPrimed = fromWand && SpellKeepsWandPrimedAfterAimConfirm(spells[i].runes);

        // A wand fires once per use, and the items' wait comes between two uses: while its cursor is grey a
        // click is refused, and the wand stays readied with its charge.
        if (fromWand && primedWand && primedWand.HoldsSpell && !ItemSpellReady)
        {
            BeginItemSpell(true);
            suppressMousePrimedAimUntilPrimaryReleased = true;
            suppressWorldMousePrimaryUntilReleased = !onPad;
            return;
        }

        // an object spell waits for an object within reach: the click is answered and the star stays (fixes 663, 721)
        if (ObjectSpellWaitsForTarget(spells[i].runes) && nameEnchantInventoryItem == null
            && ObjectSpellTarget(spells[i].runes, worldAimDirection, say: true) == null)
        {
            suppressMousePrimedAimUntilPrimaryReleased = true;
            suppressWorldMousePrimaryUntilReleased = !onPad;
            return;
        }

        if (mousePrimedFromScroll)
        {
            // paid for by the scroll; with no room for the missile the spell is lost, as a rune cast's is (255; UW.EXE
            // 0x3488e (release_missile, SPELLS.C))
            if (MissileHasNoRoom(i, worldAimDirection))
            {
                ClearMousePrimedSpellIfAny();
                suppressWorldMousePrimaryUntilReleased = !onPad;
                return;
            }
            ClearMousePrimedSpellIfAny();
            Cast(i, false, worldAimDirection, nameEnchantInventoryItem);
            suppressWorldMousePrimaryUntilReleased = !onPad;
            return;
        }

        if (!keepWandPrimed)
        {
            mousePrimedSpellIndex = -1;
            mousePrimedSpellWasCritical = false;
            mousePrimedWand = null;
            primedOnPad = false;
            SoftwareCursorOverlay.DefaultTextureOverride = null;
        }

        if (fromWand)
        {
            if (!primedWand || !primedWand.HoldsSpell)
            {
                if (keepWandPrimed)
                {
                    ClearMousePrimedSpellIfAny();
                }
                return;
            }

            // with its charges spent the wand finds its spell six times in ten, and a miss does nothing (fix 332)
            if (!primedWand.SpellAnswers())
            {
                if (keepWandPrimed)
                {
                    suppressMousePrimedAimUntilPrimaryReleased = true;
                }
                suppressWorldMousePrimaryUntilReleased = !onPad;
                return;
            }

            if (!onPad && nameEnchantInventoryItem != null && Inventory.sInv != null)
            {
                Inventory.sInv.SuppressInventoryMousePrimaryShortReleaseOnce();
            }

            // The items' wait, not the runes'; where magic is forbidden the charge goes for nothing.
            EItemSpell gate = BeginItemSpell(true);
            if (gate == EItemSpell.Forbidden || Cast(i, false, worldAimDirection, nameEnchantInventoryItem))
            {
                primedWand.ConsumeChargeAfterUse();
            }
            if (keepWandPrimed)
            {
                // the spell gone: the wand snaps at the end of the frame (Object.Destroy), so it is still here
                if (!primedWand || !primedWand.HoldsSpell)
                {
                    ClearMousePrimedSpellIfAny();
                }
                else
                {
                    suppressMousePrimedAimUntilPrimaryReleased = true;
                }
            }
            suppressWorldMousePrimaryUntilReleased = !onPad;
            return;
        }

        if (MissileHasNoRoom(i, worldAimDirection))
        {
            suppressWorldMousePrimaryUntilReleased = !onPad;
            return;
        }

        // The full cost either way: see the note on the critical success in
        // TryCastFromSpellRunes(). The flag still picks the longer bubble.
        PayMana(spells[i].cost);
        manaBubbleTime = crit ? 3.0f : 2.0f;

        castSpells[i] = true;
        timeBeforeCanCastAgain = (float)spells[i].circle / PlayerData.sData.charLevel;
        if (!onPad && nameEnchantInventoryItem != null && Inventory.sInv != null)
        {
            Inventory.sInv.SuppressInventoryMousePrimaryShortReleaseOnce();
        }

        Cast(i, false, worldAimDirection, nameEnchantInventoryItem);
        suppressWorldMousePrimaryUntilReleased = !onPad;
    }

    private static bool ShouldPauseMousePrimedSpellAimingForModalUi()
    {
        if (MapScreen.IsMapScreenVisible())
        {
            return true;
        }

        if (PlayerObject.Player != null
            && (PlayerObject.Player.controlsDisabled & (EControlMask.HowMany | EControlMask.RepairDialog | EControlMask.Cutscene
                | EControlMask.Flute | EControlMask.Resting | EControlMask.RoamingSight | EControlMask.EnterMoongate
                | EControlMask.Warning)) != 0)
        {
            return true;
        }

        if (Conversations.runningConversation != null)
        {
            return true;
        }

        if (PlayerObject.Player != null)
        {
            if ((PlayerObject.Player.controlsDisabled & EControlMask.SaveLoad) != 0)
            {
                return true;
            }

            if ((PlayerObject.Player.controlsDisabled & EControlMask.Keyboard) != 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A spell readied on the pad (mod 800): the attack trigger casts it at the crosshair, the cancel button puts it
    /// away. The mouse's click and right click, with the pad's buttons; the right stick turns the view meanwhile, with
    /// the pack open or closed. A missile wand stays ready for the next shot, as with the mouse
    /// (<see cref="SpellKeepsWandPrimedAfterAimConfirm"/>). Name Enchantment takes an item in the pack too, through
    /// <see cref="TryFinalizePadPrimedSpellOnItem"/>.
    /// </summary>
    private void UpdatePadPrimedSpellAiming()
    {
        if (GameInput.LastActiveDevice != GameInputDevice.Gamepad)
        {
            return;
        }

        // before the cancel: on the map, in a dialog or a conversation the button is theirs
        if (ShouldPauseMousePrimedSpellAimingForModalUi())
        {
            return;
        }

        if (PadCancelPressedThisFrame())
        {
            ClearMousePrimedSpellIfAny();
            padPrimedCancelFrame = Time.frameCount;
            return;
        }

        if (GameActions.PadWorld.Attack.WasPressedThisFrame())
        {
            // no direction: the spell takes the crosshair, as one cast at once on the pad does
            FinalizeMousePrimedSpell(null, null);
        }
    }

    /// <summary>
    /// Names <paramref name="item"/>, picked in the pack on the pad, with the Name Enchantment waiting there. False,
    /// and nothing done, when no such spell waits: the button then does what it always does.
    /// </summary>
    public bool TryFinalizePadPrimedSpellOnItem(UUObject item)
    {
        if (item == null || !PadPrimedSpellTakesAnItem || ShouldPauseMousePrimedSpellAimingForModalUi())
        {
            return false;
        }

        FinalizeMousePrimedSpell(null, item);
        return true;
    }

    private void UpdateMousePrimedSpellAiming()
    {
        if (mousePrimedSpellIndex < 0)
        {
            return;
        }

        // a readied wand that has left the pack - thrown, traded, dropped - is put away: it fired from where it lay (fix 461);
        // so is a potion of Poison waiting to be thrown
        if ((!ReferenceEquals(mousePrimedWand, null)
             && (!mousePrimedWand || Inventory.sInv == null || !Inventory.sInv.Carries(mousePrimedWand)))
            || (!ReferenceEquals(mousePrimedPotion, null)
                && (!mousePrimedPotion || Inventory.sInv == null || !Inventory.sInv.Carries(mousePrimedPotion))))
        {
            ClearMousePrimedSpellIfAny();
            return;
        }

        if (primedOnPad)
        {
            UpdatePadPrimedSpellAiming();
            return;
        }

        if (GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        if (TryCancelMousePrimedSpellOnSecondaryClick(mouse))
        {
            return;
        }

        if (ShouldPauseMousePrimedSpellAimingForModalUi())
        {
            return;
        }

        if (suppressMousePrimedAimUntilPrimaryReleased)
        {
            if (!mouse.leftButton.isPressed)
            {
                suppressMousePrimedAimUntilPrimaryReleased = false;
            }
            else
            {
                return;
            }
        }

        if (!mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Vector2 guiMouse = GuiInput.MousePositionGuiSpace;
        string runes = spells[mousePrimedSpellIndex].runes;
        Camera cam = PlayerObject.Player.mainCamera;
        bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;

        // Name Enchantment takes a thing in the pack, so its click is looked at before the panels block it.
        if (!cursorLocked
            && runes == "OWY"
            && Inventory.sInv != null
            && Inventory.sInv.TryGetNameEnchantmentInventoryTarget(guiMouse, out UUObject invObj)
            && invObj != null)
        {
            if (!Inventory.sInv.TryOpenBagForNaming(invObj))
            {
                FinalizeMousePrimedSpell(null, invObj);
            }
            return;
        }

        // a click on a panel, or one a panel's widget took, is not a cast into the world
        if (GuiInput.ShouldSuppressWorldMousePrimary())
        {
            return;
        }

        // With the cursor locked (left Shift, see PlayerInput.PanelMouseLookHeld) the click aims at the
        // centre crosshair, as a world click does in Interaction, and never at a panel.
        if (cursorLocked)
        {
            FinalizeMousePrimedSpell(cam.transform.forward, null);
            return;
        }

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        Vector3 dir = ray.direction;
        if (dir.sqrMagnitude < 1e-8f)
        {
            dir = cam.transform.forward;
        }
        else
        {
            dir.Normalize();
        }

        FinalizeMousePrimedSpell(dir, null);
    }

    private bool TryCancelMousePrimedSpellOnSecondaryClick(Mouse mouse)
    {
        // On the press, as the pack's right click acts: the press that readied the spell, a right
        // click on a wand in the pack (Inventory.Update, earlier in the frame), is not the one that
        // puts it away. The weapon and the panels have already let this press go by, seeing the
        // spell still waiting (WeaponBase.Update, PlayerPanelInput.Update).
        if (!mouse.rightButton.wasPressedThisFrame || mousePrimedFrame == Time.frameCount)
        {
            return false;
        }

        ClearMousePrimedSpellIfAny();
        return true;
    }

    /// <summary>How far an object spell's aim looks along the pointer: 10 m, or as far as Telekinesis reaches while it lasts.</summary>
    private float AimRayReach() => IsSpellActive(ESpell.Telekinesis) ? Interaction.TelekinesisReach : 10.0f;

    private bool TryGetBestUuObjectAlongAimRay(Vector3 rayOrigin, Vector3 rayDir, out UUObject best, out float bestDist)
    {
        best = null;
        bestDist = float.MaxValue;
        rayDir.Normalize();
        float maxDist = AimRayReach();
        float radius = 0.1f;
        int fatRayMask =
            (1 << LayerMask.NameToLayer("Objects")) |
            (1 << LayerMask.NameToLayer("NonBlockingObject")) |
            (1 << LayerMask.NameToLayer("PhysicsDebris")) |
            (1 << LayerMask.NameToLayer("Characters"));

        RaycastHit[] envRayHits = Physics.RaycastAll(rayOrigin, rayDir, maxDist, LayerMasks.EnvironmentAndCeiling);
        RaycastHit[] fatHits = Physics.SphereCastAll(rayOrigin, radius, rayDir, maxDist, fatRayMask);

        float bestEnvNonUuDist = float.MaxValue;
        for (int h = 0; h < envRayHits.Length; h++)
        {
            RaycastHit hit = envRayHits[h];
            if (hit.collider.transform.root.GetComponent<UUObject>() != null)
            {
                continue;
            }

            if (hit.distance < bestEnvNonUuDist)
            {
                bestEnvNonUuDist = hit.distance;
            }
        }

        if (bestEnvNonUuDist >= float.MaxValue)
        {
            bestEnvNonUuDist = maxDist;
        }

        UUObject bestNonIncidental = null;
        float bestNonIncidentalDist = bestEnvNonUuDist;
        UUObject bestIncidental = null;
        float bestIncidentalDist = bestEnvNonUuDist;

        void ConsiderHit(RaycastHit hit)
        {
            UUObject obj = hit.collider.transform.root.GetComponent<UUObject>();
            if (obj == null)
            {
                return;
            }

            float dist = hit.distance;
            if (obj.isIncidental)
            {
                if (dist < bestIncidentalDist)
                {
                    bestIncidental = obj;
                    bestIncidentalDist = dist;
                }
            }
            else if (dist < bestNonIncidentalDist)
            {
                bestNonIncidental = obj;
                bestNonIncidentalDist = dist;
            }
        }

        for (int h = 0; h < envRayHits.Length; h++)
        {
            ConsiderHit(envRayHits[h]);
        }

        for (int h = 0; h < fatHits.Length; h++)
        {
            ConsiderHit(fatHits[h]);
        }

        if (bestNonIncidental != null)
        {
            best = bestNonIncidental;
            bestDist = bestNonIncidentalDist;
            return true;
        }

        if (bestIncidental != null)
        {
            best = bestIncidental;
            bestDist = bestIncidentalDist;
            return true;
        }

        return false;
    }

    private bool TryGetDoorAlongAimRay(Vector3 rayOrigin, Vector3 rayDir, out Door doorOut)
    {
        doorOut = null;
        rayDir.Normalize();
        float maxDist = AimRayReach();
        float radius = 0.1f;
        int fatRayMask =
            (1 << LayerMask.NameToLayer("Objects")) |
            (1 << LayerMask.NameToLayer("NonBlockingObject")) |
            (1 << LayerMask.NameToLayer("PhysicsDebris")) |
            (1 << LayerMask.NameToLayer("Characters"));

        RaycastHit[] envRayHits = Physics.RaycastAll(rayOrigin, rayDir, maxDist, LayerMasks.EnvironmentAndCeiling);
        RaycastHit[] fatHits = Physics.SphereCastAll(rayOrigin, radius, rayDir, maxDist, fatRayMask);
        float best = float.MaxValue;
        Door bestDoor = null;

        void TryHit(RaycastHit hit)
        {
            Door d = hit.collider.transform.root.GetComponent<Door>();
            if (d == null)
            {
                return;
            }

            if (hit.distance < best)
            {
                best = hit.distance;
                bestDoor = d;
            }
        }

        for (int h = 0; h < envRayHits.Length; h++)
        {
            TryHit(envRayHits[h]);
        }

        for (int h = 0; h < fatHits.Length; h++)
        {
            TryHit(fatHits[h]);
        }

        doorOut = bestDoor;
        return doorOut != null;
    }

    /// <summary>
    /// Takes a spell's mana, never below zero. Only the Cast Without Mana cheat lets a cast through
    /// with less than its cost, and it left the mana negative, owed back once the cheat was off.
    /// </summary>
    private static void PayMana(int cost)
    {
        PlayerData.sData.mana = Mathf.Max(0, PlayerData.sData.mana - cost);
    }

    /// <param name="repeat">
    /// A held cast key or button trying again. What holding cannot change - not a spell, a circle too
    /// high, too little mana, a spell still waiting for its aim - is passed over in silence, so a held key
    /// does not print the same refusal eight times a second; the wait after the last cast is told each
    /// time, as a failed roll is (the user's choice of 17 November 2026). The original's F8 repeats every
    /// refusal.
    /// </param>
    /// <returns>Whether a spell went off: the roll passed or backfired.</returns>
    private bool TryCastFromSpellRunes(bool repeat = false)
    {
        if (spellInProgress.Count <= 1)
        {
            return false;
        }

        if (repeat && mousePrimedSpellIndex >= 0)
        {
            return false;
        }

        bool wentOff = false;

        if (!repeat)
        {
            TutorialManager.NotifyCastAttempt();
        }

        string spellToCast = "";
        foreach (int r in spellInProgress)
        {
            int rune = r == 23 ? 24 : r;
            spellToCast += (char)('A' + rune);
        }

        bool wasASpell = false;
        for (int i = 0; i < spells.Count; ++i)
        {
            if (spells[i].runes != spellToCast)
                continue;

            if (mousePrimedSpellIndex >= 0 && spells[i].runes != spells[mousePrimedSpellIndex].runes)
            {
                ClearMousePrimedSpellIfAny();
            }

            wasASpell = true;
            castASpellWithTheseRunes = true;

            if (repeat && ((PlayerData.sData.charLevel + 1) / 2 < spells[i].circle
                           || PlayerData.sData.mana < spells[i].cost) && !Cheats.sCheats.castWithoutMana)
            {
                // a held key: not at all (see the parameter)
            }
            else if (timeBeforeCanCastAgain > 0.0f || (spells[i].runes == "OPW" && RoamingSightFading))
            {
                // Roaming Sight cast again while the eye fades out is refused the same way, as its view is still
                // being put away: it spent the mana and did nothing (fix 515).
                // Too soon after the last cast the original prints nothing, it only plays a
                // sound (UW.EXE 0x78e2e). Here that sound is lost under the cast sound of the
                // spell just cast, so the refusal gets a line of its own, which the original's
                // strings do not have: its message sound is what makes it heard. The wait is
                // tested before the circle and the mana, as the original's gate, UW.EXE
                // 0x78dd9 (try_cast, RUNES.C), tests it before anything else.
                Messages.Add("You are not ready to cast that spell yet.");
                PlayRefusalSound();
            }
            else if ((PlayerData.sData.charLevel + 1) / 2 < spells[i].circle && !Cheats.sCheats.castWithoutMana)
            {
                // The original plays its refusal sound before each of messages 210 to 213,
                // the circle and the mana included: UW.EXE 0x78ea5 (fail_spell, RUNES.C).
                Messages.Add(1, 210);
                PlayRefusalSound();
            }
            else if (PlayerData.sData.mana < spells[i].cost && !Cheats.sCheats.castWithoutMana)
            {
                Messages.Add(1, 211);
                PlayRefusalSound();
            }
            else
            {
                // The original rolls Casting with five added to it against twice the circle, not
                // against the mana cost, which is three times the circle. The margin differs by
                // 5 + circle: six points at the first circle, thirteen at the eighth. UW.EXE
                // 0x78ec8, read from its prologue to the lret; the roll is at 0x78f4d and calls
                // GetResult, which is 0x30f9:0x000c, file 0x3419c. The circle is SSpell.circle, the
                // original's for every spell but Curse.
                int casting = Skills.GetSkill(ESkill.Casting) + 5;
                if (Cheats.sCheats.boostCasting)
                {
                    casting += 20;
                }
                Skills.ESkillTestResult result = Skills.GetResult(casting, 2 * spells[i].circle);
                switch (result)
                {
                case Skills.ESkillTestResult.CriticalFailure:
                    wentOff = true;
                    // "The spell backfires." In the original a backfire is still a cast: it goes on
                    // to the wait before the next cast and to the full mana (UW.EXE 0x78f67, then
                    // 0x78fad and 0x78fd2), and casts effect 9 on the caster with circle / 2 as
                    // its power (0x78f71). Effect 9 is circle / 2 d8 off the hit points (0x34813).
                    // Only a plain failure skips all of this (0x78f5e).
                    Messages.Add(1, 214);
                    if (IsMagicForbiddenAt(PlayerObject.Player.transform.position))
                    {
                        // the backfire is a spell too, and the place refuses it like any other
                        RefuseCastHere(i, true);
                        break;
                    }
                    PayMana(spells[i].cost);
                    timeBeforeCanCastAgain = (float)spells[i].circle / PlayerData.sData.charLevel;
                    PlayerObject.Player.DamageFromBackfire(spells[i].circle / 2);
                    PlayCastSound(i);
                    break;
                case Skills.ESkillTestResult.Failure:
                    // "The incantation failed." The original prints 210 + its outcome code
                    // (UW.EXE 0x78ea5), and 212 is the failed roll; 213, "Casting was not
                    // successful.", is a spell that went off and did nothing.
                    Messages.Add(1, 212);
                    PlayRefusalSound();
                    break;
                case Skills.ESkillTestResult.Success:
                    wentOff = true;
                    // runes that worked go on the spell list, whatever happens to the spell next
                    AddToSpellList(i);
                    if (IsMagicForbiddenAt(PlayerObject.Player.transform.position))
                    {
                        RefuseCastHere(i, false);
                        break;
                    }

                    if (TryBeginMousePrimedSpellAfterRuneSuccess(i, false) || MissileHasNoRoom(i, null))
                    {
                        break;
                    }

                    PayMana(spells[i].cost);
                    manaBubbleTime = 2.0f;
                    timeBeforeCanCastAgain = (float)spells[i].circle / PlayerData.sData.charLevel;
                    TryCast(i);
                    castSpells[i] = true;
                    break;
                case Skills.ESkillTestResult.CriticalSuccess:
                    wentOff = true;
                    AddToSpellList(i);
                    if (IsMagicForbiddenAt(PlayerObject.Player.transform.position))
                    {
                        RefuseCastHere(i, false);
                        break;
                    }

                    if (TryBeginMousePrimedSpellAfterRuneSuccess(i, true) || MissileHasNoRoom(i, null))
                    {
                        break;
                    }

                    // A critical success costs what any success costs. The original cannot
                    // charge less for one: it overwrites the roll's result with the spell's
                    // power before it comes to the mana, so by then nothing can tell the two
                    // apart, and it takes three per circle either way (UW.EXE 0x78f99 then
                    // 0x78fd2). The power is the same for both too, at 0x78f83 - a critical
                    // success in the original buys nothing at all - so what is left here is
                    // the longer bubble, which is only feedback.
                    PayMana(spells[i].cost);
                    manaBubbleTime = 3.0f;
                    timeBeforeCanCastAgain = (float)spells[i].circle / PlayerData.sData.charLevel;
                    TryCast(i);
                    castSpells[i] = true;
                    break;
                }

                // A successful cast closes the panel; a failed one leaves it up so the runes can
                // be tried again without reopening it.
                //
                // This matters most for the seven spells that wait for a mouse aim - Magic Arrow,
                // Lightning, Fireball, Acid, Open, Strengthen Door and Name Enchantment. Aiming
                // one is a click on the point you want, with the pointer free, and the panel
                // covers the left of the screen and swallows any click over it through
                // GuiInput.BlocksPointer, so anything behind it could not be targeted at all.
                // Closing the panel does not release the pointer - a primed spell keeps it free
                // on its own, see GameplayCursorPolicy - it just uncovers the screen.
                //
                // Safe to do while a spell is primed: PlayerPanelState.SetPanel does not touch
                // mousePrimedSpellIndex, so the aim survives the panel going away.
                if (result >= Skills.ESkillTestResult.Success)
                {
                    HidePanel();

                    // On the pad Name Enchantment waits with the pack open, where the select button picks
                    // the item to name; the attack trigger names what the crosshair is on (mod 800).
                    if (PadPrimedSpellTakesAnItem && PlayerPanelState.ArePanelsAvailable)
                    {
                        StatsPanel.sStatsPanel?.Hide();
                        // the cast button is still down: in the pack it would be a held Throw
                        Inventory.sInv?.IgnorePadButtonsHeldNow();
                        PlayerPanelState.SetPanel(EPlayerPanel.Inventory);
                    }
                }
            }
            break;
        }

        if (!wasASpell && !repeat)
            Messages.Add("Not a spell.");

        return wentOff;
    }

    /// <summary>
    /// Levitate and Fly end with Slow Fall, as in the original, where an effect with either runs
    /// out into one more tick of Slow Fall (UW.EXE 0x2ab8c, dispel_spell, PLAYTIME.C, at
    /// 0x2aba0-0x2abf8): a life of 1, which the next world tick ends. One that runs out does so at a
    /// tick, so its tail is a whole tick; one the player dispels has what is left until the next tick,
    /// which falls anywhere in it.
    /// </summary>
    private static float SlowFallTailSeconds(bool dispelled)
    {
        return dispelled ? Random.Range(0.0f, PlayerObject.WorldTickSeconds) : PlayerObject.WorldTickSeconds;
    }

    /// <summary>A spell that runs out, or that the player dispels: Levitate and Fly become Slow Fall in
    /// the same place, the rest go.</summary>
    private void EndSpell(int _index, bool dispelled = false)
    {
        ESpell spell = (ESpell)activeSpells[_index].spell;
        if (spell != ESpell.Levitate && spell != ESpell.Fly)
        {
            RemoveSpell(_index);
            return;
        }

        // a Slow Fall already running is kept if it lasts longer, so it is never there twice
        float tail = SlowFallTailSeconds(dispelled);
        for (int j = 0; j < activeSpells.Count; ++j)
        {
            if ((ESpell)activeSpells[j].spell == ESpell.SlowFall && activeSpells[j].time >= tail)
            {
                RemoveSpell(_index);
                return;
            }
        }
        for (int j = activeSpells.Count - 1; j >= 0; --j)
        {
            if ((ESpell)activeSpells[j].spell == ESpell.SlowFall)
            {
                RemoveSpell(j);
                if (j < _index)
                {
                    --_index;
                }
            }
        }

        activeSpells[_index].spell = (int)ESpell.SlowFall;
        activeSpells[_index].time = activeSpells[_index].fullTime = tail;
    }

    /// <summary>
    /// The player ends an active spell, as a left click on its symbol does in the original (manual,
    /// page 27): a click on its icon with a panel open, or A on it in the magic panel on the gamepad.
    /// </summary>
    /// <summary>
    /// The names the original prints for its active spells, block 6 from 384 (UW.EXE 0x78d09 (try_clear,
    /// RUNES.C), through 0x7e23e (parse_aspells, PLAYDATA.C)). Time Warp, the original's Speed, is "Haste" there,
    /// string 397 (class 11, minor 2, UW.EXE 0x359e5 (xt_spells, SPELLS.C)), and is left out for its own name.
    /// </summary>
    private static readonly Dictionary<ESpell, int> ActiveSpellStrings = new()
    {
        { ESpell.Leap, 384 }, { ESpell.SlowFall, 385 }, { ESpell.Levitate, 386 }, { ESpell.WaterWalk, 387 },
        { ESpell.Fly, 388 }, { ESpell.Curse, 389 }, { ESpell.Stealth, 390 }, { ESpell.Conceal, 391 },
        { ESpell.Invisibility, 392 }, { ESpell.MissileProtection, 393 }, { ESpell.Flameproof, 394 },
        { ESpell.FreezeTime, 395 }, { ESpell.RoamingSight, 396 }, { ESpell.Telekinesis, 398 },
        { ESpell.ResistBlows, 399 }, { ESpell.ThickSkin, 400 }, { ESpell.Light, 401 }, { ESpell.IronFlesh, 402 },
        { ESpell.NightVision, 403 }, { ESpell.Daylight, 404 },
    };

    /// <summary>
    /// An active spell's name as a click on its icon prints it; one the original has no active spell for, Poison Resistance,
    /// and Time Warp, renamed (TimeWarpName), by its own name.
    /// </summary>
    private static string ActiveSpellName(int spell)
    {
        return ActiveSpellStrings.TryGetValue((ESpell)spell, out int index)
            ? StringLoader.GetString(6, index)
            : spells[spell].name;
    }

    private void DispelSpell(int _index)
    {
        EndSpell(_index, dispelled: true);
        Utils.PlayClip2d(clearSpell);
    }

    private void RemoveSpell(int _index)
    {
        int spell = activeSpells[_index].spell;
        activeSpells.RemoveAt(_index);
        EquipmentRebuilt();

        switch ((ESpell)spell)
        {
        case ESpell.NightVision:
            if (!IsSpellActive(ESpell.NightVision)) // make sure no other night vision spells active
            {
                PostProcessVolume vol = PlayerObject.Player.GetComponentInChildren<PostProcessVolume>();
                if (vol != null)
                {
                    if (vol.profile.TryGetSettings(out ColorGrading colorGrading))
                    {
                        colorGrading.enabled.Override(false);
                    }
                }
            }
            break;
        }
    }

    /// <summary>
    /// Casting Night Vision puts out the player's lights: the light sources he holds or is trying in the
    /// inventory, and the Light and Daylight spells running, so the spell is a way to go dark and be
    /// seen less (PlayerObject.Visibility). A light worn as an enchantment stays. Ours, the user's choice
    /// of 11 October 2026; the original leaves the lights alone.
    /// </summary>
    private void PutOutLightsForNightVision()
    {
        bool putOut = false;
        for (int j = activeSpells.Count - 1; j >= 0; --j)
        {
            if ((ESpell)activeSpells[j].spell is ESpell.Light or ESpell.Daylight)
            {
                RemoveSpell(j);
                putOut = true;
            }
        }

        if (Inventory.sInv != null)
        {
            foreach (EInvSlot slot in LightSource.WornSlots)
            {
                if (Inventory.sInv.invSlotContents[(int)slot] is LightSource light && light.IsLit())
                {
                    light.SetLit(false);
                    putOut = true;
                }
            }

        }

        if (putOut)
        {
            Messages.Add("Your lights go out.");
        }
    }

    /// <summary>
    /// Casts spell i at once. The runes' wait is started by the rune cast that calls this, not here: a
    /// potion, scroll, wand, food or trap has the items' wait or none (BeginItemSpell()).
    /// </summary>
    public bool TryCast(int i, bool anonymous = false)
    {
        // duration spell? Decided by the duration, not the icon: Curse has an icon, the one worn
        // Cursed items show, and was taken for a spell that lasts nothing, so its effect never ran.
        if (spells[i].duration > 0)
        {
            // the original's ticks for its class; Poison Resistance, which the original has not, keeps the
            // remake's seconds and their spread
            float time = spells[i].length != ESpellLength.None
                ? SSpell.SecondsOfTicks(SSpell.RollTicks(spells[i].length))
                : Random.Range(0.8f, 1.1f) * spells[i].duration;

            // The same spell cast again replaces the one running, however many there are, and keeps
            // the longer of the two times with its bar back at full. It goes to the top, so the list
            // stays in the order of casting. The original adds a second copy (UW.EXE 0x2b109, no
            // check for one there), which only takes up a slot here.
            SActiveSpell running = activeSpells.Find(a => a.spell == i);
            if (running != null)
            {
                running.time = running.fullTime = Mathf.Max(running.time, time);
                activeSpells.Remove(running);
                activeSpells.Add(running);
                EquipmentRebuilt();
                PlayCastSound(i);
                if (i == (int)ESpell.NightVision)
                {
                    PutOutLightsForNightVision();
                }
                return true;
            }

            if (activeSpells.Count == 3)
            {
                // remove one. use some heuristics to determine which
                // first, if there's already a similar spell, replace it
                for (int j = 0; j < activeSpells.Count; ++j)
                {
                    // check for similar but weaker
                    for (int k = 0; k < similarSpells.Length; ++k)
                    {
                        for (int l = 0; l < similarSpells[k].Length; ++l)
                        {
                            if (spells[i].runes == similarSpells[k][l])
                            {
                                for (int m = l + 1; m < similarSpells[k].Length; ++m)
                                {
                                    if (spells[activeSpells[j].spell].runes == similarSpells[k][m])
                                    {
                                        // found one weaker than the current cast
                                        RemoveSpell(j);
                                        break;
                                    }
                                }
                                break;
                            }
                        }
                    }
                }
            }

            if (activeSpells.Count == 3)
            {
                // lowest circle spell
                int lowestCost = 27;
                int lowestIndex = 0;
                for (int j = 0; j < activeSpells.Count; ++j)
                {
                    if (spells[activeSpells[j].spell].cost < lowestCost)
                    {
                        lowestCost = spells[activeSpells[j].spell].cost;
                        lowestIndex = j;
                    }
                }
                RemoveSpell(lowestIndex);
            }

            SActiveSpell activeSpell = new();
            activeSpell.spell = i;
            activeSpell.time = activeSpell.fullTime = time;
            activeSpells.Add(activeSpell);
            EquipmentRebuilt();
            
            PlayCastSound(i);

            if (spells[activeSpell.spell].runes == "QL") // night vision
            {
                PostProcessVolume vol = PlayerObject.Player.GetComponentInChildren<PostProcessVolume>();
                if (vol != null)
                {
                    if (vol.profile.TryGetSettings(out ColorGrading colorGrading))
                    {
                        colorGrading.enabled.Override(true);
                    }
                }

                PutOutLightsForNightVision();
            }
            else if (spells[activeSpell.spell].runes == "OPW") // roaming sight
            {
                CastRoamingSight();
            }

            return true;
        }

        return Cast(i, anonymous);
    }

    private AudioClip GetCastSoundClip(int _index)
    {
        if (castSpellSound != null && _index >= 0 && _index < castSpellSound.Length && castSpellSound[_index] != null)
        {
            return castSpellSound[_index];
        }

        if (defaultCastSound != null)
        {
            return defaultCastSound;
        }

        return null;
    }

    private void PlayCastSound(int _index)
    {
        AudioClip clip = GetCastSoundClip(_index);
        if (clip != null)
        {
            Utils.PlayClip2d(clip);
        }
    }

    private void PlayCastSound2d(int _index)
    {
        AudioClip clip = GetCastSoundClip(_index);
        if (clip != null)
        {
            Utils.PlayClip2d(clip);
        }
    }

    /// <summary>
    /// Set by a spell on creatures that found none it could touch - none in its area, or only ones that resist or are
    /// immune: its sound then plays an octave down, so the player hears that it went for nothing (the user's choice of 16
    /// and 17 December 2026). Cause Fear, Smite Undead, Paralyze, Ally, Poison, Confusion and Mass Paralyze; not Sheet
    /// Lightning and Flame Wind, whose storm is seen. Cleared at each cast (Cast()).
    /// </summary>
    private bool castStruckNothing;

    /// <summary>The pitch of a spell's sound when it struck nothing: an octave down (the user's choice of 17 December 2026; two were too many).</summary>
    private const float StruckNothingPitch = 0.5f;

    /// <summary>How long that sound lasts against the spell's own: a quarter more, not the twice a slowed clip would.</summary>
    private const float StruckNothingLength = 1.25f;

    private readonly Dictionary<AudioClip, AudioClip> struckNothingSounds = new();

    /// <summary>
    /// A spell's sound an octave down and a quarter longer, made once from the clip by grains: each window of the
    /// output reads the clip at half speed from the place the output has reached, scaled to the new length, and the
    /// windows overlap by half with a Hann window. Null when the clip's samples cannot be read (the clip is then played
    /// slowed, StruckNothingPitch alone).
    /// </summary>
    private AudioClip StruckNothingSound(AudioClip clip)
    {
        if (struckNothingSounds.TryGetValue(clip, out AudioClip made))
        {
            return made;
        }

        made = null;
        if (clip.loadState != AudioDataLoadState.Loaded)
        {
            clip.LoadAudioData();
        }

        int channels = clip.channels;
        int frames = clip.samples;
        float[] source = new float[frames * channels];
        if (clip.loadState == AudioDataLoadState.Loaded && frames > 0 && clip.GetData(source, 0))
        {
            int grain = Mathf.Max(64, Mathf.RoundToInt(0.06f * clip.frequency));
            int hop = grain / 2;
            int outFrames = Mathf.RoundToInt(frames * StruckNothingLength);
            float[] output = new float[outFrames * channels];
            for (int start = -hop; start < outFrames; start += hop)
            {
                float from = Mathf.Max(0, start) / StruckNothingLength;
                for (int n = 0; n < grain; ++n)
                {
                    int o = start + n;
                    if (o < 0 || o >= outFrames)
                    {
                        continue;
                    }

                    float w = 0.5f - 0.5f * Mathf.Cos(2.0f * Mathf.PI * n / grain);
                    float at = from + n * StruckNothingPitch;
                    int i0 = (int)at;
                    if (i0 + 1 >= frames)
                    {
                        continue;
                    }

                    float f = at - i0;
                    for (int c = 0; c < channels; ++c)
                    {
                        float a = source[i0 * channels + c];
                        float b = source[(i0 + 1) * channels + c];
                        output[o * channels + c] += w * (a + f * (b - a));
                    }
                }
            }

            made = AudioClip.Create(clip.name + "_struckNothing", outFrames, channels, clip.frequency, false);
            made.SetData(output, 0);
        }

        struckNothingSounds[clip] = made;
        return made;
    }

    /// <summary>Seconds a spell's own messages wait, so that they follow the casting line.</summary>
    const float SpellMessageDelay = 0.1f;

    bool Cast(int _index, bool anonymous, Vector3? mouseWorldAimDirOpt = null, UUObject nameEnchantInventoryItem = null)
    {
        bool success = true;
        castStruckNothing = false;

        // A spell may print its own messages, and they belong after the casting line printed
        // below: they come out a moment later instead of first.
        if (!anonymous)
        {
            Messages.BeginDelay(SpellMessageDelay);
        }

        switch (spells[_index].runes)
        {
        case "IBM":
            CastLesserHeal();
            break;
        case "IM":
            CastHeal();
            break;
        case "VIM":
            CastGreaterHeal();
            break;
        case "IMY":
            CastCreateFood();
            break;
        case "OJ":
            success = CastProjectile(EObjectType.MagicMissile, mouseWorldAimDirOpt);
            break;
        case "OG":
            success = CastProjectile(EObjectType.LightningBolt, mouseWorldAimDirOpt);
            break;
        case "PF":
            success = CastProjectile(EObjectType.Fireball, mouseWorldAimDirOpt);
            break;
        case "ZZZ":
            success = CastProjectile(EObjectType.Acid, mouseWorldAimDirOpt);
            break;
        case "QC":
            CastCreateFear();
            break;
        case "WM":
            CastDetectMonster();
            break;
        case "AN":
            CastCurePoison();
            break;
        case "IJ":
            success = CastRuneOfWarding();
            break;
        case "VPY":
            CastTremor();
            break;
        case "OAQ":
            CastReveal();
            break;
        case "OWY":
            success = CastNameEnchantment(mouseWorldAimDirOpt, nameEnchantInventoryItem);
            break;
        case "SJ":
            CastStrengthenDoor(mouseWorldAimDirOpt);
            break;
        case "AJ":
            CastRemoveTrap(mouseWorldAimDirOpt);
            break;
        case "VRP":
            CastGateTravel();
            break;
        case "NM":
            success = CastPoison(mouseWorldAimDirOpt);
            break;
        case "ZMP":
            CastMassParalyze();
            break;
        case "ZLT":
            success = CastLocalTeleport();
            break;
        case "EY":
            CastOpen(mouseWorldAimDirOpt);
            break;
        case "ACM":
            CastSmiteUndead();
            break;
        case "AEP":
            CastParalyze();
            break;
        case "VKC":
            CastArmageddon();
            break;
        case "IMR":
            CastAlly();
            break;
        case "VAW":
            CastConfusion();
            break;
        case "KM":
            CastSummonMonster();
            break;
        case "VOG":
            CastSheetLightning();
            break;
        case "FH":
            CastFlameWind();
            break;
        }

        Messages.EndDelay();

        if (success)
        {
            if (!anonymous)
            {
                Messages.Add($"Casting {spells[_index].name}.");
            }

            if (castStruckNothing)
            {
                AudioClip clip = GetCastSoundClip(_index);
                if (clip != null)
                {
                    AudioClip low = StruckNothingSound(clip);
                    if (low != null)
                    {
                        Utils.PlayClip2dAtPitch(low, 1.0f);
                    }
                    else
                    {
                        Utils.PlayClip2dAtPitch(clip, StruckNothingPitch);
                    }
                }
            }
            else if (nameEnchantInventoryItem != null)
            {
                PlayCastSound2d(_index);
            }
            else
            {
                PlayCastSound(_index);
            }
        }

        return success;
    }

    /// <summary>
    /// Lesser Heal, from the runes, a potion, a scroll or the ale: 2d8 hit points, as the original rolls its heal
    /// spells (UW.EXE 0x347cc, healing, SPELLS.C: the minor's number of d8, capped at the maximum). It was a
    /// quarter of Vitality, Kweepa's scale of 2/8, 5/8 and 8/8 against the costs 6, 12 and 18; the original's
    /// dice by the user's choice of 14 December 2026, with no option (fix 560).
    /// </summary>
    void CastLesserHeal()
    {
        PlayerObject.Player.RestoreHealth(Utils.DiceRoll(8, 2));
    }

    /// <summary>Heal: 4d8 hit points, as Lesser Heal (fix 560); it was five eighths of Vitality.</summary>
    void CastHeal()
    {
        PlayerObject.Player.RestoreHealth(Utils.DiceRoll(8, 4));
    }

    /// <summary>
    /// What a Mana Boost (n 3) or a Restore Mana (n 9) gives: (n + 0..3) sixteenths of the maximum, and one point,
    /// as UW.EXE 0x34656 (restore_mana, SPELLS.C) rolls it - 3/16 to 6/16 and 9/16 to 12/16 (fix 566). They gave
    /// half the maximum and all of it, Kweepa's *the original is too random here*; the original's roll by the
    /// user's choice of 14 December 2026, with no option.
    /// </summary>
    public static int ManaPotionGain(int n)
    {
        return (PlayerData.sData.maxMana * (n + Random.Range(0, 4)) >> 4) + 1;
    }

    void CastGreaterHeal()
    {
        // restore all health
        PlayerObject.Player.RestoreHealth(PlayerData.sData.vitality);
    }

    void CastCurePoison()
    {
        PlayerData.sData.poison = 0;
    }

    /// <summary>
    /// Create Food: one of the seven foods, as fresh as it goes, on the floor 9/8 of a tile ahead (CreationSpot()), as
    /// UW.EXE 0x351e5 (creat_spell, SPELLS.C) makes it: 176 + rand() % 7, quality 63. With no room there, *There is no
    /// room to create that.* (block 1, 277), the mana spent (fix 765). It went up to 4 m ahead, short of a wall, and
    /// never failed.
    /// </summary>
    void CastCreateFood()
    {
        if (!CreationSpot(CreateFoodEighths, FoodRoomRadius, FoodRoomRadius + 0.05f, out Vector3 spot))
        {
            castStruckNothing = true;
            Messages.Add(1, NoRoomToCreate);
            return;
        }

        EObjectType foodToSpawn =
            (EObjectType)Random.Range((int)EObjectType.PieceOfMeat, (int)EObjectType.Fish + 1);
        UUObject obj = LevelLoader.CreateObjectOfType(foodToSpawn);
        obj.transform.position = spot;
        obj.quality = 63; // as fresh as it goes: the original writes the top of the scale, 0x351e5
        obj.PostLoadInitialize(); // Initialize name properties so food has proper inspect name
        LevelLoader.AddToWorld(obj);

        ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, spot);
    }

    /// <summary>*There is no room to create that.* (block 1), when Create Food or Summon Monster find no room (UW.EXE 0x351e5).</summary>
    private const int NoRoomToCreate = 277;

    /// <summary>How far ahead Create Food and Summon Monster make what they make, in eighths of a tile (UW.EXE 0x351e5).</summary>
    private const int CreateFoodEighths = 9;
    private const int SummonMonsterEighths = 12;

    /// <summary>The room a piece of food needs, and a summoned creature's body, as the mages' summoning takes it (Mage).</summary>
    private const float FoodRoomRadius = 0.2f;
    private const float CreatureRoomRadius = 0.5f;

    /// <summary>
    /// Where Create Food and Summon Monster put what they make, as UW.EXE 0x351e5 (creat_spell, SPELLS.C) finds it:
    /// <paramref name="eighths"/> of a tile along the caster's heading turned by up to 13/256 of a turn either way,
    /// on the floor there. False when there is no room, as UW.EXE 0x29498 (can_place, COLLIDE.C) answers for the spot
    /// alone: a tile of rock, a wall within the body's reach of it, or a creature or the player in it. Nothing between
    /// the caster and the spot is looked at, as there; a test of the line made both spells fail often near walls (the
    /// user's test kkkk., 18 December 2026).
    /// </summary>
    private static bool CreationSpot(int eighths, float radius, float lift, out Vector3 spot)
    {
        Transform player = PlayerObject.Player.transform;
        PlayerObject.Player.GetBody(out float feet, out _);
        Vector3 heading = Quaternion.AngleAxis((Random.Range(0, 27) - 13) * 360.0f / 256.0f, Vector3.up) * player.forward;
        heading.y = 0.0f;
        heading.Normalize();
        spot = new Vector3(player.position.x, feet, player.position.z) + heading * (eighths * Tile.xzScale / 8.0f);

        Tile tile = LevelLoader.GetTile(spot);
        if (tile == null || tile.type == 0)
        {
            return false;
        }

        Vector3 above = new Vector3(spot.x, Mathf.Max(feet, tile.floorHeight * Tile.yScale) + 2.0f, spot.z);
        // a little above the floor, by what is made: food a body's width, or its collider would start in the floor and it
        // fall through (test ad., 18 December 2026: cheese fallen out of the world); a creature stands on its feet
        spot = (Physics.Raycast(above, Vector3.down, out RaycastHit floor, 6.0f, LayerMasks.EnvironmentOnly,
                QueryTriggerInteraction.Ignore)
            ? floor.point
            : new Vector3(spot.x, tile.floorHeight * Tile.yScale, spot.z)) + lift * Vector3.up;

        int mask = LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Characters"))
            | (1 << LayerMask.NameToLayer("Player"));
        Vector3 floorPoint = spot - lift * Vector3.up;
        return !Physics.CheckSphere(floorPoint + (radius + 0.15f) * Vector3.up, radius, mask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>The missile a spell launches, or 0 for a spell that launches none.</summary>
    private static EObjectType GetSpellMissile(string runes)
    {
        return runes switch
        {
            "OJ" => EObjectType.MagicMissile,
            "OG" => EObjectType.LightningBolt,
            "PF" => EObjectType.Fireball,
            "ZZZ" => EObjectType.Acid,
            _ => 0,
        };
    }

    /// <summary>
    /// Whether spell i is a missile with no room to leave the player (Projectile.HasRoomToLaunch()).
    /// The original then says so and takes no mana (UW.EXE 0x3488e), so this is asked before the
    /// mana is paid.
    /// </summary>
    private bool MissileHasNoRoom(int i, Vector3? aimDirFromCameraOpt)
    {
        EObjectType missile = GetSpellMissile(spells[i].runes);
        if (missile == 0)
        {
            return false;
        }

        GetMissileLaunch(aimDirFromCameraOpt, out Vector3 start, out Vector3 dir);
        if (Projectile.HasRoomToLaunch(missile, PlayerObject.Player.gameObject,
                PlayerObject.Player.cachedCharacterController.radius, start, dir))
        {
            return false;
        }

        // "There is not enough room to release that spell."
        Messages.Add(1, 255);
        return true;
    }

    /// <summary>
    /// Launches a missile spell, unless it has no room to leave the player: then it says so and
    /// returns false (UW.EXE 0x3488e), and a wand keeps its charge.
    /// </summary>
    bool CastProjectile(EObjectType type, Vector3? aimDirFromCameraOpt = null)
    {
        GetMissileLaunch(aimDirFromCameraOpt, out Vector3 start, out Vector3 dir);
        if (!Projectile.HasRoomToLaunch(type, PlayerObject.Player.gameObject,
                PlayerObject.Player.cachedCharacterController.radius, start, dir))
        {
            // "There is not enough room to release that spell."
            Messages.Add(1, 255);
            return false;
        }

        LaunchSpellMissile(type, start, dir, PlayerObject.Player.gameObject);
        return true;
    }

    /// <summary>
    /// A spell's missile leaves <paramref name="start"/> along <paramref name="dir"/>: the player's, or a spell trap's
    /// with no owner (Trap.CastTrapSpell()).
    /// </summary>
    public static void LaunchSpellMissile(EObjectType type, Vector3 start, Vector3 dir, GameObject owner)
    {
        Projectile proj = LevelLoader.CreateObjectOfType(type) as Projectile;
        if (proj != null)
        {
            // Initialize name properties so projectile has proper name
            proj.PostLoadInitialize();
            proj.projectileOwner = owner;
            proj.gameObject.transform.SetPositionAndRotation(start, Quaternion.LookRotation(dir, Vector3.up));
            LevelLoader.AddToWorld(proj);
            Rigidbody rb = proj.gameObject.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // set velocity
                rb.linearVelocity = 10.0f * dir;
            }
            proj.doDamage = true;
        }
    }

    /// <summary>Where a missile spell leaves the player from, and which way it goes.</summary>
    private static void GetMissileLaunch(Vector3? aimDirFromCameraOpt, out Vector3 start, out Vector3 dir)
    {
        // aim the projectile at whatever is being looked at
        int layerMask = LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Characters"));
        start = PlayerObject.Player.mainCamera.transform.position;
        dir = aimDirFromCameraOpt ?? PlayerObject.Player.mainCamera.transform.forward;
        if (dir.sqrMagnitude < 1e-8f)
        {
            dir = PlayerObject.Player.mainCamera.transform.forward;
        }
        else
        {
            dir.Normalize();
        }

        float maxDistance = 20.0f;
        Vector3 target = start + maxDistance * dir;
        RaycastHit hit;
        if (Physics.Raycast(start, dir, out hit, maxDistance, layerMask))
        {
            target = hit.point;
        }
        start = PlayerObject.Player.transform.position + 0.6f * Vector3.up;
        dir = (target - start).normalized;
    }

    // ---- The areas of the area spells (PR 2 of the spells, fixes 260, 265, 217, 565)
    //
    // The original walks a square of tiles on the map's grid, its centre moved along the caster's heading:
    // 6 x 6 tiles four tiles ahead for its classes 6 and 7, 8 x 8 five ahead for Tremor (UW.EXE 0x35017,
    // gronk_area, and UW.EXE 0x34d67, process_area, SPELLS.C), through walls. Here, by the user's choices of
    // 15 and 16 December 2026, the area is a circle of the same number of tiles, a tile in or out whole by its
    // centre; a creature is in it when its tile is; and every area spell but Tremor and Reveal needs the
    // caster's sight of its target, so walls and closed doors stop it.

    /// <summary>The circle of the 6 x 6 square: 36 tiles, a radius of 3.39 tiles.</summary>
    private static readonly float AreaRadiusTiles = Mathf.Sqrt(36.0f / Mathf.PI);

    /// <summary>How far ahead the 6 x 6 square lies: its centre four tiles along the heading (gronk_area's dist).</summary>
    private const float AreaAheadTiles = 4.0f;

    /// <summary>Tremor's circle, of the 8 x 8 square: 64 tiles, a radius of 4.51 tiles, five tiles ahead.</summary>
    private static readonly float TremorRadiusTiles = Mathf.Sqrt(64.0f / Mathf.PI);
    private const float TremorAheadTiles = 5.0f;

    /// <summary>The way the player faces, flat.</summary>
    private static Vector3 FlatForward()
    {
        Vector3 f = PlayerObject.Player.mainCamera.transform.forward;
        f.y = 0.0f;
        if (f.sqrMagnitude < 1e-6f)
        {
            f = PlayerObject.Player.transform.forward;
            f.y = 0.0f;
        }
        return f.normalized;
    }

    /// <summary>The centre of an area this many tiles ahead of the player.</summary>
    private static Vector3 AreaCentreAhead(float tilesAhead)
    {
        return PlayerObject.Player.transform.position + tilesAhead * Tile.xzScale * FlatForward();
    }

    /// <summary>Whether a tile is in the circle: its centre within the radius, so a tile is in or out whole.</summary>
    private static bool TileInCircle(Vector2Int tile, Vector3 centre, float radiusTiles)
    {
        float dx = (tile.x + 0.5f) * Tile.xzScale - centre.x;
        float dz = (tile.y + 0.5f) * Tile.xzScale - centre.z;
        float r = radiusTiles * Tile.xzScale;
        return dx * dx + dz * dz <= r * r;
    }

    /// <summary>Whether the player sees a point: no wall, ceiling or closed door between it and his eye (doors are on the Environment layer).</summary>
    private static bool PlayerSees(Vector3 point)
    {
        Vector3 eye = PlayerObject.Player.mainCamera.transform.position;
        Vector3 to = point - eye;
        float distance = to.magnitude;
        return distance < 0.01f || !Physics.Raycast(eye, to / distance, distance, LayerMasks.EnvironmentAndCeiling);
    }

    /// <summary>
    /// The living creatures of a circle, whose tile is in it, and in the player's sight when <paramref name="needSight"/>.
    /// </summary>
    private List<Critter> CrittersInCircle(Vector3 centre, float radiusTiles, bool needSight)
    {
        List<Critter> found = new();
        int count = Physics.OverlapSphereNonAlloc(centre, (radiusTiles + 1.0f) * Tile.xzScale, detectedColliders,
                     1 << LayerMask.NameToLayer("Characters"));
        for (int i = 0; i < count; i++)
        {
            if (detectedColliders[i] is not CharacterController body)
            {
                continue;
            }

            Critter critter = body.transform.root.GetComponent<Critter>();
            // not a dying creature: a spell sent one from Die to flight, and it died a second time (fix 400)
            if (critter == null || !critter.IsDamageable() || found.Contains(critter)
                || !TileInCircle(Critter.TileOf(critter.transform.position), centre, radiusTiles)
                || (needSight && !PlayerSees(body.bounds.center)))
            {
                continue;
            }
            found.Add(critter);
        }
        return found;
    }

    /// <summary>
    /// The creature a one-creature spell takes: among those of the circle four tiles ahead and in sight, the one
    /// nearest the centre of the view (the user's choice of 16 December 2026). The original takes the first its
    /// walk meets, west to east and south to north (UW.EXE 0x351a0, nail_1area, SPELLS.C), which only the loop's
    /// order decides; the manual speaks of a target and an opponent. Null when there is none.
    /// </summary>
    private Critter CritterInFront(System.Func<Critter, bool> takes = null)
    {
        Transform eye = PlayerObject.Player.mainCamera.transform;
        Critter best = null;
        float bestAngle = float.MaxValue;
        foreach (Critter critter in CrittersInCircle(AreaCentreAhead(AreaAheadTiles), AreaRadiusTiles, needSight: true))
        {
            if (takes != null && !takes(critter))
            {
                continue;
            }
            CharacterController body = critter.GetComponentInChildren<CharacterController>();
            Vector3 centre = body != null ? body.bounds.center : critter.transform.position;
            float angle = Vector3.Angle(eye.forward, centre - eye.position);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                best = critter;
            }
        }
        return best;
    }

    /// <summary>
    /// Up to 3d4 creatures of the circle four tiles ahead, in sight, taken at random, each once: Confusion and Mass
    /// Paralyze (the user's choice of 14 December 2026). The original takes the first 3d4 its walk meets (UW.EXE
    /// 0x3515a, nail_area, SPELLS.C).
    /// </summary>
    private List<Critter> SomeCrittersAhead()
    {
        List<Critter> found = CrittersInCircle(AreaCentreAhead(AreaAheadTiles), AreaRadiusTiles, needSight: true);
        int count = Utils.DiceRoll(4, 3);
        for (int i = found.Count - 1; i > 0; --i)
        {
            int j = Random.Range(0, i + 1);
            Critter swap = found[i];
            found[i] = found[j];
            found[j] = swap;
        }
        if (found.Count > count)
        {
            found.RemoveRange(count, found.Count - count);
        }
        return found;
    }

    /// <summary>
    /// Cause Fear: the creature in front flees, whatever its attitude, unless it resists (UW.EXE 0x34d2f, sp_fear,
    /// SPELLS.C, through hit_critter_goal). It was every upset or hostile creature within three tiles around the player.
    /// </summary>
    void CastCreateFear()
    {
        Critter critter = CritterInFront();
        if (critter != null && !ResistsSpell(critter))
        {
            critter.CreateFear();
            ParticleSpawner.SpawnSpellEffect(critter, ParticleSpawner.FearLights);
        }
        else
        {
            castStruckNothing = true;
        }
    }

    void CastDetectMonster()
    {
        // The spell's roll is the Track skill's with the skill at 45, which no creature can
        // resist: UW.EXE 0x35a28 calls 0x356ee(10, 45). What the creatures are is read with Track,
        // or with Casting if that is higher, so a mage with no Track still learns something from it.
        int reading = Mathf.Max(Skills.GetSkill(ESkill.Track), Skills.GetSkill(ESkill.Casting));
        ReportNearbyCreatures(detectMonsterRadius, 45, reading, onDemand: true);
    }

    /// <summary>How far Detect Monster reaches, in tiles: UW.EXE 0x35a28.</summary>
    public const int detectMonsterRadius = 10;

    /// <summary>
    /// Difficulty of the roll that tells what a creature is, made for each creature sensed.
    /// At 15 the chance is Track / 31: 3% at Track 1, 32% at 10, 65% at 20, 97% at 30.
    /// </summary>
    public const int identifyCreatureDifficulty = 15;

    /// <summary>
    /// Difficulty of the roll that tells a creature is hostile, made for each hostile creature
    /// sensed, whether or not it is named. Much easier than naming it: 35% at Track 1, 65% at 10,
    /// 97% at 20, always from 21.
    /// </summary>
    public const int hostileCreatureDifficulty = 5;

    /// <summary>Seconds before the timed Track report shows the same creature again.</summary>
    public const float creatureReportDelay = 120.0f;

    // Time.time each creature was last part of a report. Every report writes it and only the timed
    // one reads it, so a creature just shown by the timer, the Track key or the spell is not
    // reported again by the timer.
    private readonly Dictionary<Critter, float> lastCreatureReportTime = new Dictionary<Critter, float>();
    private readonly List<Critter> expiredCreatureReports = new List<Critter>();

    // Enough for every creature in the 19 by 19 tiles of Detect Monster, which the 32 entries of
    // cachedColliders are not.
    private readonly Collider[] detectedColliders = new Collider[128];

    // The kinds of creature named in a report, by plural name, in the order they were named.
    private readonly List<string> namedKindOrder = new List<string>();

    /// <summary>
    /// Reports the creatures around the player in one line: how many were sensed, whether any is
    /// known to be hostile, every direction they are in, and then what kinds of creature the Track
    /// skill could tell.
    /// </summary>
    /// <param name="radius">
    /// How far to look, in tiles. The area is a square: a creature counts when its tile is less
    /// than this many tiles from the player's on both axes, at any height and through any wall.
    /// </param>
    /// <param name="skill">
    /// The skill each creature is rolled against, one roll each, at a difficulty of 15 minus the
    /// creature's own detection byte (critterStats 0x1d, low nibble): a high byte is easy to sense.
    /// The spell passes 45, which always succeeds; the Track skill passes its value.
    /// </param>
    /// <param name="reading">
    /// The skill that tells what the creatures sensed are and whether they are hostile.
    /// </param>
    /// <param name="onDemand">
    /// True for the spell and for the Track key: "You detect no monster activity" when nothing is
    /// found, and every creature counts. The timed report says nothing then, and leaves out the
    /// creatures any report showed in the last creatureReportDelay seconds, so a room of creatures
    /// that stay put is not announced every few seconds.
    /// </param>
    /// <remarks>
    /// Which creatures are sensed is the original's Detect Monster (UW.EXE 0x356ee): the square
    /// area, the roll per creature, and every creature counting, friendly or not. The original's
    /// own Track use, the F9 key (UW.EXE 0x7ebb6 to 0x812e0 and 0x81270), calls that function with
    /// radius 8 and the player's Track.
    ///
    /// The report is ours. The original names the direction with the most creatures, banded one,
    /// two to four, five or more (0x3569d), and a second direction if another has more than three.
    /// Here the band is taken from all the creatures sensed and every direction is named, with the
    /// same strings: block 1, 59 to 61, and the directions 36 to 43; StringLoader shortens 61 to
    /// "You detect many creatures ". Then each creature sensed has two rolls of its own, one
    /// independent of the other: if it is hostile, one against hostileCreatureDifficulty, and a
    /// single success makes the line say "hostile creatures"; and one against
    /// identifyCreatureDifficulty, which names its kind. Both use reading: the roll finds the
    /// creatures, the reading skill reads them. The names are from block 4: the singular with its
    /// article when one creature was sensed, else the plurals. Hostile means the Hostile attitude
    /// only: an upset creature is not attacking.
    /// </remarks>
    public void ReportNearbyCreatures(int radius, int skill, int reading, bool onDemand)
    {
        PruneCreatureReports();

        int[] critters = { 0, 0, 0, 0, 0, 0, 0, 0 };
        int total = 0;
        bool hostileSensed = false;
        namedKindOrder.Clear();
        string namedSingle = null;

        Vector3 playerPosition = PlayerObject.Player.transform.position;
        int playerTileX = Mathf.FloorToInt(playerPosition.x / Tile.xzScale);
        int playerTileZ = Mathf.FloorToInt(playerPosition.z / Tile.xzScale);

        Vector3 halfExtents = new Vector3(radius * Tile.xzScale, 1000.0f, radius * Tile.xzScale);
        int count = Physics.OverlapBoxNonAlloc(playerPosition, halfExtents, detectedColliders, Quaternion.identity,
                     1 << LayerMask.NameToLayer("Characters"));
        for (int i = 0; i < count; i++)
        {
            Collider col = detectedColliders[i];
            if (col is not CharacterController)
            {
                continue;
            }

            Critter critter = col.transform.root.gameObject.GetComponent<Critter>();
            if (critter == null || critter.state is Critter.EState.Die or Critter.EState.Dead or Critter.EState.Cleanup)
            {
                continue;
            }

            if (!onDemand && lastCreatureReportTime.ContainsKey(critter))
            {
                continue;
            }

            Vector3 critterPosition = critter.transform.position;
            if (Mathf.Abs(Mathf.FloorToInt(critterPosition.x / Tile.xzScale) - playerTileX) >= radius
                || Mathf.Abs(Mathf.FloorToInt(critterPosition.z / Tile.xzScale) - playerTileZ) >= radius)
            {
                continue;
            }

            int detection = DataLoader.sDataLoader.objectsData.critterStats[(int)critter.type & 63].unk1d & 0xf;
            if (Skills.GetResult(skill, 15 - detection) < Skills.ESkillTestResult.Success)
            {
                continue;
            }

            Vector3 offset = critterPosition - playerPosition;
            // Zero out Y component to ensure horizontal-only direction calculation
            offset.y = 0.0f;
            // Skip if critter is at exact same horizontal position (directly above/below)
            if (offset.sqrMagnitude <= 0.001f)
            {
                continue;
            }

            ++critters[Utils.OffsetToOctant(offset)];
            ++total;
            lastCreatureReportTime[critter] = Time.time;

            // Whether it is hostile, then what it is: two rolls, neither depending on the other.
            if (critter.attitude == Critter.EAttitude.Hostile
                && Skills.GetResult(reading, hostileCreatureDifficulty) >= Skills.ESkillTestResult.Success)
            {
                hostileSensed = true;
            }

            if (!string.IsNullOrEmpty(critter.pluralName)
                && Skills.GetResult(reading, identifyCreatureDifficulty) >= Skills.ESkillTestResult.Success
                && !namedKindOrder.Contains(critter.pluralName))
            {
                namedKindOrder.Add(critter.pluralName);
                namedSingle = critter.singularArticle + critter.singularName;
            }
        }

        if (total == 0)
        {
            if (onDemand)
            {
                Messages.Add(1, 62);
            }
            return;
        }

        // "You detect a few hostile creatures to the North, to the East and to the Southwest."
        // Each direction is the whole string from the data.
        // "hostile" goes in before "creature" when any creature was told hostile.
        int index = 59 + (total > 1 ? 1 : 0) + (total > 4 ? 1 : 0);
        List<string> directions = new List<string>();
        for (int i = 0; i < 8; ++i)
        {
            if (critters[i] > 0)
            {
                directions.Add(StringLoader.GetString(1, 36 + i));
            }
        }
        string detected = StringLoader.GetString(1, index);
        if (hostileSensed)
        {
            detected = detected.Replace(" creature", " hostile creature");
        }
        string message = detected + JoinList(directions) + ".";

        // "Probably a goblin." for one creature, "Possibly goblins and mongbats." for more. Each kind
        // named is there, but the others sensed may not be of those kinds.
        if (namedKindOrder.Count > 0)
        {
            message += total == 1
                ? " Probably " + namedSingle + "."
                : " Possibly " + JoinList(namedKindOrder) + ".";
        }

        Messages.Add(message);
    }

    // "A", "A and B", "A, B and C".
    private static string JoinList(List<string> items)
    {
        if (items.Count == 1)
        {
            return items[0];
        }
        return string.Join(", ", items.GetRange(0, items.Count - 1)) + " and " + items[items.Count - 1];
    }

    // Forgets the creatures reported long enough ago, and the ones that no longer exist.
    private void PruneCreatureReports()
    {
        expiredCreatureReports.Clear();
        foreach (KeyValuePair<Critter, float> entry in lastCreatureReportTime)
        {
            if (entry.Key == null || Time.time - entry.Value >= creatureReportDelay)
            {
                expiredCreatureReports.Add(entry.Key);
            }
        }
        foreach (Critter critter in expiredCreatureReports)
        {
            lastCreatureReportTime.Remove(critter);
        }
    }

    /// <summary>
    /// The nearest a Rune of Warding is placed in front of the player, in metres. With a wall closer
    /// than that plus a metre, there is no room for it.
    /// </summary>
    private const float MinRuneDistance = 1.0f;

    /// <returns>False when there is no room for the rune, so that the cast does not sound like a success.</returns>
    bool CastRuneOfWarding()
    {
        // find a spot in front of the player to place the rune: 2 m ahead, or a metre short of a
        // wall closer than 3 m
        int environmentLayerMask = LayerMasks.EnvironmentAndCeiling;

        Vector3 startPos = PlayerObject.Player.transform.position;
        Vector3 forward = PlayerObject.Player.transform.forward;
        float distance = 2.0f;
        if (Physics.Raycast(startPos, forward, out RaycastHit wallHit, 3.0f, environmentLayerMask))
        {
            distance = wallHit.distance - 1.0f;
        }

        // Ours: the original tests nothing about the spot and drops the rune inside a wall in front
        // of the caster (UW.EXE 0x351e5, 0x84c0a). Here it is not placed, with the message the
        // original gives when it cannot make the rune at all.
        if (distance < MinRuneDistance)
        {
            Messages.Add(1, 277); // no room
            return false;
        }

        UUObject rune = Instantiate(runeOfWarding);
        if (rune == null)
        {
            return false;
        }

        rune.transform.SetPositionAndRotation(startPos + distance * forward, PlayerObject.Player.transform.rotation);
        LevelLoader.AddToWorld(rune);
        Messages.Add(1, 276); // placed
        return true;
    }

    /// <summary>
    /// Tremor, in the circle of 64 tiles five tiles ahead, through walls (the original's 8 x 8 square, UW.EXE 0x359e5
    /// case 9 and tremor_area, SPELLS.C): 8d3 boulders fall on different open tiles of it, as the original drops them;
    /// up to four of the boulders lying there break; every creature there takes 1d8 and flees unless the blow kills it;
    /// the view shakes. The original's boulders hurt nothing (seen under DOSBox by the user, 16 December 2026), and its
    /// spell writes no damage nor fear: the blow, the fear and the broken boulders are the remake's, Kweepa's, kept for
    /// an eighth circle spell, on every creature and with 1d8 by the user's choice of 16 December 2026 (fix 565). They
    /// were 5 points to the hostile creatures within four tiles around the player, and twelve boulders around him.
    /// </summary>
    public void CastTremor()
    {
        Vector3 centre = AreaCentreAhead(TremorAheadTiles);

        // the boulders lying there first, so that the new ones do not break: four at most, at random, so that
        // a boulder may well stand (the user's choice); all of them looked for, so that none is missed (fix 582)
        List<Boulder> boulders = new();
        int boulderLayerMask = LayerMasks.EnvironmentOnly | (1 << LayerMask.NameToLayer("Objects"));
        int found = Physics.OverlapSphereNonAlloc(centre, (TremorRadiusTiles + 1.0f) * Tile.xzScale, detectedColliders,
                     boulderLayerMask);
        for (int i = 0; i < found; ++i)
        {
            Boulder boulder = detectedColliders[i].transform.root.GetComponent<Boulder>();
            if (boulder != null && !boulders.Contains(boulder)
                && TileInCircle(Critter.TileOf(boulder.transform.position), centre, TremorRadiusTiles))
            {
                boulders.Add(boulder);
            }
        }
        for (int broken = 0; broken < 4 && boulders.Count > 0; ++broken)
        {
            int pick = Random.Range(0, boulders.Count);
            boulders[pick].Break();
            boulders.RemoveAt(pick);
        }

        // 8d3 boulders on different open tiles of the circle
        List<Vector2Int> open = new();
        Vector2Int c = Critter.TileOf(centre);
        int reach = Mathf.CeilToInt(TremorRadiusTiles);
        for (int x = c.x - reach; x <= c.x + reach; ++x)
        {
            for (int y = c.y - reach; y <= c.y + reach; ++y)
            {
                Tile t = LevelLoader.GetTile(x, y);
                if (t != null && t.type != 0 && TileInCircle(new Vector2Int(x, y), centre, TremorRadiusTiles))
                {
                    open.Add(new Vector2Int(x, y));
                }
            }
        }
        for (int n = Utils.DiceRoll(3, 8); n > 0 && open.Count > 0; --n)
        {
            int pick = Random.Range(0, open.Count);
            Vector2 within = 0.3f * Tile.xzScale * Random.insideUnitCircle;
            DropTremorRock(new Vector3((open[pick].x + 0.5f) * Tile.xzScale + within.x, 0.0f,
                                       (open[pick].y + 0.5f) * Tile.xzScale + within.y));
            open.RemoveAt(pick);
        }

        foreach (Critter critter in CrittersInCircle(centre, TremorRadiusTiles, needSight: false))
        {
            if (critter.type == EObjectType.SlasherOfVeils)
            {
                continue;
            }

            critter.TryDamage(Utils.DiceRoll(8, 1), Skills.ESkillTestResult.Success);
            critter.StruckByPlayer();
            // not if the blow killed it: fear would take it out of its death (fix 400)
            if (critter.IsDamageable())
            {
                critter.CreateFear();
            }
        }

        StartCoroutine(Tremor());
    }

    /// <summary>
    /// Tremor cast by a creature, which the sequel lets through where the first game does not (its
    /// xt_spells, SPELLS2.C; UW.EXE 0x359e5 acts for the player alone): boulders drop on twelve points
    /// within three tiles of the spot five tiles ahead of the caster, towards the player, as the
    /// original's drops them on squares around the square five ahead (gronk_area(caster, 8d3, ..., 5, 3)),
    /// with the ceiling's dust, and the view shakes. Unlike the player's Tremor here, it hurts no creature.
    /// Under Critter.CastDefensiveSpell()'s option.
    /// </summary>
    public void CastTremorByCreature(Critter caster)
    {
        Vector3 toward = PlayerObject.Player.transform.position - caster.transform.position;
        toward.y = 0.0f;
        Vector3 centre = caster.transform.position + Mathf.Min(toward.magnitude, 5.0f * Tile.xzScale) * toward.normalized;
        for (int i = 0; i < 12; ++i)
        {
            Vector2 off = 3.0f * Tile.xzScale * Random.insideUnitCircle;
            DropTremorRock(centre + new Vector3(off.x, 0.0f, off.y));
        }
        if (castSpellSound != null && (int)ESpell.Tremor < castSpellSound.Length)
        {
            Utils.PlayClipOccluded(castSpellSound[(int)ESpell.Tremor], caster.transform.position);
        }
        StartCoroutine(Tremor());
    }

    /// <summary>One boulder of a Tremor, dropped from high over an open tile, with the ceiling's dust.</summary>
    private void DropTremorRock(Vector3 pos)
    {
        int tx = Tile.GetTileX(pos.x);
        int ty = Tile.GetTileY(pos.z);
        Tile t = LevelLoader.GetTile(tx, ty);
        if (t == null || t.type == 0)
        {
            return;
        }
        pos.y = 14.0f * Tile.yScale;
        if (Physics.Raycast(pos, Vector3.up, out RaycastHit ceilingHit, 50.0f, LayerMasks.EnvironmentAndCeiling))
        {
            ParticleSpawner.SpawnParticle(EParticleType.CeilingDust, ceilingHit.point);
        }
        UUObject rock = LevelLoader.CreateObjectOfType(EObjectType.MediumBoulder + Random.Range(0, 3));
        if (rock != null)
        {
            rock.PostLoadInitialize();
            rock.transform.root.SetPositionAndRotation(pos, Quaternion.identity);
            rock.isStatic = false;
            LevelLoader.AddToWorld(rock);
        }
    }

    private IEnumerator Tremor()
    {
        Camera cam = PlayerObject.Player.GetComponentInChildren<Camera>();
        if (cam != null)
        {
            float timeRemaining = 5.0f;

            while (timeRemaining > 0.0f)
            {
                timeRemaining -= Time.deltaTime;
                Vector3 euler = cam.transform.localEulerAngles;
                // level while the game is paused - the menu, a conversation - as the count stands still (fix 557)
                euler.z = Time.timeScale > 0.0f ? Random.Range(-10.0f, 10.0f) : 0.0f;
                cam.transform.localEulerAngles = euler;
                yield return null;
            }
            
            // Reset camera roll to zero after tremor ends
            Vector3 finalEuler = cam.transform.localEulerAngles;
            finalEuler.z = 0.0f;
            cam.transform.localEulerAngles = finalEuler;
        }
    }

    private void CastReveal()
    {
        // A look trigger rolls Search against its difficulty, and the original's Reveal is not
        // meant to fail that roll: it sets Search to 45 for each look trigger it fires (UW.EXE
        // 0x34963), which passes every difficulty a player can meet. Trigger.searchSkillOverride
        // is that 45, for the length of the spell.
        Trigger.searchSkillOverride = 45;
        try
        {
            RevealAround();
        }
        finally
        {
            Trigger.searchSkillOverride = -1;
        }
    }

    /// <summary>
    /// Reveal's reach: up to 3d4 objects with a look trigger, among those lying in the circle of 36 tiles around the
    /// player, through walls, taken at random; each one's trigger is fired as by a look (UW.EXE 0x34963,
    /// sp_true_sight, SPELLS.C: the object neither a trap nor a pile, and only one whose trigger fires spends one of
    /// the 3d4). The original walks the 6 x 6 square four tiles ahead, the area routine every class 6 spell shares;
    /// centred on the player by the user's choice of 16 December 2026, the manual's "from current location". It was
    /// every wall writing with an open tile behind it within two tiles, with no limit (fix 217).
    /// </summary>
    private void RevealAround()
    {
        Vector3 centre = PlayerObject.Player.transform.position;
        Vector2Int here = Critter.TileOf(centre);
        int reach = Mathf.CeilToInt(AreaRadiusTiles);
        List<UUObject> found = new();
        for (int x = Mathf.Max(0, here.x - reach); x <= Mathf.Min(here.x + reach, 63); ++x)
        {
            for (int y = Mathf.Max(0, here.y - reach); y <= Mathf.Min(here.y + reach, 63); ++y)
            {
                Tile t = LevelLoader.GetTile(x, y);
                if (t == null || !TileInCircle(new Vector2Int(x, y), centre, AreaRadiusTiles))
                {
                    continue;
                }

                int o = t.firstObject;
                while (o != 0)
                {
                    UUObject obj = LevelLoader.GetObj(o);
                    if (obj != null && obj.isActiveAndEnabled && obj is not Trap && obj is not Trigger
                        && obj.HasLookTrigger && !found.Contains(obj))
                    {
                        found.Add(obj);
                    }
                    o = LevelLoader.sLevelLoader.GetChainIndexFromObjectData(o);
                }
            }
        }

        // A line for each thing found, ours, the user's choice of 16 December 2026: the original says nothing but what
        // the trap itself prints. In the game the look triggers open secret doors with a change of terrain, or work an
        // orb, a pile of debris or an apple.
        int count = Utils.DiceRoll(4, 3);
        while (count > 0 && found.Count > 0)
        {
            int pick = Random.Range(0, found.Count);
            bool door = found[pick].LookTriggerTrapType == EObjectType.ChangeTerrainTrap;
            found[pick].SendLookToTrigger();
            Messages.Add(door ? "A secret door is revealed." : "Something hidden is revealed.");
            found.RemoveAt(pick);
            --count;
        }
    }

    /// <summary>
    /// Name Enchantment: what the object clicked with the blue star is, in the pack or in the world within the hand's
    /// reach (Telekinesis counted), as UW.EXE 0x35900 (obj_spells, SPELLS.C) looks at it with Lore 3. A click on
    /// nothing or out of reach keeps the star waiting (FinalizeMousePrimedSpell()); it reached 10 m and a miss ended the
    /// spell (fix 721). False with nothing named.
    /// </summary>
    bool CastNameEnchantment(Vector3? aimDirFromCameraOpt = null, UUObject inventoryItem = null)
    {
        if (inventoryItem != null)
        {
            inventoryItem.NameEnchantment(spawnParticleEffect: false);
            // the effect the world shows, drawn over the item in the pack instead (mod 1190)
            if (!string.IsNullOrEmpty(inventoryItem.enchantmentName) && Inventory.sInv != null)
            {
                Inventory.sInv.ShowNameEnchantmentRunes(inventoryItem);
            }
            return true;
        }

        UUObject target = ObjectSpellTarget("OWY", aimDirFromCameraOpt, say: true);
        if (target == null)
        {
            return false;
        }
        target.NameEnchantment();
        return true;
    }

    /// <summary>
    /// Strengthen Door, whose spell does nothing in the original (UW.EXE 0x35900 has no case for it),
    /// here spikes the targeted closed door shut with five nails - see Door.Spike() - and answers as
    /// the iron spike does, message 129, or 128 for an open door.
    /// </summary>
    void CastStrengthenDoor(Vector3? aimDirFromCameraOpt = null)
    {
        if (aimDirFromCameraOpt.HasValue)
        {
            Camera c = PlayerObject.Player.mainCamera;
            Vector3 d = aimDirFromCameraOpt.Value;
            if (d.sqrMagnitude < 1e-8f)
            {
                d = c.transform.forward;
            }
            else
            {
                d.Normalize();
            }

            if (TryGetDoorAlongAimRay(c.transform.position, d, out Door door) && door != null)
            {
                SpikeDoorMessage(door.Spike(bySpell: true));
            }

            return;
        }

        if (Interaction.sInt.centeredObject != null)
        {
            Door door = Interaction.sInt.centeredObject as Door;
            if (door != null)
            {
                SpikeDoorMessage(door.Spike(bySpell: true));
            }
        }
    }

    /// <summary>
    /// The iron spike's two answers (Spike.Equip()): "The door is now spiked closed.", or for an open
    /// door "You can only spike closed doors."
    /// </summary>
    private static void SpikeDoorMessage(bool spiked)
    {
        Messages.Add(1, spiked ? 129 : 128);
    }

    /// <summary>
    /// Remove Trap: the trap on the object clicked with the blue star, within reach, as UW.EXE 0x35900 (obj_spells,
    /// SPELLS.C) runs UW.EXE 0x82a99 (DetectedTrap) and 0x82b3d (RemoveTrap, SKILLS.C) at skill 45, against 8, which
    /// both pass for certain (TrapSearch.RemoveTrapFrom()). It disarmed every trap around the player, with no aim, from
    /// mod 130 (fix 663). On the pad, cast at once, it takes the object at the crosshair.
    /// </summary>
    void CastRemoveTrap(Vector3? aimDirection)
    {
        UUObject target = ObjectSpellTarget("AJ", aimDirection, say: false);
        if (target == null || !TrapSearch.RemoveTrapFrom(target))
        {
            castStruckNothing = true;
            Messages.Add(1, 271); // the spell has no discernable effect
        }
    }

    /// <summary>
    /// Gate Travel: to the moonstone, wherever it lies now, as UW.EXE 0x359e5 (xt_spells, SPELLS.C) sends the player to
    /// the level the game recorded for it and UW.EXE 0x82864 (do_mstone, SKILLS.C) to the stone there. The original
    /// records the level when the stone, or anything holding it, is dropped (UW.EXE 0x77110, DoSpecialActions, BAGS.C),
    /// clears it when it is picked up (UW.EXE 0x26b8e, player_3dget, INTERACT.C), and starts a new game with it on
    /// level 2 (UW.EXE 0x6c830, init_char, CHARGEN.C); since only the player moves it, the level it lies on now is the same answer, looked up here
    /// (FindMoonstone()). Carried, or nowhere: *The moonstone is not available.* (block 1, 273; it said 271). A stone
    /// with no room for the player beside it lands him on the nearest tile of its level he has mapped and fits on, and
    /// with none he dies: the user's choice of 14 December 2026 (fix 595), where the original would put him in the rock.
    /// </summary>
    void CastGateTravel()
    {
        if (!FindMoonstone(out int level))
        {
            castStruckNothing = true;
            Messages.Add(1, MoonstoneNotAvailable);
            return;
        }

        Vector3 from = PlayerObject.Player.mainCamera.transform.position;
        int fromLevel = LevelLoader.sLevelLoader.loadedLevel;
        if (level != fromLevel)
        {
            // the level first, made if it was never visited, so that the stone is there to be found
            LevelLoader.sLevelLoader.ChangeLevel(level, PlayerObject.Player.transform.position);
        }

        UUObject stone = MoonstoneOnLevel(level);
        Vector3 place = stone != null ? stone.transform.position + Vector3.up : PlayerObject.Player.transform.position;
        if (!HasRoomForPlayer(place) && !NearestMappedRoom(level, place, out place))
        {
            PlayerObject.Player.Die();
            return;
        }

        float totalDistance = (from - place).magnitude + 7.0f * Mathf.Abs(fromLevel - level);
        if (totalDistance > 10.0f)
        {
            PlayerData.sData.gateTravelDistance += totalDistance;
        }
        PlayerObject.Player.fade = 1.0f;
        PlayerObject.Player.fadeIn = true;
        PlayerObject.Player.TeleportTo(place, PlayerObject.Player.transform.rotation);
    }

    /// <summary>*The moonstone is not available.* (block 1), Gate Travel with no stone placed (UW.EXE 0x359e5).</summary>
    private const int MoonstoneNotAvailable = 273;

    /// <summary>
    /// The level the moonstone lies on, on its own or inside anything, false when the player carries it. A level never
    /// visited holds it where the level's data has it: only level 2's does, where a new game starts it.
    /// </summary>
    private static bool FindMoonstone(out int level)
    {
        level = 0;
        if ((Inventory.sInv != null && Inventory.sInv.FindObjectInInventory(EObjectType.Moonstone) != null)
            || HoldsMoonstone(Inventory.sInv != null ? Inventory.sInv.mouseCursorCarriedPortable : null))
        {
            return false;
        }

        LevelLoader loader = LevelLoader.sLevelLoader;
        for (int i = 1; i < loader.levels.Length; ++i)
        {
            if (MoonstoneOnLevel(i) != null)
            {
                level = i;
                return true;
            }
        }

        if (loader.levels.Length > MoonstoneStartLevel && loader.levels[MoonstoneStartLevel] == null)
        {
            level = MoonstoneStartLevel;
            return true;
        }
        return false;
    }

    /// <summary>The level the moonstone starts on in a new game (UW.EXE 0x6c830, init_char, CHARGEN.C).</summary>
    private const int MoonstoneStartLevel = 2;

    /// <summary>The object of <paramref name="level"/> that is the moonstone or holds it, null if none or the level was never made.</summary>
    private static UUObject MoonstoneOnLevel(int level)
    {
        Level lev = level > 0 && level < LevelLoader.sLevelLoader.levels.Length ? LevelLoader.sLevelLoader.levels[level] : null;
        if (lev == null)
        {
            return null;
        }
        // walked to the end: the list's enumerator unlocks it only there (ObservableLinkedList.GetEnumerator())
        UUObject found = null;
        foreach (LevelObject obj in lev.worldObj)
        {
            if (found == null && obj is UUObject u && u != null && HoldsMoonstone(u))
            {
                found = u;
            }
        }
        return found;
    }

    private static bool HoldsMoonstone(UUObject obj)
    {
        return obj != null && (obj.type == EObjectType.Moonstone
            || (Inventory.sInv != null && Inventory.sInv.FindObjectInInventoryRecursive(obj.contents, EObjectType.Moonstone) != null));
    }

    /// <summary>
    /// The nearest place to <paramref name="near"/> on a tile of <paramref name="level"/> the player has mapped where he
    /// fits, false if there is none (Gate Travel's walled-in moonstone).
    /// </summary>
    private static bool NearestMappedRoom(int level, Vector3 near, out Vector3 place)
    {
        place = near;
        int cx = Tile.GetTileX(near.x);
        int cy = Tile.GetTileY(near.z);
        for (int r = 0; r < 64; ++r)
        {
            float best = float.MaxValue;
            for (int x = cx - r; x <= cx + r; ++x)
            {
                for (int y = cy - r; y <= cy + r; ++y)
                {
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != r || !MapScreen.IsMapped(level, x, y))
                    {
                        continue;
                    }
                    Tile t = LevelLoader.GetTile(level, x, y);
                    if (t == null || t.type == 0)
                    {
                        continue;
                    }
                    Vector3 candidate = t.GetCenter() + Vector3.up;
                    float d = (candidate - near).sqrMagnitude;
                    if (d < best && HasRoomForPlayer(candidate))
                    {
                        best = d;
                        place = candidate;
                    }
                }
            }
            if (best < float.MaxValue)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>What the Poison spell does, at once: 5d4 (UW.EXE 0x34bd4, through 0x38eee(5, 4)).</summary>
    private const int PoisonDice = 5;
    private const int PoisonDieFaces = 4;

    /// <summary>The colour a creature Poison hurts bleeds: a sickly yellow, apart from any blood. Ours.</summary>
    private static readonly Color PoisonSplatTint = new(0.8f, 0.8f, 0.1f, 1.0f);

    /// <summary>
    /// Poison: the original's damage, on a creature of our choosing. The original casts it as effect
    /// 7 (UW.EXE 0x351a0), which hands one target to its callback: the first creature a walk of 6 x 6
    /// tiles ahead finds, of any attitude and seen or not (0x34d67). That creature takes 5d4 at once,
    /// typed poison and magic (0x34bd4, mask 0x13), so the ghosts and the Slasher of Veils resist it;
    /// nothing lasts. Ours: from the runes the creature in front (CritterInFront(), the other one-creature
    /// spells' rule); from the potion, which is thrown, the creature the red circle was clicked on
    /// (<paramref name="aimDirection"/>; the user's choice of 16 December 2026, fix 604). Only one that
    /// bleeds is hurt - on any other the spell is wasted, as the original's is on a ghost. False when
    /// an aimed throw finds no creature, so that the potion waits for another click.
    /// </summary>
    bool CastPoison(Vector3? aimDirection = null)
    {
        Critter target = aimDirection.HasValue ? CritterAimedAt(aimDirection.Value) : CritterInFront();
        if (target == null)
        {
            castStruckNothing = true;
            return !aimDirection.HasValue;
        }

        castStruckNothing = !target.Bleeds || Resistance.Immune(Resistance.Poison | Resistance.Magic, target.resistances);
        PoisonCritter(target);
        return true;
    }

    /// <summary>The farthest an aimed creature spell reaches: the far edge of the original's 6 x 6 square, seven tiles.</summary>
    private const float AimedCreatureReachTiles = 7.0f;

    /// <summary>The living creature the aim falls on, within seven tiles and in sight, or null.</summary>
    private static Critter CritterAimedAt(Vector3 direction)
    {
        Transform eye = PlayerObject.Player.mainCamera.transform;
        if (direction.sqrMagnitude < 1e-8f)
        {
            direction = eye.forward;
        }
        int mask = LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Characters"));
        if (Physics.SphereCast(eye.position, 0.2f, direction.normalized, out RaycastHit hit,
                AimedCreatureReachTiles * Tile.xzScale, mask, QueryTriggerInteraction.Ignore))
        {
            Critter critter = hit.collider.transform.root.GetComponent<Critter>();
            if (critter != null && critter.IsDamageable())
            {
                return critter;
            }
        }
        return null;
    }

    private void PoisonCritter(Critter target)
    {
        // Ours: a creature it hurts bleeds a sickly yellow, as from a blow to the body, and one it does not
        // shows nothing. The original puts its spell effect, object 455, on either (UW.EXE 0x34beb).
        if (target.Bleeds)
        {
            CharacterController body = target.GetComponentInChildren<CharacterController>();
            target.MarkNextBlow(EBodyPart.Torso, body != null ? body.bounds.center : target.transform.position);
            target.MarkNextSplat(EParticleType.PoisonSplat, PoisonSplatTint);
            target.TryDamage(Utils.DiceRoll(PoisonDieFaces, PoisonDice), Skills.ESkillTestResult.Success,
                Resistance.Poison | Resistance.Magic);
            target.StruckByPlayer();
        }
    }

    /// <summary>The skill the Open spell tries a lock with (UW.EXE 0x3599f, `push $0xffd3`).</summary>
    private const int OpenSpellSkill = 45;

    /// <summary>
    /// Open, as the original casts it: on the one door or chest aimed at, within reach. The
    /// original arms a targeted cast (UW.EXE 0x359e5) whose callback hands the object clicked to
    /// the lock routine with a skill of 45 (0x35900, 0x3831b), refuses an object out of reach with
    /// message 94 (0x270bc), and says 270 when the lock opens and 271 otherwise. Its reach is 1.5
    /// tiles (0x2661b, DS:0x286); this uses the remake's own reach for using the object.
    /// </summary>
    void CastOpen(Vector3? aimDirFromCameraOpt = null)
    {
        Camera c = PlayerObject.Player.mainCamera;
        UUObject target = null;
        if (aimDirFromCameraOpt.HasValue)
        {
            Vector3 d = aimDirFromCameraOpt.Value;
            if (d.sqrMagnitude < 1e-8f)
            {
                d = c.transform.forward;
            }
            else
            {
                d.Normalize();
            }

            TryGetBestUuObjectAlongAimRay(c.transform.position, d, out target, out _);
        }
        else
        {
            target = Interaction.sInt.centeredObject;
        }

        if (target == null)
        {
            Messages.Add(1, 271); // the spell has no discernable effect
            return;
        }

        if (!Interaction.sInt.IsWithinUseReach(target))
        {
            Messages.Add(1, 94); // you cannot reach that
            return;
        }

        Lockable lockable = target as Lockable;
        if (lockable == null || !lockable.TryUnlockWithSpell(OpenSpellSkill))
        {
            Messages.Add(1, 271); // the spell has no discernable effect
            return;
        }

        if (lockable is Door)
        {
            Quaternion q = lockable.transform.rotation;
            // maybe rotate the particle 180 so it's on the same side of the door as the player
            if (Vector3.Dot(c.transform.position - lockable.transform.position, lockable.transform.forward) < 0.0f)
            {
                q *= Quaternion.AngleAxis(180.0f, Vector3.up);
            }
            ParticleSpawner.SpawnParticle(EParticleType.MagicOpenDoor, lockable.transform.position, q);
        }
        else if (lockable is Chest)
        {
            ParticleSpawner.SpawnParticle(EParticleType.MagicOpenChest, lockable.transform.position, lockable.transform.rotation);
        }
        Messages.Add(1, 270); // the spell unlocks the lock
    }

    /// <summary>
    /// What Smite Undead does to a creature it reaches: the original picks the ones with the
    /// undead mark in their resistances (UW.EXE 0x34b98, 0x25eaf with mask 0x80) and hands each 255
    /// points of magic damage (0x34bc4).
    /// </summary>
    private const int SmiteUndeadDamage = 255;

    /// <summary>
    /// Smite Undead: the undead in front takes 255 of magic, which no undead resists (UW.EXE 0x34b8a, sp_ward_undead,
    /// SPELLS.C, which passes over a living creature without spending the spell). It was every undead in a sphere ahead.
    /// </summary>
    void CastSmiteUndead()
    {
        // not a body: a creature already smitten is still in the overlap while it dies (CrittersInCircle())
        Critter critter = CritterInFront(c => (c.resistances & Resistance.Undead) != 0);
        if (critter != null)
        {
            critter.TryDamage(SmiteUndeadDamage, Skills.ESkillTestResult.Success, Resistance.Magic);
            critter.StruckByPlayer();
        }
        else
        {
            castStruckNothing = true;
        }
    }

    /// <summary>Paralyze: the creature in front, unless it resists (UW.EXE 0x34d4b, sp_hold, SPELLS.C). It was every creature in a sphere ahead.</summary>
    void CastParalyze()
    {
        Critter critter = CritterInFront();
        if (critter != null && !ResistsSpell(critter))
        {
            critter.TryParalyze();
            ParticleSpawner.SpawnSpellEffect(critter, ParticleSpawner.ParalyzeLights);
        }
        else
        {
            castStruckNothing = true;
        }
    }

    /// <summary>
    /// Mass Paralyze, which only an item could carry and none in the game does: Paralyze on up to 3d4 creatures ahead
    /// (SomeCrittersAhead()). The original runs Cause Fear's callback instead, reading one past its table of four
    /// (UW.EXE 0x3515a, nail_area, SPELLS.C); here it does what its name says, the user's choice of 15 December 2026
    /// (fix 188), for a campaign that would use it.
    /// </summary>
    void CastMassParalyze()
    {
        castStruckNothing = true;
        foreach (Critter critter in SomeCrittersAhead())
        {
            if (!ResistsSpell(critter))
            {
                critter.TryParalyze();
                ParticleSpawner.SpawnSpellEffect(critter, ParticleSpawner.ParalyzeLights);
                castStruckNothing = false;
            }
        }
    }

    /// <summary>
    /// Local Teleport, which only an item could carry and none in the game does: a blink, the player moved to a random
    /// place two to five tiles away that he can see and stand in - at the same height when he flies or levitates, else
    /// on the floor there, higher or lower. With none, "The spell has no discernable effect." (271). The original's
    /// does nothing at all, class 11 minor 13 having no case (UW.EXE 0x359e5, xt_spells, SPELLS.C); this is the user's
    /// design of 15 December 2026 (fix 188), for a campaign that would use it.
    /// </summary>
    bool CastLocalTeleport()
    {
        Transform player = PlayerObject.Player.transform;
        Vector3 from = player.position;
        bool airborne = IsSpellActive(ESpell.Fly) || IsSpellActive(ESpell.Levitate);
        Vector2Int here = Critter.TileOf(from);
        List<Vector3> places = new();
        for (int x = here.x - 5; x <= here.x + 5; ++x)
        {
            for (int y = here.y - 5; y <= here.y + 5; ++y)
            {
                Tile t = LevelLoader.GetTile(x, y);
                if (t == null || t.type == 0)
                {
                    continue;
                }

                float dx = (x + 0.5f) * Tile.xzScale - from.x;
                float dz = (y + 0.5f) * Tile.xzScale - from.z;
                float tiles = Mathf.Sqrt(dx * dx + dz * dz) / Tile.xzScale;
                if (tiles < 2.0f || tiles > 5.0f)
                {
                    continue;
                }

                Vector3 floor = t.GetCenter();
                Vector3 place = airborne && from.y > floor.y + 1.0f ? new Vector3(floor.x, from.y, floor.z) : floor + Vector3.up;
                if (PlayerSees(place) && HasRoomForPlayer(place))
                {
                    places.Add(place);
                }
            }
        }

        if (places.Count == 0)
        {
            Messages.Add(1, 271); // "The spell has no discernable effect."
            return true;
        }

        PlayerObject.Player.TeleportTo(places[Random.Range(0, places.Count)], player.rotation);
        return true;
    }

    /// <summary>Whether the player fits at a place: nothing solid, no creature, no object within a body's width of it, nor just above.</summary>
    private static bool HasRoomForPlayer(Vector3 place)
    {
        int mask = LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Characters"))
            | (1 << LayerMask.NameToLayer("Objects"));
        return !Physics.CheckSphere(place, 0.4f, mask, QueryTriggerInteraction.Ignore)
            && !Physics.CheckSphere(place + 0.8f * Vector3.up, 0.4f, mask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// What Curse takes off a creature's swing at the player while it lasts, on every body part: 3, as UW.EXE
    /// 0x7e007 (player_affected_by, PLAYDATA.C) adds it to the protection cells DS:0x266a, which UW.EXE 0x24ac9
    /// (frp_check, COMBAT.C) takes off the attacker's score - the cells an "of Protection" piece fills. Melee
    /// only, as there; 0 when the spell is not running.
    /// </summary>
    public int CurseWard() => IsSpellActive(ESpell.Curse) ? CurseWardPoints : 0;

    private const int CurseWardPoints = 3;

    void CastRoamingSight()
    {
        StartCoroutine(RoamingSight());
    }

    /// <summary>Roaming Sight's eye is out: the spell lasting, or the view fading back to the player.</summary>
    public bool RoamingSightRunning { get; private set; }

    /// <summary>The light that flies with the eye of Roaming Sight, null when it is not cast (FlickerLight).</summary>
    public Light RoamingSightLight { get; private set; }

    /// <summary>The spell ended and its eye still fading out, when a new cast would find no room for its camera.</summary>
    private bool RoamingSightFading => RoamingSightRunning && !IsSpellActive(ESpell.RoamingSight);

    private void RoamingSightControls(Camera c, ref float yaw, ref float yawVel, ref float pitch, ref Vector3 pos, ref Vector3 vel)
    {
        pos.y = Utils.DampedApproach(pos.y, 14.0f, 1.0f);

        Vector2 kbMove = PlayerInput.ReadMoveVector();
        Vector2 gpMove = GameActions.PadWorld.Move.ReadValue<Vector2>();
        Vector2 moveControl = kbMove.sqrMagnitude > 0.0001f ? kbMove : gpMove;

        // left/right at 75%, backward at 50% of forward speed
        Vector3 desiredMove = 6.0f * RoamingSightCurve(moveControl.x) * c.transform.right
            + 9.0f * (moveControl.y > 0.0f ? 1.0f : 0.5f) * RoamingSightCurve(moveControl.y) * c.transform.forward;
        vel.x = Utils.DampedApproach(vel.x, desiredMove.x, 1.0f);
        pos.x += vel.x * Time.deltaTime;
        vel.z = Utils.DampedApproach(vel.z, desiredMove.z, 1.0f);
        pos.z += vel.z * Time.deltaTime;

        // Pad look speed, as the walking view has it (fix 470); the stick on the same curve as the move, and 40% faster
        // than the 45 degrees a second it had (the user's, 11 November 2026)
        float targetYawVel = RoamingSightTurnRate * PlayerInput.PadLookSpeed
            * RoamingSightCurve(GameActions.PadWorld.Look.ReadValue<Vector2>().x);
        if (PlayerInput.ShouldApplyMouseLook() && GameInput.CurrentMouse != null)
        {
            float sens = PlayerInput.MouseLookSpeed * roamingSightMouseSensitivity;
            targetYawVel += GameInput.CurrentMouse.delta.ReadValue().x * sens;
        }

        yawVel = Utils.DampedApproach(yawVel, targetYawVel, 1.0f);
        yaw += yawVel * Time.deltaTime;
        pitch = Utils.DampedApproach(pitch, 30.0f, 1.0f);
        gameObject.transform.position = pos;
        gameObject.transform.eulerAngles = new Vector3(pitch, yaw, 0.0f);
    }

    private IEnumerator RoamingSight()
    {
        RoamingSightRunning = true;
        // adding the camera to the Magic object - seems ok
        Camera c = gameObject.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        Light l = c.gameObject.AddComponent<Light>();
        RoamingSightLight = l;  // FlickerLight gives it Daylight's reach
        Camera old = PlayerObject.Player.mainCamera;
        // the player's own eye flying off, so the player's field of view (the Field of view row)
        c.fieldOfView = old.fieldOfView;
        old.tag = "Untagged";
        tag = "MainCamera";
        float yaw = old.transform.eulerAngles.y;
        float pitch = old.transform.eulerAngles.x;
        Vector3 pos = old.transform.position;
        Vector3 vel = Vector3.zero;
        float yawVel = 0.0f;
        PlayerObject.DisableControls(EControlMask.RoamingSight, true);
        
        // Hide the active weapon (or fist if no weapon equipped)
        EInvSlot weaponSlot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
        WeaponBase weapon = Inventory.sInv.invSlotContents[(int)weaponSlot] as WeaponBase;
        if (weapon == null)
        {
            // Fist is equipped when weapon slot is null
            weapon = Inventory.sInv.fist;
        }
        if (weapon != null && weapon.gameObject.activeSelf)
        {
            hiddenWeapon = weapon;
            hiddenWeapon.gameObject.SetActive(false);
        }
        
        while (IsSpellActive(ESpell.RoamingSight))
        {
            RoamingSightControls(c, ref yaw, ref yawVel, ref pitch, ref pos, ref vel);
            yield return null;
        }

        // fade down to black
        PlayerObject.Player.fadeIn = false;

        while (PlayerObject.Player.fade < 1.0f)
        {
            PlayerObject.Player.fade += Time.unscaledDeltaTime;
            RoamingSightControls(c, ref yaw, ref yawVel, ref pitch, ref pos, ref vel);
            yield return null;
        }
        PlayerObject.Player.fade = 1.0f;

        tag = "Untagged";
        old.tag = "MainCamera";

        // wait a frame before destroying camera
        yield return null;

        Destroy(c);
        Destroy(l);
        RoamingSightLight = null;

        RoamingSightRunning = false;
        PlayerObject.DisableControls(EControlMask.RoamingSight, false);
        
        // Show the weapon again
        if (hiddenWeapon != null)
        {
            hiddenWeapon.gameObject.SetActive(true);
            hiddenWeapon = null;
        }

        // fade up from black
        while (PlayerObject.Player.fade > 0.0f)
        {
            PlayerObject.Player.fade -= Time.unscaledDeltaTime;
            yield return null;
        }
        PlayerObject.Player.fade = 0.0f;
    }

    /// <summary>
    /// Armageddon, as UW.EXE 0x359e5 (xt_spells, SPELLS.C) casts it: everything the player carries but his fist goes,
    /// the runes of the bag and of the shelf, every object of the level, and the sapling is forgotten; then every level
    /// is swept the same way on arrival, under a saved flag (UW.EXE 0x80d16, do_level_hacks, GAMEWRAP.C;
    /// SweepAfterArmageddon()). Doors, bridges and wall writings stay, ours, the user's choice of 14 December 2026
    /// (fix 127): inanimate, and the spell is more an easter egg than a way to play. It destroyed the objects of every
    /// level visited at the cast, the fist with them, and kept the shelf and the sapling (fixes 127, 512, 587).
    /// </summary>
    private void CastArmageddon()
    {
        Inventory inv = Inventory.sInv;
        List<UUObject> carried = new(inv.inventory);
        foreach (UUObject worn in inv.invSlotContents)
        {
            if (worn != null)
            {
                carried.Add(worn);
            }
        }
        if (inv.mouseCursorCarriedPortable != null)
        {
            carried.Add(inv.mouseCursorCarriedPortable);
        }
        inv.Clear();
        foreach (UUObject item in carried)
        {
            if (item != null && item != inv.fist)
            {
                DestroyWithContents(item);
            }
        }
        // the hand empty, the fist takes it, as when a weapon is put away (Inventory)
        if (inv.fist != null && !inv.fist.isActiveAndEnabled)
        {
            inv.fist.Equip();
        }

        ClearRunestones();
        spellInProgress.Clear();
        PlayerData.sData.saplingPlanted = false;
        PlayerData.sData.armageddon = true;
        SweepAfterArmageddon();
    }

    /// <summary>
    /// After Armageddon, the level loaded is emptied: every object on it, creatures included, but its doors, bridges and
    /// wall writings (CastArmageddon()) and its stairs (IsStairway()), and the lights of ours on the walls of its halls,
    /// which the user asked gone too on 18 December 2026. Run at the cast and on every arrival on a level, as the original's clearobj
    /// (UW.EXE 0x80d16, do_level_hacks, GAMEWRAP.C) - not on loading a save, as there (fix 127). Nothing before the cast.
    /// </summary>
    public static void SweepAfterArmageddon()
    {
        if (PlayerData.sData == null || !PlayerData.sData.armageddon)
        {
            return;
        }

        // the lights the remake hangs on the walls of the halls go too (DynamicLights.CreateWallLights())
        DynamicLights.ClearWallLights();

        List<UUObject> doomed = new();
        foreach (LevelObject obj in LevelLoader.worldObj)
        {
            if (obj is UUObject u && u != null && u is not (Decal or Door or Bridge) && u != Inventory.sInv.fist
                && !IsStairway(u))
            {
                doomed.Add(u);
            }
        }
        foreach (UUObject u in doomed)
        {
            if (u is Critter critter)
            {
                Utils.DestroyCritter(critter);
            }
            else
            {
                DestroyWithContents(u);
            }
        }
    }

    /// <summary>
    /// Whether an object takes the player to another level: a teleport trap whose level is another, or the move trigger
    /// that springs one (Trigger.MarkAsStairIfNeeded()), the stairs. Armageddon keeps them, ours, the user's choice of 18
    /// December 2026: the original's clearobj takes them with the rest (UW.EXE 0x2994b, Map_ObjFix, OBJECTS.C), and the
    /// level can then be left only by Gate Travel, so the emptied dungeon could hardly be walked (fix 127).
    /// </summary>
    private static bool IsStairway(UUObject obj)
    {
        static bool ChangesLevel(UUObject o) => o != null && o.type == EObjectType.TeleportTrap && o.z != 0 && o.z != o.levelIndex;
        return ChangesLevel(obj)
            || (obj.type == EObjectType.MoveTrigger && ChangesLevel(LevelLoader.GetObj(obj.link, obj.levelIndex)));
    }

    /// <summary>An object destroyed with whatever it holds.</summary>
    private static void DestroyWithContents(UUObject item)
    {
        if (item.contents != null)
        {
            foreach (UUObject inside in new List<UUObject>(item.contents))
            {
                if (inside != null)
                {
                    DestroyWithContents(inside);
                }
            }
        }
        Utils.DestroyItem(item);
    }

    /// <summary>
    /// Whether the creature saves against the player's spell (Critter.SavesAgainstMagic()), saying so in the
    /// message scroll: a line of ours, the user's rule of 5 December 2026, since the original's resisted Cause Fear,
    /// Paralyze, Confusion or Ally passes in silence (UW.EXE 0x34c29, hit_critter_goal, and 0x34c98, sp_charm, SPELLS.C).
    /// </summary>
    private static bool ResistsSpell(Critter critter)
    {
        if (!critter.SavesAgainstMagic())
        {
            return false;
        }

        string name = critter.GetLookName();
        Messages.Add(char.ToUpper(name[0]) + name.Substring(1) + " resists your spell.");
        return true;
    }

    /// <summary>Ally: the creature in front, unless it resists (UW.EXE 0x34c98, sp_charm, SPELLS.C). It was every creature in a sphere ahead.</summary>
    private void CastAlly()
    {
        Critter critter = CritterInFront();
        if (critter == null)
        {
            castStruckNothing = true;
            return;
        }

        if (ResistsSpell(critter))
        {
            critter.ResistedAlly();
            castStruckNothing = true;
        }
        else
        {
            critter.TryAlly();
            ParticleSpawner.SpawnSpellEffect(critter, ParticleSpawner.AllyLights);
        }
    }

    /// <summary>Confusion: up to 3d4 creatures ahead (SomeCrittersAhead()), each unless it resists (UW.EXE 0x34d13, sp_confusion, SPELLS.C).</summary>
    private void CastConfusion()
    {
        castStruckNothing = true;
        foreach (Critter critter in SomeCrittersAhead())
        {
            if (!ResistsSpell(critter))
            {
                critter.TryConfuse();
                ParticleSpawner.SpawnSpellEffect(critter, ParticleSpawner.ConfusionLights);
                castStruckNothing = false;
            }
        }
    }

    /// <summary>
    /// Summon Monster, as UW.EXE 0x351e5 (creat_spell, SPELLS.C, mode 4) casts it for the player: a creature of the band
    /// the Casting skill sets (SummonedType()), on the floor 12/8 of a tile ahead (CreationSpot()), the player's ally.
    /// With no room, *There is no room to create that.*, the mana spent (fix 765). It was a creature of a kind the
    /// player had met, drawn evenly, and never failed (fix 82).
    /// </summary>
    void CastSummonMonster()
    {
        EObjectType typeToSpawn = SummonedType();
        if (typeToSpawn == 0)
        {
            castStruckNothing = true;
            Messages.Add(1, 271); // the spell has no discernable effect
            return;
        }

        if (!CreationSpot(SummonMonsterEighths, CreatureRoomRadius, 0.1f, out Vector3 spot))
        {
            castStruckNothing = true;
            Messages.Add(1, NoRoomToCreate);
            return;
        }

        // its hit points as the original rolls a new creature's: the average times 16 to 39 over 32 (UW.EXE 0x7010e,
        // creature_obj_init, CREATURE.C); a new creature, with no name or conversation, as the mages' summons (Mage)
        int hitPoints = Critter.getStats(typeToSpawn).AvgHit * (Random.Range(0, 24) + 16) / 32;
        Critter obj = Critter.CreateFromStats(typeToSpawn, Critter.EAttitude.Mellow, hitPoints);
        if (obj == null)
        {
            return;
        }

        obj.transform.position = spot;
        obj.x = Tile.GetSubTileX(spot.x);
        obj.y = Tile.GetSubTileY(spot.z);
        LevelLoader.AddToWorld(obj);
        obj.WorldInitialize();
        obj.PostLoadInitialize();

        Vector3 spawnPos = spot;
        if (obj.movementType == Critter.EMovementType.Flying)
        {
            spawnPos.y += 2.0f;
        }

        // allow it to wander (otherwise it tries to path to the wrong place)
        obj.xhome = Tile.GetTileX(spawnPos.x);
        obj.yhome = Tile.GetTileY(spawnPos.z);
        obj.transform.position = spawnPos;
        obj.FitFlightHeight();
        obj.x = Tile.GetSubTileX(spawnPos.x);
        obj.y = Tile.GetSubTileY(spawnPos.z);

        // Mellow and the player's ally, as the original's (UW.EXE 0x351e5, creat_spell,
        // SPELLS.C, after creature_obj_init, CREATURE.C): it fights the creatures he
        // strikes at any attitude (Critter.AllyJoinsFight()). It was hostile here,
        // and looked it, because only a hostile creature went to a fight.
        obj.attitude = Critter.EAttitude.Mellow;
        obj.summonedByPlayer = true;
        obj.BeginAlliance(Critter.EAttitude.Mellow);

        ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, spawnPos);
    }

    /// <summary>
    /// The kind of creature the player's Summon Monster makes, 0 if none can be found: 64 + n + rand() % n, n the Casting
    /// skill and at least 2, drawn again for one with no hit points, one with bit 1 of critterStats byte 0x0a, one that
    /// swims, and 123 and 124 (UW.EXE 0x351e5, creat_spell, SPELLS.C): bats and rats at Casting 2, golems, reapers and
    /// fire elementals among those at 30. The remake's filter is kept too, the user's choice of 14 December 2026 (fix 82):
    /// no creature that opens doors (ComObjProps.canBeSummoned), so no humanoid.
    /// </summary>
    private static EObjectType SummonedType()
    {
        int n = Mathf.Max(2, Skills.GetSkill(ESkill.Casting));
        for (int tries = 0; tries < 200; ++tries)
        {
            int t = 64 + n + Random.Range(0, n);
            if (t >= 128 || t == 123 || t == 124 || !Critter.canBeSummoned((EObjectType)t))
            {
                continue;
            }
            ObjectsData.CritterData stats = Critter.getStats((EObjectType)t);
            // byte 0x0a: bit 1, and bit 6 the swimmers
            if (stats.AvgHit == 0 || (stats.Passive & 0x02) != 0 || (stats.Passive & 0x40) != 0)
            {
                continue;
            }
            return (EObjectType)t;
        }
        return 0;
    }

    private void CastSheetLightning()
    {
        SpawnCascadingEffect(PlayerObject.Player, flameWind: false);
    }

    private void CastFlameWind()
    {
        SpawnCascadingEffect(PlayerObject.Player, flameWind: true);
    }

    /// <summary>Sheet Lightning, by the player or a creature (CascadingSpellEffect).</summary>
    public void CastSheetLightning(MonoBehaviour owner)
    {
        SpawnCascadingEffect(owner, flameWind: false);
    }

    /// <summary>Flame Wind, by the player or a creature (CascadingSpellEffect).</summary>
    public void CastFlameWind(MonoBehaviour owner)
    {
        SpawnCascadingEffect(owner, flameWind: true);
    }

    private CascadingSpellEffect SpawnCascadingEffect(MonoBehaviour owner, bool flameWind)
    {
        // Create the effect object
        GameObject effectObj = new GameObject(flameWind ? "CascadingSpellEffect_FlameWind" : "CascadingSpellEffect_SheetLightning");
        CascadingSpellEffect effect = effectObj.AddComponent<CascadingSpellEffect>();
        effect.Initialize(owner, flameWind);
        effect.levelIndex = LevelLoader.sLevelLoader.loadedLevel;
        LevelLoader.worldObj.AddLast(effect);
        return effect;
    }

    public void StopDamageWaves()
    {
        // Find and stop all active cascading spell effects
        foreach (CascadingSpellEffect effect in FindObjectsByType<CascadingSpellEffect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            effect.Stop();
        }
    }

    // Whether level 7 holds the player's mana (UpdateLevel7Drain()), and the maximum it keeps meanwhile.
    private bool level7Drained;
    private int level7SavedMaxMana;

    /// <summary>
    /// Whether Tyball's orb on level 7, object 820, is whole. The original keeps a bit of the player's for it
    /// (player->orb, set by UW.EXE 0x36ff2, TybalsOrb, USEITEMS.C); here the orb itself tells, as the level
    /// keeps it switched off once broken.
    /// </summary>
    public static bool OrbOfLevel7Whole()
    {
        UUObject orb = LevelLoader.GetObj(820, 7);
        return orb != null && orb.gameObject.activeInHierarchy;
    }

    /// <summary>
    /// Level 7 takes the player's mana while the orb is whole, as the original does on arriving there (UW.EXE
    /// 0x80d16, do_level_hacks, GAMEWRAP.C): the maximum is kept aside and both it and the current mana are 0,
    /// so the flask and the stats show nothing, a spell from the runes is refused for want of mana (211) and
    /// every refill - a potion, a sleep, the world tick - is lost against a maximum of 0; wands and scrolls,
    /// which take no mana, still work. Run on every frame rather than on the arrival alone, so that a save of
    /// an earlier build on the level is drained too (fix 123). The remake used to refuse the cast and show an
    /// empty flask while the mana stayed and grew.
    /// </summary>
    private void UpdateLevel7Drain()
    {
        if (level7Drained || LevelLoader.sLevelLoader == null || LevelLoader.sLevelLoader.loadedLevel != 7
            || !OrbOfLevel7Whole())
        {
            return;
        }

        level7SavedMaxMana = PlayerData.sData.maxMana;
        PlayerData.sData.maxMana = 0;
        PlayerData.sData.mana = 0;
        level7Drained = true;
    }

    /// <summary>
    /// Level 7 gives the mana back: the maximum, and a quarter of it as the mana on leaving the level (do_level_hacks,
    /// UW.EXE 0x80d16), or all of it when the orb is broken (UW.EXE 0x36ff2, TybalsOrb, USEITEMS.C).
    /// </summary>
    public void EndLevel7Drain(bool orbBroken)
    {
        if (!level7Drained)
        {
            return;
        }

        level7Drained = false;
        PlayerData.sData.maxMana = level7SavedMaxMana;
        PlayerData.sData.mana = orbBroken ? level7SavedMaxMana : level7SavedMaxMana >> 2;
    }

    /// <summary>
    /// A new mana maximum while level 7 holds the mana - a level gained there, a Mana skill raised - is kept aside
    /// for the return, and the maximum stays 0; true when it was. The original writes it to the same place
    /// (UW.EXE 0x81305, player_compute, SKILLS.C).
    /// </summary>
    public bool KeepAsideOnLevel7(int maxMana)
    {
        if (!level7Drained)
        {
            return false;
        }

        level7SavedMaxMana = maxMana;
        return true;
    }

    public void StopAllSpells()
    {
        for (int i = activeSpells.Count - 1; i >= 0; --i)
        {
            RemoveSpell(i);
        }
    }

    private Rect gr;
    private readonly GUIStyle style = new();

    private readonly Dictionary<int, Texture2D> bubbleMap = new();

    /// <summary>
    /// Maps physical letter keys to rune slots (24 runes; no X/Z). Y selects Ylem (index 23).
    /// </summary>
    private static int KeyCodeToRuneIndex(KeyCode keyCode)
    {
        if (keyCode >= KeyCode.A && keyCode <= KeyCode.W)
            return keyCode - KeyCode.A;
        if (keyCode == KeyCode.Y)
            return 23;
        return -1;
    }

    /// <summary>The letter that types a rune: A to W in order, then Y for Ylem.</summary>
    private static char RuneKey(int rune)
    {
        return rune == 23 ? 'Y' : (char)('A' + rune);
    }

    /// <summary>
    /// Lays a rune, or a gap, on the shelf. A full shelf shifts left and drops its first entry, as
    /// the original does (UW.EXE 0x78bae, the shift at 0x78c80).
    /// </summary>
    private void LayOnShelf(int rune)
    {
        if (castASpellWithTheseRunes)
        {
            spellInProgress.Clear();
            castASpellWithTheseRunes = false;
        }

        if (spellInProgress.Count == MaxRunesOnShelf)
        {
            spellInProgress.RemoveAt(0);
        }

        spellInProgress.Add(rune);
        Utils.PlayClip2d(moveToRune);
    }

    /// <summary>Typing needs a rune to type: a rune bag with at least one rune in it.</summary>
    private bool CanStartTypingRunes()
    {
        PlayerObject player = PlayerObject.Player;
        if (player == null
            || !PlayerPanelState.ArePanelsAvailable
            || (player.controlsDisabled & ~(EControlMask.Magic | EControlMask.Inventory)) != 0
            || Conversations.runningConversation != null
            || MapScreen.IsMapScreenVisible())
        {
            return false;
        }

        RefreshRunestones();
        return System.Array.IndexOf(hasRunestone, true) >= 0;
    }

    private void StartTypingRunes()
    {
        typingRunes = true;
        typingKeysHeld = false;

        // the magic panel takes over from whatever panel was open, the stats one included
        if (PlayerPanelState.ActivePanel == EPlayerPanel.Inventory)
        {
            Inventory.HidePanel(fromUserToggle: false);
        }

        StatsPanel.sStatsPanel?.Hide();
        if (PlayerPanelState.ActivePanel != EPlayerPanel.Magic)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.Magic);
        }

        // the game's own keys are off while typing: W, A, S and D are runes here, not steps
        PlayerObject.DisableControls(EControlMask.Keyboard, true);
    }

    private void StopTypingRunes()
    {
        typingRunes = false;
        typingKeysHeld = true;
    }

    /// <summary>Gives the game its keys back once the key that ended typing is up.</summary>
    private void ReleaseTypingKeys()
    {
        Keyboard kb = GameInput.CurrentKeyboard;
        bool endKeyDown = kb != null
                          && (kb.escapeKey.isPressed || kb.escapeKey.wasPressedThisFrame
                              || kb.enterKey.isPressed || kb.enterKey.wasPressedThisFrame
                              || kb.numpadEnterKey.isPressed || kb.numpadEnterKey.wasPressedThisFrame);
        if (!endKeyDown)
        {
            typingKeysHeld = false;
            PlayerObject.DisableControls(EControlMask.Keyboard, false);
        }
    }

    /// <summary>
    /// Runes typed on the keyboard, ours. Enter starts typing and opens the magic panel; a letter
    /// lays its rune, A to W and Y for Ylem; Space lays a gap; Backspace takes the last rune back,
    /// with any gap it leaves at the end; Enter casts and stops; Esc stops, leaving the runes on the
    /// shelf and the panel open. Kweepa's first version
    /// typed straight into the open panel, and was taken out because the letters are also WASD.
    /// Handled in OnGUI, after every Update of the frame, so the Esc or Enter that ends typing is
    /// not read again by the panels' own keys once the keyboard is given back.
    /// </summary>
    private void HandleRuneTypingGui()
    {
        Event e = Event.current;
        if (e.type == EventType.KeyUp)
        {
            heldTypingKeys.Remove(e.keyCode);
            return;
        }
        if (e.type != EventType.KeyDown)
        {
            return;
        }

        KeyCode k = e.keyCode;
        if ((k == KeyCode.Return || k == KeyCode.KeypadEnter) && e.alt)
        {
            // Alt-Enter is the fullscreen switch: it neither starts typing nor casts (mod 740)
            return;
        }

        // IMGUI sends KeyDown again at the system's key repeat while a key is held: a held Enter
        // started typing, cast, and started again, and a held letter filled the shelf. A key taken is
        // ignored until it is up; Backspace keeps its repeat, to take a row of runes back.
        if (k != KeyCode.Backspace && heldTypingKeys.Contains(k))
        {
            if (typingRunes)
            {
                e.Use();
            }
            return;
        }

        if (!typingRunes)
        {
            if ((k == KeyCode.Return || k == KeyCode.KeypadEnter) && CanStartTypingRunes())
            {
                StartTypingRunes();
                heldTypingKeys.Add(k);
                e.Use();
            }

            return;
        }

        if (k != KeyCode.None)
        {
            heldTypingKeys.Add(k);
        }

        switch (k)
        {
        case KeyCode.Return:
        case KeyCode.KeypadEnter:
            StopTypingRunes();
            TryCastFromSpellRunes();
            break;
        case KeyCode.Escape:
            StopTypingRunes();
            break;
        case KeyCode.Space:
            // shifts the runes left and drops the first, leaving no gap of its own: A B, Space,
            // C, D is B C D
            if (spellInProgress.Count > 0)
            {
                spellInProgress.RemoveAt(0);
                Utils.PlayClip2d(moveToEmpty);
            }
            break;
        case KeyCode.Backspace:
            if (spellInProgress.Count > 0)
            {
                spellInProgress.RemoveAt(spellInProgress.Count - 1);
                Utils.PlayClip2d(clearSpell);
            }
            break;
        default:
            int rune = KeyCodeToRuneIndex(k);
            if (rune < 0)
            {
                return;
            }

            if (hasRunestone[rune])
            {
                LayOnShelf(rune);
            }
            break;
        }

        e.Use();
    }

    private void UpdateMagicGridHover(float invPosition)
    {
        magicGridHoverRuneIndex = -1;
        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            return;

        Vector2 guiMouse = UiScale.ToRef(GuiInput.MousePositionGuiSpace);
        for (int i = 0; i < 24; ++i)
        {
            if (!hasRunestone[i])
                continue;
            Texture2D tex = DataLoader.sDataLoader.objTex[232 + i];
            float rw = 3 * tex.width;
            float rh = 3.6f * tex.height;
            Rect r = new Rect(invPosition + 54 * (i % 4) + 21, PanelTop + 18 + 53 * (i / 4), rw, rh);
            if (r.Contains(guiMouse))
            {
                magicGridHoverRuneIndex = i;
                return;
            }
        }
    }

    private void HandleMagicRuneGuiMouse(float invPosition)
    {
        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            return;
        if (Event.current.type != EventType.MouseDown || Event.current.button != 0)
            return;
        Vector2 m = UiScale.ToRef(GuiInput.PointerPosition(Event.current));

        Texture2D panelTex = DataLoader.sDataLoader.panelsTex[1];
        float panelW = 3 * panelTex.width;

        // Click current spell runes (bottom row) -> cast
        if (spellInProgress.Count > 1)
        {
            for (int i = 0; i < spellInProgress.Count; ++i)
            {
                int ri = spellInProgress[i];
                Texture2D stex = DataLoader.sDataLoader.objTex[232 + ri];
                float rw = 3 * stex.width;
                float rh = 3.6f * stex.height;
                Rect spellRuneRect = new Rect(invPosition + PanelShelfX + PanelShelfSlot * i, PanelTop + 414, rw, rh);
                if (!spellRuneRect.Contains(m))
                    continue;
                TryCastFromSpellRunes();
                GuiInput.MarkPrimaryClickConsumed();
                Event.current.Use();
                return;
            }
        }

        for (int i = 0; i < 24; ++i)
        {
            if (!hasRunestone[i])
                continue;
            Texture2D tex = DataLoader.sDataLoader.objTex[232 + i];
            float rw = 3 * tex.width;
            float rh = 3.6f * tex.height;
            Rect r = new Rect(invPosition + 54 * (i % 4) + 21, PanelTop + 18 + 53 * (i / 4), rw, rh);
            if (!r.Contains(m))
                continue;
            LayOnShelf(i);
            Event.current.Use();
            return;
        }

        // Bottom bar [R]->[bag]: clear spell
        if (spellInProgress.Count > 0)
        {
            Rect clearBarRect = new Rect(invPosition + 63f, PanelTop + 343f, 123f, 52f);
            if (clearBarRect.Contains(m))
            {
                spellInProgress.Clear();
                Utils.PlayClip2d(clearSpell);
                Event.current.Use();
            }
        }

        {
            Rect todoClickRect = new Rect(invPosition + 7f, PanelTop + 373f, 54f, 85f);
            if (todoClickRect.Contains(m))
            {
                Messages.Add(HudInfo.Mana());
                Event.current.Use();
                return;
            }
        }
    }

    /// <summary>Draws tex at a rect in reference pixels (UiScale), as everything in the panel and the HUD row is laid out.</summary>
    private void DrawTex(float x, float y, float w, float h, Texture tex)
    {
        gr = UiScale.R(x, y, w, h);
        UiScale.DrawTexture(gr, tex);
    }

    private readonly Dictionary<Texture2D, Texture2D> greyTextures = new();

    /// <summary>A grey copy of a flask's picture, made once: each pixel's luminance, its alpha kept.</summary>
    private Texture2D Grey(Texture2D tex)
    {
        if (!greyTextures.TryGetValue(tex, out Texture2D grey))
        {
            Color[] pix = tex.GetPixels();
            for (int i = 0; i < pix.Length; ++i)
            {
                float l = pix[i].grayscale;
                pix[i] = new Color(l, l, l, pix[i].a);
            }
            grey = new Texture2D(tex.width, tex.height)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            grey.SetPixels(pix);
            grey.Apply();
            greyTextures.Add(tex, grey);
        }
        return grey;
    }

    private void DrawFlask(int x, int flaskY, int type, int numSegs, float bubbles, bool grey = false)
    {
        // draw flask
        int y = flaskY;
        {
            Texture2D tex = grey ? Grey(flaskCopy) : flaskCopy;
            DrawTex(x, y - 3 * tex.height + 21, 3 * tex.width, 3 * tex.height, tex);
        }
        if (numSegs > 0)
        {
            for (int i = 0; i < numSegs; ++i)
            {
                Texture2D tex = DataLoader.sDataLoader.flasksTex[25 * type + i];
                if (grey)
                {
                    tex = Grey(tex);
                }
                DrawTex(x, y, 3 * tex.width, 3 * tex.height, tex);
                if (i < numSegs - 1)
                {
                    y -= 3 * flaskOffsets[i];
                }
            }

#if true
            // draw masked out bubbles
            if (bubbles > 0.0f && numSegs > 0)
            {
                int bubbleIndex = ((int)(6 * bubbles)) % 12;
                int bubbleTexIndex = 25 * type + 13 + bubbleIndex;
                int maskTexIndex = 25 * type + numSegs - 1;
                int key = bubbleTexIndex + (maskTexIndex << 9);
                if (!bubbleMap.TryGetValue(key, out Texture2D maskedBubbleTex))
                {
                    Texture2D bubbleTex = DataLoader.sDataLoader.flasksTex[bubbleTexIndex];
                    Texture2D maskTex = DataLoader.sDataLoader.flasksTex[maskTexIndex];
                    maskedBubbleTex = new Texture2D(bubbleTex.width, Mathf.Min(bubbleTex.height, maskTex.height));
                    Color[] bubblePix = bubbleTex.GetPixels();
                    Color[] maskPix = maskTex.GetPixels();
                    for (int i = 1; i <= Mathf.Min(bubblePix.Length, maskPix.Length); ++i)
                    {
                        // upside down so pull from end (^ means index from end)
                        bubblePix[^i].a = maskPix[^i].a;
                    }

                    maskedBubbleTex.SetPixels(bubblePix);
                    maskedBubbleTex.wrapMode = TextureWrapMode.Clamp;
                    maskedBubbleTex.filterMode = FilterMode.Point;
                    maskedBubbleTex.Apply();
                    
                    bubbleMap.Add(key, maskedBubbleTex);
                }

                Texture2D bubble = grey ? Grey(maskedBubbleTex) : maskedBubbleTex;
                DrawTex(x, y, 3 * bubble.width, 3 * bubble.height, bubble);
            }
#endif

            // draw the base on top
            {
                Texture2D tex = grey ? Grey(flaskBase) : flaskBase;
                DrawTex(x, flaskY - 3 * tex.height + 21, 3 * tex.width, 3 * tex.height, tex);
            }
        }
    }

    /// <summary>
    /// The shelf, cut once out of MAIN.BYT. ReadBYT stores the file's top row at the top of the
    /// texture, y = 199, so the plate's rows start at 200 - y - height.
    /// </summary>
    private Texture2D GetRuneShelf()
    {
        if (runeShelf == null)
        {
            Texture2D screen = GraphicsLoader.ReadBYT("../Data/main.byt");
            RectInt r = RuneShelfSource;
            runeShelf = new Texture2D(r.width, r.height, TextureFormat.RGB24, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            runeShelf.SetPixels(screen.GetPixels(r.x, 200 - r.y - r.height, r.width, r.height));
            runeShelf.Apply();
            Destroy(screen);
        }

        return runeShelf;
    }

    /// <summary>
    /// Whether the HUD's rune shelf and active spells take a click: only while a panel is open, since
    /// with none the mouse looks around.
    /// </summary>
    /// <summary>Whether the HUD's pictures take the mouse's clicks: while a panel is open; with none, the mouse looks around.</summary>
    public static bool HudTakesClicks()
    {
        bool panelOpen = PlayerPanelState.ActivePanel != EPlayerPanel.None
                         || (StatsPanel.sStatsPanel != null && StatsPanel.sStatsPanel.ShouldDismissWithEscape());
        return panelOpen
               && (PlayerObject.Player.controlsDisabled
                   & (EControlMask.Map | EControlMask.SaveLoad | EControlMask.Conversation | EControlMask.Cutscene)) == 0;
    }

    /// <summary>
    /// The rune shelf at the given place, HudRowHeight tall, with the runes laid on it. A click on
    /// it casts them, as in the original, whose manual says "left-click on the runes on the rune
    /// shelf, regardless of whether your rune bag is open or closed". Here only while a panel is
    /// open: with none, the mouse looks around.
    /// </summary>
    private void DrawRuneShelf(float x, float y)
    {
        Texture2D shelf = GetRuneShelf();
        Rect shelfRect = new Rect(x, y, RuneShelfWidth, HudRowHeight);
        DrawTex(shelfRect.x, shelfRect.y, shelfRect.width, shelfRect.height, shelf);

        if (HudTakesClicks())
        {
            GuiInput.RegisterBlockingRect(UiScale.R(shelfRect));
            if (GameInput.LastActiveDevice != GameInputDevice.Gamepad && GuiInput.TryConsumeClickInRect(UiScale.R(shelfRect)))
            {
                TryCastFromSpellRunes();
            }
        }

        for (int i = 0; i < spellInProgress.Count; ++i)
        {
            Texture2D tex = DataLoader.sDataLoader.objTex[232 + spellInProgress[i]];
            // only the stone: the top-left RuneStone pixels of the image, whose top is v = 1
            Rect stone = new Rect(0, 1 - (float)RuneStone / tex.height, (float)RuneStone / tex.width, (float)RuneStone / tex.height);
            UiScale.DrawTextureWithTexCoords(
                UiScale.R(x + RuneShelfEdgeX + (RuneOnShelfWidth + RuneShelfGapPixels) * i, y + RuneShelfEdgeY,
                          RuneOnShelfWidth, RuneOnShelfHeight),
                tex, stone);
        }
    }

    private Texture2D GetSpellIcon(int spellIndex)
    {
        return SpellIcons.Get(spells[spellIndex].icon);
    }

    /// <summary>
    /// Draws an icon at a whole scale, centred in the box of a 16 x 18 cell at that scale whose top
    /// left is at x, y; its corner is rounded to a whole pixel, so at a scale of the interface of 1
    /// every pixel of the icon is scale screen pixels wide. Its edge is softened, so it blends into
    /// the view (UiScale.SoftCopy()). See SpellIconScale.
    /// </summary>
    private void DrawIcon(float x, float y, int scale, Texture2D tex)
    {
        if (tex == null)
        {
            return;
        }

        float width = scale * tex.width, height = scale * tex.height;
        float left = Mathf.Round(x + (scale * IconCellWidth - width) / 2);
        float top = Mathf.Round(y + (scale * IconCellHeight - height) / 2);
        // the soft outline at Smooth only (the setting Pixel art)
        Texture2D soft = UiScale.PixelArt == UiScale.EPixelArt.Smooth ? UiScale.SoftCopy(tex, scale) : null;
        if (soft != null)
        {
            DrawTex(left - UiScale.SoftEdge, top - UiScale.SoftEdge, soft.width, soft.height, soft);
        }
        else
        {
            DrawTex(left, top, width, height, tex);
        }
    }

    /// <summary>
    /// A gauge with its top at x, y: a white line left long, over a dark track full long, both on
    /// a black line. See GaugeHeight.
    /// </summary>
    private void DrawGauge(float x, float y, float full, float left)
    {
        left = Mathf.Min(left, full);
        Color previousGuiColor = GUI.color;
        GUI.color = Color.black;
        DrawTex(x, y + GaugeHeight, full, GaugeShadow, Texture2D.whiteTexture);
        GUI.color = GaugeTrackColor;
        DrawTex(x + left, y, full - left, GaugeHeight, Texture2D.whiteTexture);
        GUI.color = previousGuiColor;
        if (left > 0)
        {
            DrawTex(x, y, left, GaugeHeight, Texture2D.whiteTexture);
        }
    }

    /// <summary>Where the stamina gauge's track runs, centred on the screen: from x, full long.</summary>
    private static void StaminaGaugeSpan(out float x, out float full)
    {
        float pixelsPerSecond = StaminaGaugeFullWidth / PlayerObject.MaxSprintSeconds;
        full = Mathf.Round(pixelsPerSecond * Mathf.Min(PlayerObject.Player.SprintSecondsFull, PlayerObject.MaxSprintSeconds));
        x = Mathf.Round((UiScale.Width - full) / 2);
    }

    /// <summary>
    /// The stamina gauge, centred on the screen and standing on bottom, as long as DrawGauge()'s but
    /// with the white in the middle and the track on both sides of it. Drawn only while the bar is
    /// not full, and for StaminaGaugeHoldSeconds after it fills, then faded out over
    /// StaminaGaugeFadeSeconds. See StaminaGaugeFullWidth.
    /// </summary>
    private void DrawStaminaGauge(float bottom)
    {
        PlayerObject player = PlayerObject.Player;
        // a tired player's gauge is full at its cap (Needs.StaminaCap)
        float cap = Needs.StaminaCap;
        if (player.stamina < cap)
        {
            staminaLastNotFullTime = Time.time;
        }
        float sinceFull = Time.time - staminaLastNotFullTime;
        float alpha = 1f - Mathf.Clamp01((sinceFull - StaminaGaugeHoldSeconds) / StaminaGaugeFadeSeconds);
        if (alpha <= 0f)
        {
            return;
        }

        StaminaGaugeSpan(out float x, out float full);
        float pixelsPerSecond = StaminaGaugeFullWidth / PlayerObject.MaxSprintSeconds;
        float left = Mathf.Min(Mathf.Round(pixelsPerSecond * player.SprintSecondsLeft), full);
        // the track on each side whole pixels, and the same on both
        float side = Mathf.Ceil((full - left) / 2);
        left = full - 2 * side;
        // what tiredness takes, dark red at the two outer ends of the track
        float lost = Mathf.Min(Mathf.Round(full * (1f - cap) / 2), side);
        float y = bottom - GaugeShadow - GaugeHeight;

        Color previousGuiColor = GUI.color;
        GUI.color = new Color(0, 0, 0, alpha);
        DrawTex(x, y + GaugeHeight, full, GaugeShadow, Texture2D.whiteTexture);
        if (side > 0)
        {
            GUI.color = new Color(GaugeTrackColor.r, GaugeTrackColor.g, GaugeTrackColor.b, GaugeTrackColor.a * alpha);
            DrawTex(x + lost, y, side - lost, GaugeHeight, Texture2D.whiteTexture);
            DrawTex(x + full - side, y, side - lost, GaugeHeight, Texture2D.whiteTexture);
        }
        if (lost > 0)
        {
            GUI.color = new Color(UiScale.HinderedRed.r, UiScale.HinderedRed.g, UiScale.HinderedRed.b, alpha);
            DrawTex(x, y, lost, GaugeHeight, Texture2D.whiteTexture);
            DrawTex(x + full - lost, y, lost, GaugeHeight, Texture2D.whiteTexture);
        }
        if (left > 0)
        {
            GUI.color = new Color(previousGuiColor.r, previousGuiColor.g, previousGuiColor.b, previousGuiColor.a * alpha);
            DrawTex(x + side, y, left, GaugeHeight, Texture2D.whiteTexture);
        }
        GUI.color = previousGuiColor;
    }

    public void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.Magic;

        if (PlayerObject.HudHidden)
        {
            return;
        }

        HandleRuneTypingGui();

        ScrubUpFlaskTextures();

        style.font = font;
        style.fontSize = 20;
        style.normal.textColor = Color.yellow;

        // draw active spells, stacked up from just above the rune shelf
        bool hudTakesClicks = HudTakesClicks() && GameInput.LastActiveDevice != GameInputDevice.Gamepad;
        int dispelled = -1;
        for (int i = 0; i < activeSpells.Count; ++i)
        {
            SSpell spell = spells[activeSpells[i].spell];
            Texture2D tex = GetSpellIcon(activeSpells[i].spell);
            float y = UiScale.Height - HudRowFromBottom - 4 - 64 * (i + 1);
            // the box centred where the 64 x 64 slot was
            float boxX = HudRowX + (TimedIconSlot - SpellIconScale * IconCellWidth) / 2;
            float boxY = y + (TimedIconSlot - SpellIconScale * IconCellHeight) / 2;
            DrawIcon(boxX, boxY, SpellIconScale, tex);
            GUI.Label(UiScale.R(HudRowX + 68, y + 20, 100, 20), spell.name, UiScale.Style(style));
            float fullTime = activeSpells[i].fullTime > 0 ? activeSpells[i].fullTime : spell.duration;
            DrawGauge(HudRowX + 68, y + 50, SpellGaugeWidth,
                Mathf.Round(SpellGaugeWidth * Mathf.Min(activeSpells[i].time / fullTime, 1)));

            if (i == activeSpellCursor && tex != null)
            {
                // the panel's rune cursor, scaled from the rune it frames, 48 x 57.6, to the icon's box
                float sx = SpellIconScale * IconCellWidth / 48f, sy = SpellIconScale * IconCellHeight / 57.6f;
                DrawTex(boxX - 3 * sx, boxY - 2 * sy,
                    3 * cursor.width * sx, 3.6f * cursor.height * sy, cursor);
            }

            // The left button dispels the spell, the right one tells how long it holds, as in the
            // original (UW.EXE 0x78d09 (try_clear, RUNES.C)).
            Rect iconRect = new Rect(HudRowX, y, 64, 64);
            if (hudTakesClicks)
            {
                int button = HudInfo.Click(UiScale.R(iconRect));
                if (button == 0)
                {
                    dispelled = i;
                }
                else if (button == 1)
                {
                    Messages.Add(HudInfo.ActiveSpell(ActiveSpellName(activeSpells[i].spell), activeSpells[i].time));
                }
            }
        }
        if (dispelled >= 0)
        {
            DispelSpell(dispelled);
        }

        {
            // The worn icons sat 64 apart, which left 21 pixels between two 48 tall icons once they
            // were drawn their own width; about half of that is enough, and whole, so every box
            // starts on a whole pixel.
            const float wornIconGap = 11;
            // after the rune shelf, with the gap there is between two icons
            float wornLeft = HudRowX + RuneShelfWidth + wornIconGap;
            float wornTop = UiScale.Height - HudRowFromBottom;

            // An icon that would reach over the stamina gauge's track is drawn small, whether the
            // gauge shows or not, so its size goes with the screen's width and Acrobat and does
            // not jump when a sprint starts. See WornIconSmallScale.
            float gaugeX = float.PositiveInfinity, gaugeFull = 0;
            if (PlayerInput.Sprint)
            {
                StaminaGaugeSpan(out gaugeX, out gaugeFull);
            }
            // A click on a worn icon, with either button, prints what it is: ours (mod 2200, the user's
            // request of 8 December 2026). The original shows no icon for what is worn.
            void DrawWornIcon(Texture2D tex, string name)
            {
                bool overGauge = wornLeft + SpellIconScale * IconCellWidth > gaugeX && wornLeft < gaugeX + gaugeFull;
                int scale = overGauge ? WornIconSmallScale : SpellIconScale;
                // centred in the row, or in the part of it above the gauge
                float space = overGauge ? RowAboveGaugeHeight : HudRowHeight;
                float top = wornTop + (space - scale * IconCellHeight) / 2;
                DrawIcon(wornLeft, top, scale, tex);
                if (hudTakesClicks
                    && HudInfo.Click(UiScale.R(wornLeft, top, scale * IconCellWidth, scale * IconCellHeight)) >= 0)
                {
                    Messages.Add(name);
                }
                wornLeft += scale * IconCellWidth + wornIconGap;
            }

            // Only the stronger of the two protections counts (GetResistances()), so only it is shown.
            bool greaterProtectionShown = IsSpellKnownActive(ESpell.GreaterMagicProtection);
            foreach (SPermanentSpell spell in permanentSpells)
            {
                if (IsPermanentSpellKnown(spell)
                    && !(spell.spell == ESpell.MagicProtection && greaterProtectionShown))
                {
                    int icon = spells[(int)spell.spell].icon;
                    if (icon >= 0)
                    {
                        DrawWornIcon(SpellIcons.Get(icon), spells[(int)spell.spell].name);
                    }
                }
            }

            // The dragon skin boots are no enchantment: PlayerObject checks for them by type to stop
            // the lava, so they are not among the permanent spells. Nothing to identify on them.
            if (Inventory.sInv != null && Inventory.sInv.Wearing(EObjectType.DragonskinBoots))
            {
                DrawWornIcon(SpellIcons.Get(SpellIcons.LavaResistance), DataLoader.GetCleanedObjectName(EObjectType.DragonskinBoots));
            }
        }

        // no sprint, no gauge
        if (PlayerInput.Sprint)
        {
            DrawStaminaGauge(UiScale.Height - PlayerPanelState.PanelMargin);
        }

        if (lerpIn > 0.01f)
        {
            GuiInput.RegisterBlockingRect(GetPanelGuiRectForOutsideClick());

            const float kExtendedInvPosition = 16 + 4 * 60;
            float invPosition = lerpIn * kExtendedInvPosition - kExtendedInvPosition + PlayerPanelState.PanelMargin;

            if (!MapScreen.IsMapScreenVisible())
            {
                UpdateMagicGridHover(invPosition);
                HandleMagicRuneGuiMouse(invPosition);
            }

            // background
            {
                Texture2D tex = DataLoader.sDataLoader.panelsTex[1];
                UiScale.DrawArt(invPosition, PanelTop, tex, 3, 3.6f);
            }

            // draw owned runes
            for (int i = 0; i < 24; ++i)
            {
                if (hasRunestone[i])
                {
                    Texture2D tex = DataLoader.sDataLoader.objTex[232 + i];
                    UiScale.DrawArt(invPosition + 54 * (i % 4) + 21, PanelTop + 18 + 53 * (i / 4), tex, 3, 3.6f);
                    if (typingRunes)
                    {
                        // the key that types it, in the bottom right corner of the stone
                        style.fontSize = 16;
                        TextAnchor previousAlignment = style.alignment;
                        Color previousColour = style.normal.textColor;
                        style.alignment = TextAnchor.LowerRight;
                        style.normal.textColor = Color.white;
                        Utils.DropShadowText(RuneKey(i).ToString(), invPosition + 54 * (i % 4) + 21 - 2,
                            PanelTop + 18 + 53 * (i / 4), 3 * RuneStone, 3.6f * RuneStone, style);
                        style.alignment = previousAlignment;
                        style.normal.textColor = previousColour;
                    }
                }
            }

            if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                // draw cursor, unless it is down on the active spells or on the spell list
                if (activeSpellCursor < 0 && listCursor < 0)
                {
                    UiScale.DrawArt(invPosition + 54 * (index % 4) + 21 - 3, PanelTop + 18 + 53 * (index / 4) - 2, cursor, 3, 3.6f);

                    if (hasRunestone[index])
                    {
                        style.fontSize = 16;
                        GUI.Label(UiScale.R(invPosition + 5, PanelTop, 100, 20), DataLoader.GetCleanedObjectName(EObjectType.RunestoneAn + index), UiScale.Style(style));
                    }
                }
            }
            else if (magicGridHoverRuneIndex >= 0 && hasRunestone[magicGridHoverRuneIndex])
            {
                style.fontSize = 16;
                GUI.Label(UiScale.R(invPosition + 5, PanelTop, 100, 20),
                    DataLoader.GetCleanedObjectName(EObjectType.RunestoneAn + magicGridHoverRuneIndex), UiScale.Style(style));
            }

            // draw current spell runes
            for (int i = 0; i < spellInProgress.Count; ++i)
            {
                Texture2D tex = DataLoader.sDataLoader.objTex[232 + spellInProgress[i]];
                UiScale.DrawArt(invPosition + PanelShelfX + PanelShelfSlot * i, PanelTop + 414, tex, 3, 3.6f);
                style.fontSize = 16;
                GUI.Label(UiScale.R(invPosition + PanelShelfX + 6 + PanelShelfSlot * i, PanelTop + 460, 40, 20), runeShortNames[spellInProgress[i]], UiScale.Style(style));
            }

            if (lerpIn > 0.02f && GameInput.LastActiveDevice == GameInputDevice.Gamepad)
            {
                style.fontSize = 16;
                int sz = 24;

                if (activeSpellCursor >= 0 || (listCursor < 0 && hasRunestone[index]))
                {
                    PadGlyphs.DrawBound(UiScale.R(invPosition + 60, PanelTop + 484, sz, sz), GameActions.PadMagic.Select);
                    GUI.Label(UiScale.R(invPosition + 90, PanelTop + 484, 100, 60),
                        activeSpellCursor >= 0 ? "Dispel" : "Select", UiScale.Style(style));
                }
                if (spellInProgress.Count > 1)
                {
                    PadGlyphs.DrawBound(UiScale.R(invPosition + 140, PanelTop + 484, sz, sz), GameActions.PadMagic.Cast);
                    GUI.Label(UiScale.R(invPosition + 170, PanelTop + 484, 100, 60), "Cast", UiScale.Style(style));
                }
                if (spellInProgress.Count > 0)
                {
                    PadGlyphs.DrawBound(UiScale.R(invPosition + 50, PanelTop + 344, sz, sz), GameActions.PadMagic.Clear);
                }
            }

            if (Cheats.sCheats.showSpellIcons)
            {
                float x = invPosition;
                for (int i = 0; i < spells.Count; ++i)
                {
                    if (spells[i].icon != -1)
                    {
                        Texture2D tex = GetSpellIcon(i);
                        DrawTex(x, PanelTop + 570, 3 * tex.width, 3.6f * tex.height, tex);
                        x += 60;
                    }
                }
            }

            spellListPanel ??= new SpellListPanel();
            spellListPanel.Draw(lerpIn, GetSpellListEntries(), font, runeFont);
            DrawHelpScrolls(invPosition);
        }

        // for now draw health flask here
        if ((PlayerObject.Player.controlsDisabled & EControlMask.Cutscene) == 0)
        {
            // at most the 13 segments there are pictures for: a test character or an edited save can have
            // more points than the maximum
            int manaSegs = FlaskSegments(PlayerData.sData.mana, PlayerData.sData.maxMana);
            // grey where a spell would be refused, so that the player sees it before he casts: ours, the
            // original says nothing until a cast fails (the user's choice of 29 November 2026, fix 123)
            bool magicForbidden = IsMagicForbiddenAt(PlayerObject.Player.transform.position);
            // the flasks stand on the bottom of the row, like the shelf, the worn spells and the
            // compass: DrawFlask() draws the base down to flaskY + 21
            int flaskY = Mathf.RoundToInt(UiScale.Height) - (int)(HudRowFromBottom - HudRowHeight) - 21;
            DrawFlask(PlayerPanelState.PanelMargin, flaskY, 1, manaSegs, manaBubbleTime, magicForbidden);
            DrawRuneShelf(HudRowX, UiScale.Height - HudRowFromBottom);

            int numSegs = PlayerData.sData.vitality > 0 ? FlaskSegments(PlayerData.sData.hp, PlayerData.sData.vitality) : 13;
            int type = PlayerData.sData.poison > 0 ? 2 : 0;
            float vitalityX = Mathf.RoundToInt(UiScale.Width - PlayerPanelState.PanelMargin - FlaskWidth);
            DrawFlask((int)vitalityX, flaskY, type, numSegs, vitalityBubbleTime);

            // A click on a flask, with either button, prints its points, as in the original (UW.EXE 0x261ff
            // (flask_info, INTERACT.C)); its chain, which flips the inventory to the statistics, is not here.
            if (hudTakesClicks)
            {
                float flaskHeight = 3 * flaskCopy.height;
                float flaskTop = flaskY + 21 - flaskHeight;
                if (HudInfo.Click(UiScale.R(PlayerPanelState.PanelMargin, flaskTop, FlaskWidth, flaskHeight)) >= 0)
                {
                    Messages.Add(HudInfo.Mana());
                }
                if (HudInfo.Click(UiScale.R(vitalityX, flaskTop, FlaskWidth, flaskHeight)) >= 0)
                {
                    Messages.Add(HudInfo.Vitality());
                }
            }
        }
    }
    
    public MagicSaveData SaveToData()
    {
        MagicSaveData saveData = new MagicSaveData
        {
            lastWorldTick = this.lastWorldTick,
            worldTicks = this.worldTicks,
            level7Drained = this.level7Drained,
            level7SavedMaxMana = this.level7SavedMaxMana,
        };

        saveData.castSpells = new bool[castSpells.Length];
        for (int i = 0; i < castSpells.Length; i++)
        {
            saveData.castSpells[i] = castSpells[i];
        }

        saveData.learnedSpells = (bool[])learnedSpells.Clone();
        
        // Save active spells
        foreach (SActiveSpell activeSpell in activeSpells)
        {
            saveData.activeSpells.Add(new SActiveSpell
            {
                spell = activeSpell.spell,
                time = activeSpell.time,
                fullTime = activeSpell.fullTime
            });
        }

        // A readied spell is not kept, from the runes or a wand: it is cast or readied again after the
        // load. The waits are, so that a save and a load do not skip them.
        saveData.castWait = Mathf.Max(0.0f, timeBeforeCanCastAgain);
        saveData.itemSpellWait = Mathf.Max(0.0f, timeBeforeItemSpellAgain);

        saveData.runeShelf = spellInProgress.ToArray();
        
        return saveData;
    }

    public void LoadFromData(MagicSaveData data)
    {
        if (data == null) return;

        // a load rebuilds the worn effects (UW.EXE 0x7e444, FixPlayerEquips, from RestorePlayerInv, INVSAVE.C), and
        // the things carried before it are no measure of a change
        EquipmentRebuilt();
        arrangementWatched = false;
        
        // a save of an earlier build may hold a mark hours behind the clock, after a sleep: at most one tick is still due
        lastWorldTick = System.Math.Max(data.lastWorldTick, PlayerData.sData.gameTime - PlayerObject.WorldTickSeconds);
        marksSet = true;
        worldTicks = data.worldTicks;
        level7Drained = data.level7Drained;
        level7SavedMaxMana = data.level7SavedMaxMana;
        // The two waits come back as they were saved, so that a save and a load do not skip them. The
        // original zeroes them on a restore (lstime and nextSpellTime in UW.EXE 0x750ac, reset_game,
        // UWEDIT.C); here a quicksave and a quickload take a second. Never longer than a wait can be:
        // the longest after the runes is a second, a circle 1 spell at level 1, so 8 is a wide margin.
        timeBeforeCanCastAgain = Mathf.Clamp(data.castWait, 0.0f, 8.0f);
        timeBeforeItemSpellAgain = Mathf.Clamp(data.itemSpellWait, 0.0f, ItemSpellWait);
        // Nothing of the game being left: the last cast, whose runes the next one would wipe from the
        // loaded shelf, the spells learned there and not yet announced. And no readied spell, from the
        // runes or a wand: none is saved, and one readied in the game left is put away.
        castASpellWithTheseRunes = false;
        spellListAnnouncements.Clear();
        ClearMousePrimedSpellIfAny();

        mousePrimedSpellIndex = -1;
        mousePrimedSpellWasCritical = false;
        primedOnPad = false;
        SoftwareCursorOverlay.DefaultTextureOverride = null;

        for (int i = 0; i < castSpells.Length; i++)
        {
            castSpells[i] = data.castSpells != null && i < data.castSpells.Length && data.castSpells[i];
        }

        for (int i = 0; i < learnedSpells.Length; i++)
        {
            learnedSpells[i] = data.learnedSpells != null && i < data.learnedSpells.Length && data.learnedSpells[i];
        }
        
        // Clear and restore active spells
        activeSpells.Clear();
        if (data.activeSpells != null)
        {
            foreach (SActiveSpell savedSpell in data.activeSpells)
            {
                // a Roaming Sight is dropped: its view is not saved, and starting it again would let one cast look over
                // a level twice (the user's choice of 18 December 2026, fix 515); it came back with no view
                if (savedSpell.spell == (int)ESpell.RoamingSight)
                {
                    continue;
                }
                activeSpells.Add(new SActiveSpell
                {
                    spell = savedSpell.spell,
                    time = savedSpell.time,
                    fullTime = savedSpell.fullTime
                });
            }
        }

        // Restore the rune shelf. The limits are re-checked rather than trusted: three runes and
        // indices inside hasRunestone are the same constraints that apply when you lay the shelf
        // out by hand, so a hand edited or future version save cannot get the state into a shape
        // the rest of the class does not expect.
        // Deliberately NOT gated on hasRunestone. That array is rebuilt from the inventory in
        // RefreshRunestones(), which runs when the magic panel is opened, so at this point it may
        // not be populated yet and the shelf would always come back empty. Losing a rune while it
        // sits on the shelf is rare and harmless: you see the letter and the cast matches no spell.
        spellInProgress.Clear();
        if (data.runeShelf != null)
        {
            for (int i = 0; i < data.runeShelf.Length && spellInProgress.Count < MaxRunesOnShelf; i++)
            {
                int rune = data.runeShelf[i];
                if (rune >= 0 && rune < hasRunestone.Length)
                {
                    spellInProgress.Add(rune);
                }
            }
        }

        // Sync night vision greyscale (Color Grading) to loaded spell state — cast enables PP override; load must also clear it when NV is not in the save
        PostProcessVolume nightVisionVol = PlayerObject.Player?.GetComponentInChildren<PostProcessVolume>();
        if (nightVisionVol != null && nightVisionVol.profile.TryGetSettings(out ColorGrading nightVisionGrading))
        {
            nightVisionGrading.enabled.Override(IsSpellActive(ESpell.NightVision));
        }
    }
}
