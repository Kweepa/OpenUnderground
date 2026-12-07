using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public enum EInvSlot
{
    RightShoulder,
    Head,
    LeftShoulder,
    RightHand,
    Torso,
    LeftHand,
    Hands,
    RightFinger,
    Legs,
    LeftFinger,
    Feet,
    None
}

/// <summary>
/// The four body parts the original splits armour across, in its own order. A melee hit picks one
/// and the protection covering it is subtracted from the damage (UW.EXE 0x24dc1).
/// </summary>
public enum EBodyPart
{
    Torso,
    Arms,
    Legs,
    Head
}

public class Inventory : MonoBehaviour
{
    public Texture cursor;
    public Texture tradingLight;
    public Texture2D aButton;
    public Texture2D bButton;
    public Texture2D xButton;
    public Texture2D yButton;
    public Texture2D xButtonChargeRing;
    public Material xButtonChargeRingMaterial;

    public Texture2D inventoryMouseLeftHint;
    public Texture2D inventoryMouseRightHint;

    [Tooltip("I-beam for insertion gaps (assign on prefab). Drawn at 3× / 3.6× source pixels like other inventory icons.")]
    public Texture2D inventoryInsertCursor;

    public WeaponBase fistToSpawn;
    public WeaponBase fist;

    // the style for the carry weight number
    public GUIStyle carryStyle;

    // carryStyle is centred. The two ratings are drawn flush to their own side instead, the
    // defence against the left edge of the shield slot and the armour against the right.
    private GUIStyle ratingLeftStyle;
    private GUIStyle ratingRightStyle;

    // the style for the item labels
    public GUIStyle descriptionStyle;

    public AudioClip moveCursor;
    public AudioClip open;
    public AudioClip backOut;
    public AudioClip equip;
    public AudioClip unequip;
    public AudioClip place;
    public AudioClip slideIn;
    public AudioClip slideOut;
    public AudioClip combine;
    public AudioClip fail;
    public AudioClip throwClip;

    [System.Serializable]
    public struct CombinationSoundEntry
    {
        public EObjectTypeEntry object1;
        public EObjectTypeEntry object2;
        public AudioClip soundClip;
    }

    [SerializeField]
    public List<CombinationSoundEntry> combinationSounds = new ();

    [SerializeField, Min(0f)]
    [Tooltip("Seconds after holding a direction before the first repeated inventory cursor step.")]
    private float inventoryMoveRepeatInitialDelay = 0.25f;

    [SerializeField, Min(0f)]
    [Tooltip("Seconds between repeated inventory cursor steps while holding a direction.")]
    private float inventoryMoveRepeatInterval = 0.05f;

    public List<UUObject> inventory = new List<UUObject>();
    private float lerpIn;
    private float slideTarget;
    private static int panelSlideFrame = -1;
    private float holdTime;
    /// <summary>True last frame if slide was held open (inventory or trade HowMany); used to zero holdTime immediately on dismiss instead of ~2s countdown.</summary>
    private bool inventorySlideWasOpenLastFrame;
    private List<UUObject> stack = new List<UUObject>();
    private int index;
    private int viewIndex;
    private int equipSlot;
    private int tradeSlot;

    public UUObject[] tradeSlots = new UUObject[8];
    public bool[] tradeSlotSelected = new bool[8];


    public static Inventory sInv;

    /// <summary>Top of the panel; every place on it is measured from here.</summary>
    private const int PanelTop = PlayerPanelState.PanelMargin;

    /// <summary>How far the panel slides in: its width, 83 pixels at 3x, and the side margin.</summary>
    public const float InvSlide = PlayerPanelState.PanelMargin + 3 * 83;

    private int ix = 15;
    // 75 rows of the panel down, the top of the first row of slots, and the four rows the panel is lengthened by above it
    private int iy = PanelTop + 284;

    // The panel is four of its rows longer than the original's (mod 160): the rows 62-74, the leather between the
    // grey stones and the first row of slots, are drawn seventeen rows high, so the open container's picture above the
    // slots stands clear of the stone of the weight in hand. Everything below them moves down by PanelExtra.
    private const int PanelStretchFirst = 62;
    private const int PanelStretchRows = 13;
    private const int PanelExtraRows = 4;
    private const float PanelExtra = 3.6f * PanelExtraRows;

    // At its foot the panel is lengthened again by its own last 40 rows drawn over its last 4 (rows 74-113 at 110),
    // which makes room for two more rows of slots: 154 rows in all.
    private const int PanelArtRows = 114;
    private const int PanelFootFirst = 74;
    private const int PanelFootAt = PanelArtRows - 4;
    private const int LongPanelRows = PanelFootAt + PanelExtraRows + PanelArtRows - PanelFootFirst;

    private Texture2D longPanelTex;
    private Texture2D longPanelSource;

    /// <summary>
    /// The panel's picture as it is drawn, 154 rows, made once so that it is drawn as one picture (UiScale.DrawArt()):
    /// rows 0-61; the 13 rows 62-74 drawn as 17, four of them twice; rows 75-109; then rows 74-113, the foot. Null if
    /// the panel's picture cannot be read.
    /// </summary>
    private Texture2D LongPanelTexture(Texture2D panel)
    {
        if (longPanelTex != null && longPanelSource == panel)
        {
            return longPanelTex;
        }

        if (panel == null || !panel.isReadable || panel.height != PanelArtRows)
        {
            return null;
        }

        Color32[] source = panel.GetPixels32();
        int w = panel.width;
        Color32[] pixels = new Color32[w * LongPanelRows];
        const int stretchEnd = PanelStretchFirst + PanelStretchRows + PanelExtraRows;
        const int footStart = PanelFootAt + PanelExtraRows;
        for (int row = 0; row < LongPanelRows; ++row)
        {
            int from = row < PanelStretchFirst ? row
                : row < stretchEnd ? PanelStretchFirst + (row - PanelStretchFirst) * PanelStretchRows / (PanelStretchRows + PanelExtraRows)
                : row < footStart ? row - PanelExtraRows
                : PanelFootFirst + row - footStart;
            // the rows of a texture run bottom up, as GraphicsLoader flips them
            System.Array.Copy(source, (PanelArtRows - 1 - from) * w, pixels, (LongPanelRows - 1 - row) * w, w);
        }

        longPanelTex = new Texture2D(w, LongPanelRows, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        longPanelTex.SetPixels32(pixels);
        longPanelTex.Apply();
        longPanelSource = panel;
        return longPanelTex;
    }

    /// <summary>A picture of the original's art on the panel, 3 x 3.6 a pixel (UiScale.DrawArt()).</summary>
    private static void DrawArt(float x, float y, Texture tex)
    {
        UiScale.DrawArt(x, y, tex, 3, 3.6f);
    }

    /// <summary>The cursor's frame on a cell-sized rectangle.</summary>
    private void DrawCursorAt(Rect cell)
    {
        DrawArt(cell.x, cell.y, cursor);
    }

    /// <summary>An item taken up with the pad, small beside the cursor of the cell or slot at x, y.</summary>
    private static void DrawHeldPicture(float x, float y, Texture2D tex)
    {
        UiScale.DrawArt(x + 32, y - 1, tex, 2, 2.4f);
    }

    private int dx = 57;
    // the rows of slots 18 rows of the panel apart, as its art has them (66 put the fourth a row low)
    private float dy = 18 * 3.6f;

    // the small-window warning too, modal: its press does not reach the pack (SmallWindowWarning.BlocksInput)
    // and the sleep, which in the original is one call that takes no input (UW.EXE 0x81f8f, player_sleep, SKILLS.C)
    private const EControlMask InventoryModalUiMask = EControlMask.HowMany | EControlMask.RepairDialog | EControlMask.Warning
        | EControlMask.Resting;

    // Screens whose left clicks are their own: a click there does not throw the item on the mouse cursor. The game
    // menu, the map, a cutscene and the flute used to count as "outside the panel", and the click threw it.
    private const EControlMask CursorThrowOwnClicksMask =
        EControlMask.RepairDialog | EControlMask.SaveLoad | EControlMask.Map | EControlMask.Cutscene | EControlMask.Flute;

    private static bool IsInventoryModalUiBlocking(PlayerObject player) =>
        player != null && (player.controlsDisabled & InventoryModalUiMask) != 0;

    // Mouse UI support (used by PlayerPanelInput outside-click logic).
    public bool IsDraggingItemWithMouse =>
        mouseCursorCarriedPortable != null && GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard;

    /// <summary>
    /// Portable following the mouse pointer (ground pickup or inventory drag-off). Separate from gamepad <see cref="usingItem"/>.
    /// </summary>
    public UUObject mouseCursorCarriedPortable;

    /// <summary>Legacy name — true when a portable is held for cursor placement (not in any list).</summary>
    public bool IsWorldPickupUsingItem()
    {
        return mouseCursorCarriedPortable != null;
    }

    public void GetInventoryPanelLayout(out float panelLeft, out float invSlidePixels)
    {
        invSlidePixels = lerpIn * InvSlide;
        panelLeft = UiScale.Width - invSlidePixels;
    }

    private void RestoreBridgedCursorPortable(bool bridgedPortableFromCursor)
    {
        if (!bridgedPortableFromCursor || usingItem == null)
            return;
        mouseCursorCarriedPortable = usingItem;
        usingItem = null;
    }

    /// <summary>If the float was bridged into <see cref="usingItem"/> and code left an orphaned floated object, put it back on the mouse cursor.</summary>
    private void SealBridgedFloatIfUsingItemOrphaned(bool bridgedPortableFromCursor)
    {
        if (!bridgedPortableFromCursor || usingItem == null || FindObjectInInventory(usingItem) != null)
        {
            return;
        }

        mouseCursorCarriedPortable = usingItem;
        usingItem = null;
    }

    private static void NotifyTutorialMouseWorldPickupPlaced(bool fromCursorPortable)
    {
        if (fromCursorPortable)
        {
            TutorialManager.NotifyMouseInventoryItemPlaced();
        }
    }

    /// <summary>Click placement for <see cref="mouseCursorCarriedPortable"/> (world pickup / drag-off). Uses <see cref="usingItem"/> only internally for shared combine/equip paths.</summary>
    public bool TryHandleFloatingUsingItemClick(Vector2 guiMouse, float invPosition)
    {
        bool bridgedPortableFromCursor = false;
        if (mouseCursorCarriedPortable != null)
        {
            usingItem = mouseCursorCarriedPortable;
            mouseCursorCarriedPortable = null;
            bridgedPortableFromCursor = true;
        }

        if (usingItem == null || FindObjectInInventory(usingItem) != null)
        {
            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return false;
        }

        if (IsInventoryModalUiBlocking(PlayerObject.Player))
        {
            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return false;
        }

        if (lerpIn < 0.001f)
        {
            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return false;
        }

        if (Conversations.runningConversation != null)
        {
            if (TryGetTradeSlotUnderMouse(guiMouse, out int tradeSlotHit))
            {
                if (!IsPlayerTradeSlotIndex(tradeSlotHit))
                {
                    Utils.PlayClip2d(fail);
                    RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                    return false;
                }

                UUObject fo = usingItem;
                if (fo != null && fo.quantity > 1 && fo.stackable && !skipTradeHowManyOnNextFloatingDrop)
                {
                    pendingFloatingTradeSlot = tradeSlotHit;
                    HowMany.AskHowMany(EHowManyReason.Trade, fo);
                    return true;
                }

                if (TryPutFloatingIntoTradeTrayAtSlot(tradeSlotHit, fo, fo != null ? fo.quantity : 1))
                {
                    SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                    NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                    return true;
                }

                RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                return false;
            }

            if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
            {
                RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                return false;
            }

            GetInventoryPanelLayout(out float panelLeftConv, out _);

            if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeftConv, out int slotIdxConv, out _))
            {
                if (TryPaperdollPlaceWorldPickup(slotIdxConv))
                {
                    SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                    NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                    return true;
                }

                RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                return bridgedPortableFromCursor;
            }

            if (TryGetStuffListInsertIndexFromMouse(guiMouse, panelLeftConv, out int insertIdxConv))
            {
                if (TryInsertFloatingUsingItemAt(insertIdxConv))
                {
                    SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                    NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                    return true;
                }

                RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                return bridgedPortableFromCursor;
            }

            if (TryHitStuffGridForWorldPickup(guiMouse, panelLeftConv, out int listIndexConv))
            {
                if (TryStuffPlaceFloatingItemAtListIndex(listIndexConv))
                {
                    SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                    NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                    return true;
                }

                RestoreBridgedCursorPortable(bridgedPortableFromCursor);
                return bridgedPortableFromCursor;
            }

            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return false;
        }

        if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
        {
            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return false;
        }

        GetInventoryPanelLayout(out float panelLeft, out _);

        if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int slotIdx, out _))
        {
            if (TryPaperdollPlaceWorldPickup(slotIdx))
            {
                SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                return true;
            }

            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return bridgedPortableFromCursor;
        }

        if (TryGetStuffListInsertIndexFromMouse(guiMouse, panelLeft, out int insertIdx))
        {
            if (TryInsertFloatingUsingItemAt(insertIdx))
            {
                SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                return true;
            }

            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return bridgedPortableFromCursor;
        }

        if (TryHitStuffGridForWorldPickup(guiMouse, panelLeft, out int listIndex))
        {
            if (TryStuffPlaceFloatingItemAtListIndex(listIndex))
            {
                SealBridgedFloatIfUsingItemOrphaned(bridgedPortableFromCursor);
                NotifyTutorialMouseWorldPickupPlaced(bridgedPortableFromCursor);
                return true;
            }

            RestoreBridgedCursorPortable(bridgedPortableFromCursor);
            return bridgedPortableFromCursor;
        }

        RestoreBridgedCursorPortable(bridgedPortableFromCursor);
        return false;
    }

    private const string CarryWeightLegend = "carry weight left";

    // The carry weight's 0 in red while the player is overloaded, past the capacity (mod 160); at it exactly the 0 stays as it is.
    private GUIStyle overloadedCarryStyle;

    private GUIStyle OverloadedCarryStyle()
    {
        if (overloadedCarryStyle == null)
        {
            overloadedCarryStyle = new GUIStyle(carryStyle);
            overloadedCarryStyle.normal.textColor = new Color(0.86f, 0.12f, 0.08f);
        }

        return overloadedCarryStyle;
    }

    // The grey circle the carry weight number is drawn in: panel pixels 62-74 across and 50-59
    // down, scaled 3 and 3.6 as the panel is.
    private static Rect CarryWeightRect(float panelLeft)
    {
        return new Rect(panelLeft + 186, PanelTop + 180, 39, 36);
    }

    // Four numbers is more than anyone should have to hold in their head, so a hand under the
    // pointer or the pad cursor says what its pair is. The name of a held item goes to the top of
    // the panel when the paperdoll is pointed at or selected, which leaves this box free.
    private void DrawHandLegend(int handSlot, float invPosition)
    {
        bool weaponHand = handSlot == (int)(PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand);
        Utils.DropShadowText(weaponHand ? "attack / max damage" : "defence / armour",
            UiScale.Width - invPosition + ix, iy + 250, 240, 20, descriptionStyle);
    }

    // The cursor on the carry weight is the size of a slot's, centred on the circle.
    private static Rect CarryWeightCursorRect(float panelLeft)
    {
        Rect r = CarryWeightRect(panelLeft);
        return new Rect(r.center.x - 24, r.center.y - 29, 48, 58);
    }

    // At the top of the panel, where the name of a paperdoll item goes.
    private void DrawCarryWeightLegend(float invPosition)
    {
        DrawStoneLegend(CarryWeightLegend, invPosition);
    }

    private void DrawStoneLegend(string legend, float invPosition)
    {
        descriptionStyle.alignment = TextAnchor.LowerLeft;
        Utils.DropShadowText(legend, UiScale.Width - invPosition + ix, PanelTop - 20, 240, 40, descriptionStyle);
        descriptionStyle.alignment = TextAnchor.UpperLeft;
    }

    // The weight in hand (ours, mod 160): a second grey stone where the panel is bare, level with the carry weight's
    // and as far from the left edge as that one is from the right, so the pad and the pointer can learn what an item
    // weighs by taking it up. The original has no such number; it shows an item's weight only as the change of the
    // carry weight when it leaves or enters the pack.
    private const string HeldWeightLegend = "weight in hand";

    // The carry weight's stone with its shadow is panel pixels 62-75 across and 50-59 down; its copy goes 54 pixels
    // to the left, so the stone itself, 62-74, mirrors to 8-20.
    private const int HeldStoneShift = 3 * 54;

    private static Rect HeldWeightRect(float panelLeft)
    {
        Rect r = CarryWeightRect(panelLeft);
        r.x -= HeldStoneShift;
        return r;
    }

    private static Rect HeldWeightCursorRect(float panelLeft)
    {
        Rect r = CarryWeightCursorRect(panelLeft);
        r.x -= HeldStoneShift;
        return r;
    }

    private void DrawHeldWeightLegend(float invPosition)
    {
        DrawStoneLegend(HeldWeightLegend, invPosition);
    }

    private Texture2D heldStoneTex;

    /// <summary>
    /// The stone of the weight in hand: the carry weight's own pixels, panel pixels 62-75 by 50-59, not mirrored,
    /// since the panel's light falls from the upper left on both. The grey stone and its black rim are copied; the
    /// leather around it is left out, and the darker leather of its socket becomes a shadow over whatever leather lies
    /// under the copy, as dark against the leather of the right side as the socket is there.
    /// </summary>
    private Texture2D HeldStoneTexture()
    {
        if (heldStoneTex != null)
        {
            return heldStoneTex;
        }

        Texture2D panel = DataLoader.sDataLoader.panelsTex[0];
        const int x0 = 62, y0 = 50, w = 14, h = 10;
        // the right side's leather by the stone, 0x64380c
        const float leather = (0x64 + 0x38 + 0x0c) / (3f * 255f);
        heldStoneTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        heldStoneTex.filterMode = FilterMode.Point;
        heldStoneTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; ++y)
        {
            for (int x = 0; x < w; ++x)
            {
                // the panel's rows run bottom up, as GraphicsLoader flips them
                Color c = panel.GetPixel(x0 + x, panel.height - 1 - (y0 + y));
                Color o;
                if (Mathf.Abs(c.r - c.g) < 0.03f && Mathf.Abs(c.g - c.b) < 0.03f)
                {
                    o = new Color(c.r, c.g, c.b, 1f);
                }
                else
                {
                    float shade = 1f - (c.r + c.g + c.b) / 3f / leather;
                    o = new Color(0f, 0f, 0f, shade < 0.12f ? 0f : shade);
                }

                heldStoneTex.SetPixel(x, h - 1 - y, o);
            }
        }

        heldStoneTex.Apply();
        return heldStoneTex;
    }

    /// <summary>
    /// The weight in hand as its stone shows it, never more than two digits: in tenths of a stone below ten stones,
    /// rounded to the nearest, so a key or a few coins read 0.0; in whole stones from ten; 0 with nothing in hand.
    /// </summary>
    private static string HeldWeightText(UUObject held, int hundredths)
    {
        if (held == null)
        {
            return "0";
        }

        int tenths = (hundredths + 5) / 10;
        if (tenths < 100)
        {
            return (tenths / 10) + "." + (tenths % 10);
        }

        return ((hundredths + 50) / 100).ToString();
    }

    private static Rect PaperdollSlotHitRect(float panelLeft, int slotIndex)
    {
        float x = panelLeft + 3 * invSlots[slotIndex].cx;
        float y = PanelTop + 3.6f * invSlots[slotIndex].cy;
        return new Rect(x, y, 48, 58);
    }

    private bool PaperdollSlotHitTest(int slotIndex, Vector2 guiMouse, float panelLeft)
    {
        if (slotIndex == (int)EInvSlot.Hands)
        {
            Rect r1 = PaperdollSlotHitRect(panelLeft, slotIndex);
            Rect r2 = new Rect(r1.x + 72, r1.y, 48, 58);
            return r1.Contains(guiMouse) || r2.Contains(guiMouse);
        }

        return PaperdollSlotHitRect(panelLeft, slotIndex).Contains(guiMouse);
    }

    /// <summary>Top-most paperdoll slot under the mouse; <paramref name="secondHandsRect"/> if over the auxiliary gloves rect.</summary>
    private bool TryGetPaperdollSlotUnderMouse(Vector2 guiMouse, float panelLeft, out int slotIdx, out bool secondHandsRect)
    {
        secondHandsRect = false;
        slotIdx = -1;
        for (int ord = slotDrawOrder.Length - 1; ord >= 0; ord--)
        {
            int i = (int)slotDrawOrder[ord];
            if (i == (int)EInvSlot.Hands)
            {
                Rect r1 = PaperdollSlotHitRect(panelLeft, i);
                Rect r2 = new Rect(r1.x + 72, r1.y, 48, 58);
                if (r2.Contains(guiMouse))
                {
                    slotIdx = i;
                    secondHandsRect = true;
                    return true;
                }

                if (r1.Contains(guiMouse))
                {
                    slotIdx = i;
                    return true;
                }

                continue;
            }

            if (PaperdollSlotHitRect(panelLeft, i).Contains(guiMouse))
            {
                slotIdx = i;
                return true;
            }
        }

        return false;
    }

    private EInvSlot GetDesiredPaperdollSlotForItem(UUObject obj)
    {
        if (obj == null)
            return EInvSlot.None;
        if (obj is Standard || obj is LightSource)
            return FreeHoldingSlotOrFirst();
        EInvSlot invSlot = EInvSlot.None;
        switch (obj.getClass)
        {
        case UUObject.EClass.Armour:
        case UUObject.EClass.Armour2:
            invSlot = slotMap[(int)obj.type & 31];
            if (invSlot == EInvSlot.LeftHand && PlayerData.sData.leftHanded)
                invSlot = EInvSlot.RightHand;
            if (invSlot == EInvSlot.RightFinger
                && invSlotContents[(int)EInvSlot.RightFinger] != null
                && invSlotContents[(int)EInvSlot.LeftFinger] == null)
                invSlot = EInvSlot.LeftFinger;
            break;
        case UUObject.EClass.Weapons:
            invSlot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
            break;
        case UUObject.EClass.LampsAndWands:
            invSlot = EInvSlot.RightShoulder;
            if (invSlotContents[(int)EInvSlot.RightShoulder] != null
                && invSlotContents[(int)EInvSlot.LeftShoulder] == null)
                invSlot = EInvSlot.LeftShoulder;
            break;
        }

        return invSlot;
    }

    /// <summary>Food / potions: paperdoll eat-or-quaff only when dropped on head or torso slots.</summary>
    private static bool IsEatOrQuaffPaperdollSlot(int slotIndex)
    {
        return slotIndex == (int)EInvSlot.Head || slotIndex == (int)EInvSlot.Torso;
    }

    private static bool IsShoulderPaperdollSlot(int slotIndex)
    {
        return slotIndex == (int)EInvSlot.RightShoulder || slotIndex == (int)EInvSlot.LeftShoulder;
    }

    private static EInvSlot ShieldHandSlot => PlayerData.sData.leftHanded ? EInvSlot.RightHand : EInvSlot.LeftHand;

    /// <summary>
    /// The slots a light or the Standard of Honor can be put in: the two shoulders and the shield
    /// hand. The original takes any portable object on the shoulders and in both hands (UW.EXE
    /// 0x7aaeb, bit 5 of COMOBJ byte 3); the weapon hand is left out here because an object there
    /// that is not a weapon would leave the player no fist to fight with.
    /// </summary>
    private static bool IsHoldingSlot(int slotIndex)
    {
        return IsShoulderPaperdollSlot(slotIndex) || slotIndex == (int)ShieldHandSlot;
    }

    /// <summary>The first free holding slot, in the original's order (shoulders, then hand), or None.</summary>
    private EInvSlot FreeHoldingSlot()
    {
        foreach (EInvSlot slot in new[] { EInvSlot.RightShoulder, EInvSlot.LeftShoulder, ShieldHandSlot })
        {
            if (invSlotContents[(int)slot] == null)
                return slot;
        }

        return EInvSlot.None;
    }

    /// <summary>The first free holding slot, or the right shoulder to swap with, as a light does.</summary>
    private EInvSlot FreeHoldingSlotOrFirst()
    {
        EInvSlot slot = FreeHoldingSlot();
        return slot != EInvSlot.None ? slot : EInvSlot.RightShoulder;
    }

    /// <summary>
    /// Puts an object from the pack, or the cursor, into the first free holding slot and equips it;
    /// false, with nothing moved, when all three are taken. A light lights there.
    /// </summary>
    /// <summary>
    /// One light off a pile in the pack, worn and lit in the first free shoulder or hand, the rest of the pile left
    /// where it is (UW.EXE 0x37266, UseLight, USEITEMS.C, through InvRemoveOneObject). False with no slot free.
    /// </summary>
    public bool TryWearOneFromPile(UUObject pile)
    {
        if (FreeHoldingSlot() == EInvSlot.None)
            return false;

        return TryWearFromPack(Split(pile));
    }

    public bool TryWearFromPack(UUObject obj)
    {
        EInvSlot slot = FreeHoldingSlot();
        if (slot == EInvSlot.None)
            return false;

        RemoveItemFromInventory(obj);
        invSlotContents[(int)slot] = obj;
        obj.Equip();
        Utils.PlayClip2d(PlayerObject.Player.pickupClip);
        index = Mathf.Max(0, Mathf.Min(index, GetCurrentListInternal().Count - 1));
        return true;
    }

    /// <summary>Mouse floating drop / cursor: whether this paperdoll slot accepts the carried item.</summary>
    private bool PaperdollSlotAcceptsFloatingEquip(UUObject obj, int slotIndex)
    {
        if (obj == null)
            return false;

        EInvSlot desired = GetDesiredPaperdollSlotForItem(obj);
        if (desired != EInvSlot.None && (int)desired == slotIndex)
            return true;

        if (obj.getClass == UUObject.EClass.LampsAndWands && IsShoulderPaperdollSlot(slotIndex))
            return true;

        if ((obj is LightSource || obj is Standard) && IsHoldingSlot(slotIndex))
            return true;

        if ((obj is Food || obj is Potion) && IsEatOrQuaffPaperdollSlot(slotIndex))
            return true;

        return false;
    }

    private static bool TryGetIncenseBurnPair(UUObject a, UUObject b, out Incense incense)
    {
        incense = null;
        if (a == null || b == null)
        {
            return false;
        }

        if (a.type == EObjectType.BlockOfIncense && b is LightSource ls && ls.IsLit())
        {
            incense = a as Incense;
            return incense != null;
        }

        if (b.type == EObjectType.BlockOfIncense && a is LightSource ls2 && ls2.IsLit())
        {
            incense = b as Incense;
            return incense != null;
        }

        return false;
    }

    /// <summary>Light, snuff, incense burn, and item combines are disabled while the trade conversation UI is open.</summary>
    private static bool CanCraftInInventory()
    {
        return Conversations.runningConversation == null;
    }

    private bool TryIncenseBurnInteraction(UUObject held, UUObject target)
    {
        if (!TryGetIncenseBurnPair(held, target, out Incense incense))
        {
            return false;
        }

        if (!CanCraftInInventory())
        {
            NormalizeUnusedCombineHeldItem(true);
            return true;
        }

        // asked before a block is peeled off a pile: a refused burn peeled one that belonged to nothing (fix 492)
        if (!Utils.CanSleepHere(notify: true))
        {
            NormalizeUnusedCombineHeldItem(true);
            return true;
        }

        if (held != null && held.type == EObjectType.BlockOfIncense && held.quantity > 1)
        {
            UUObject peeled = LevelLoader.CreateObjectOfType(held.type);
            CopyPeeledStackProperties(held, peeled);
            peeled.PostLoadInitialize();
            --held.quantity;
            // the rest of the pile into the pack, unless it is in a list already
            if (FindObjectInInventory(held) == null)
            {
                GetCurrentListInternal().Add(held);
            }

            incense = peeled as Incense;
        }
        else if (target != null && target.type == EObjectType.BlockOfIncense && target.quantity > 1)
        {
            incense = Split(target) as Incense;
        }

        incense.TryBurn();
        if (Utils.CanSleepHere())
        {
            usingItem = null;
            mouseCursorCarriedPortable = null;
        }
        else
        {
            NormalizeUnusedCombineHeldItem(true);
        }

        return true;
    }

    private bool TryGetMousePrimaryHint(UUObject carried, UUObject target, int paperdollSlot, bool overPaperdoll,
        out string hint)
    {
        hint = null;
        if (carried != null)
        {
            if (TryGetIncenseBurnPair(carried, target, out _))
            {
                if (!CanCraftInInventory())
                {
                    return false;
                }

                hint = "Burn";
                return true;
            }

            if (overPaperdoll && paperdollSlot >= 0 && PaperdollSlotAcceptsFloatingEquip(carried, paperdollSlot))
            {
                hint = "Swap";
                return true;
            }

            return false;
        }

        if (target != null)
        {
            hint = $"{target.GetLookText()}/Move";
            return true;
        }

        return false;
    }

    /// <summary>
    /// A held item on a worn one, by the CMB.DAT table: an ear of corn on the lit torch makes popcorn (fix 490). The
    /// original tries the table on any occupied slot, the paperdoll's too, and the product goes on the cursor while
    /// the worn one stays (UW.EXE 0x7b2bb, AddToOccupiedSlot, INVPANEL.C; 0x6e156, ObjsBeCombinable, COMBINE.C).
    /// Only the recipes that use up the held item and keep the worn one. A held pile gives one, the rest staying in the
    /// pack, as the pack's own recipes peel a pile (TryCombineObjects()); the original refuses a pile. False when the
    /// pair is no such recipe, for the caller to go on.
    /// </summary>
    private bool TryPaperdollRecipe(UUObject slotObj)
    {
        if (usingItem == null || slotObj == null)
        {
            return false;
        }

        ObjectCombination comb = CombineObjects.FindCombination(slotObj, usingItem);
        if (comb == null || comb.GetResult() == 0 || comb.Object1Destroyed() || !comb.Object2Destroyed())
        {
            return false;
        }

        if (!CanCraftInInventory())
        {
            NormalizeUnusedCombineHeldItem(true);
            return true;
        }

        UUObject held = usingItem;
        bool inPack = FindObjectInInventory(held) != null;
        UUObject result = LevelLoader.CreateObjectOfType((EObjectType)comb.GetResult());
        result.PostLoadInitialize();
        Utils.PlayClip2d(GetCombinationSound(slotObj.type, held.type) ?? combine);
        if (held.quantity > 1)
        {
            // one off the pile is used; the rest stays in the pack, or goes there from the pointer
            --held.quantity;
            if (!inPack)
            {
                GetCurrentListInternal().Add(held);
            }

            if (inPack)
            {
                // the product joins a pile of its kind in the same list, which a drop of it there would do with the
                // mouse; else it goes beside the pile
                List<UUObject> list = FindObjectInInventory(held);
                UUObject pile = FindStackToJoin(list, result, result.quantity);
                if (pile != null)
                {
                    JoinStack(pile, result, result.quantity);
                    Utils.DestroyItem(result);
                }
                else
                {
                    list.Insert(list.IndexOf(held) + 1, result);
                }
            }
            else
            {
                mouseCursorCarriedPortable = result;
            }
        }
        else
        {
            if (inPack)
            {
                // held from the pack (the pad): the product joins a pile of its kind in the same list, or else takes
                // the held item's place there
                UUObject pile = FindStackToJoin(FindObjectInInventory(held), result, result.quantity);
                if (pile != null)
                {
                    JoinStack(pile, result, result.quantity);
                    Utils.DestroyItem(result);
                    RemoveItemFromInventory(held);
                }
                else
                {
                    ReplaceItemInInventory(held, result);
                }
            }
            else
            {
                // held on the pointer: the product goes on it
                mouseCursorCarriedPortable = result;
            }

            Utils.DestroyItem(held);
        }

        usingItem = null;
        return true;
    }

    /// <summary>
    /// Held oil flask on an equipped torch/lantern (paperdoll). Handles success, lit/full refusal, and craft lockout.
    /// Returns false when the pair is not oil + torch/lantern (caller should continue).
    /// </summary>
    private bool TryCombineHeldOilWithPaperdollLight(UUObject slotObj)
    {
        if (usingItem == null || slotObj == null || usingItem.type != EObjectType.OilFlask)
        {
            return false;
        }

        if (slotObj.type != EObjectType.Torch && slotObj.type != EObjectType.Lantern)
        {
            return false;
        }

        if (!CanCraftInInventory())
        {
            NormalizeUnusedCombineHeldItem(true);
            return true;
        }

        if (usingItem.TryCombine(slotObj))
        {
            if (usingItem != null && FindObjectInInventory(usingItem) == null)
            {
                mouseCursorCarriedPortable = usingItem;
            }
            usingItem = null;
            return true;
        }

        // Lit / already full — message already shown; restore held oil without fail beep.
        NormalizeUnusedCombineHeldItem(false);
        return true;
    }

    private bool TryPaperdollPlaceWorldPickup(int slotIndex)
    {
        if (usingItem == null)
            return false;

        UUObject slotObj = invSlotContents[slotIndex];
        if (slotObj != null && TryIncenseBurnInteraction(usingItem, slotObj))
        {
            return true;
        }

        if (slotObj != null && TryCombineHeldOilWithPaperdollLight(slotObj))
        {
            return true;
        }

        if (slotObj != null && TryPaperdollRecipe(slotObj))
        {
            return true;
        }

        bool slotMatchesEquip = PaperdollSlotAcceptsFloatingEquip(usingItem, slotIndex);
        // Food / potions have no equip slot; dropping on head/torso runs Equip() (eat / quaff). The candle and the
        // leeches are eaten that way too, and only that way (Food.EatOddity()).
        bool oddity = Food.IsEatenOnlyFromHead(usingItem);
        bool tryConsumeOnFigure = !slotMatchesEquip
            && (usingItem is Food || usingItem is Potion || oddity)
            && IsEatOrQuaffPaperdollSlot(slotIndex);

        if (!slotMatchesEquip && !tryConsumeOnFigure)
        {
            Utils.PlayClip2d(fail);
            mouseCursorCarriedPortable = usingItem;
            usingItem = null;
            return true;
        }

        UUObject obj = usingItem;
        switch (tryConsumeOnFigure && oddity ? Food.EatOddity(obj) : obj.Equip())
        {
        case EEquipAction.Consume:
            if (obj.quantity > 1)
            {
                obj.quantity--;
            }
            else
            {
                Utils.DestroyItem(obj);
                usingItem = null;
                mouseCursorCarriedPortable = null;
            }
            return true;
        case EEquipAction.Equip:
            if (!slotMatchesEquip)
            {
                Utils.PlayClip2d(fail);
                mouseCursorCarriedPortable = usingItem;
                usingItem = null;
                return true;
            }

            DoEquipFromWorldPickup(obj, slotIndex);
            return true;
        default:
            if (tryConsumeOnFigure)
            {
                mouseCursorCarriedPortable = usingItem;
                usingItem = null;
                return true;
            }

            Utils.PlayClip2d(fail);
            mouseCursorCarriedPortable = usingItem;
            usingItem = null;
            return true;
        }
    }

    private void DoEquipFromWorldPickup(UUObject obj, int targetSlotIndex)
    {
        if (obj.quantity > 1)
        {
            int quantityRemaining = obj.quantity - 1;
            obj.quantity = 1;
            UUObject newItem = LevelLoader.CreateObjectOfType(obj.type);
            newItem.quantity = quantityRemaining;
            CopyPeeledStackProperties(obj, newItem);
            newItem.PostLoadInitialize();
            // by the containers' rules, as every other path adds: an open rune bag or map case refuses it, and it
            // goes up to the list that takes it
            AddRecursive(newItem);
        }

        if (obj.getClass == UUObject.EClass.Weapons && fist.isActiveAndEnabled)
            fist.Unequip();

        if (invSlotContents[targetSlotIndex] != null)
        {
            UUObject oldObj = invSlotContents[targetSlotIndex];
            oldObj.Unequip();
            mouseCursorCarriedPortable = oldObj;
        }
        else
        {
            mouseCursorCarriedPortable = null;
        }

        usingItem = null;
        invSlotContents[targetSlotIndex] = obj;
        // Stay on stuff list so mouse drag/pickup keeps working (floating equip is mouse-driven).
        currentArea = EInventoryArea.Stuff;
        equipSlot = targetSlotIndex;
        Utils.PlayClip2d(PlayerObject.Player.pickupClip);
    }

    private bool TryInsertFloatingUsingItemAt(int insertIndex)
    {
        List<UUObject> currentList = GetCurrentListInternal();
        if (!TryValidateFloatingPlaceIntoOpenContainer(usingItem, currentList))
        {
            return false;
        }

        UUObject u = usingItem;
        usingItem = null;
        mouseCursorCarriedPortable = null;
        int prevIdx = currentList.IndexOf(u);
        if (prevIdx >= 0)
        {
            currentList.RemoveAt(prevIdx);
            if (prevIdx < insertIndex)
                insertIndex--;
        }
        else
        {
            List<UUObject> prevList = FindListContainingItem(inventory, u);
            if (prevList != null)
                prevList.Remove(u);
        }

        insertIndex = Mathf.Clamp(insertIndex, 0, currentList.Count);
        currentList.Insert(insertIndex, u);
        index = insertIndex;
        currentArea = EInventoryArea.Stuff;
        Utils.PlayClip2d(place);
        return true;
    }

    /// <summary>
    /// Gaps between stuff cells (I-beam insertion targets). <paramref name="rawInsertIndex"/> is unclamped list index.
    /// </summary>
    private bool TryGetStuffListInsertGapFromMouse(Vector2 guiMouse, float panelLeft, out int rawInsertIndex,
        out Vector2 centerGui)
    {
        rawInsertIndex = 0;
        centerGui = default;
        float relX = guiMouse.x - (panelLeft + ix);
        float relY = guiMouse.y - iy;
        const float kSlotW = 48f;
        const float kBracketH = 58f;

        if (relY < -12f || relY > dy * 4f + kBracketH + 8f)
            return false;

        int row = Mathf.Clamp((int)(relY / dy), 0, 3);
        float yInRow = relY - row * dy;

        // Vertical gaps between rows (below the 58px-tall selection bracket row)
        if (yInRow >= kBracketH && yInRow < dy)
        {
            int col = Mathf.Clamp((int)((relX + dx * 0.5f) / dx), 0, 3);
            rawInsertIndex = viewIndex + (row + 1) * 4 + col;
            centerGui = new Vector2(
                panelLeft + ix + col * dx + dx * 0.5f,
                iy + row * dy + kBracketH + (dy - kBracketH) * 0.5f);
            return true;
        }

        if (yInRow < 0f || yInRow >= kBracketH)
            return false;

        // Horizontal gap before column 0
        if (relX >= -12f && relX < 0f)
        {
            rawInsertIndex = viewIndex + row * 4;
            centerGui = new Vector2(panelLeft + ix - 4f, iy + row * dy + kBracketH * 0.5f);
            return true;
        }

        // Horizontal gaps between columns
        for (int c = 1; c <= 3; c++)
        {
            float gapL = (c - 1) * dx + kSlotW;
            float gapR = c * dx;
            if (relX > gapL && relX < gapR)
            {
                rawInsertIndex = viewIndex + row * 4 + c;
                centerGui = new Vector2(
                    panelLeft + ix + gapL + (gapR - gapL) * 0.5f,
                    iy + row * dy + kBracketH * 0.5f);
                return true;
            }
        }

        // Gap after last column in row (append within row / before next row)
        if (relX > 3 * dx + kSlotW && relX < 4 * dx + 20f)
        {
            rawInsertIndex = viewIndex + row * 4 + 4;
            centerGui = new Vector2(
                panelLeft + ix + 3 * dx + kSlotW + (dx - kSlotW) * 0.5f,
                iy + row * dy + kBracketH * 0.5f);
            return true;
        }

        return false;
    }

    /// <summary>Gaps between stuff cells: horizontal gutters and vertical row spacing (insertion point in list).</summary>
    private bool TryGetStuffListInsertIndexFromMouse(Vector2 guiMouse, float panelLeft, out int insertIndex)
    {
        insertIndex = 0;
        if (!TryGetStuffListInsertGapFromMouse(guiMouse, panelLeft, out int raw, out _))
            return false;
        List<UUObject> currentList = GetCurrentListInternal();
        // At/past the append position (after last item / among blanks): grid hit + slot cursor, not I-beam.
        if (raw >= currentList.Count)
            return false;
        insertIndex = raw;
        return true;
    }

    private bool TryGetStuffListInsertPreviewCenter(Vector2 guiMouse, float panelLeft, out Vector2 centerGui)
    {
        centerGui = default;
        if (!TryGetStuffListInsertGapFromMouse(guiMouse, panelLeft, out int raw, out Vector2 ctr))
        {
            return false;
        }
        List<UUObject> currentList = GetCurrentListInternal();
        if (raw >= currentList.Count)
        {
            return false;
        }
        centerGui = ctr;
        return true;
    }

    private Rect GetStuffGridHitRect(float panelLeft)
    {
        return new Rect(panelLeft + ix, iy, dx * 4, dy * 4);
    }

    private bool TryApplyStuffViewScroll(int rowDelta, int itemsToDisplayCount)
    {
        if ((rowDelta < 0 && viewIndex > 0)
            || (rowDelta > 0 && viewIndex <= itemsToDisplayCount - 16))
        {
            viewIndex = Mathf.Max(0, viewIndex + 4 * rowDelta);
            Utils.PlayClip2d(moveCursor);
            return true;
        }

        return false;
    }

    private bool TryHandleInventoryScrollClick(Vector2 guiMouse, float invPosition, int itemsToDisplayCount)
    {
        if (DataLoader.sDataLoader?.buttonsTex == null || DataLoader.sDataLoader.buttonsTex.Length <= 28)
        {
            return false;
        }

        float scrollIndicatorX = UiScale.Width - invPosition + 174;

        if (viewIndex > 0)
        {
            Texture2D upArrow = DataLoader.sDataLoader.buttonsTex[27];
            if (upArrow != null)
            {
                Rect r = new Rect(scrollIndicatorX, PanelTop + 226 + PanelExtra, 3 * upArrow.width, 3.6f * upArrow.height);
                if (r.Contains(guiMouse))
                {
                    return TryApplyStuffViewScroll(-1, itemsToDisplayCount);
                }
            }
        }

        // Same condition as down-arrow visibility (>=).
        if (itemsToDisplayCount >= viewIndex + 16)
        {
            Texture2D downArrow = DataLoader.sDataLoader.buttonsTex[28];
            if (downArrow != null)
            {
                Rect r = new Rect(scrollIndicatorX + downArrow.width * 3 + 6, PanelTop + 226 + PanelExtra, 3 * downArrow.width, 3.6f * downArrow.height);
                if (r.Contains(guiMouse))
                {
                    return TryApplyStuffViewScroll(1, itemsToDisplayCount);
                }
            }
        }

        return false;
    }

    private bool TryHandleOpenContainerCloseClick(Vector2 guiMouse, float invPosition)
    {
        if (stack.Count == 0)
            return false;
        if (!OpenContainerIconRect(invPosition).Contains(guiMouse))
            return false;
        BackOutOfContainer();
        return true;
    }

    /// <summary>The icon of the open container, above the grid: a left click on it closes the container.</summary>
    private Rect OpenContainerIconRect(float invPosition)
    {
        float panelLeft = UiScale.Width - invPosition;
        return new Rect(panelLeft + ix, iy - 64, 48, 58);
    }

    /// <summary>
    /// Mouse RMB while carrying, on the open container's icon: <see cref="mouseCursorCarriedPortable"/>
    /// goes into the list that holds the container, joining a stack there, and the container stays open.
    /// </summary>
    private bool TryMouseStoreCarriedPortableOutOfOpenContainer(Vector2 guiMouse, float invPosition)
    {
        if (mouseCursorCarriedPortable == null || stack.Count == 0
            || IsInventoryModalUiBlocking(PlayerObject.Player) || lerpIn < 0.001f)
            return false;
        if (!OpenContainerIconRect(invPosition).Contains(guiMouse))
            return false;

        UUObject carried = mouseCursorCarriedPortable;
        UUObject parent = stack.Count > 1 ? stack[^2] : null;
        if (parent != null && !ValidatePutUsingItemInContainer(parent, carried))
            return false;

        List<UUObject> parentList = parent != null ? parent.contents : inventory;
        RemoveItemFromInventory(carried);
        mouseCursorCarriedPortable = null;
        UUObject joined = FindStackToJoin(parentList, carried, carried.quantity);
        if (joined != null)
        {
            JoinStack(joined, carried, carried.quantity);
            Utils.DestroyItem(carried);
        }
        else
        {
            parentList.Add(carried);
        }

        Utils.PlayClip2d(place);
        return true;
    }

    private bool TryHitStuffGridForWorldPickup(Vector2 guiMouse, float panelLeft, out int listIndex)
    {
        listIndex = 0;
        float relX = guiMouse.x - (panelLeft + ix);
        float relY = guiMouse.y - iy;
        if (relX < 0 || relY < 0)
            return false;
        int col = (int)(relX / dx);
        int row = (int)(relY / dy);
        if (col < 0 || col > 3 || row < 0 || row >= 4)
            return false;

        List<UUObject> currentList = GetCurrentListInternal();
        listIndex = viewIndex + row * 4 + col;
        if (listIndex > currentList.Count)
            listIndex = currentList.Count;
        return true;
    }

    /// <summary>Unclamped list index for the stuff grid cell under the mouse (4×4 visible window).</summary>
    private bool TryGetStuffGridCellListIndex(Vector2 guiMouse, float panelLeft, out int listIndex)
    {
        listIndex = 0;
        float relX = guiMouse.x - (panelLeft + ix);
        float relY = guiMouse.y - iy;
        if (relX < 0 || relY < 0)
            return false;
        int col = (int)(relX / dx);
        int row = (int)(relY / dy);
        if (col < 0 || col > 3 || row < 0 || row >= 4)
            return false;
        listIndex = viewIndex + row * 4 + col;
        return true;
    }

    private bool TryStuffPlaceFloatingItemAtListIndex(int listIndex)
    {
        List<UUObject> currentList = GetCurrentListInternal();
        index = Mathf.Clamp(listIndex, 0, currentList.Count);
        currentArea = EInventoryArea.Stuff;

        if (index < currentList.Count && currentList[index] != null
            && currentList[index].getClass == UUObject.EClass.Containers)
        {
            UUObject container = currentList[index];
            if (usingItem == container)
            {
                Utils.PlayClip2d(fail);
                if (usingItem != null && FindObjectInInventory(usingItem) == null)
                {
                    mouseCursorCarriedPortable = usingItem;
                }
                usingItem = null;
                return true;
            }

            if (container.contents == null)
            {
                container.contents = new List<UUObject>();
            }

            if (usingItem != null)
            {
                if (!ValidatePutUsingItemInContainer(container, usingItem))
                {
                    if (FindObjectInInventory(usingItem) == null)
                    {
                        mouseCursorCarriedPortable = usingItem;
                    }
                    usingItem = null;
                    return true;
                }

                // Cursor-held drop: if the item *could* be stored, open the container and keep holding it (same as click-to-open with empty hand).
                bool openToStow = container.type is EObjectType.Sack or EObjectType.Pack or EObjectType.Box;
                if (openToStow)
                {
                    OpenContainer(container);
                    mouseCursorCarriedPortable = usingItem;
                    usingItem = null;
                    return true;
                }

                TryPutUsingItemInContainer(skipValidation: true);
            }
            return true;
        }

        if (index < currentList.Count && currentList[index] != null && usingItem != null)
        {
            TryCombineObjects(swapWhenUnused: true);
            return true;
        }

        if (usingItem != null && index == currentList.Count)
        {
            if (!TryValidateFloatingPlaceIntoOpenContainer(usingItem, currentList))
            {
                if (FindObjectInInventory(usingItem) == null)
                {
                    mouseCursorCarriedPortable = usingItem;
                }
                usingItem = null;
                return true;
            }

            FinishDropIntoOpenContainer(usingItem, currentList);
            return true;
        }

        Utils.PlayClip2d(fail);
        if (usingItem != null && FindObjectInInventory(usingItem) == null)
            mouseCursorCarriedPortable = usingItem;
        usingItem = null;
        return true;
    }

    private void FinishDropIntoOpenContainer(UUObject movingItem, List<UUObject> currentList)
    {
        RemoveItemFromInventory(movingItem);
        currentList.Add(movingItem);
        if (GetCurrentContainerInternal()?.type == EObjectType.RuneBag && movingItem is RuneStone)
        {
            Magic.AddRunestone(movingItem.type);
            RuneStone.PlayStowSound(movingItem);
        }
        else
        {
            Utils.PlayClip2d(place);
        }

        usingItem = null;
    }

    /// <summary>The panel in screen pixels; everything else here is in reference pixels (UiScale).</summary>
    public Rect GetPanelGuiRectForOutsideClick()
    {
        return UiScale.R(GetInventoryPanelScreenRect(lerpIn * InvSlide));
    }

    /// <summary>Same horizontal slide distance as <see cref="GetPanelGuiRectForOutsideClick"/>.</summary>
    public float GetCurrentInventoryPanelInvPosition()
    {
        return lerpIn * InvSlide;
    }

    public bool IsGuiMouseOverInventoryPanelGui(Vector2 guiMouse)
    {
        return IsGuiMouseOverInventoryPanel(guiMouse, GetCurrentInventoryPanelInvPosition());
    }

    /// <summary>Name Enchantment from magic priming: paperdoll slot or stuff cell under the mouse (in screen pixels) when the inventory panel is open.</summary>
    public bool TryGetNameEnchantmentInventoryTarget(Vector2 guiMouse, out UUObject target)
    {
        guiMouse = UiScale.ToRef(guiMouse);
        target = null;
        if (!PlayerPanelState.IsEffectivelyExploringInventory)
        {
            return false;
        }

        float invPos = GetCurrentInventoryPanelInvPosition();
        if (!IsGuiMouseOverInventoryPanel(guiMouse, invPos))
        {
            return false;
        }

        float panelLeft = UiScale.Width - invPos;
        if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int pdSlot, out _)
            && pdSlot >= 0 && pdSlot < invSlotContents.Length
            && invSlotContents[pdSlot] != null)
        {
            target = invSlotContents[pdSlot];
            return true;
        }

        if (TryGetStuffGridCellListIndex(guiMouse, panelLeft, out int cellIdx))
        {
            List<UUObject> list = GetCurrentListInternal();
            if (cellIdx >= 0 && cellIdx < list.Count && list[cellIdx] != null)
            {
                target = list[cellIdx];
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Primed Name Enchantment uses LMB down to cast; inventory arms stuff/paperdoll pending on the same press and would
    /// run <see cref="UUObject.TryInventoryUse"/> on release — suppress that once so the item is not described twice.
    /// </summary>
    public void SuppressInventoryMousePrimaryShortReleaseOnce()
    {
        suppressStuffMousePrimaryOnNextLeftRelease = true;
        suppressPaperdollMousePrimaryOnNextLeftRelease = true;
    }

    private bool IsGuiMouseOverInventoryPanel(Vector2 guiMouse, float invPosition)
    {
        Rect r = GetInventoryPanelScreenRect(invPosition);
        return r.width > 0f && r.height > 0f && r.Contains(guiMouse);
    }

    private Rect GetInventoryPanelScreenRect(float invPosition)
    {
        Texture2D tex = DataLoader.sDataLoader != null ? DataLoader.sDataLoader.panelsTex[0] : null;
        if (tex == null)
            return default;
        float panelLeft = UiScale.Width - invPosition;
        float w = 3f * tex.width;
        float h = Mathf.Min(UiScale.Height - PanelTop, 3.6f * tex.height + 3.6f * 50f + PanelExtra);
        return new Rect(panelLeft, PanelTop, w, h);
    }

    private static bool IsPlayerTradeSlotIndex(int slotIndex)
    {
        return (slotIndex & 3) >= 2;
    }

    // What Lore made of each of the trader's goods in this trade (TradeSlotName()).
    private readonly Dictionary<UUObject, Skills.ESkillTestResult> traderGoodsLore = new();

    /// <summary>A new trade: its goods are looked at afresh (Critter.Conversation_setup_to_barter()).</summary>
    public void ForgetTraderGoodsLore()
    {
        traderGoodsLore.Clear();
    }

    /// <summary>
    /// The name of what lies in a trade slot. The player's own items read as in the pack. The
    /// trader's are never named past "magical": the original rolls Lore against 20 at each look
    /// at one of them, for "magical" at best (UW.EXE 0x6ac13, UseTradeSlot_ovr097_6E8, BARTER.C),
    /// and no spell can be cast in a conversation to learn more. Here the roll is made once per
    /// item in each trade, not at every frame the name is drawn, and nothing of it is kept on the
    /// item.
    /// </summary>
    private string TradeSlotName(int slot)
    {
        UUObject item = tradeSlots[slot];
        if (IsPlayerTradeSlotIndex(slot))
        {
            return item.GetLookName();
        }
        if (!traderGoodsLore.TryGetValue(item, out Skills.ESkillTestResult detail))
        {
            detail = Skills.GetResult(Skills.GetSkill(ESkill.Lore), 20) >= Skills.ESkillTestResult.Success
                ? Skills.ESkillTestResult.Success
                : Skills.ESkillTestResult.Failure;
            traderGoodsLore[item] = detail;
        }
        return item.GetLookNameAt(detail);
    }

    private void GetTradeTrayColumnXs(out int tx1, out int tx2)
    {
        // 27 into each tray drawn by Conversations
        tx1 = (int)(Conversations.PanelLeft + Conversations.LeftTrayX) + 27;
        tx2 = (int)(Conversations.PanelLeft + Conversations.RightTrayX) + 27;
    }

    private Rect GetTradeSlotCellRect(int i)
    {
        GetTradeTrayColumnXs(out int tx1, out int tx2);
        float x = tx1 + ddx * (i & 1) + (tx2 - tx1) * (i & 2) / 2;
        float y = y1 + ddy * (i / 4);
        return new Rect(x, y, 48, 58);
    }

    private Rect GetTradeSelectionDotRect(int i)
    {
        GetTradeTrayColumnXs(out int tx1, out int tx2);
        float x = tx1 + ddx * (i & 1) + (tx2 - tx1) * (i & 2) / 2;
        float y = y1 + ddy * (i / 4);
        int xoff = (i & 1) > 0 ? xo2 : xo1;
        return new Rect(x + xoff, y + yo1, 9, 11);
    }

    /// <summary>Axis-aligned union of all eight trade slot hit rects (conversation UI).</summary>
    public Rect GetTradeTraysBoundingRect()
    {
        if (Conversations.runningConversation == null)
            return default;

        Rect u = GetTradeSlotCellRect(0);
        for (int i = 1; i < 8; ++i)
        {
            u = RectUnion(u, GetTradeSlotCellRect(i));
        }

        return u;
    }

    private static Rect RectUnion(Rect a, Rect b)
    {
        float xMin = Mathf.Min(a.xMin, b.xMin);
        float yMin = Mathf.Min(a.yMin, b.yMin);
        float xMax = Mathf.Max(a.xMax, b.xMax);
        float yMax = Mathf.Max(a.yMax, b.yMax);
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    private bool TryGetTradeSlotUnderMouse(Vector2 guiMouse, out int slotIndex)
    {
        slotIndex = -1;
        if (Conversations.runningConversation == null)
            return false;

        for (int i = 7; i >= 0; --i)
        {
            if (GetTradeSlotCellRect(i).Contains(guiMouse))
            {
                slotIndex = i;
                return true;
            }
        }

        return false;
    }

    private bool TryGetTradeSelectionDotUnderMouse(Vector2 guiMouse, out int slotIndex)
    {
        slotIndex = -1;
        if (Conversations.runningConversation == null)
            return false;

        for (int i = 7; i >= 0; --i)
        {
            if (GetTradeSelectionDotRect(i).Contains(guiMouse))
            {
                slotIndex = i;
                return true;
            }
        }

        return false;
    }

    public bool IsGuiMouseOverTradeTraysBounding(Vector2 guiMouse)
    {
        Rect r = GetTradeTraysBoundingRect();
        return r.width > 0f && r.height > 0f && r.Contains(guiMouse);
    }

    private class InvSlot
    {
        // cx,cy is for cursor x,y (and also for items that use their inventory graphic for the paperdoll)
        // ax,ay is for item x,y
        public InvSlot(int _cx, int _cy, int _ax, int _ay, int _goLeft, int _goRight, int _goUp, int _goDown)
        {
            cx = _cx;
            cy = _cy;
            ax = _ax;
            ay = _ay;
            goLeft = _goLeft;
            goRight = _goRight;
            goUp = _goUp;
            goDown = _goDown;
        }

        public readonly int cx;
        public readonly int cy;
        public readonly int ax;
        public readonly int ay;
        public readonly int goLeft;
        public readonly int goRight;
        public readonly int goUp;
        public readonly int goDown;
    }

    private static InvSlot[] invSlots =
    {
        new InvSlot(9, 6, 9, 6, -1, 1, -1, 3), // 0
        new InvSlot(34, 3, 31, 3, 0, 2, -1, 4), // 1
        new InvSlot(58, 6, 58, 6, 1, -1, -1, 5), // 2
        new InvSlot(6, 28, 6, 28, -1, 4, 0, 7), // 3
        new InvSlot(34, 23, 26, 15, 3, 5, 1, 6), // 4
        new InvSlot(60, 28, 60, 28, 4, -1, 2, 9), // 5
        new InvSlot(20, 37, 25, 35, 3, 5, 4, 8), // 6 - hands
        new InvSlot(18, 43, 18, 43, 3, 8, 6, 10), // 7
        new InvSlot(34, 44, 32, 17, 7, 9, 6, 10), // 8
        new InvSlot(49, 43, 49, 43, 8, 5, 6, 10), // 9
        new InvSlot(34, 60, 30, 59, 7, 9, 8, -1), // 10
    };

    public UUObject[] invSlotContents = new UUObject[11];

    // map of (object type & 31) to paperdoll position
    private static EInvSlot[] slotMap =
    {
        EInvSlot.Torso, EInvSlot.Torso, EInvSlot.Torso,
        EInvSlot.Legs, EInvSlot.Legs, EInvSlot.Legs,
        EInvSlot.Hands, EInvSlot.Hands, EInvSlot.Hands,
        EInvSlot.Feet, EInvSlot.Feet, EInvSlot.Feet,
        EInvSlot.Head, EInvSlot.Head, EInvSlot.Head,
        EInvSlot.Feet, // dragonskin boots
        EInvSlot.Head, EInvSlot.Head, EInvSlot.Head, // crowns
        EInvSlot.None, EInvSlot.None, EInvSlot.None,
        EInvSlot.RightFinger,
        EInvSlot.LeftHand,
        EInvSlot.RightFinger, EInvSlot.RightFinger, EInvSlot.RightFinger,
        EInvSlot.LeftHand, EInvSlot.LeftHand, EInvSlot.LeftHand, EInvSlot.LeftHand,
        EInvSlot.LeftHand
    };

    private static EInvSlot[] slotDrawOrder =
    {
        EInvSlot.Legs,
        EInvSlot.Torso,
        EInvSlot.Head,
        EInvSlot.Feet,
        EInvSlot.Hands,
        EInvSlot.RightShoulder,
        EInvSlot.LeftShoulder,
        EInvSlot.RightHand,
        EInvSlot.LeftHand,
        EInvSlot.RightFinger,
        EInvSlot.LeftFinger,
    };

    // A map of all object types to a conceptual "size" value.
    // Size Scale: 1=Tiny, 2=Small, 3=Medium, 4=Large, 5=Huge
    private static readonly Dictionary<EObjectType, int> objectSizes = new()
    {
        // === TINY (SIZE 1) ===
        // --- Rings, Keys, & Quest Items ---
        { EObjectType.IronRing, 1 }, { EObjectType.GoldRing, 1 }, { EObjectType.SilverRing, 1 }, { EObjectType.RedRing, 1 },
        { EObjectType.KeyOfTruth, 1 }, { EObjectType.KeyOfLove, 1 }, { EObjectType.KeyOfCourage, 1 }, { EObjectType.TwoPartKeyA, 1 },
        { EObjectType.TwoPartKeyB, 1 }, { EObjectType.TwoPartKeyC, 1 }, { EObjectType.KeyOfInfinity, 1 }, { EObjectType.KeyA, 1 },
        { EObjectType.KeyB, 1 }, { EObjectType.KeyC, 1 }, { EObjectType.KeyD, 1 }, { EObjectType.KeyE, 1 },
        { EObjectType.KeyF, 1 }, { EObjectType.KeyG, 1 }, { EObjectType.KeyH, 1 }, { EObjectType.KeyI, 1 },
        { EObjectType.KeyJ, 1 }, { EObjectType.KeyK, 1 }, { EObjectType.KeyL, 1 }, { EObjectType.KeyM, 1 }, { EObjectType.KeyN, 1 },
        { EObjectType.Lockpick, 1 }, { EObjectType.CrystalSplinter, 1 }, { EObjectType.OrbRock, 1 }, { EObjectType.BlockOfIncense, 1 },
        { EObjectType.StrongThread, 1 }, { EObjectType.SilverSeed, 1 }, { EObjectType.Leeches, 1 }, { EObjectType.Moonstone, 1 },
        { EObjectType.Spike, 1 }, { EObjectType.OilFlask, 1 }, { EObjectType.Amulet, 1 }, { EObjectType.AnkhPendant, 1 },
        { EObjectType.Medallion, 1 }, { EObjectType.Figurine, 1 }, { EObjectType.DragonScales, 1 }, { EObjectType.BlockOfBurningIncense, 1 },
        // --- Runes & Ammo ---
        { EObjectType.Runestone, 1 },
        { EObjectType.RunestoneAn, 1 }, { EObjectType.RunestoneBet, 1 }, { EObjectType.RunestoneCorp, 1 }, { EObjectType.RunestoneDes, 1 },
        { EObjectType.RunestoneEx, 1 }, { EObjectType.RunestoneFlam, 1 }, { EObjectType.RunestoneGrav, 1 }, { EObjectType.RunestoneHur, 1 },
        { EObjectType.RunestoneIn, 1 }, { EObjectType.RunestoneJux, 1 }, { EObjectType.RunestoneKal, 1 }, { EObjectType.RunestoneLor, 1 },
        { EObjectType.RunestoneMani, 1 }, { EObjectType.RunestoneNox, 1 }, { EObjectType.RunestoneOrt, 1 }, { EObjectType.RunestonePor, 1 },
        { EObjectType.RunestoneQuas, 1 }, { EObjectType.RunestoneRel, 1 }, { EObjectType.RunestoneSanct, 1 }, { EObjectType.RunestoneTym, 1 },
        { EObjectType.RunestoneUus, 1 }, { EObjectType.RunestoneVas, 1 }, { EObjectType.RunestoneWis, 1 }, { EObjectType.RunestoneYlem, 1 },
        { EObjectType.SlingStone, 1 }, { EObjectType.CrossbowBolt, 1 }, { EObjectType.Arrow, 1 }, { EObjectType.Stone, 1 },
        // --- Treasure ---
        { EObjectType.Coin, 1 }, { EObjectType.GoldCoin, 1 }, { EObjectType.Ruby, 1 }, { EObjectType.RedGem, 1 },
        { EObjectType.SmallBlueGem, 1 }, { EObjectType.LargeBlueGem, 1 }, { EObjectType.Sapphire, 1 }, { EObjectType.Emerald, 1 },
        { EObjectType.LargeGoldNugget, 1 }, { EObjectType.GoldChain, 1 }, { EObjectType.GoldPlate, 1 },
        // --- Food & Potions ---
        { EObjectType.PieceOfMeat, 1 }, { EObjectType.LoafOfBreadA, 1 }, { EObjectType.PieceOfCheese, 1 }, { EObjectType.Apple, 1 },
        { EObjectType.EarOfCorn, 1 }, { EObjectType.LoafOfBreadB, 1 }, { EObjectType.Fish, 1 }, { EObjectType.Popcorn, 1 },
        { EObjectType.Mushroom, 1 }, { EObjectType.Toadstool, 1 }, { EObjectType.BottleOfAle, 1 }, { EObjectType.RedPotion, 1 },
        { EObjectType.GreenPotion, 1 }, { EObjectType.BottleOfWater, 1 }, { EObjectType.FlaskOfPort, 1 }, { EObjectType.BottleOfWine, 1 },
        { EObjectType.RotwormStew, 1 },
        // --- Small Containers (as items) ---
        { EObjectType.Pouch, 1 }, { EObjectType.MapCase, 1 }, { EObjectType.RuneBag, 1 }, { EObjectType.OpenPouch, 1 }, { EObjectType.OpenMapCase, 1 },

        // === SMALL (SIZE 2) ===
        { EObjectType.Dagger, 2 }, // Special case weapon
        { EObjectType.WandA, 2 }, { EObjectType.WandB, 2 }, { EObjectType.WandC, 2 }, { EObjectType.WandD, 2 },
        { EObjectType.BrokenWandA, 2 }, { EObjectType.BrokenWandB, 2 }, { EObjectType.BrokenWandC, 2 }, { EObjectType.BrokenWandD, 2 },
        { EObjectType.Candle, 2 }, { EObjectType.Taper, 2 }, { EObjectType.Torch, 2 }, { EObjectType.LitCandle, 2 }, { EObjectType.LitTaper, 2 },
        { EObjectType.BookA, 2 }, { EObjectType.BookB, 2 }, { EObjectType.BookC, 2 }, { EObjectType.BookD, 2 }, { EObjectType.BookE, 2 },
        { EObjectType.BookF, 2 }, { EObjectType.BookOfHonesty, 2 }, { EObjectType.BookH, 2 }, { EObjectType.ExplodingBook, 2 },
        { EObjectType.ScrollA, 2 }, { EObjectType.ScrollB, 2 }, { EObjectType.ScrollC, 2 }, { EObjectType.ScrollD, 2 },
        { EObjectType.ScrollE, 2 }, { EObjectType.ScrollF, 2 }, { EObjectType.ScrollG, 2 }, { EObjectType.Map, 2 },
        { EObjectType.RockHammer, 2 }, { EObjectType.FishingPole, 2 }, { EObjectType.Flute, 2 }, { EObjectType.Mandolin, 2 },
        { EObjectType.Goblet, 2 }, { EObjectType.Sceptre, 2 }, { EObjectType.ShinyCup, 2 }, { EObjectType.PieceOfWoodA, 2 },
        { EObjectType.PieceOfWoodB, 2 }, { EObjectType.PlantB, 2 }, { EObjectType.PlantC, 2 }, { EObjectType.PictureOfTom, 2 },
        { EObjectType.GemCutterOfCoulnes, 2 }, { EObjectType.Orb, 2 }, { EObjectType.BrokenBlade, 2 }, { EObjectType.BrokenHilt, 2 },
        { EObjectType.ResilientSphere, 2 }, { EObjectType.Spell, 2 }, { EObjectType.DeadRotworm, 2 },

        // === MEDIUM (SIZE 3) ===
        // --- Weapons (Standard Size) ---
        { EObjectType.Fist, 3}, { EObjectType.HandAxe, 3 }, { EObjectType.BattleAxe, 3 }, { EObjectType.Axe, 3 }, { EObjectType.Shortsword, 3 },
        { EObjectType.Longsword, 3 }, { EObjectType.Broadsword, 3 }, { EObjectType.Cudgel, 3 }, { EObjectType.LightMace, 3 },
        { EObjectType.Mace, 3 }, { EObjectType.ShinySword, 3 }, { EObjectType.JeweledAxe, 3 }, { EObjectType.BlackSword, 3 },
        { EObjectType.JeweledSword, 3 }, { EObjectType.JeweledMace, 3 }, { EObjectType.Sling, 3 }, { EObjectType.Bow, 3 },
        { EObjectType.Crossbow, 3 }, { EObjectType.JeweledBow, 3 }, { EObjectType.BrokenAxe, 3 }, { EObjectType.BrokenSword, 3 },
        { EObjectType.BrokenMace, 3 },
        // --- Smaller Armor & Shields ---
        { EObjectType.LeatherGloves, 3 }, { EObjectType.ChainGauntlets, 3 }, { EObjectType.PlateGauntlets, 3 },
        { EObjectType.LeatherBoots, 3 }, { EObjectType.ChainBoots, 3 }, { EObjectType.PlateBoots, 3 },
        { EObjectType.DragonskinBoots, 3 }, { EObjectType.LeatherCap, 3 }, { EObjectType.ChainCowl, 3 },
        { EObjectType.Helmet, 3 }, { EObjectType.CrownA, 3 }, { EObjectType.CrownB, 3 }, { EObjectType.CrownC, 3 },
        { EObjectType.WoodenShield, 3 }, { EObjectType.SmallShield, 3 }, { EObjectType.Buckler, 3 }, { EObjectType.BrokenShield, 3 },
        // --- Other Medium Items ---
        { EObjectType.Lantern, 3 }, { EObjectType.LitLantern, 3 }, { EObjectType.LitTorch, 3 }, { EObjectType.LeatherVest, 3 },
        { EObjectType.SkullA, 3 }, { EObjectType.SkullB, 3 }, { EObjectType.GlowingRock, 3 }, { EObjectType.Urn, 3 },
        { EObjectType.Quiver, 3 }, { EObjectType.Bowl, 3 }, { EObjectType.BoneA, 3 }, { EObjectType.BoneB, 3 },
        { EObjectType.PileOfBonesA, 3 },
        { EObjectType.PileOfDebrisD, 3 }, { EObjectType.PileOfDebrisE, 3 },

        // === LARGE (SIZE 4) ===
        // --- Bulky Armor & Shields ---
        { EObjectType.MailShirt, 4 }, { EObjectType.Breastplate, 4 }, { EObjectType.LeatherLeggings, 4 },
        { EObjectType.MailLeggings, 4 }, { EObjectType.PlateLeggings, 4 },
        { EObjectType.ShinyShield, 4 }, { EObjectType.JeweledShield, 4 },
        // --- Containers (as items) ---
        { EObjectType.Sack, 4 }, { EObjectType.Pack, 4 }, { EObjectType.Box, 4 },
        { EObjectType.Chest, 4 }, { EObjectType.GoldCoffer, 4 }, { EObjectType.OpenSack, 4 }, { EObjectType.OpenPack, 4 },
        { EObjectType.OpenBox, 4 }, { EObjectType.OpenGoldCoffer, 4 },
        // --- Other Large Items ---
        { EObjectType.Pole, 4 }, { EObjectType.SmallBoulder, 4 },

        // === HUGE (SIZE 5) ===
        { EObjectType.TowerShield, 5 },
        { EObjectType.Bedroll, 5 },
        { EObjectType.Standard, 4 }, // A battle standard/flag: a pack holds it; the original takes it anywhere at 0.4 stones
        { EObjectType.Fountain, 5 },
        { EObjectType.Boulder, 5 },
        { EObjectType.LotusEspritTurbo, 5 }
    };

    public static void ShowPanel()
    {
        if (sInv == null || !PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }
        StatsPanel.sStatsPanel?.Hide();
        if (PlayerPanelState.ActivePanel != EPlayerPanel.Inventory)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.Inventory, fromUserToggle: false);
        }
        sInv.holdTime = 2.0f;
    }

    public static void HidePanel(bool fromUserToggle = true)
    {
        if (PlayerPanelState.ActivePanel == EPlayerPanel.Inventory)
        {
            sInv.TryStowMouseCursorCarriedPortable();
            PlayerPanelState.SetPanel(EPlayerPanel.None, fromUserToggle);
        }
        sInv.holdTime = 0.0f;
        sInv.inventorySlideWasOpenLastFrame = false;
    }

    /// <summary>
    /// Return <see cref="mouseCursorCarriedPortable"/> to inventory via <see cref="Add"/> rules (container stack, size, merge).
    /// </summary>
    public bool TryStowMouseCursorCarriedPortable()
    {
        UUObject carried = mouseCursorCarriedPortable;
        if (carried == null)
        {
            return true;
        }

        mouseCursorCarriedPortable = null;
        if (usingItem == carried)
        {
            usingItem = null;
        }

        CancelPendingThrowCloseInventory();

        if (FindObjectInInventory(carried) != null)
        {
            return true;
        }

        Add(carried);
        return true;
    }

    /// <summary>
    /// Opens the inventory on an item just put in the pack by the F key, as a mouse pick-up opens it with the item on
    /// the cursor. An item that merged into a stack is not in the list itself, and the selection then stays.
    /// </summary>
    public void ShowPanelOn(UUObject obj)
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        StatsPanel.sStatsPanel?.Hide();
        if (PlayerPanelState.ActivePanel != EPlayerPanel.Inventory)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.Inventory, fromUserToggle: false);
        }

        int listIndex = GetCurrentListInternal().IndexOf(obj);
        if (listIndex >= 0)
        {
            currentArea = EInventoryArea.Stuff;
            index = listIndex;
            viewIndex = Mathf.Max(0, index - 12) & ~3;
        }
    }

    public void BeginWorldPickupFromGround(UUObject obj)
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        (obj as Food)?.NoticeSeen();
        mouseCursorCarriedPortable = obj;
        usingItem = null;
        StatsPanel.sStatsPanel?.Hide();
        if (PlayerPanelState.ActivePanel != EPlayerPanel.Inventory)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.Inventory, fromUserToggle: false);
        }

        currentArea = EInventoryArea.Stuff;
        List<UUObject> list = GetCurrentListInternal();
        index = list.Count;
        viewIndex = Mathf.Max(0, index - 12) & ~3;
        TutorialManager.NotifyPickup();
    }

    /// <summary>
    /// Gets the conceptual size of any game object.
    /// </summary>
    private static int GetObjectSize(UUObject obj)
    {
        if (obj == null) return 0;
        // Return defined size or a default of 2 (Small) if not in the map.
        return objectSizes.TryGetValue(obj.type, out int size) ? size : 2;
    }
    
    // A map of container types to the maximum item size they can hold.
    private static readonly Dictionary<EObjectType, int> containerSizeLimits = new()
    {
        { EObjectType.Pouch, 1 },      // Can only hold Tiny items
        { EObjectType.RuneBag, 1 },    // Can only hold Tiny items
        { EObjectType.MapCase, 2 },    // Scrolls and maps (Small)
        { EObjectType.Sack, 3 },       // Can hold items up to Medium size
        { EObjectType.Pack, 4 },       // Can hold items up to Large size
        { EObjectType.Box, 4 },        // Can hold items up to Large size
        { EObjectType.Chest, 4 },      // Can hold items up to Large size
        { EObjectType.GoldCoffer, 4 }  // Can hold items up to Large size
    };

    /// <summary>
    /// Gets the maximum item size a container can hold.
    /// </summary>
    private static int GetContainerSizeLimit(UUObject container)
    {
        if (container == null) return int.MaxValue; // Root inventory can hold any size
        if (UUObject.GetClass(container.type) != UUObject.EClass.Containers) return 0;
        // Return defined limit or a default of 2 (Small) if not in the map.
        return containerSizeLimits.TryGetValue(container.type, out int limit) ? limit : 2;
    }

    private static bool FitsInMapCase(UUObject obj)
    {
        return obj != null
            && obj.type >= EObjectType.ScrollA
            && obj.type <= EObjectType.ScrollG;
    }
    
    
    public void Clear()
    {
        inventory.Clear();
        stack.Clear();
        viewIndexWhenOpened.Clear();
        viewIndexWhenClosed.Clear();
        for (int i = 0; i < invSlotContents.Length; ++i)
        {
            if (invSlotContents[i] != null)
            {
                invSlotContents[i].Unequip();
                invSlotContents[i] = null;
            }
        }

        index = 0;
        viewIndex = 0;
        usingItem = null;
        mouseCursorCarriedPortable = null;
        HowMany.sHowMany.howManyItem = null;
    }

    public void ClearStack()
    {
        stack.Clear();
        viewIndexWhenOpened.Clear();
        viewIndexWhenClosed.Clear();
    }

    public List<UUObject> GetCurrentListInternal()
    {
        List<UUObject> itemsToDisplay = inventory;
        int stackCount = stack.Count;
        if (stackCount > 0)
        {
            // Check if the stack object is null or destroyed before accessing it
            UUObject topStackObj = stack[stackCount - 1];
            if (topStackObj == null || topStackObj.gameObject == null)
            {
                // Remove destroyed objects from the stack
                stack.RemoveAt(stackCount - 1);
                return itemsToDisplay; // Fall back to root inventory
            }
            
            UUObject stackObj = topStackObj.GetComponent<UUObject>();
            if (stackObj != null && stackObj.contents != null)
            {
                itemsToDisplay = stackObj.contents;
            }
        }

        return itemsToDisplay;
    }

    public UUObject GetCurrentItemInternal()
    {
        List<UUObject> objs = GetCurrentListInternal();
        if (objs != null && index >= 0 && index < objs.Count)
        {
            return objs[index];
        }

        return null;
    }

    /// <summary>The view of the list below each container when it was last opened, put back when it closes.</summary>
    private readonly Dictionary<UUObject, int> viewIndexWhenOpened = new();

    /// <summary>The view inside each container when it was last closed, put back when it opens again.</summary>
    private readonly Dictionary<UUObject, int> viewIndexWhenClosed = new();

    /// <summary>
    /// The lowest a view can go for a list of <paramref name="count"/>: the one where the empty cell
    /// after the last item is on the bottom row, as <see cref="TryApplyStuffViewScroll"/> allows.
    /// </summary>
    private static int MaxViewIndex(int count)
    {
        return Mathf.Max(0, (count - 12) & ~3);
    }

    /// <summary>
    /// The sound of a panel - the inventory, the stats or the magic - starting to slide in or out, when
    /// <paramref name="target"/> differs from <paramref name="lastTarget"/>, which it then takes. Ours: the
    /// original turns its one panel in silence. The slide reaches 99% in 0.2 s; the clip lasts 0.45 s, the user's choice.
    /// Two panels trading places in one frame sound once.
    /// </summary>
    public static void SoundPanelSlide(ref float lastTarget, float target)
    {
        if (target == lastTarget)
        {
            return;
        }

        bool opening = target > lastTarget;
        lastTarget = target;
        if (sInv != null && Time.frameCount != panelSlideFrame && PlayerInput.PanelSound)
        {
            panelSlideFrame = Time.frameCount;
            Utils.PlayClip2d(opening ? sInv.slideIn : sInv.slideOut, PanelSlideVolume, false);
        }
    }

    private const float PanelSlideVolume = 0.38f;

    private void OpenContainer(UUObject container)
    {
        viewIndexWhenOpened[container] = viewIndex;
        stack.Add(container);
        // Back where the player left it, unless what it holds has shrunk since.
        viewIndexWhenClosed.TryGetValue(container, out int closed);
        viewIndex = Mathf.Clamp(closed & ~3, 0, MaxViewIndex(GetCurrentListInternal().Count));
        index = viewIndex;
        Utils.PlayClip2d(open);
    }

    public void BackOutOfContainer()
    {
        UUObject bag = stack[^1];
        viewIndexWhenClosed[bag] = viewIndex;
        stack.Remove(bag);
        index = GetCurrentListInternal().IndexOf(bag);
        // The list comes back as it was when the container was opened, with the container where it
        // was; only if the list has changed so that it would be out of sight is it brought to the
        // last row.
        if (viewIndexWhenOpened.TryGetValue(bag, out int opened) && index >= opened && index < opened + 16
            && opened <= MaxViewIndex(GetCurrentListInternal().Count))
            viewIndex = opened;
        else
            viewIndex = Mathf.Max(0, index - 12) & ~3;
        Utils.PlayClip2d(backOut);
    }

    public UUObject GetCurrentContainerInternal()
    {
        int stackCount = stack.Count;
        if (stackCount > 0)
        {
            // Check if the stack object is null or destroyed before accessing it
            UUObject topStackObj = stack[stackCount - 1];
            if (topStackObj == null || topStackObj.gameObject == null)
            {
                // Remove destroyed objects from the stack
                stack.RemoveAt(stackCount - 1);
                return null; // Fall back to no container
            }
            
            return topStackObj.GetComponent<UUObject>();
        }
        return null;
    }

    public static UUObject GetCurrentItem()
    {
        return sInv.GetCurrentItemInternal();
    }
    
    public static void Add(UUObject obj)
    {
        (obj as Food)?.NoticeSeen();
        ApplyItemGrantSideEffects(obj);
        sInv.AddRecursive(obj);
    }

    /// <summary>
    /// An item of the pack's top list back from a save, at the end of the list and joined to nothing: piles the
    /// player kept apart stay apart, as Add() would not leave them.
    /// </summary>
    public static void RestoreToPack(UUObject obj)
    {
        ApplyItemGrantSideEffects(obj);
        sInv.inventory.Add(obj);
    }

    /// <summary>Fresh quest/script reward: mouse/kb cursor carry; gamepad direct stuff-list add.</summary>
    public static void GrantNewItemToMouseOrInventory(UUObject obj)
    {
        if (obj == null || sInv == null)
        {
            return;
        }

        ApplyItemGrantSideEffects(obj);
        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
        {
            sInv.BeginWorldPickupFromGround(obj);
        }
        else
        {
            sInv.AddRecursive(obj);
            TutorialManager.NotifyPickup();
        }
    }

    private static void ApplyItemGrantSideEffects(UUObject obj)
    {
        if (obj == null)
        {
            return;
        }

        switch (obj.type)
        {
        case EObjectType.BookOfHonesty:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Book;
            break;
        case EObjectType.BottleOfWine:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Bottle;
            break;
        case EObjectType.ShinyCup:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Cup;
            break;
        case EObjectType.IronRing:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Ring;
            break;
        case EObjectType.ShinyShield:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Shield;
            break;
        case EObjectType.ShinySword:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Sword;
            break;
        case EObjectType.Standard:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Standard;
            break;
        case EObjectType.Taper:
            PlayerData.sData.talismansCollected |= 1 << (int)ETalisman.Taper;
            break;
        }
    }

    private void AddRecursive(UUObject obj)
    {
        UUObject bag = GetCurrentContainerInternal();

        // If we are trying to place an object into a container...
        if (bag != null)
        {
            // --- Special Rule Application ---
            // A pouch cannot contain another small container like itself.
            if (bag.type == EObjectType.Pouch)
            {
                if (obj.type is EObjectType.Pouch or EObjectType.RuneBag or EObjectType.MapCase)
                {
                    Messages.Add("A pouch cannot hold another container.");
                    BackOutOfContainer();
                    AddRecursive(obj); // Recurse to place in parent container
                    return;
                }
            }

            // --- General Size Check ---
            int objectSize = GetObjectSize(obj);
            int containerLimit = GetContainerSizeLimit(bag);

            // Check if the object is too large for this container's limit.
            if (objectSize > containerLimit)
            {
                // The item is too big. Back out and try the parent container.
                string itemName = obj.quantity > 1 ? obj.pluralName : obj.singularName;
                Messages.Add($"The {itemName} won't fit in the {bag.singularName}.");
                BackOutOfContainer();
                AddRecursive(obj); // Recursive call
                return;
            }

            // Too heavy for the bag or one that holds it (ContainerTooFull()): the parent's list, as for one too big.
            UUObject full = ContainerTooFull(bag, obj, obj.carryWeightWithContents);
            if (full != null)
            {
                Messages.Add($"The {full.singularName} is too full.");
                BackOutOfContainer();
                AddRecursive(obj);
                return;
            }
        }

        if (bag != null)
        {
            if (bag.type == EObjectType.RuneBag)
            {
                BackOutOfContainer();
            }
            if (bag.type == EObjectType.MapCase)
            {
                if (!FitsInMapCase(obj))
                {
                    Messages.Add("Only scrolls and maps can be placed in a map case.");
                    BackOutOfContainer();
                    AddRecursive(obj); // Recurse to place in parent container
                    return;
                }
            }
            if (bag.type == EObjectType.Quiver)
            {
                if (obj.type is not (EObjectType.Arrow or EObjectType.CrossbowBolt))
                {
                    string itemName = obj.quantity > 1 ? obj.pluralName : obj.singularName;
                    Messages.Add($"Only arrows and bolts can be placed in a quiver.");
                    BackOutOfContainer();
                    AddRecursive(obj); // Recurse to place in parent container
                    return;
                }
            }
        }
        
        if (obj.stackable)
        {
            // try to find another like object in the same list
            List<UUObject> curList = GetCurrentListInternal();
            for (int i = 0; i < curList.Count; ++i)
            {
                // TODO: check for enchanted etc
                if (CanJoinStack(curList[i], obj, obj.quantity))
                {
                    JoinStack(curList[i], obj, obj.quantity);
                    Utils.DestroyItem(obj);

                    // scroll to show it
                    index = i;
                    viewIndex = Mathf.Max(0, index - 12) & ~3;

                    holdTime = 2.0f;
                    return;
                }
            }
        }

        GetCurrentListInternal().Add(obj);

        // scroll to show it at the bottom of the list
        index = GetCurrentListInternal().Count - 1;
        viewIndex = Mathf.Max(0, index - 12) & ~3;
        currentArea = EInventoryArea.Stuff;

        holdTime = 2.0f;
    }
    
    public static bool Contains(EObjectType type)
    {
        return sInv.ContainsInternal(type);
    }

    private bool ContainsInternal(EObjectType type)
    {
        bool found = false;
        foreach (UUObject obj in inventory)
        {
            if (obj.ContainsRecursive(type))
            {
                found = true;
                break;
            }
        }

        return found;
    }

    public static List<UUObject> GetAllItems()
    {
        List<UUObject> allItems = new List<UUObject>();
        allItems.AddRange(sInv.inventory);
        foreach (UUObject obj in sInv.inventory)
        {
            obj.GetAllContents(allItems);
        }

        return allItems;
    }

    private AudioClip GetCombinationSound(EObjectType obj1Type, EObjectType obj2Type)
    {
        if (combinationSounds == null || combinationSounds.Count == 0)
        {
            return null;
        }

        // Check both orders (obj1+obj2 and obj2+obj1) since combinations can work either way
        foreach (CombinationSoundEntry entry in combinationSounds)
        {
            if (entry.soundClip == null)
            {
                continue;
            }

            if ((entry.object1 == obj1Type && entry.object2 == obj2Type) ||
                (entry.object1 == obj2Type && entry.object2 == obj1Type))
            {
                return entry.soundClip;
            }
        }

        return null;
    }

    private void DoEquip(UUObject obj, List<UUObject> currentList)
    {
        if (obj.quantity > 1)
        {
            int quantityRemaining = obj.quantity - 1;
            obj.quantity = 1;
            UUObject newItem = LevelLoader.CreateObjectOfType(obj.type);
            newItem.quantity = quantityRemaining;
            CopyPeeledStackProperties(obj, newItem);
            // Same as Split(): remainder must get name strings for GetLookName()
            newItem.PostLoadInitialize();
            currentList.Insert(index, newItem);
        }
        int swapInsertIndex = index;
        currentList.Remove(obj);
        
        EInvSlot invSlot = EInvSlot.None;
        if (obj is Standard || obj is LightSource)
        {
            invSlot = FreeHoldingSlotOrFirst();
        }
        else switch (obj.getClass)
        {
        case UUObject.EClass.Armour:
        case UUObject.EClass.Armour2:
            // find where on the body to put it
            invSlot = slotMap[(int)obj.type & 31];
            if (invSlot == EInvSlot.LeftHand && PlayerData.sData.leftHanded)
            {
                invSlot = EInvSlot.RightHand;
            }

            if (invSlot == EInvSlot.RightFinger
                && invSlotContents[(int)EInvSlot.RightFinger] != null
                && invSlotContents[(int)EInvSlot.LeftFinger] == null)
            {
                invSlot = EInvSlot.LeftFinger;
            }
            break;
        case UUObject.EClass.Weapons:
            // try to put in weapon hand
            invSlot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
            if (fist.isActiveAndEnabled)
            {
                fist.Unequip();
            }
            break;
        case UUObject.EClass.LampsAndWands:
            invSlot = EInvSlot.RightShoulder;
            if (invSlotContents[(int)EInvSlot.RightShoulder] != null
                && invSlotContents[(int)EInvSlot.LeftShoulder] == null)
            {
                invSlot = EInvSlot.LeftShoulder;
            }
            break;
        }

        if (invSlot != EInvSlot.None)
        {
            // swap for what's there already
            if (invSlotContents[(int)invSlot] != null)
            {
                UUObject oldObj = invSlotContents[(int)invSlot];
                oldObj.Unequip();
                currentList.Insert(swapInsertIndex, oldObj);
            }

            invSlotContents[(int)invSlot] = obj;
            
            // I tried modifying the pitch based on armor/weapon rating
            // but that was confusing as the sound length changed and longer sounds seemed stronger

            Utils.PlayClip2d(PlayerObject.Player.pickupClip);
        }
        else
        {
            Utils.PlayClip2d(PlayerObject.Player.pickupClip);
        }

        index = Mathf.Max(0, Mathf.Min(index, currentList.Count - 1));
    }

    private void TryEquipSelection(List<UUObject> currentList)
    {
        if (index >= currentList.Count)
        {
            return;
        }

        UUObject obj = currentList[index];
        if (obj == null)
        {
            return;
        }

        // A used-up light is not put on: lighting it is all Equip is for (UW.EXE 0x37266 refuses it
        // with string 124).
        if (obj is LightSource && obj.quality <= 0)
        {
            Messages.Add(1, 124); // that light is already used up
            Utils.PlayClip2d(fail);
            usingItem = null;
            return;
        }

        switch (obj.Equip())
        {
        case EEquipAction.Consume:
            // remove one from inventory
            if (obj.quantity > 1)
            {
                obj.quantity--;
            }
            else
            {
                currentList.Remove(obj);
                index = Mathf.Clamp(index, 0, currentList.Count - 1);
            }
            break;
        case EEquipAction.Equip:
            DoEquip(obj, currentList);
            break;
        }
        usingItem = null;
    }

    /// <summary>Y / RMB secondary hint for stuff grid (excludes floating Store over containers).</summary>
    private bool TryGetStuffSecondaryUseHint(UUObject obj, bool hoverPaperdoll, out string hint)
    {
        hint = null;
        if (obj == null)
        {
            return false;
        }

        if (hoverPaperdoll)
        {
            hint = "Unequip";
            return true;
        }

        // the rune bag opens the magic panel (mod 1080); in a conversation it is traded like anything else
        if (obj.type == EObjectType.RuneBag && Conversations.runningConversation == null)
        {
            hint = "Magic panel";
            return true;
        }

        if (obj.getClass == UUObject.EClass.Containers
            && !(Conversations.runningConversation != null && obj.type == EObjectType.RuneBag))
        {
            return false;
        }

        if (Conversations.runningConversation != null)
        {
            hint = "Trade";
            return true;
        }

        hint = obj.GetUseText();
        return !string.IsNullOrEmpty(hint);
    }

    /// <summary>Same as gamepad Y on the stuff list: trade / equip / eat / map Equip side-effects (<see cref="TryEquipSelection"/>).</summary>
    private void RunStuffYButtonActionAtIndex(List<UUObject> currentList, int cellIdx)
    {
        if (cellIdx < 0 || cellIdx >= currentList.Count || currentList[cellIdx] == null)
            return;

        int savedIndex = index;
        index = cellIdx;
        try
        {
            if (Conversations.runningConversation != null)
            {
                UUObject obj = GetCurrentItemInternal();
                if (obj != null)
                {
                    HowMany.sHowMany.howMany = 1;
                    if (obj.quantity > 1)
                    {
                        HowMany.AskHowMany(EHowManyReason.Trade, obj);
                    }
                    else
                    {
                        TryPutSelectionInTradeTray();
                    }
                }
            }
            else
            {
                UUObject obj = GetCurrentItemInternal();
                if (obj != null && obj.type == EObjectType.RuneBag)
                {
                    // a right click (Y) on the rune bag opens the magic panel (mod 1080, the user's of 4 November
                    // 2026): its way when the key is taken away, as with the Classic keys
                    PlayerPanelInput.OpenMagicPanel();
                }
                else if (obj != null && TryGetStuffSecondaryUseHint(obj, hoverPaperdoll: false, out _))
                {
                    TryEquipSelection(currentList);
                }
            }
        }
        finally
        {
            index = savedIndex;
        }
    }

    private List<UUObject> FindListContainingItem(List<UUObject> list, UUObject obj)
    {
        if (list.Contains(obj)) return list;
        foreach (UUObject listObj in list)
        {
            if (listObj && listObj.contents != null && listObj.getClass == UUObject.EClass.Containers)
            {
                List<UUObject> potential = FindListContainingItem(listObj.contents, obj);
                if (potential != null)
                {
                    return potential;
                }
            }
        }

        return null;
    }

    public void RemoveItemFromInventory(UUObject obj)
    {
        List<UUObject> list = FindListContainingItem(inventory, obj);
        if (list != null)
        {
            list.Remove(obj);
        }
        if (obj == usingItem)
        {
            usingItem = null;
        }

        if (obj == mouseCursorCarriedPortable)
            mouseCursorCarriedPortable = null;
    }

    public void ReplaceItemInInventory(UUObject obj, UUObject rep)
    {
        List<UUObject> list = FindListContainingItem(inventory, obj);
        if (list != null)
        {
            int i = list.IndexOf(obj);
            list[i] = rep;
        }
    }

#if UNITY_EDITOR
    private static bool hasVerifiedSizes = false;
    /// <summary>
    /// A temporary, editor-only check that runs once to ensure all portable objects
    /// have a size defined in the objectSizes map.
    /// This uses the definitive 'isPortable' flag from the game data.
    /// </summary>
    private void VerifyAllObjectSizes()
    {
        if (hasVerifiedSizes) return;

        // List to hold the names of missing objects.
        List<string> missingObjects = new List<string>();

        // Get all possible values from the EObjectType enum.
        var allObjectTypes = System.Enum.GetValues(typeof(EObjectType));

        foreach (EObjectType itemType in allObjectTypes)
        {
            // Ensure the item type is within the bounds of the properties array.
            if ((int)itemType >= DataLoader.sDataLoader.comObjProps.Length) continue;

            // Check if the object is officially marked as portable in the game's data files.
            if (DataLoader.sDataLoader.comObjProps[(int)itemType].isPortable)
            {
                // If it's portable, it MUST have a size definition.
                if (!objectSizes.ContainsKey(itemType))
                {
                    // Add the missing enum name to our list.
                    missingObjects.Add(itemType.ToString());
                }
            }
        }

        if (missingObjects.Count > 0)
        {
            // Join all missing object names into a single string.
            string missingObjectsString = string.Join(", ", missingObjects);
            Debug.LogWarning($"Verification Finished: Found {missingObjects.Count} portable objects missing a size definition. Please add the following to the 'objectSizes' map:");
            // Log the single string for easy copy-pasting.
            Debug.LogWarning(missingObjectsString);
        }

        hasVerifiedSizes = true; // Mark as complete so it doesn't run again.
    }
#endif

    
    protected void Start()
    {
        sInv = this;
        // the face pictures a rebound action's hint is drawn with (PadGlyphs.DrawBound)
        PadGlyphs.Remember(aButton, bButton, xButton, yButton);
        if (GetComponent<SoftwareCursorOverlay>() == null)
            gameObject.AddComponent<SoftwareCursorOverlay>();

#if UNITY_EDITOR
        // Run the exhaustive check once at startup.
        VerifyAllObjectSizes();
#endif

        if (xButtonChargeRingMaterial != null)
        {
            chargeRingMatInstance = new Material(xButtonChargeRingMaterial);
        }

        if (fistToSpawn != null)
        {
            fist = Instantiate(fistToSpawn);
            fist.Equip();
        }
    }

    private void OnDestroy()
    {
        if (chargeRingMatInstance != null)
        {
            Destroy(chargeRingMatInstance);
            chargeRingMatInstance = null;
        }
    }

    private float aPressedTime;

    /// <summary>
    /// The pack was opened by the game with a pad button still down - the magic panel's cast button, when Name
    /// Enchantment opens the pack to wait for an item (mod 800) - so the pack's buttons are ignored until all are
    /// up: the held cast button would otherwise be a held Throw here, and throw the selected item when let go.
    /// </summary>
    private bool padButtonsDownWhenOpened;
    private bool wasExploringInventory;

    /// <summary>The pack is opening with pad buttons that may be down: they act only once they are let go.</summary>
    public void IgnorePadButtonsHeldNow()
    {
        padButtonsDownWhenOpened = true;
    }

    /// <summary>True while a button that was down when the game opened the pack, or any other of its buttons, is still down.</summary>
    private bool PadButtonsStillDownSinceOpened()
    {
        if (!padButtonsDownWhenOpened)
        {
            return false;
        }

        GameActions.PadInventoryActions pad = GameActions.PadInventory;
        // the frame of the release counts too, or a let-go Select would read as a tap
        if (pad.Select.IsPressed() || pad.SecondaryUse.IsPressed() || pad.Throw.IsPressed() || pad.Back.IsPressed()
            || pad.Select.WasReleasedThisFrame() || pad.SecondaryUse.WasReleasedThisFrame()
            || pad.Throw.WasReleasedThisFrame() || pad.Back.WasReleasedThisFrame())
        {
            return true;
        }

        padButtonsDownWhenOpened = false;
        return false;
    }
    public UUObject usingItem;

    private enum EInventoryArea
    {
        Stuff,
        Paperdoll,
        Trading,
        // The carry weight number. It can be selected so that the pad can show what it means, as
        // the pointer does; nothing is done with it.
        CarryWeight,
        // The weight in hand, the same on the other side (mod 160).
        HeldWeight
    }

    private EInventoryArea currentArea;

    private float invMoveNextFireLeft = -1f;
    private float invMoveNextFireRight = -1f;
    private float invMoveNextFireUp = -1f;
    private float invMoveNextFireDown = -1f;

    private static bool InvMoveLeftHeld()
        => GameActions.PadInventory.Left.IsPressed();

    private static bool InvMoveLeftPressedThisFrame()
        => GameActions.PadInventory.Left.WasPressedThisFrame();

    private static bool InvMoveRightHeld()
        => GameActions.PadInventory.Right.IsPressed();

    private static bool InvMoveRightPressedThisFrame()
        => GameActions.PadInventory.Right.WasPressedThisFrame();

    private static bool InvMoveUpHeld()
        => GameActions.PadInventory.Up.IsPressed();

    private static bool InvMoveUpPressedThisFrame()
        => GameActions.PadInventory.Up.WasPressedThisFrame();

    private static bool InvMoveDownHeld()
        => GameActions.PadInventory.Down.IsPressed();

    private static bool InvMoveDownPressedThisFrame()
        => GameActions.PadInventory.Down.WasPressedThisFrame();

    private bool ShouldInventoryMoveRepeat(ref float nextFireUnscaledTime, bool held, bool pressedThisFrame)
    {
        if (!held)
        {
            nextFireUnscaledTime = -1f;
            return false;
        }

        if (pressedThisFrame)
        {
            nextFireUnscaledTime = Time.unscaledTime + inventoryMoveRepeatInitialDelay;
            return true;
        }

        if (nextFireUnscaledTime < 0f)
            nextFireUnscaledTime = Time.unscaledTime + inventoryMoveRepeatInitialDelay;

        if (Time.unscaledTime >= nextFireUnscaledTime)
        {
            nextFireUnscaledTime = Time.unscaledTime + inventoryMoveRepeatInterval;
            return true;
        }

        return false;
    }

    private void SyncInventoryMoveRepeatIdleDirections()
    {
        if (!InvMoveLeftHeld()) invMoveNextFireLeft = -1f;
        if (!InvMoveRightHeld()) invMoveNextFireRight = -1f;
        if (!InvMoveUpHeld()) invMoveNextFireUp = -1f;
        if (!InvMoveDownHeld()) invMoveNextFireDown = -1f;
    }

    private void ResetInventoryMoveRepeatTimers()
    {
        invMoveNextFireLeft = -1f;
        invMoveNextFireRight = -1f;
        invMoveNextFireUp = -1f;
        invMoveNextFireDown = -1f;
    }

    private void RunPaperdollShortPrimaryReleaseAtSlot(int slotIndex)
    {
        UUObject obj = invSlotContents[slotIndex];
        // an item held on the pad and used on what is worn: incense or corn on the lit torch, oil on the lantern;
        // incense no longer puts the torch out (fix 490)
        if (obj != null && usingItem != null
            && (TryIncenseBurnInteraction(usingItem, obj) || TryCombineHeldOilWithPaperdollLight(obj) || TryPaperdollRecipe(obj)))
        {
            return;
        }

        if (obj != null)
        {
            if (obj is LightSource ls)
            {
                if (!CanCraftInInventory())
                {
                    return;
                }

                if (ls.IsLit())
                {
                    ls.SetLit(false);
                }
                else
                {
                    obj.InventoryLook();
                }
            }
            else
            {
                obj.InventoryLook();
            }
        }
    }

    /// <summary>Unequip into main stuff list (gamepad Y).</summary>
    private void RunPaperdollUnequipToStuffList(int slotIndex)
    {
        UUObject obj = invSlotContents[slotIndex];
        if (obj == null)
            return;

        // a lit light taken off is snuffed, and its sound is the one heard: the move's would cover it
        bool snuffed = obj is LightSource light && light.IsLit();
        obj.Unequip();
        if (!snuffed)
        {
            Utils.PlayClip2d(unequip);
        }

        List<UUObject> curList = GetCurrentListInternal();
        invSlotContents[slotIndex] = null;
        curList.Add(obj);
        currentArea = EInventoryArea.Stuff;
        index = curList.Count - 1;
        viewIndex = Mathf.Max(0, index - 12) & ~3;

        if (obj is WeaponBase)
            fist.Equip();
    }

    /// <summary>Strip from paperdoll into <see cref="mouseCursorCarriedPortable"/> (mouse drag-off).</summary>
    private void RunPaperdollDragPickupFromSlot(int slotIndex)
    {
        skipTradeHowManyOnNextFloatingDrop = false;
        UUObject obj = invSlotContents[slotIndex];
        if (obj == null)
            return;

        // a lit light taken off is snuffed, and its sound is the one heard: the move's would cover it
        bool snuffed = obj is LightSource light && light.IsLit();
        obj.Unequip();
        if (!snuffed)
        {
            Utils.PlayClip2d(unequip);
        }

        invSlotContents[slotIndex] = null;
        if (obj is WeaponBase)
            fist.Equip();

        usingItem = null;
        mouseCursorCarriedPortable = obj;
        currentArea = EInventoryArea.Stuff;
        List<UUObject> curList = GetCurrentListInternal();
        index = curList.Count;
        viewIndex = Mathf.Max(0, index - 12) & ~3;
        equipSlot = slotIndex;
    }

    private void UpdatePaperdoll()
    {
        if (ShouldInventoryMoveRepeat(ref invMoveNextFireLeft, InvMoveLeftHeld(), InvMoveLeftPressedThisFrame()))
        {
            // The weight in hand sits just left of the right ring, as the carry weight sits right of the left one,
            // and is reached from it the same ways, left and down.
            if (equipSlot == (int)EInvSlot.RightFinger)
            {
                Utils.PlayClip2d(moveCursor);
                currentArea = EInventoryArea.HeldWeight;
            }
            else if (invSlots[equipSlot].goLeft != -1)
            {
                Utils.PlayClip2d(moveCursor);
                equipSlot = invSlots[equipSlot].goLeft;
            }
            else if (Conversations.runningConversation != null)
            {
                Utils.PlayClip2d(moveCursor);
                currentArea = EInventoryArea.Trading;
                tradeSlot = 3;
            }
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireRight, InvMoveRightHeld(), InvMoveRightPressedThisFrame()) && invSlots[equipSlot].goRight != -1)
        {
            Utils.PlayClip2d(moveCursor);
            // The carry weight sits just right of the left ring, and is reached from it both
            // ways, right and down.
            if (equipSlot == (int)EInvSlot.LeftFinger)
            {
                currentArea = EInventoryArea.CarryWeight;
            }
            else
            {
                equipSlot = invSlots[equipSlot].goRight;
            }
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireUp, InvMoveUpHeld(), InvMoveUpPressedThisFrame()) && invSlots[equipSlot].goUp != -1)
        {
            Utils.PlayClip2d(moveCursor);
            equipSlot = invSlots[equipSlot].goUp;
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireDown, InvMoveDownHeld(), InvMoveDownPressedThisFrame()))
        {
            if (equipSlot == (int)EInvSlot.LeftFinger)
            {
                Utils.PlayClip2d(moveCursor);
                currentArea = EInventoryArea.CarryWeight;
            }
            else if (equipSlot == (int)EInvSlot.RightFinger)
            {
                Utils.PlayClip2d(moveCursor);
                currentArea = EInventoryArea.HeldWeight;
            }
            else if (invSlots[equipSlot].goDown != -1)
            {
                Utils.PlayClip2d(moveCursor);
                equipSlot = invSlots[equipSlot].goDown;
            }
            else if (InvMoveDownPressedThisFrame())
            {
                // Into the list only on a fresh press, as out of it.
                Utils.PlayClip2d(moveCursor);
                currentArea = EInventoryArea.Stuff;
            }
        }
        else if (GameActions.PadInventory.SecondaryUse.WasPressedThisFrame())
        {
            RunPaperdollUnequipToStuffList(equipSlot);
        }
        else if (GameActions.PadInventory.Select.WasReleasedThisFrame() && aPressedTime < 0.2f)
        {
            // Name Enchantment readied on the pad names the item worn there (mod 800)
            if (!(Magic.sMagic != null && Magic.sMagic.TryFinalizePadPrimedSpellOnItem(invSlotContents[equipSlot])))
            {
                RunPaperdollShortPrimaryReleaseAtSlot(equipSlot);
            }
        }
    }

    /// <summary>The carry weight is selected only to show its legend: the buttons do nothing here.</summary>
    private void UpdateCarryWeight()
    {
        int slot = -1;
        if (ShouldInventoryMoveRepeat(ref invMoveNextFireLeft, InvMoveLeftHeld(), InvMoveLeftPressedThisFrame())
            || ShouldInventoryMoveRepeat(ref invMoveNextFireUp, InvMoveUpHeld(), InvMoveUpPressedThisFrame()))
        {
            slot = (int)EInvSlot.LeftFinger;
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireDown, InvMoveDownHeld(), InvMoveDownPressedThisFrame()))
        {
            slot = (int)EInvSlot.Feet;
        }

        if (slot >= 0)
        {
            Utils.PlayClip2d(moveCursor);
            currentArea = EInventoryArea.Paperdoll;
            equipSlot = slot;
        }
    }

    /// <summary>The weight in hand, like the carry weight, is selected only to show its legend.</summary>
    private void UpdateHeldWeight()
    {
        int slot = -1;
        if (ShouldInventoryMoveRepeat(ref invMoveNextFireRight, InvMoveRightHeld(), InvMoveRightPressedThisFrame())
            || ShouldInventoryMoveRepeat(ref invMoveNextFireUp, InvMoveUpHeld(), InvMoveUpPressedThisFrame()))
        {
            slot = (int)EInvSlot.RightFinger;
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireDown, InvMoveDownHeld(), InvMoveDownPressedThisFrame()))
        {
            slot = (int)EInvSlot.Feet;
        }

        if (slot >= 0)
        {
            Utils.PlayClip2d(moveCursor);
            currentArea = EInventoryArea.Paperdoll;
            equipSlot = slot;
        }
    }

    /// <summary>Stack merge identity beyond type. Keys also require matching lock id (ownerIndex).</summary>
    private static bool SameStackMergeIdentity(UUObject a, UUObject b)
    {
        // Both sides have to be stacks. An object of a stackable type whose special holds a link
        // or an enchantment - 368 or more - is not one: setting its quantity writes nothing, so a
        // merge into it destroyed the stack carried onto it, and a merge of it into a stack
        // destroyed it and whatever its link carried.
        if (!a.stackable || !b.stackable)
        {
            return false;
        }
        // UW.EXE 0x7b14f (AddTogether, INVPANEL.C): sling stones, bolts and arrows join at any quality, anything
        // else within one band of 16 qualities (quality / 16), and a quality 0 only with another 0
        bool missile = a.type is >= EObjectType.SlingStone and <= EObjectType.Arrow;
        int qa = StackQuality(a);
        int qb = StackQuality(b);
        if (!missile && (qa >> 4 != qb >> 4 || (qa == 0) != (qb == 0)))
        {
            return false;
        }
        if (a.getClass == UUObject.EClass.Keys && a.ownerIndex != b.ownerIndex)
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// The most a pile holds. The original joins two piles while their counts sum below 999 (UW.EXE 0x7b14f,
    /// AddTogether, INVPANEL.C), but the remake keeps a pile's count in special, where 368 and above mean an
    /// enchantment or a link (UUObject.stackable): the limit had to be a number below 368.
    /// </summary>
    public const int MaxStack = 350;

    /// <summary>Whether <paramref name="howMany"/> of <paramref name="obj"/> can join the pile <paramref name="onto"/>.</summary>
    private static bool CanJoinStack(UUObject onto, UUObject obj, int howMany)
    {
        return onto != null && onto != obj && onto.type == obj.type && onto.quantity + howMany <= MaxStack
               && SameStackMergeIdentity(onto, obj);
    }

    /// <summary>
    /// <paramref name="howMany"/> of <paramref name="obj"/> join the pile <paramref name="onto"/>, which takes the
    /// average of the two qualities weighted by the counts, rounded, so that the pile is worth what its two parts were
    /// (Inventory.AssessValue() counts quality / 64). The original takes the plain average, (a + b) / 2, in
    /// UW.EXE 0x7b2bb (AddToOccupiedSlot, INVPANEL.C) and UW.EXE 0x77c3d (PutObjectInBag, BAGS.C): there 100 coins
    /// of 40 and one of 63 make 101 of 51, worth a quarter more than before.
    /// </summary>
    private static void JoinStack(UUObject onto, UUObject obj, int howMany)
    {
        int total = onto.quantity + howMany;
        if (onto is Food food && obj is Food other)
        {
            food.JoinPile(other, howMany);
        }
        else
        {
            onto.quality = (onto.quality * onto.quantity + obj.quality * howMany + total / 2) / total;
        }
        onto.quantity = total;
    }

    /// <summary>The quality two piles are compared by: a food's as it is now, stale or not (Food.CurrentQuality).</summary>
    private static int StackQuality(UUObject obj)
    {
        return obj is Food food ? food.CurrentQuality : obj.quality;
    }

    /// <summary>
    /// The stack in <paramref name="list"/> that <paramref name="howMany"/> of <paramref name="obj"/> join
    /// when put there, by the rule of <see cref="AddRecursive"/>; null if there is none.
    /// </summary>
    private static UUObject FindStackToJoin(List<UUObject> list, UUObject obj, int howMany)
    {
        if (list == null || !obj.stackable)
        {
            return null;
        }

        foreach (UUObject other in list)
        {
            if (CanJoinStack(other, obj, howMany))
            {
                return other;
            }
        }

        return null;
    }

    /// <summary>Copy stack identity fields onto a peeled/split object (mirrors UUObject world partial pickup).</summary>
    public static void CopyPeeledStackProperties(UUObject source, UUObject peeled)
    {
        peeled.quality = source.quality;
        if (source is Food sourceFood && peeled is Food peeledFood)
        {
            peeledFood.CopyAgeFrom(sourceFood);
        }
        peeled.flags = source.flags;
        peeled.ownerIndex = source.ownerIndex;
        // the level a key belongs to, which its name prints, "(level N)" (fix 579)
        peeled.originalLevel = source.originalLevel;

        // The enchantment too. The peeled object is made fresh, so its special is 0 and says
        // nothing, and special cannot carry the enchantment of anything that stacks anyway: below
        // 368 it is the size of the stack. Without these a potion taken off a pile of them came
        // out as Light whatever the pile was - 256 + 0 - and once potions derive their
        // enchantment only from a special that holds one, it came out with no enchantment at all.
        peeled.isEnchanted = source.isEnchanted;
        peeled.enchantmentName = source.enchantmentName;
        peeled.enchantmentNumber = source.enchantmentNumber;
    }

    public UUObject Split(UUObject obj)
    {
        // need to split out into stack and single object, so we can destroy the single object.
        // add the single object immediately after the stack in the current list, so that if it's
        // replaced, it's next to the stack
        UUObject splitObj = LevelLoader.CreateObjectOfType(obj.type);
        CopyPeeledStackProperties(obj, splitObj);
        // Initialize name and inventory-related properties for the peeled-off item
        splitObj.PostLoadInitialize();
        --obj.quantity;
        ++index;
        GetCurrentListInternal().Insert(index, splitObj);
        return splitObj;
    }

    /// <summary>Clears combine "held" item; refloats to mouse cursor when not in any list (mouse drag path).</summary>
    private void NormalizeUnusedCombineHeldItem(bool playFailSound)
    {
        if (usingItem == null)
        {
            return;
        }

        if (playFailSound)
        {
            Utils.PlayClip2d(fail);
        }

        if (FindObjectInInventory(usingItem) == null)
        {
            mouseCursorCarriedPortable = usingItem;
        }

        usingItem = null;
    }

    /// <param name="swapWhenUnused">An item held on the mouse pointer, put down on a pack item it neither joins nor
    /// combines with, takes that item's place, and the item there comes onto the pointer (TrySwapFloatingWithListItem()).</param>
    private void TryCombineObjects(bool swapWhenUnused = false)
    {
        List<UUObject> currentList = GetCurrentListInternal();

        if (index < currentList.Count && currentList[index] != null && usingItem != null
            && TryIncenseBurnInteraction(usingItem, currentList[index]))
        {
            return;
        }

        // cmb.dat recipes, with one held ingredient. Asked of the object itself, not of the last How many? answer,
        // which a pile taken earlier may have left above 1 (fix 491): the original refuses a pile on either side
        // (UW.EXE 0x6e156, ObjsBeCombinable, COMBINE.C); a pile in the pack is peeled below, the remake's.
        if (usingItem.quantity == 1)
        {
            UUObject obj1 = currentList[index];
            UUObject obj2 = usingItem;
            ObjectCombination comb = CombineObjects.FindCombination(obj1, obj2);
            if (comb != null)
            {
                if (!CanCraftInInventory())
                {
                    NormalizeUnusedCombineHeldItem(true);
                    return;
                }

                if (obj1.quantity > 1 && (comb.Object1Destroyed() || obj1.type == EObjectType.BlockOfIncense))
                {
                    obj1 = Split(obj1);
                }
                if (obj2.quantity > 1 && (comb.Object2Destroyed() || obj2.type == EObjectType.BlockOfIncense))
                {
                    UUObject obj = LevelLoader.CreateObjectOfType(obj2.type);
                    CopyPeeledStackProperties(obj2, obj);
                    // Mirror Split(obj1): peeled single needs name strings (GetLookName, etc.)
                    obj.PostLoadInitialize();
                    --obj2.quantity;
                    List<UUObject> obj2List = FindObjectInInventory(obj2);
                    obj2List.Add(obj);
                    obj2 = obj;
                }
                if (obj1.type == EObjectType.BlockOfIncense || obj2.type == EObjectType.BlockOfIncense)
                {
                    if (obj1.type == EObjectType.BlockOfIncense)
                    {
                        (obj1 as Incense).TryBurn();
                        if (Utils.CanSleepHere())
                        {
                            usingItem = null;
                        }
                        else
                        {
                            NormalizeUnusedCombineHeldItem(true);
                        }

                        return;
                    }

                    (obj2 as Incense).TryBurn();
                    if (Utils.CanSleepHere())
                    {
                        usingItem = null;
                    }
                    else
                    {
                        NormalizeUnusedCombineHeldItem(true);
                    }

                    return;
                }
                UUObject result = LevelLoader.CreateObjectOfType((EObjectType)comb.GetResult());
                // Initialize name properties so combined result has proper name
                result.PostLoadInitialize();
                
                // Play combination sound if available
                AudioClip combinationSound = GetCombinationSound(obj1.type, obj2.type);
                if (combinationSound != null)
                {
                    Utils.PlayClip2d(combinationSound);
                }
                else
                {
                    // Fall back to default combine sound
                    Utils.PlayClip2d(combine);
                }
                
                if (comb.Object1Destroyed() && comb.Object2Destroyed())
                {
                    // destroy both
                    // replace list item with result
                    // remove using item from inventory
                    currentList[index] = result;
                    Utils.DestroyItem(obj1);
                    Utils.DestroyItem(obj2);
                    usingItem = null;
                }
                else if (comb.Object1Destroyed()) // list item destroyed
                {
                    currentList[index] = result;
                    Utils.DestroyItem(obj1);
                }
                else
                {
                    ReplaceItemInInventory(obj2, result);
                    Utils.DestroyItem(obj2);
                    usingItem = result;
                }

                return;
            }
        }

        // stack/group — the merge count is usingItem.quantity, but for a pile picked up with A on the pad (PadHeldPart());
        // otherwise HowMany.sHowMany.howMany is unrelated (often still 0 before any dialog).
        // Before the custom combinations, which are never between two objects of one type: in a conversation their
        // refusal below read a How many? answer of 1 left by the last pile taken, and a coin taken off the trade
        // table would not join its pile in the pack until the conversation was over.
        if (currentList[index].type == usingItem.type && usingItem.stackable && usingItem != currentList[index])
        {
            // all of it, or of a pile picked up with A on the pad the how many's part (PadHeldPart())
            int padPart = PadHeldPart(usingItem);
            int howMany = padPart > 0 ? padPart : usingItem.quantity;
            UUObject openBag = GetCurrentContainerInternal();
            UUObject full = openBag != null ? ContainerTooFull(openBag, usingItem, usingItem.carryWeight * howMany) : null;
            if (full != null)
            {
                Messages.Add($"The {full.singularName} is too full.");
                Utils.PlayClip2d(fail);
                if (FindObjectInInventory(usingItem) == null)
                {
                    mouseCursorCarriedPortable = usingItem;
                }

                usingItem = null;
            }
            else if (CanJoinStack(currentList[index], usingItem, howMany))
            {
                Utils.PlayClip2d(combine);
                JoinStack(currentList[index], usingItem, howMany);
                if (howMany == usingItem.quantity)
                {
                    Utils.DestroyItem(usingItem);
                }
                else
                {
                    usingItem.quantity -= howMany;
                }
            }
            else if (swapWhenUnused && TrySwapFloatingWithListItem())
            {
                return;
            }
            else
            {
                Utils.PlayClip2d(fail);
                if (FindObjectInInventory(usingItem) == null)
                {
                    mouseCursorCarriedPortable = usingItem;
                }
            }

            usingItem = null;

            return;
        }

        // Custom TryCombine (oil→lantern, etc.) — independent of HowMany.howMany (often 0 until a dialog runs).
        if (!CanCraftInInventory())
        {
            // the oil flask is the one custom combination, refused in a conversation; anything else swaps
            if (swapWhenUnused && usingItem is not OilFlask && TrySwapFloatingWithListItem())
            {
                return;
            }

            if (HowMany.sHowMany.howMany == 1)
            {
                NormalizeUnusedCombineHeldItem(true);
                return;
            }
        }
        else if (usingItem.TryCombine(currentList[index]))
        {
            // Partial consume left a cursor-held stack (e.g. multi oil flask); keep it on the mouse.
            if (usingItem != null && FindObjectInInventory(usingItem) == null)
            {
                mouseCursorCarriedPortable = usingItem;
            }
            usingItem = null;
            return;
        }

        if (swapWhenUnused && (CanCraftInInventory() || usingItem is not OilFlask) && TrySwapFloatingWithListItem())
        {
            return;
        }

        if (currentList[index].type == EObjectType.Torch)
        {
            Messages.Add(1, 132); // no effect
            NormalizeUnusedCombineHeldItem(false);
            return;
        }

        NormalizeUnusedCombineHeldItem(true);
    }

    /// <summary>
    /// The held item (<see cref="usingItem"/>, off the mouse pointer and in no list) takes the place of the list item at
    /// <see cref="index"/>, and that item comes onto the pointer whole: the original swaps an item put down on another it
    /// does not join, combine with or go into (UW.EXE 0x7b2bb (AddToOccupiedSlot, INVPANEL.C)). In an open container only
    /// if the container takes the held item, else nothing changes and the refusal is told (UW.EXE 0x77f59 (SwapItemsInBag,
    /// BAGS.C)). False when there is nothing to swap, and the caller refuses as before.
    /// </summary>
    private bool TrySwapFloatingWithListItem()
    {
        List<UUObject> currentList = GetCurrentListInternal();
        UUObject held = usingItem;
        if (held == null || index < 0 || index >= currentList.Count || currentList[index] == null
            || currentList[index] == held || FindObjectInInventory(held) != null)
        {
            return false;
        }

        if (!TryValidateFloatingPlaceIntoOpenContainer(held, currentList))
        {
            // ValidatePutUsingItemInContainer() has said why and played the refusal
            mouseCursorCarriedPortable = held;
            usingItem = null;
            return true;
        }

        UUObject old = currentList[index];
        currentList[index] = held;
        usingItem = null;
        mouseCursorCarriedPortable = old;
        currentArea = EInventoryArea.Stuff;
        if (GetCurrentContainerInternal()?.type == EObjectType.RuneBag && held is RuneStone)
        {
            Magic.AddRunestone(held.type);
            RuneStone.PlayStowSound(held);
        }
        else
        {
            Utils.PlayClip2d(place);
        }

        return true;
    }

    private static bool IsRuneBagDirectStowTarget(UUObject container, UUObject carried) =>
        container != null && container.type == EObjectType.RuneBag && carried is RuneStone;

    private bool CanMouseStoreCarriedInContainer(UUObject container, UUObject carried) =>
        container != null
        && carried != null
        && container.getClass == UUObject.EClass.Containers
        && !IsRuneBagDirectStowTarget(container, carried)
        && ValidatePutUsingItemInContainer(container, carried, playFeedback: false);

    /// <summary>When viewing container contents, block placing a new item that fails container rules.</summary>
    private bool TryValidateFloatingPlaceIntoOpenContainer(UUObject item, List<UUObject> targetList)
    {
        UUObject openContainer = GetCurrentContainerInternal();
        if (openContainer == null || item == null)
        {
            return true;
        }

        // Reordering within the open container is allowed.
        if (targetList.Contains(item))
        {
            return true;
        }

        return ValidatePutUsingItemInContainer(openContainer, item, playFeedback: true);
    }

    /// <summary>Same validation as <see cref="TryPutUsingItemInContainer"/> — returns false and plays feedback if the item cannot be stored.</summary>
    private bool ValidatePutUsingItemInContainer(UUObject targetContainer, UUObject item, bool playFeedback = true)
    {
        if (item == null)
        {
            return false;
        }

        if (targetContainer.type == EObjectType.Pouch && item.type is EObjectType.Pouch or EObjectType.RuneBag or EObjectType.MapCase)
        {
            if (playFeedback)
            {
                Messages.Add(1, 248); // that item does not fit
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        if (targetContainer.type == EObjectType.MapCase && !FitsInMapCase(item))
        {
            if (playFeedback)
            {
                Messages.Add("Only scrolls and maps can be placed in a map case.");
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        if (targetContainer.type == EObjectType.RuneBag && !(item is RuneStone))
        {
            if (playFeedback)
            {
                Messages.Add(1, 247); // you can only put runes in the rune bag
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        if (targetContainer.type == EObjectType.Quiver && item.type is not (EObjectType.Arrow or EObjectType.CrossbowBolt))
        {
            if (playFeedback)
            {
                Messages.Add($"Only arrows and bolts can be placed in a quiver.");
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        if (targetContainer.type == EObjectType.RuneBag && item is RuneStone && targetContainer.contents != null)
        {
            foreach (var existing in targetContainer.contents)
            {
                if (existing.type == item.type)
                {
                    if (playFeedback)
                    {
                        Messages.Add($"The rune bag already contains {item.GetLookName()}.");
                        Utils.PlayClip2d(fail);
                    }
                    return false;
                }
            }
        }

        if (GetObjectSize(item) > GetContainerSizeLimit(targetContainer))
        {
            if (playFeedback)
            {
                Messages.Add(1, 248); // that item does not fit
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        // the original's words when a bag is past its own capacity (ItemFitsSlot, INVPANEL.C)
        UUObject full = ContainerTooFull(targetContainer, item, MovingLoad(item));
        if (full != null)
        {
            if (playFeedback)
            {
                Messages.Add($"The {full.singularName} is too full.");
                Utils.PlayClip2d(fail);
            }
            return false;
        }

        return true;
    }

    private void TryPutUsingItemInContainer(bool skipValidation = false)
    {
        List<UUObject> currentList = GetCurrentListInternal();
        UUObject targetContainer = currentList[index];

        if (!skipValidation && !ValidatePutUsingItemInContainer(targetContainer, usingItem))
            return;

        // --- IF ALL CHECKS PASS, MOVE THE ITEM ---
        
        // Find the using item, place in new container then remove from old container
        List<UUObject> sourceContainer = FindObjectInInventoryRecursive(inventory, usingItem);
        // Cursor-held / peeled items use their quantity; gamepad MoveStuff partial deposit uses HowMany while stack stays in list.
        int howMany = usingItem.quantity;
        if (sourceContainer != null && usingItem.stackable)
        {
            howMany = Mathf.Clamp(HowMany.sHowMany.howMany, 1, usingItem.quantity);
        }

        // A stack put into a closed container joins the same stack inside, as it does when it is
        // dropped on that stack with the container open.
        UUObject joined = FindStackToJoin(targetContainer.contents, usingItem, howMany);
        if (joined != null)
        {
            JoinStack(joined, usingItem, howMany);
            if (howMany == usingItem.quantity)
            {
                Utils.DestroyItem(usingItem);
            }
            else
            {
                usingItem.quantity -= howMany;
            }
        }
        else if (usingItem.stackable && howMany != usingItem.quantity)
        {
            UUObject newItem = LevelLoader.CreateObjectOfType(usingItem.type);
            newItem.quantity = howMany;
            CopyPeeledStackProperties(usingItem, newItem);
            // Initialize name properties so item has proper name
            newItem.PostLoadInitialize();
            targetContainer.contents.Add(newItem);
            usingItem.quantity -= howMany;
            if (targetContainer.type == EObjectType.RuneBag && newItem is RuneStone)
            {
                Magic.AddRunestone(newItem.type);
            }
        }
        else
        {
            targetContainer.contents.Add(usingItem);
            if (sourceContainer != null)
            {
                sourceContainer.Remove(usingItem);
            }
            if (targetContainer.type == EObjectType.RuneBag && usingItem is RuneStone)
            {
                Magic.AddRunestone(usingItem.type);
            }
        }

        if (targetContainer.type == EObjectType.RuneBag
            && targetContainer.contents != null
            && targetContainer.contents.Count > 0
            && targetContainer.contents[targetContainer.contents.Count - 1] is RuneStone stowedStone)
        {
            RuneStone.PlayStowSound(stowedStone);
        }
        else
        {
            Utils.PlayClip2d(combine);
        }

        HowMany.sHowMany.howMany = 1;
        usingItem = null;
    }

    public static int[] npcTradeIndices = { 0, 1, 4, 5 };
    public static int[] playerTradeIndices = { 2, 3, 6, 7 };

    /// <summary>
    /// <paramref name="obj"/>, an item of the open list, offered on the trade table: what a right click on a pile asks
    /// How many? for. The selection is pointed at it first, since the box is answered later, when the selection is the
    /// item last clicked or dragged, or none.
    /// </summary>
    public void PutInTradeTray(UUObject obj)
    {
        int at = GetCurrentListInternal().IndexOf(obj);
        if (at < 0)
        {
            return;
        }

        int savedIndex = index;
        index = at;
        try
        {
            TryPutSelectionInTradeTray();
        }
        finally
        {
            index = savedIndex;
        }
    }

    public void TryPutSelectionInTradeTray()
    {
        List<UUObject> currentList = GetCurrentListInternal();
        if (index >= 0 && index < currentList.Count)
        {
            UUObject obj = currentList[index];
            if (obj != null)
            {
                // first try to stack with item in trade tray
                bool stacked = false;
                foreach (int i in playerTradeIndices)
                {
                    if (tradeSlots[i] != null && obj.stackable && CanJoinStack(tradeSlots[i], obj, obj.quantity))
                    {
                        int howMany = HowMany.sHowMany.howMany;
                        if (howMany < obj.quantity)
                        {
                            JoinStack(tradeSlots[i], obj, howMany);
                            obj.quantity -= howMany;
                        }
                        else
                        {
                            JoinStack(tradeSlots[i], obj, obj.quantity);
                            Utils.DestroyItem(obj);
                            obj = null;
                        }
                        tradeSlotSelected[i] = true;
                        usingItem = null;
                        stacked = true;

                        Utils.PlayClip2d(equip);
                        
                        break;
                    }
                }
                if (obj != null && !stacked)
                {
                    // find a free spot in the trade tray
                    foreach (int i in playerTradeIndices)
                    {
                        if (tradeSlots[i] == null)
                        {
                            int howMany = HowMany.sHowMany.howMany;
                            if (obj.stackable && howMany < obj.quantity)
                            {
                                UUObject newObj = LevelLoader.CreateObjectOfType(obj.type);
                                newObj.quantity = howMany;
                                CopyPeeledStackProperties(obj, newObj);
                                // Initialize name properties so item has proper name
                                newObj.PostLoadInitialize();
                                obj.quantity -= howMany;

                                tradeSlots[i] = newObj;
                            }
                            else
                            {
                                tradeSlots[i] = obj;
                                currentList.RemoveAt(index);
                            }
                            tradeSlotSelected[i] = true;
                            usingItem = null;
                        
                            Utils.PlayClip2d(equip);
                        
                            break;
                        }
                    }
                }
                // if there isn't one, report, or swap perhaps
            }
        }
    }

    /// <summary>Restore cursor portable after cancelling HowMany for a floating trade onto a specific slot.</summary>
    public void RestoreFloatingTradeHowManyCancel(UUObject item)
    {
        pendingFloatingTradeSlot = -1;
        if (item != null)
        {
            mouseCursorCarriedPortable = item;
            usingItem = null;
        }
    }

    /// <summary>Floating item (<see cref="usingItem"/> not in list) into one player trade slot; <paramref name="howManyCount"/> from HowMany or full stack.</summary>
    public bool TryPutFloatingIntoTradeTrayAtSlot(int slot, UUObject obj, int howManyCount)
    {
        if (!IsPlayerTradeSlotIndex(slot) || obj == null || howManyCount < 1)
            return false;

        List<UUObject> currentList = GetCurrentListInternal();

        bool objFromList = index >= 0 && index < currentList.Count && currentList[index] == obj;

        if (tradeSlots[slot] != null)
        {
            if (obj.stackable && CanJoinStack(tradeSlots[slot], obj, howManyCount))
            {
                // Stackable quantity uses special; getter returns max(special,1) so "empty" reads as 1 — cannot use obj.quantity <= 0 after subtract.
                int qtyBeforeConsume = obj.quantity;
                JoinStack(tradeSlots[slot], obj, howManyCount);
                obj.quantity -= howManyCount;
                if (qtyBeforeConsume <= howManyCount)
                {
                    if (objFromList)
                        currentList.RemoveAt(index);
                    else
                        Utils.DestroyItem(obj);
                    obj = null;
                }

                tradeSlotSelected[slot] = true;
                usingItem = null;
                if (obj != null && !objFromList)
                    mouseCursorCarriedPortable = obj;
                else
                    mouseCursorCarriedPortable = null;

                if (mouseCursorCarriedPortable == null)
                    skipTradeHowManyOnNextFloatingDrop = false;

                Utils.PlayClip2d(equip);
                return true;
            }

            Utils.PlayClip2d(fail);
            return false;
        }

        bool splitRemainderToCursor = false;
        if (obj.stackable && howManyCount < obj.quantity)
        {
            UUObject newObj = LevelLoader.CreateObjectOfType(obj.type);
            newObj.quantity = howManyCount;
            CopyPeeledStackProperties(obj, newObj);
            newObj.PostLoadInitialize();
            obj.quantity -= howManyCount;

            tradeSlots[slot] = newObj;
            splitRemainderToCursor = true;
        }
        else
        {
            tradeSlots[slot] = obj;
            if (objFromList)
                currentList.RemoveAt(index);
        }

        tradeSlotSelected[slot] = true;
        usingItem = null;
        if (splitRemainderToCursor && obj != null && obj.quantity > 0 && !objFromList)
            mouseCursorCarriedPortable = obj;
        else
            mouseCursorCarriedPortable = null;

        if (mouseCursorCarriedPortable == null)
            skipTradeHowManyOnNextFloatingDrop = false;

        Utils.PlayClip2d(equip);
        return true;
    }

    private void TryTakeSelectionFromTradeTray()
    {
        if (IsPlayerTradeSlotIndex(tradeSlot) && tradeSlots[tradeSlot] != null)
        {
            currentArea = EInventoryArea.Stuff;
            TakeFromTradeTray(tradeSlot);
        }
    }

    /// <summary>One of the player's offered items back into the pack: Y on the pad, or a right click.</summary>
    private void TakeFromTradeTray(int slot)
    {
        Add(tradeSlots[slot]);
        tradeSlots[slot] = null;
        tradeSlotSelected[slot] = false;

        Utils.PlayClip2d(unequip);
    }

    public void TryTakeAllFromTradeTray()
    {
        foreach (int i in playerTradeIndices)
        {
            tradeSlot = i;
            TryTakeSelectionFromTradeTray();
        }
    }

    /// <summary>Gamepad A short release / mouse LMB release — open container, combine, drop, or same as A on item (<see cref="UUObject.TryInventoryUse"/>).</summary>
    /// <summary>True while Name Enchantment, readied on the pad, waits for the item the select button picks (mod 800).</summary>
    private static bool PadSpellTakesAnItem()
    {
        return Magic.sMagic != null && Magic.sMagic.PadPrimedSpellTakesAnItem && Conversations.runningConversation == null;
    }

    /// <summary>
    /// How many of a stack picked up with A on the pad go when it is put down: the how many's answer, while the stack
    /// stays in its list (RunStuffDragPickupFromSelection()); 0 for anything else, which moves whole.
    /// </summary>
    private int PadHeldPart(UUObject item)
    {
        if (item == null || item != usingItem || mouseCursorCarriedPortable != null || !item.stackable || item.quantity <= 1
            || HowMany.sHowMany == null || !Carries(item))
        {
            return 0;
        }

        return Mathf.Clamp(HowMany.sHowMany.howMany, 1, item.quantity);
    }

    private void RunStuffShortPrimaryRelease()
    {
        if (mouseCursorCarriedPortable != null)
            return;

        List<UUObject> currentList = GetCurrentListInternal();
        if (index < currentList.Count && currentList[index] != null
            && currentList[index].getClass == UUObject.EClass.Containers)
        {
            // try putting item on itself
            if (usingItem == currentList[index])
            {
                usingItem = null;
                Utils.PlayClip2d(fail);
            }

            if (currentList[index].contents == null)
            {
                currentList[index].contents = new();
            }

            if (usingItem != null)
            {
                TryPutUsingItemInContainer();
            }
            else
            {
                OpenContainer(currentList[index]);
            }
        }
        else if (index < currentList.Count && currentList[index] != null && usingItem != null)
        {
            TryCombineObjects();
        }
        else if (usingItem != null && index == currentList.Count)
        {
            if (!TryValidateFloatingPlaceIntoOpenContainer(usingItem, currentList))
            {
                return;
            }

            // Part of a pile, the how many's answer: it goes to the free slot as a pile of its own, and the rest stays
            // where it was, as the mouse's drag does (CompleteMoveStuffMouseAfterHowMany()). Before, the whole pile went.
            int part = PadHeldPart(usingItem);
            if (part > 0 && part < usingItem.quantity)
            {
                UUObject peeled = LevelLoader.CreateObjectOfType(usingItem.type);
                CopyPeeledStackProperties(usingItem, peeled);
                peeled.quantity = part;
                peeled.PostLoadInitialize();
                usingItem.quantity -= part;
                currentList.Add(peeled);
                Utils.PlayClip2d(place);
                usingItem = null;
                return;
            }

            FinishDropIntoOpenContainer(usingItem, currentList);
        }
        else if (index < currentList.Count && currentList[index] != null)
        {
            UUObject obj = currentList[index];
            if (obj is LightSource ls)
            {
                if (!CanCraftInInventory())
                {
                    return;
                }

                if (ls.IsLit())
                {
                    ls.SetLit(false);
                }
                else
                {
                    obj.InventoryLook();
                }
            }
            else
            {
                obj.InventoryLook();
            }
        }
    }

    private void RunStuffDragPickupFromSelection()
    {
        UUObject obj = GetCurrentItemInternal();
        if (obj == null)
            return;
        HowMany.sHowMany.howMany = 1;
        if (obj.quantity > 1)
        {
            HowMany.AskHowMany(EHowManyReason.MoveStuff, obj);
        }

        usingItem = obj;
    }

    /// <summary>Called from HowMany after <see cref="EHowManyReason.MoveStuffMouse"/>.</summary>
    public void CompleteMoveStuffMouseAfterHowMany(UUObject stackItem, int takeQty)
    {
        if (pendingTradeTrayDragSlot >= 0
            && pendingTradeTrayDragSlot < tradeSlots.Length
            && tradeSlots[pendingTradeTrayDragSlot] != null
            && tradeSlots[pendingTradeTrayDragSlot] == stackItem)
        {
            int slot = pendingTradeTrayDragSlot;
            pendingTradeTrayDragSlot = -1;
            UUObject inTray = tradeSlots[slot];
            if (takeQty >= inTray.quantity)
            {
                tradeSlots[slot] = null;
                tradeSlotSelected[slot] = false;
                mouseCursorCarriedPortable = inTray;
            }
            else
            {
                UUObject peeled = LevelLoader.CreateObjectOfType(inTray.type);
                peeled.quantity = takeQty;
                CopyPeeledStackProperties(inTray, peeled);
                peeled.PostLoadInitialize();
                inTray.quantity -= takeQty;
                mouseCursorCarriedPortable = peeled;
            }

            skipTradeHowManyOnNextFloatingDrop = true;
            usingItem = null;
            Utils.PlayClip2d(unequip);
            return;
        }

        List<UUObject> list = GetCurrentListInternal();
        int idx = list.IndexOf(stackItem);
        if (idx < 0)
            return;

        if (takeQty >= stackItem.quantity)
        {
            list.RemoveAt(idx);
            mouseCursorCarriedPortable = stackItem;
        }
        else
        {
            UUObject peeled = LevelLoader.CreateObjectOfType(stackItem.type);
            peeled.quantity = takeQty;
            CopyPeeledStackProperties(stackItem, peeled);
            peeled.PostLoadInitialize();
            stackItem.quantity -= takeQty;
            mouseCursorCarriedPortable = peeled;
        }

        if (index >= list.Count)
            index = Mathf.Max(0, list.Count - 1);

        skipTradeHowManyOnNextFloatingDrop = true;
    }

    /// <summary>Mouse drag from stuff list — detach from list and follow cursor (not gamepad <see cref="usingItem"/>).</summary>
    private void RunStuffMouseDragPickupFromSelection()
    {
        skipTradeHowManyOnNextFloatingDrop = false;
        UUObject obj = GetCurrentItemInternal();
        if (obj == null)
            return;

        if (obj.quantity > 1)
        {
            HowMany.sHowMany.howMany = 1;
            HowMany.AskHowMany(EHowManyReason.MoveStuffMouse, obj);
            return;
        }

        List<UUObject> list = GetCurrentListInternal();
        int idx = index;
        if (idx < 0 || idx >= list.Count || list[idx] != obj)
            return;

        list.RemoveAt(idx);
        mouseCursorCarriedPortable = obj;
        HowMany.sHowMany.howMany = 1;
        if (index >= list.Count)
            index = Mathf.Max(0, list.Count - 1);
    }

    private void ClearGamepadStuffYUseChargeState()
    {
        gamepadYUseChargeIndex = -1;
        gamepadYUseChargeNormalized = 0f;
    }

    private void UpdateGamepadStuffYUseChargeState()
    {
        if (currentArea != EInventoryArea.Stuff)
        {
            ClearGamepadStuffYUseChargeState();
            gamepadYUseAwaitingRelease = false;
            return;
        }

        if (Gamepad.current == null)
        {
            ClearGamepadStuffYUseChargeState();
            gamepadYUseAwaitingRelease = false;
            return;
        }

        List<UUObject> currentList = GetCurrentListInternal();

        // a Y let go where the pack did not see it - in the magic panel its hold on the rune bag opened - ends the wait
        // too, or the next hold did nothing (fix 471)
        if (GameActions.PadInventory.SecondaryUse.WasReleasedThisFrame()
            || (gamepadYUseAwaitingRelease && !GameActions.PadInventory.SecondaryUse.IsPressed()))
        {
            gamepadYUseAwaitingRelease = false;
            ClearGamepadStuffYUseChargeState();
            return;
        }

        if (GameActions.PadInventory.SecondaryUse.WasPressedThisFrame())
        {
            if (!gamepadYUseAwaitingRelease
                && index >= 0 && index < currentList.Count && currentList[index] != null
                && TryGetStuffSecondaryUseHint(currentList[index], hoverPaperdoll: false, out _))
            {
                if (Conversations.runningConversation != null)
                {
                    RunStuffYButtonActionAtIndex(currentList, index);
                    ClearGamepadStuffYUseChargeState();
                    return;
                }

                gamepadYUseChargeIndex = index;
                gamepadYUseChargeNormalized = 0f;
            }
            else
            {
                ClearGamepadStuffYUseChargeState();
            }

            return;
        }

        if (GameActions.PadInventory.SecondaryUse.IsPressed() && gamepadYUseChargeIndex >= 0)
        {
            if (index != gamepadYUseChargeIndex
                || index < 0
                || index >= currentList.Count
                || currentList[index] == null)
            {
                ClearGamepadStuffYUseChargeState();
            }
            else
            {
                gamepadYUseChargeNormalized += Time.deltaTime / GamepadYUseChargeDurationSeconds;
                if (gamepadYUseChargeNormalized >= 1f)
                {
                    gamepadYUseChargeNormalized = 1f;
                    RunStuffYButtonActionAtIndex(currentList, index);
                    ClearGamepadStuffYUseChargeState();
                    gamepadYUseAwaitingRelease = true;
                }
            }

            return;
        }

        ClearGamepadStuffYUseChargeState();
    }

    private bool IsGamepadStuffYChargeBlockingNavigation()
    {
        if (!GameActions.PadInventory.SecondaryUse.IsPressed())
        {
            return false;
        }

        if (gamepadYUseChargeIndex < 0)
        {
            return false;
        }

        List<UUObject> currentList = GetCurrentListInternal();
        return index == gamepadYUseChargeIndex
            && index >= 0
            && index < currentList.Count
            && currentList[index] != null;
    }

    private void UpdateStuff()
    {
        if (index == -1)
        {
            index = 0;
            viewIndex = 0;
        }

        List<UUObject> currentList = GetCurrentListInternal();
        if (IsGamepadStuffYChargeBlockingNavigation())
        {
            return;
        }

        if (GameActions.PadInventory.Select.WasReleasedThisFrame() && aPressedTime < 0.2f)
        {
            // Name Enchantment readied on the pad names the item picked (mod 800); a bag opens, so that what is in it can
            // be named (fix 463, the user's answer z of 11 November 2026)
            UUObject picked = GetCurrentItemInternal();
            bool bag = picked != null && picked.getClass == UUObject.EClass.Containers;
            if (bag || !(Magic.sMagic != null && Magic.sMagic.TryFinalizePadPrimedSpellOnItem(picked)))
            {
                RunStuffShortPrimaryRelease();
            }
        }
        else if (GameActions.PadInventory.Back.WasPressedThisFrame() && stack.Count > 0)
        {
            // in a bag Back leaves it, a readied spell waiting on (Magic.PadCancelPressedThisFrame() leaves it be)
            padBackLeftBagFrame = Time.frameCount;
            BackOutOfContainer();
        }
        else if (aPressedTime >= 0.2f)
        {
            RunStuffDragPickupFromSelection();
        }
        else
        {
            // navigate

            if (ShouldInventoryMoveRepeat(ref invMoveNextFireLeft, InvMoveLeftHeld(), InvMoveLeftPressedThisFrame()))
            {
                if (Conversations.runningConversation != null && (index & 3) == 0)
                {
                    currentArea = EInventoryArea.Trading;
                    tradeSlot = 7;
                    
                    Utils.PlayClip2d(moveCursor);
                }
                else if (index > 0)
                {
                    --index;
                    if (index < viewIndex)
                    {
                        viewIndex = index & ~3;
                    }
                    
                    Utils.PlayClip2d(moveCursor);
                }
            }
            else if (ShouldInventoryMoveRepeat(ref invMoveNextFireRight, InvMoveRightHeld(), InvMoveRightPressedThisFrame()) && index < currentList.Count)
            {
                ++index;
                if (index >= viewIndex + 16)
                {
                    viewIndex = (index - 12) & ~3;
                }
                    
                Utils.PlayClip2d(moveCursor);
            }
            else if (ShouldInventoryMoveRepeat(ref invMoveNextFireUp, InvMoveUpHeld(), InvMoveUpPressedThisFrame()))
            {
                if (index >= 4)
                {
                    index -= 4;
                    if (index < viewIndex)
                    {
                        viewIndex = index & ~3;
                    }
                    
                    Utils.PlayClip2d(moveCursor);
                }
                else if (InvMoveUpPressedThisFrame())
                {
                    // Out of the list only on a fresh press: a held Up stops at the top row instead
                    // of running on through the paperdoll. An item picked up with A stays picked up,
                    // and is there again when the cursor comes back down.
                    currentArea = EInventoryArea.Paperdoll;
                    equipSlot = (int)EInvSlot.Feet;
                    
                    Utils.PlayClip2d(moveCursor);
                }
            }
            else if (ShouldInventoryMoveRepeat(ref invMoveNextFireDown, InvMoveDownHeld(), InvMoveDownPressedThisFrame()))
            {
                if (index < currentList.Count)
                {
                    index += 4;
                    index = Mathf.Min(index, currentList.Count);

                    if (index >= viewIndex + 16)
                    {
                        viewIndex = (index - 12) & ~3;
                    }
                    
                    Utils.PlayClip2d(moveCursor);
                }
            }
            else if (GameActions.PadInventory.Select.WasReleasedThisFrame() && aPressedTime < 0.2f)
            {
                UUObject x = GetCurrentItemInternal();
                if (x != null)
                {
                    x.InventoryLook();
                }
            }
        }
    }

    /// <summary>Mouse RMB while carrying — deposit <see cref="mouseCursorCarriedPortable"/> into hovered container (no open-first).</summary>
    private bool TryMouseStoreCarriedPortableInContainer(Vector2 guiMouse, float invPosition)
    {
        if (mouseCursorCarriedPortable == null || IsInventoryModalUiBlocking(PlayerObject.Player) || lerpIn < 0.001f)
            return false;
        if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
            return false;

        float panelLeft = UiScale.Width - invPosition;
        if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int overlapPdSlot, out _)
            && overlapPdSlot >= 0 && overlapPdSlot < invSlotContents.Length
            && invSlotContents[overlapPdSlot] != null)
            return false;

        if (!TryGetStuffGridCellListIndex(guiMouse, panelLeft, out int cellIdx))
            return false;

        List<UUObject> list = GetCurrentListInternal();
        if (cellIdx < 0 || cellIdx >= list.Count || list[cellIdx] == null)
            return false;

        UUObject container = list[cellIdx];
        if (container.getClass != UUObject.EClass.Containers)
            return false;
        if (container == mouseCursorCarriedPortable)
            return false;
        if (IsRuneBagDirectStowTarget(container, mouseCursorCarriedPortable))
            return false;

        UUObject carried = mouseCursorCarriedPortable;
        usingItem = carried;
        mouseCursorCarriedPortable = null;
        index = cellIdx;
        currentArea = EInventoryArea.Stuff;

        if (!ValidatePutUsingItemInContainer(container, usingItem))
        {
            mouseCursorCarriedPortable = usingItem;
            usingItem = null;
            return false;
        }

        TryPutUsingItemInContainer(skipValidation: true);
        if (usingItem != null)
        {
            mouseCursorCarriedPortable = usingItem;
            usingItem = null;
            return false;
        }

        return true;
    }

    /// <summary>Mouse RMB — same as gamepad Y (unequip from paperdoll, or trade/eat/<see cref="UUObject.Equip"/> on stuff cell).</summary>
    private void TryInventorySecondaryUseAtMouse(Vector2 guiMouse, float invPosition)
    {
        if (mouseCursorCarriedPortable != null)
            return;
        if (Magic.sMagic != null && Magic.sMagic.HasMousePrimedSpellAwaitingAim)
            return;
        if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
            return;

        float panelLeft = UiScale.Width - invPosition;
        if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int pdSlot, out _)
            && pdSlot >= 0 && pdSlot < invSlotContents.Length
            && invSlotContents[pdSlot] != null)
        {
            RunPaperdollUnequipToStuffList(pdSlot);
            return;
        }

        if (TryGetStuffGridCellListIndex(guiMouse, panelLeft, out int cellIdx))
        {
            List<UUObject> list = GetCurrentListInternal();
            if (cellIdx >= 0 && cellIdx < list.Count && list[cellIdx] != null)
            {
                UUObject cellObj = list[cellIdx];
                if (!cellObj.SupportsStuffGridMouseSecondaryUse)
                {
                    return;
                }

                RunStuffYButtonActionAtIndex(list, cellIdx);
            }
        }
    }

    /// <summary>
    /// Mouse on stuff grid: LMB = gamepad A tap; RMB = gamepad Y (<see cref="RunStuffYButtonActionAtIndex"/>); drag past threshold = pick up portable.
    /// </summary>
    private void UpdateStuffMouseInteraction(float invPosition, bool swallowPrimaryPressForFloatingPlace = false)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        // Update runs before OnGUI: don't arm click-to-look while placing a cursor-carried portable (same click would fire RunStuffShortPrimaryRelease on mouse up).
        if (mouseCursorCarriedPortable != null)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame)
            {
                mouseStuffPendingListIdx = -1;
                mouseStuffDragThresholdCrossed = false;
            }

            Vector2 guiMouseCarried = UiScale.ToRef(GuiInput.ScreenToGuiMouse(mouse.position.ReadValue()));
            if (mouse.rightButton.wasPressedThisFrame
                && !TryMouseStoreCarriedPortableOutOfOpenContainer(guiMouseCarried, invPosition))
                TryMouseStoreCarriedPortableInContainer(guiMouseCarried, invPosition);

            return;
        }

        Vector2 guiMouse = UiScale.ToRef(GuiInput.ScreenToGuiMouse(mouse.position.ReadValue()));
        float panelLeft = UiScale.Width - invPosition;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            mouseStuffPendingListIdx = -1;
            mouseStuffDragThresholdCrossed = false;
            if (swallowPrimaryPressForFloatingPlace)
                return;

            if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
                return;

            // Paperdoll slots overlap the stuff grid; floating placement checks paperdoll first — don't arm a stuff cell under an occupied slot.
            if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int overlapPdSlot, out _)
                && overlapPdSlot >= 0 && overlapPdSlot < invSlotContents.Length
                && invSlotContents[overlapPdSlot] != null)
                return;

            if (!TryGetStuffGridCellListIndex(guiMouse, panelLeft, out int cellIdx))
                return;
            List<UUObject> list = GetCurrentListInternal();
            if (cellIdx >= list.Count || list[cellIdx] == null)
                return;
            mouseStuffPendingListIdx = cellIdx;
            mouseStuffDownScreen = mouse.position.ReadValue();
            return;
        }

        if (mouseStuffPendingListIdx >= 0 && mouse.leftButton.isPressed)
        {
            if (!mouseStuffDragThresholdCrossed
                && (mouse.position.ReadValue() - mouseStuffDownScreen).sqrMagnitude
                >= MouseStuffDragThresholdPx * MouseStuffDragThresholdPx)
            {
                index = mouseStuffPendingListIdx;
                mouseStuffDragThresholdCrossed = true;
                RunStuffMouseDragPickupFromSelection();
            }
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (suppressStuffMousePrimaryOnNextLeftRelease)
            {
                suppressStuffMousePrimaryOnNextLeftRelease = false;
            }
            else if (mouseStuffPendingListIdx >= 0 && !mouseStuffDragThresholdCrossed)
            {
                index = mouseStuffPendingListIdx;
                RunStuffShortPrimaryRelease();
            }

            mouseStuffPendingListIdx = -1;
            mouseStuffDragThresholdCrossed = false;
        }

        // The right click acts on the press, here, on the trade trays and with an item on the cursor:
        // it has no drag or hold to wait for, as the left click has.
        if (mouse.rightButton.wasPressedThisFrame)
            TryInventorySecondaryUseAtMouse(guiMouse, invPosition);
    }

    /// <summary>
    /// Mouse on paperdoll: LMB = inspect; RMB handled in <see cref="TryInventorySecondaryUseAtMouse"/>; drag off = portable pickup.
    /// </summary>
    private void UpdatePaperdollMouseInteraction(float invPosition, bool swallowPrimaryPressForFloatingPlace = false)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        if (mouseCursorCarriedPortable != null)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame)
            {
                mousePaperPendingSlotIdx = -1;
                mousePaperDragThresholdCrossed = false;
            }

            return;
        }

        Vector2 guiMouse = UiScale.ToRef(GuiInput.ScreenToGuiMouse(mouse.position.ReadValue()));
        float panelLeft = UiScale.Width - invPosition;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            mousePaperPendingSlotIdx = -1;
            mousePaperDragThresholdCrossed = false;
            if (swallowPrimaryPressForFloatingPlace)
                return;

            if (!IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
                return;
            if (!TryGetPaperdollSlotUnderMouse(guiMouse, panelLeft, out int slotIdx, out _))
                return;
            if (invSlotContents[slotIdx] == null)
                return;
            mousePaperPendingSlotIdx = slotIdx;
            mousePaperDownScreen = mouse.position.ReadValue();
            return;
        }

        if (mousePaperPendingSlotIdx >= 0 && mouse.leftButton.isPressed)
        {
            if (!mousePaperDragThresholdCrossed
                && (mouse.position.ReadValue() - mousePaperDownScreen).sqrMagnitude
                >= MouseStuffDragThresholdPx * MouseStuffDragThresholdPx)
            {
                equipSlot = mousePaperPendingSlotIdx;
                mousePaperDragThresholdCrossed = true;
                RunPaperdollDragPickupFromSlot(mousePaperPendingSlotIdx);
            }
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (suppressPaperdollMousePrimaryOnNextLeftRelease)
            {
                suppressPaperdollMousePrimaryOnNextLeftRelease = false;
            }
            else if (mousePaperPendingSlotIdx >= 0 && !mousePaperDragThresholdCrossed)
            {
                RunPaperdollShortPrimaryReleaseAtSlot(mousePaperPendingSlotIdx);
            }

            mousePaperPendingSlotIdx = -1;
            mousePaperDragThresholdCrossed = false;
        }
    }

    private void ToggleTradeSlotMouse(int slot)
    {
        if (tradeSlotSelected[slot])
        {
            tradeSlotSelected[slot] = false;
            Utils.PlayClip2d(unequip);
        }
        else if (tradeSlots[slot] != null)
        {
            tradeSlotSelected[slot] = true;
            Utils.PlayClip2d(equip);
        }
    }

    private void RunTradeTrayDragPickupFromSlot(int slotIndex)
    {
        skipTradeHowManyOnNextFloatingDrop = false;
        if (!IsPlayerTradeSlotIndex(slotIndex) || tradeSlots[slotIndex] == null)
            return;

        UUObject o = tradeSlots[slotIndex];
        if (o.quantity > 1 && o.stackable)
        {
            pendingTradeTrayDragSlot = slotIndex;
            HowMany.sHowMany.howMany = 1;
            HowMany.AskHowMany(EHowManyReason.MoveStuffMouse, o);
            return;
        }

        tradeSlots[slotIndex] = null;
        tradeSlotSelected[slotIndex] = false;
        mouseCursorCarriedPortable = o;
        usingItem = null;
        Utils.PlayClip2d(unequip);
    }

    private void UpdateTradeTrayMouseInteraction(bool swallowPrimaryPressForFloatingPlace = false)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || Conversations.runningConversation == null)
            return;

        if (mouseCursorCarriedPortable != null)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame)
            {
                mouseTradePendingSlotIdx = -1;
                mouseTradeDotPressSlot = -1;
                mouseTradeDragThresholdCrossed = false;
            }

            return;
        }

        Vector2 guiMouse = UiScale.ToRef(GuiInput.ScreenToGuiMouse(mouse.position.ReadValue()));

        if (mouse.leftButton.wasPressedThisFrame)
        {
            mouseTradePendingSlotIdx = -1;
            mouseTradeDotPressSlot = -1;
            mouseTradeDragThresholdCrossed = false;

            // The press that has just put a carried item down in a cell: it lit the dot already,
            // and must not reach the cell as a click, which would put it out again on release.
            if (swallowPrimaryPressForFloatingPlace)
                return;

            if (TryGetTradeSelectionDotUnderMouse(guiMouse, out int dotSlot) && tradeSlots[dotSlot] != null)
            {
                mouseTradeDotPressSlot = dotSlot;
                mouseTradeDownScreen = mouse.position.ReadValue();
                return;
            }

            // A click on the item toggles its dot as a click on the dot does, on both sides: the
            // manual says "Clicking on the item toggles the lit dot". A drag from the player's
            // side still takes the item back.
            if (TryGetTradeSlotUnderMouse(guiMouse, out int cellSlot) && tradeSlots[cellSlot] != null)
            {
                mouseTradeDotPressSlot = cellSlot;
                if (IsPlayerTradeSlotIndex(cellSlot))
                {
                    mouseTradePendingSlotIdx = cellSlot;
                }
                mouseTradeDownScreen = mouse.position.ReadValue();
            }

            return;
        }

        // A cell that can be dragged finds its threshold below, where crossing it starts the drag.
        if (mouseTradeDotPressSlot >= 0 && mouseTradePendingSlotIdx < 0 && mouse.leftButton.isPressed)
        {
            if ((mouse.position.ReadValue() - mouseTradeDownScreen).sqrMagnitude
                >= MouseStuffDragThresholdPx * MouseStuffDragThresholdPx)
                mouseTradeDragThresholdCrossed = true;
        }

        if (mouseTradePendingSlotIdx >= 0 && mouse.leftButton.isPressed)
        {
            if (!mouseTradeDragThresholdCrossed
                && (mouse.position.ReadValue() - mouseTradeDownScreen).sqrMagnitude
                >= MouseStuffDragThresholdPx * MouseStuffDragThresholdPx)
            {
                mouseTradeDragThresholdCrossed = true;
                RunTradeTrayDragPickupFromSlot(mouseTradePendingSlotIdx);
            }
        }

        // A right click on one of the player's offered items puts it back in the pack, as a right
        // click on an item in the pack offers it.
        if (mouse.rightButton.wasPressedThisFrame
            && TryGetTradeSlotUnderMouse(guiMouse, out int takeSlot)
            && IsPlayerTradeSlotIndex(takeSlot)
            && tradeSlots[takeSlot] != null)
        {
            TakeFromTradeTray(takeSlot);
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (mouseTradeDotPressSlot >= 0 && !mouseTradeDragThresholdCrossed && tradeSlots[mouseTradeDotPressSlot] != null)
                ToggleTradeSlotMouse(mouseTradeDotPressSlot);

            mouseTradePendingSlotIdx = -1;
            mouseTradeDotPressSlot = -1;
            mouseTradeDragThresholdCrossed = false;
        }
    }

    private void UpdateTrading()
    {
        if (Conversations.runningConversation == null)
        {
            currentArea = EInventoryArea.Stuff;
            index = viewIndex;
            return;
        }
        if (ShouldInventoryMoveRepeat(ref invMoveNextFireLeft, InvMoveLeftHeld(), InvMoveLeftPressedThisFrame()) && (tradeSlot & 3) != 0)
        {
            --tradeSlot;
            Utils.PlayClip2d(moveCursor);
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireRight, InvMoveRightHeld(), InvMoveRightPressedThisFrame()))
        {
            if ((tradeSlot & 3) == 3)
            {
                currentArea = EInventoryArea.Stuff;
                index = viewIndex;
            }
            else
            {
                ++tradeSlot;
            }
            Utils.PlayClip2d(moveCursor);
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireUp, InvMoveUpHeld(), InvMoveUpPressedThisFrame()) && tradeSlot > 3)
        {
            tradeSlot -= 4;
            Utils.PlayClip2d(moveCursor);
        }
        else if (ShouldInventoryMoveRepeat(ref invMoveNextFireDown, InvMoveDownHeld(), InvMoveDownPressedThisFrame()) && tradeSlot < 4)
        {
            tradeSlot += 4;
            Utils.PlayClip2d(moveCursor);
        }
        else if (GameActions.PadInventory.SecondaryUse.WasPressedThisFrame())
        {
            TryTakeSelectionFromTradeTray();
        }
        else if (GameActions.PadInventory.Select.WasPressedThisFrame())
        {
            if (tradeSlotSelected[tradeSlot])
            {
                tradeSlotSelected[tradeSlot] = false;
                Utils.PlayClip2d(unequip);
            }
            else if (tradeSlots[tradeSlot] != null)
            {
                tradeSlotSelected[tradeSlot] = true;
                Utils.PlayClip2d(equip);
            }
        }
    }
    
    protected void Update()
    {
        // Panel open/close is driven by PlayerPanelInput (shoulder / key toggle) and Esc — not by holding RB.
        bool exploringInventory = PlayerPanelState.IsEffectivelyExploringInventory;

        // Omit modal UI masks so exploringInventory stays true with the panel open; inner blocks still gate on InventoryModalUiMask.
        if ((PlayerObject.Player.controlsDisabled & (EControlMask.Map | EControlMask.Cutscene | EControlMask.Flute | EControlMask.RoamingSight | EControlMask.EnterMoongate | EControlMask.SaveLoad | EControlMask.Keyboard)) > 0)
        {
            exploringInventory = false;
        }

        PlayerObject.DisableControls(EControlMask.Inventory, exploringInventory);

        // the pack getting the pad back - opened, or the map over it gone - with one of its buttons down or let go this
        // frame: that press belonged to what was before, and was taken for a tap or a hold to pick up (fix 469)
        GameActions.PadInventoryActions padKeys = GameActions.PadInventory;
        if (exploringInventory && !wasExploringInventory
            && (padKeys.Select.IsPressed() || padKeys.SecondaryUse.IsPressed() || padKeys.Throw.IsPressed() || padKeys.Back.IsPressed()
                || padKeys.Select.WasReleasedThisFrame() || padKeys.SecondaryUse.WasReleasedThisFrame()
                || padKeys.Throw.WasReleasedThisFrame() || padKeys.Back.WasReleasedThisFrame()))
        {
            padButtonsDownWhenOpened = true;
        }
        wasExploringInventory = exploringInventory;

        bool padButtonsHeldFromBefore = PadButtonsStillDownSinceOpened();

        if (exploringInventory)
        {
            if (!IsInventoryModalUiBlocking(PlayerObject.Player))
            {
                SyncInventoryMoveRepeatIdleDirections();
                if (!padButtonsHeldFromBefore)
                {
                    UpdateGamepadStuffYUseChargeState();
                    switch (currentArea)
                    {
                    case EInventoryArea.Stuff:
                        UpdateStuff();
                        break;
                    case EInventoryArea.Paperdoll:
                        UpdatePaperdoll();
                        break;
                    case EInventoryArea.Trading:
                        UpdateTrading();
                        break;
                    case EInventoryArea.CarryWeight:
                        UpdateCarryWeight();
                        break;
                    case EInventoryArea.HeldWeight:
                        UpdateHeldWeight();
                        break;
                    }
                }

                float invMousePx = lerpIn * InvSlide;

                // When true, run mouse hit-tests and button handling on the panel (paperdoll before stuff grid). Gamepad path ignores this.
                // Also handle clicks over the panel when LastActiveDevice is still Gamepad (hybrid input) so RMB/LMB are not dropped.
                Vector2 guiMouseInvInput = Mouse.current != null
                    ? UiScale.ToRef(GuiInput.ScreenToGuiMouse(Mouse.current.position.ReadValue()))
                    : Vector2.zero;
                bool mouseOverInventoryPanelForInput = Mouse.current != null
                    && IsGuiMouseOverInventoryPanel(guiMouseInvInput, invMousePx);
                bool mouseButtonsOverInventoryThisFrame = Mouse.current != null
                    && mouseOverInventoryPanelForInput
                    && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.leftButton.wasReleasedThisFrame
                        || Mouse.current.rightButton.wasPressedThisFrame
                        || Mouse.current.rightButton.wasReleasedThisFrame);
                bool mouseOverTradeTraysForInput = Mouse.current != null
                    && IsGuiMouseOverTradeTraysBounding(guiMouseInvInput);
                bool baseMouseNav = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                    || mouseButtonsOverInventoryThisFrame;
                bool conversationTradeMouse = Conversations.runningConversation != null
                    && (mouseOverTradeTraysForInput || mouseCursorCarriedPortable != null);
                bool handleMouseInventoryInput = Mouse.current != null
                    && (baseMouseNav || conversationTradeMouse);

                if (handleMouseInventoryInput)
                {
                    bool swallowPrimaryPress = Mouse.current.leftButton.wasPressedThisFrame
                        && suppressInventoryMouseArmAfterFloatingPlace;
                    if (swallowPrimaryPress)
                        suppressInventoryMouseArmAfterFloatingPlace = false;

                    // Paperdoll before stuff — matches floating-place hit order (TryHandleFloatingUsingItemClick).
                    UpdatePaperdollMouseInteraction(invMousePx, swallowPrimaryPress);
                    UpdateStuffMouseInteraction(invMousePx, swallowPrimaryPress);
                    if (Conversations.runningConversation != null)
                        UpdateTradeTrayMouseInteraction(swallowPrimaryPress);
                }
                else
                {
                    mouseStuffPendingListIdx = -1;
                    mouseStuffDragThresholdCrossed = false;
                    mousePaperPendingSlotIdx = -1;
                    mousePaperDragThresholdCrossed = false;
                    mouseTradePendingSlotIdx = -1;
                    mouseTradeDotPressSlot = -1;
                    mouseTradeDragThresholdCrossed = false;
                }
            }
            else
            {
                ResetInventoryMoveRepeatTimers();
                mouseStuffPendingListIdx = -1;
                mouseStuffDragThresholdCrossed = false;
                mousePaperPendingSlotIdx = -1;
                mousePaperDragThresholdCrossed = false;
                suppressStuffMousePrimaryOnNextLeftRelease = false;
                suppressPaperdollMousePrimaryOnNextLeftRelease = false;
                suppressInventoryMouseArmAfterFloatingPlace = false;
                CancelPendingThrowCloseInventory();
            }
        }
        else
        {
            ResetInventoryMoveRepeatTimers();
            mouseStuffPendingListIdx = -1;
            mouseStuffDragThresholdCrossed = false;
            mousePaperPendingSlotIdx = -1;
            mousePaperDragThresholdCrossed = false;
            suppressStuffMousePrimaryOnNextLeftRelease = false;
            suppressPaperdollMousePrimaryOnNextLeftRelease = false;
            suppressInventoryMouseArmAfterFloatingPlace = false;
            CancelPendingThrowCloseInventory();
            if (!IsInventoryModalUiBlocking(PlayerObject.Player))
            {
                usingItem = null;
            }
        }

        bool modalBlocksSlide = IsInventoryModalUiBlocking(PlayerObject.Player);
        if (modalBlocksSlide
            && GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard
            && !exploringInventory
            && (PlayerObject.Player.controlsDisabled & EControlMask.HowMany) != 0)
        {
            modalBlocksSlide = false;
        }

        bool shouldHoldSlideOpen = exploringInventory || modalBlocksSlide;

        if (shouldHoldSlideOpen)
            holdTime = 2.0f;
        else if (inventorySlideWasOpenLastFrame)
            holdTime = 0f;

        inventorySlideWasOpenLastFrame = shouldHoldSlideOpen;

        if (holdTime > 0.0f)
            holdTime -= Time.unscaledDeltaTime;

        // not under the pack's own how-many box and yes/no question, which take the pad's buttons (fix 459)
        if (exploringInventory && currentArea == EInventoryArea.Stuff && Conversations.runningConversation == null
            && !IsInventoryModalUiBlocking(PlayerObject.Player) && !padButtonsHeldFromBefore)
        {
            if (GameActions.PadInventory.Throw.WasPressedThisFrame())
            {
                throwTime = 0.0f;
                throwItem = GetCurrentItem();
            }
            else if (GameActions.PadInventory.Throw.WasReleasedThisFrame())
            {
                if (throwItem != null && throwItem == GetCurrentItem() && throwTime > 0.0f)
                {
                    throwForce = throwTime;
                    if (throwItem.quantity > 1)
                    {
                        HowMany.AskHowMany(EHowManyReason.Throw, throwItem);
                    }
                    else
                    {
                        HowMany.sHowMany.howMany = 1;
                        TryThrow(throwItem);
                    }
                }
            }
            else if (GameActions.PadInventory.Throw.IsPressed() && throwItem != null && throwItem == GetCurrentItem())
            {
                throwTime += Time.deltaTime;
                throwTime = Mathf.Min(throwTime, 1.0f);
            }
            else
            {
                throwItem = null;
                throwTime = 0.0f;
            }
        }
        else if (exploringInventory && Conversations.runningConversation != null)
        {
            throwItem = null;
            throwTime = 0.0f;
        }

        // Mouse: hold LMB while carrying a cursor portable — charge throw (like gamepad X), release to hurl. Outside the slide-out panel (or anytime when inventory UI is closed).
        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
            && Mouse.current != null
            && mouseCursorCarriedPortable != null
            && Conversations.runningConversation == null)
        {
            if ((PlayerObject.Player.controlsDisabled & CursorThrowOwnClicksMask) != 0)
            {
                mouseOutsideThrowItem = null;
                mouseOutsideThrowChargeTime = 0f;
            }
            else if (IsInventoryModalUiBlocking(PlayerObject.Player))
            {
                if (HowMany.sHowMany == null || HowMany.sHowMany.howManyReason != EHowManyReason.Throw)
                {
                    mouseOutsideThrowItem = null;
                    mouseOutsideThrowChargeTime = 0f;
                }
            }
            else
            {
            Mouse om = Mouse.current;
            // both in reference pixels: the panel's rect is in screen pixels, which match only at scale 1
            Rect outsideRect = UiScale.ToRef(GetPanelGuiRectForOutsideClick());
            Vector2 ogui = UiScale.ToRef(GuiInput.ScreenToGuiMouse(om.position.ReadValue()));
            bool outsidePanelForThrow = !exploringInventory
                || Cursor.lockState == CursorLockMode.Locked
                || (outsideRect.width > 0f && !outsideRect.Contains(ogui));

            if (om.leftButton.wasPressedThisFrame && outsidePanelForThrow)
            {
                mouseOutsideThrowChargeTime = 0f;
                mouseOutsideThrowItem = mouseCursorCarriedPortable;
            }
            else if (om.leftButton.wasReleasedThisFrame
                && mouseOutsideThrowItem != null
                && mouseOutsideThrowItem == mouseCursorCarriedPortable
                && outsidePanelForThrow)
            {
                throwForce = Mathf.Min(Mathf.Max(mouseOutsideThrowChargeTime, 0.02f), 1f);
                // Cursor portable quantity was already chosen via Pickup / MoveStuffMouse HowMany.
                HowMany.sHowMany.howMany = mouseOutsideThrowItem.quantity;
                PrepareThrowImpulseFromMouseCursor();
                closeInventoryAfterSuccessfulThrow = exploringInventory;
                TryThrow(mouseOutsideThrowItem);

                mouseOutsideThrowItem = null;
                mouseOutsideThrowChargeTime = 0f;
            }
            else if (om.leftButton.isPressed
                && mouseOutsideThrowItem != null
                && mouseOutsideThrowItem == mouseCursorCarriedPortable
                && outsidePanelForThrow)
            {
                mouseOutsideThrowChargeTime += Time.deltaTime;
                mouseOutsideThrowChargeTime = Mathf.Min(mouseOutsideThrowChargeTime, 1f);
            }
            else if (mouseOutsideThrowItem != null)
            {
                mouseOutsideThrowItem = null;
                mouseOutsideThrowChargeTime = 0f;
            }
            }
        }

        float lerpTarget = (holdTime > 0.0f ? 1.0f : 0.0f);
        SoundPanelSlide(ref slideTarget, lerpTarget);
        lerpIn = Utils.DampedApproachUnscaledTime(lerpIn, lerpTarget, 0.2f);

        // counted only while the pack has the pad: A held on the map or a rune came back as a hold to pick up (fix 469)
        aPressedTime = exploringInventory && GameActions.PadInventory.Select.IsPressed() && !padButtonsHeldFromBefore
            ? aPressedTime + Time.unscaledDeltaTime : 0.0f;
    }

    private float throwTime;
    private float throwForce;
    private UUObject throwItem;

    private const float GamepadYUseChargeDurationSeconds = 0.5f;
    private float gamepadYUseChargeNormalized;
    private int gamepadYUseChargeIndex = -1;
    private bool gamepadYUseAwaitingRelease;

    private float mouseOutsideThrowChargeTime;
    private UUObject mouseOutsideThrowItem;

    /// <summary>If true, the next successful <see cref="TryThrow"/> closes the inventory (outside-panel mouse throw).</summary>
    public bool closeInventoryAfterSuccessfulThrow;

    /// <summary>Set by mouse aim before <see cref="TryThrow"/>; consumed there. Null uses camera forward (gamepad X).</summary>
    private Vector3? pendingThrowDirectionWorldUnit;

    /// <summary>
    /// Mouse-through-camera ray from <see cref="PrepareThrowImpulseFromMouseCursor"/>; valid until <see cref="TryThrow"/> completes
    /// or <see cref="CancelPendingThrowCloseInventory"/>. Same geometry as throw aim — reuse for any logic that should resolve under
    /// the cursor during that mouse throw (e.g. <see cref="UUObject.FindAnvil"/>, future key-on-door checks).
    /// </summary>
    private Ray? pendingMouseScreenRayWorldQuery;

    /// <summary>Ray from mouse through the camera for thrown-object impulse (call immediately before <see cref="TryThrow"/>).</summary>
    public void PrepareThrowImpulseFromMouseCursor()
    {
        Camera cam = PlayerObject.Player != null ? PlayerObject.Player.mainCamera : null;
        Mouse m = Mouse.current;
        if (cam == null || m == null)
        {
            pendingThrowDirectionWorldUnit = null;
            pendingMouseScreenRayWorldQuery = null;
            return;
        }

        // With the cursor locked the throw goes where the centre crosshair points, as a world click does in Interaction.
        Ray ray = Cursor.lockState == CursorLockMode.Locked
            ? new Ray(cam.transform.position, cam.transform.forward)
            : cam.ScreenPointToRay(m.position.ReadValue());
        pendingMouseScreenRayWorldQuery = ray;
        Vector3 d = ray.direction;
        pendingThrowDirectionWorldUnit = d.sqrMagnitude > 1e-10f ? d.normalized : cam.transform.forward;
    }

    /// <summary>Non-consuming read of <see cref="pendingMouseScreenRayWorldQuery"/> while a mouse throw is in progress.</summary>
    public bool TryPeekPendingMouseScreenRayWorldQuery(out Ray ray)
    {
        if (pendingMouseScreenRayWorldQuery.HasValue)
        {
            ray = pendingMouseScreenRayWorldQuery.Value;
            return true;
        }

        ray = default;
        return false;
    }

    private int mouseStuffPendingListIdx = -1;
    private Vector2 mouseStuffDownScreen;
    private bool mouseStuffDragThresholdCrossed;
    private const float MouseStuffDragThresholdPx = 10f;

    private int mousePaperPendingSlotIdx = -1;
    private Vector2 mousePaperDownScreen;
    private bool mousePaperDragThresholdCrossed;

    /// <summary>When <see cref="HowManyReason.Trade"/> targets a mouse drop onto a specific tray cell (<see cref="TryPutFloatingIntoTradeTrayAtSlot"/>).</summary>
    public int pendingFloatingTradeSlot = -1;

    /// <summary>Set during <see cref="HowManyReason.MoveStuffMouse"/> when peeling from a trade tray slot (see <see cref="CompleteMoveStuffMouseAfterHowMany"/>).</summary>
    public int pendingTradeTrayDragSlot = -1;

    /// <summary>After MoveStuffMouse chose a quantity; skip opening Trade HowMany when dropping that portable onto the tray.</summary>
    private bool skipTradeHowManyOnNextFloatingDrop;

    private int mouseTradePendingSlotIdx = -1;
    private int mouseTradeDotPressSlot = -1;
    private Vector2 mouseTradeDownScreen;
    private bool mouseTradeDragThresholdCrossed;

    /// <summary>Set from OnGUI after a cursor-carried portable was placed — suppresses stuff-grid look/use on the matching mouse up (Update can run before OnGUI).</summary>
    private bool suppressStuffMousePrimaryOnNextLeftRelease;

    /// <summary>Same pattern as <see cref="suppressStuffMousePrimaryOnNextLeftRelease"/> for paperdoll LMB short-release inspect.</summary>
    private bool suppressPaperdollMousePrimaryOnNextLeftRelease;

    /// <summary>IMGUI MouseDown can place before Input System sees <c>wasPressedThisFrame</c>; swallow the next primary press so we do not arm stuff/paperdoll pending clicks on the drop target (would open sacks / use items on mouse up).</summary>
    private bool suppressInventoryMouseArmAfterFloatingPlace;

    /// <summary>Unity may deliver the same LMB MouseDown to OnGUI more than once per frame; only run one cursor-carried placement attempt.</summary>
    private int floatingPlaceMouseDownHandledFrame = -1;

    private Material chargeRingMatInstance;

    private List<UUObject> FindObjectInInventoryRecursive(List<UUObject> contents, UUObject target)
    {
        if (contents != null)
        {
            foreach (var obj in contents)
            {
                if (obj == target) return contents;
                List<UUObject> maybe = FindObjectInInventoryRecursive(obj.contents, target);
                if (maybe != null) return maybe;
            }
        }

        return null;
    }

    private int padBackLeftBagFrame = -10;

    /// <summary>
    /// True when the pad's Back, in the pack, leaves a bag rather than putting a readied spell away: inside one, or on
    /// the frame it has just left one.
    /// </summary>
    public bool PadBackLeavesABag => currentArea == EInventoryArea.Stuff && (stack.Count > 0 || padBackLeftBagFrame == Time.frameCount);

    public List<UUObject> FindObjectInInventory(UUObject target)
    {
        return FindObjectInInventoryRecursive(inventory, target);
    }

    /// <summary>True when the object is in the pack, its bags included, or worn on the paperdoll.</summary>
    public bool Carries(UUObject target)
    {
        if (target == null)
        {
            return false;
        }
        if (FindObjectInInventoryRecursive(inventory, target) != null)
        {
            return true;
        }
        foreach (UUObject worn in invSlotContents)
        {
            if (worn != null && (worn == target || FindObjectInInventoryRecursive(worn.contents, target) != null))
            {
                return true;
            }
        }
        return false;
    }

    public UUObject FindObjectInInventoryRecursive(List<UUObject> contents, EObjectType type)
    {
        if (contents != null)
        {
            foreach (var obj in contents)
            {
                if (obj.type == type) return obj;
                UUObject maybe = FindObjectInInventoryRecursive(obj.contents, type);
                if (maybe != null) return maybe;
            }
        }

        return null;
    }

    public UUObject FindObjectInInventory(EObjectType type)
    {
        return FindObjectInInventoryRecursive(inventory, type);
    }

    private void FindObjectsInInventoryRecursive(List<UUObject> inv, List<UUObject> found, EObjectType type)
    {
        if (inv != null)
        {
            foreach (UUObject obj in inv)
            {
                if (obj.type == type) found.Add(obj);
                FindObjectsInInventoryRecursive(obj.contents, found, type);
            }
        }
    }

    public List<UUObject> FindObjectsInInventory(EObjectType type)
    {
        List<UUObject> found = new List<UUObject>();
        FindObjectsInInventoryRecursive(inventory, found, type);
        return found;
    }

    private void FindObjectsInInventoryRecursive(List<UUObject> inv, List<UUObject> found, UUObject.EClass objClass)
    {
        if (inv != null)
        {
            foreach (UUObject obj in inv)
            {
                if (obj.getClass == objClass) found.Add(obj);
                FindObjectsInInventoryRecursive(obj.contents, found, objClass);
            }
        }
    }

    public List<UUObject> FindObjectsInInventory(UUObject.EClass objClass)
    {
        List<UUObject> found = new List<UUObject>();
        FindObjectsInInventoryRecursive(inventory, found, objClass);
        return found;
    }

    /// <summary>The full throw's speed before weights counted, in m/s: 10.2 m away on the flat at the best angle.</summary>
    private const float FormerFullThrowSpeed = 10.0f;

    /// <summary>The nearest a full throw lands, in metres, however heavy the item.</summary>
    private const float ShortestThrowReach = 1.0f;

    /// <summary>
    /// The speed of a full throw for an item of this mass. Its reach is the former full throw's plus 3 m, less
    /// 2 m for every 5 kg (the user's rule of 1 December 2026), down to <see cref="ShortestThrowReach"/>; a
    /// throw's reach on the flat is the square of its speed over g. So a gem lands about 13 m away, a dagger
    /// (1.6 kg) 12.6, a long sword (4.8 kg) 11.3, a battle axe (8 kg) 10, and a boulder (25.6 kg) 3.
    /// </summary>
    private static float FullThrowSpeed(float kg)
    {
        float g = Mathf.Abs(Physics.gravity.y);
        float reach = FormerFullThrowSpeed * FormerFullThrowSpeed / g + 3.0f - 0.4f * kg;
        return Mathf.Sqrt(Mathf.Max(ShortestThrowReach, reach) * g);
    }

    /// <summary>
    /// The object in the player's hand: on the mouse pointer, or picked up with A on the pad. Null when there is none.
    /// </summary>
    public UUObject HeldObject => mouseCursorCarriedPortable ?? usingItem;

    /// <summary>
    /// The load an item would move, in hundredths of a stone: all of it with its contents, but of a stack still in its
    /// list, picked up with A on the pad, only the part the how many chose, the part that goes when it is put down.
    /// </summary>
    private int MovingLoad(UUObject item)
    {
        int part = PadHeldPart(item);
        return part > 0 ? item.carryWeight * part : item.carryWeightWithContents;
    }

    /// <summary>The load in hand, in hundredths of a stone, as the stone of the weight in hand shows it; 0 with none.</summary>
    public int GetHeldWeightHundredths()
    {
        UUObject held = HeldObject;
        return held != null ? MovingLoad(held) : 0;
    }

    private static UUObject FindContainerOfRecursive(List<UUObject> list, UUObject target)
    {
        if (list == null)
        {
            return null;
        }

        foreach (UUObject obj in list)
        {
            if (obj == null || obj.contents == null)
            {
                continue;
            }

            if (obj.contents.Contains(target))
            {
                return obj;
            }

            UUObject inner = FindContainerOfRecursive(obj.contents, target);
            if (inner != null)
            {
                return inner;
            }
        }

        return null;
    }

    /// <summary>The carried container whose list holds the object; null in the pack's own list, worn, or not carried.</summary>
    private UUObject FindContainerOf(UUObject target)
    {
        UUObject found = FindContainerOfRecursive(inventory, target);
        if (found != null)
        {
            return found;
        }

        foreach (UUObject worn in invSlotContents)
        {
            if (worn == null || worn.contents == null)
            {
                continue;
            }

            if (worn.contents.Contains(target))
            {
                return worn;
            }

            found = FindContainerOfRecursive(worn.contents, target);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// The most a bag holds, in hundredths of a stone (ours, mod 160): twice its own capacity in OBJECTS.DAT, which the
    /// original holds it to (ItemFitsSlot, INVPANEL.C: a pack 25 stones, a sack, a box or a gold coffer 12.5, the urn 20,
    /// the bowl 5, the map case 3, the pouch 2, the quiver and the rune bag no limit), so a pack takes 50 stones; and
    /// never so much that the bag with what it holds weighs more than the player can lift, the ceiling of a pick-up
    /// (PlayerObject.CarryCeilingHundredths), so a full bag put down can always be picked up again with empty hands.
    /// Twice, because players are used to bags with no limit at all.
    /// </summary>
    private static int ContainerCapacityHundredths(UUObject bag)
    {
        int capacity = PlayerObject.CarryCeilingHundredths - bag.carryWeight * bag.quantity;
        int row = (int)bag.type - (int)EObjectType.Sack;
        if (row >= 0 && row < 16)
        {
            int own = 2 * 10 * DataLoader.sDataLoader.objectsData.containerStats[row].capacity;
            if (own > 0)
            {
                capacity = Mathf.Min(capacity, own);
            }
        }

        return capacity;
    }

    /// <summary>
    /// The first of the container and the containers holding it that the load would fill past its capacity
    /// (ContainerCapacityHundredths()), or null, as the original checks every open bag down to the one the item goes
    /// into (ItemFitsSlot, INVPANEL.C). Only what goes in is checked: a bag fuller than that, from a save made before
    /// the limit, gives up what it holds and takes nothing more until it is back under it. An item moved within a
    /// container adds nothing to it.
    /// </summary>
    private UUObject ContainerTooFull(UUObject container, UUObject item, int load)
    {
        for (UUObject bag = container; bag != null; bag = FindContainerOf(bag))
        {
            if (FindObjectInInventoryRecursive(bag.contents, item) != null)
            {
                return null;
            }

            int inside = bag.carryWeightWithContents - bag.carryWeight * bag.quantity;
            if (inside + load > ContainerCapacityHundredths(bag))
            {
                return bag;
            }
        }

        return null;
    }

    /// <summary>
    /// The load the player carries, in hundredths of a stone: the pack, the paperdoll with what its items hold, and
    /// the object in hand. The original leaves out the object on the cursor (AddToInventory and invRemoveObject, UW.EXE
    /// 0x790c7 and 0x79655, INVDATA.C) and counts it only when it is picked up (EncumCheck, UW.EXE 0x79ee4); here it
    /// counts all the time, so that a load too heavy cannot be walked about in hand (ours, mod 160). An object picked up
    /// with A on the pad is still in its list and counts once.
    /// </summary>
    public int GetCarriedWeightHundredths()
    {
        int weight = 0;
        foreach (UUObject obj in inventory)
        {
            if (obj != null)
            {
                weight += obj.carryWeightWithContents;
            }
        }

        foreach (UUObject obj in invSlotContents)
        {
            if (obj != null)
            {
                weight += obj.carryWeightWithContents;
            }
        }

        UUObject held = HeldObject;
        if (held != null && !Carries(held))
        {
            weight += held.carryWeightWithContents;
        }

        return weight;
    }

    /// <summary>The load the player carries, in stones (GetCarriedWeightHundredths()).</summary>
    public float GetInventoryWeight()
    {
        return 0.01f * GetCarriedWeightHundredths();
    }

    /// <summary>
    /// After <see cref="TryThrow"/>'s logical <see cref="UUObject.Throw"/> path: keys/poles/etc. can succeed without
    /// leaving the cursor — do not close the inventory slide-out in that case.
    /// </summary>
    /// <summary>
    /// Uses up one of an item whose Throw() used it rather than threw it (an iron spike on a door):
    /// the mouse's way to use a carried item. Equip()'s Consume is applied by TryEquipSelection() and
    /// the paperdoll, not by TryThrow(), which stows what is still on the cursor; so the last one is
    /// taken off the cursor before it is destroyed. The rest of a stack stays on the cursor, ready for
    /// the next door, as a pad's user just presses again.
    /// </summary>
    public void UseUpOneAfterThrow(UUObject item)
    {
        if (item.quantity > 1)
        {
            item.quantity--;
            if (mouseCursorCarriedPortable == item)
            {
                keepOnCursorAfterThrow = item;
            }

            return;
        }

        if (mouseCursorCarriedPortable == item)
        {
            mouseCursorCarriedPortable = null;
        }

        if (usingItem == item)
        {
            usingItem = null;
        }

        Utils.DestroyItem(item);
    }

    // Set by UseUpOneAfterThrow() for the stack left on the cursor, read once by TryThrow().
    private UUObject keepOnCursorAfterThrow;

    private bool ItemStillInHandAfterThrowSuccess(UUObject item)
    {
        if (!item)
        {
            return false;
        }

        return mouseCursorCarriedPortable == item || usingItem == item;
    }

    public bool TryThrow(UUObject itemToThrow)
    {
        bool closeInventoryOnSuccess = closeInventoryAfterSuccessfulThrow;
        closeInventoryAfterSuccessfulThrow = false;

        Vector3 throwDir = pendingThrowDirectionWorldUnit ?? PlayerObject.Player.mainCamera.transform.forward;
        pendingThrowDirectionWorldUnit = null;

        try
        {
            void ClearHeldAfterThrow(UUObject thrown)
            {
                if (usingItem == thrown)
                {
                    usingItem = null;
                }

                if (mouseCursorCarriedPortable == thrown)
                {
                    // Mouse charge-throw runs Throw() before physics; keys/poles/bones can "Use" in place.
                    // Only clear the follow-cursor portable when the object is gone or actually in the world.
                    if (thrown == null || LevelLoader.worldObj.Contains(thrown))
                    {
                        mouseCursorCarriedPortable = null;
                    }
                }
            }

            // throw (eg flag) // TODO: switch to use
            keepOnCursorAfterThrow = null;
            if (itemToThrow.Throw())
            {
                bool keepOnCursor = keepOnCursorAfterThrow == itemToThrow;
                keepOnCursorAfterThrow = null;
                ClearHeldAfterThrow(itemToThrow);
                if (itemToThrow != null && !LevelLoader.worldObj.Contains(itemToThrow))
                {
                    if (!keepOnCursor)
                    {
                        TryStowMouseCursorCarriedPortable();
                    }

                    CancelPendingThrowCloseInventory();
                }

                // An item let go on an anvil is not thrown but offered for repair: the inventory stays open behind
                // the question, so that No or Esc comes back to it. It used to close here, and the question then
                // only held its picture in view until it was answered.
                if (closeInventoryOnSuccess && !ItemStillInHandAfterThrowSuccess(itemToThrow) && !RepairDialog.IsActive())
                {
                    HidePanel();
                }

                return true;
            }

            // Ours: a throw of less than 15% of the full charge puts the item down upright where the pointer is,
            // on furniture or the floor (ObjectPlacement); only when there is no room for it is it thrown softly.
            if (throwForce < ObjectPlacement.PutDownBelowThrowForce)
            {
                Ray aim = new Ray(PlayerObject.Player.mainCamera.transform.position, throwDir);
                if (ObjectPlacement.TryFindPlacement(itemToThrow, aim, out Vector3 placePos, out Quaternion placeRot))
                {
                    itemToThrow = TakeOutForWorld(itemToThrow);

                    // a part of a stack is a new object, and a pile of coins changes its model with the count
                    if (ObjectPlacement.TryFindPlacement(itemToThrow, aim, out Vector3 partPos, out Quaternion partRot))
                    {
                        placePos = partPos;
                        placeRot = partRot;
                    }

                    itemToThrow.transform.SetPositionAndRotation(placePos, placeRot);
                    LevelLoader.AddToWorld(itemToThrow);
                    ObjectPlacement.Settle(itemToThrow);

                    ClearHeldAfterThrow(itemToThrow);
                    if (closeInventoryOnSuccess)
                        HidePanel();

                    return true;
                }
            }

            {
                // try to find a spot to start the throw
                Vector3 center = PlayerObject.Player.mainCamera.transform.position;
                Vector3 pos = center + 1.0f * throwDir;
                bool found = false;
                for (int i = 0; i < 10; ++i)
                {
                    int layerMask = LayerMasks.EnvironmentAndCeiling;
                    if (!Physics.SphereCast(center, 0.2f, pos - center, out RaycastHit hit, 1.0f, layerMask)
                        && !Physics.CheckSphere(pos, 0.5f, layerMask))
                    {
                        Debug.DrawLine(center, pos, Color.green, 10.0f);
                        found = true;
                        break;
                    }

                    Debug.DrawLine(pos - 0.5f * Vector3.up, pos + 0.5f * Vector3.up, Color.red, 5.0f);
                    Debug.DrawLine(pos - 0.5f * Vector3.right, pos + 0.5f * Vector3.right, Color.red, 5.0f);
                    Debug.DrawLine(pos - 0.5f * Vector3.forward, pos + 0.5f * Vector3.forward, Color.red, 5.0f);

                    pos = center + Random.onUnitSphere;
                }

                if (found)
                {
                    itemToThrow = TakeOutForWorld(itemToThrow);

                    itemToThrow.transform.position = pos;

                    LevelLoader.AddToWorld(itemToThrow);

                    Rigidbody rb = itemToThrow.GetComponentInChildren<Rigidbody>();
                    if (rb == null)
                    {
                        itemToThrow.gameObject.AddComponent<Rigidbody>();
                    }

                    itemToThrow.RefreshBodyMass();
                    float speed = throwForce * FullThrowSpeed(itemToThrow.BodyMass());
                    foreach (Rigidbody rig in itemToThrow.GetComponentsInChildren<Rigidbody>())
                    {
                        rig.isKinematic = false;
                        ObjectPlacement.Release(rig);
                        rig.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        // Throw doesn't need to depend on stats.
                        // Really shouldn't because emerald puzzle relies on a good throw.
                        // Times the mass, so that the item leaves the hand at the speed FullThrowSpeed() gives it.
                        Vector3 force = speed * rig.mass * throwDir;
                        rig.AddForceAtPosition(force, rig.transform.position, ForceMode.Impulse);
                    }

                    Utils.PlayClip2d(throwClip);

                    ClearHeldAfterThrow(itemToThrow);
                    if (closeInventoryOnSuccess)
                        HidePanel();

                    return true;
                }
            }

            return false;
        }
        finally
        {
            pendingMouseScreenRayWorldQuery = null;
        }
    }

    /// <summary>
    /// Takes the item leaving the hand out of the pack: the number chosen in How many? when it is part of a
    /// stack, which is then a new object, or the item itself out of whatever list holds it.
    /// </summary>
    private UUObject TakeOutForWorld(UUObject item)
    {
        int howMany = HowMany.sHowMany.howMany;
        if (item.stackable && howMany < item.quantity)
        {
            // split
            UUObject newItem = LevelLoader.CreateObjectOfType(item.type);
            newItem.quantity = howMany;
            CopyPeeledStackProperties(item, newItem);
            // Initialize name properties so item has proper name
            newItem.PostLoadInitialize();
            item.quantity -= howMany;
            return newItem;
        }

        List<UUObject> container = FindObjectInInventoryRecursive(inventory, item);
        if (container != null)
        {
            container.Remove(item);
            if (container == GetCurrentListInternal())
            {
                index = Mathf.Clamp(index, 0, container.Count - 1);
            }
        }

        return item;
    }

    /// <summary>Clears pending close-after-throw (e.g. How many? cancelled).</summary>
    public void CancelPendingThrowCloseInventory()
    {
        closeInventoryAfterSuccessfulThrow = false;
        mouseOutsideThrowItem = null;
        mouseOutsideThrowChargeTime = 0f;
        pendingThrowDirectionWorldUnit = null;
        pendingMouseScreenRayWorldQuery = null;
        ClearGamepadStuffYUseChargeState();
    }

    /// <summary>
    /// The pair of figures under one hand: two boxes, each flush to its own side of the slot, so
    /// they read as two numbers rather than one. Nudge the offset to move them apart; a digit is
    /// about twelve pixels wide at this font size, and the hands are 162 pixels apart, so neither
    /// pair can reach the other in either handedness.
    /// </summary>
    private void DrawRatingPair(float x, float y, int left, int right)
    {
        if (ratingLeftStyle == null && carryStyle != null)
        {
            ratingLeftStyle = new GUIStyle(carryStyle) { alignment = TextAnchor.LowerLeft };
            ratingRightStyle = new GUIStyle(carryStyle) { alignment = TextAnchor.LowerRight };
        }

        const float digit = 12.0f;
        GUI.Label(UiScale.R(x, y, 2 * digit, 20), left.ToString(), UiScale.Style(ratingLeftStyle ?? carryStyle));
        GUI.Label(UiScale.R(x + 23, y, 2 * digit + 2, 20), right.ToString(), UiScale.Style(ratingRightStyle ?? carryStyle));
    }

    /// <summary>
    /// The armour rating for the panel: every piece counted once for each body part it covers. A
    /// shield covers torso and arms, so it counts twice; a helmet covers the head, so it counts
    /// once. Pieces answer with <see cref="UUObject.GetKnownDefence"/>, so an enchantment the
    /// player has not identified stays out of the figure even though it is working: the number must
    /// not do the Lore roll's job. Combat reads <see cref="GetArmourByBodyPart"/> itself and spends
    /// only the part that was struck.
    /// </summary>
    /// <remarks>
    /// This total is exactly four times the damage a blow soaks on average, since a blow meets one
    /// part and there are four. The scale is deliberate and it is ours - the panel rating is an
    /// addition of this remake, so there is no original figure to match. Four times keeps the
    /// rating on the same footing as attack, damage and defence, where a full suit of chain reads
    /// about 16 rather than 4, and it gives the number enough resolution to move when one piece is
    /// swapped for a slightly better one. Every term scales alike, so the ratios are honest: a
    /// Thick Skin spell reads 8 and so does a full leather suit, and both do soak 2 a blow.
    /// The one figure that must NOT be scaled this way is defence, whose magic protection has to
    /// stay commensurate with the Defense skill - in the roll a point of either is worth the same -
    /// which is why that one still goes through <see cref="AverageOverBodyParts"/>.
    /// </remarks>
    public int GetKnownArmourScore()
    {
        int total = 0;
        foreach (int part in GetArmourByBodyPart(asKnown: true))
        {
            total += part;
        }

        return total;
    }

    // Which body part each worn piece covers. The original keeps it as the table 03 00 01 02 02 at
    // DS:0x1af8 in UW.EXE, indexed by these five slots in this order; the shield hand covers torso
    // and arms both (UW.EXE 0x7e512).
    private static readonly EInvSlot[] armourPieceSlots =
    {
        EInvSlot.Head, EInvSlot.Torso, EInvSlot.Hands, EInvSlot.Legs, EInvSlot.Feet
    };

    private static readonly EBodyPart[] armourPieceParts =
    {
        EBodyPart.Head, EBodyPart.Torso, EBodyPart.Arms, EBodyPart.Legs, EBodyPart.Legs
    };

    /// <summary>
    /// Protection per body part, the way the original keeps it: the pieces covering a part are
    /// summed and the total is subtracted from the damage of a hit that lands there. These are the
    /// four armour bytes of the player's critterStats row, read at UW.EXE 0x24dc1 and taken off the
    /// damage at 0x24e22.
    /// </summary>
    /// <param name="asKnown">
    /// True for the panel, where an enchantment the player has not identified must stay out of the
    /// figure although it goes on soaking damage. Combat asks for the true values.
    /// </param>
    public int[] GetArmourByBodyPart(bool asKnown = false)
    {
        int[] armour = new int[4];
        for (int i = 0; i < armourPieceSlots.Length; ++i)
        {
            UUObject piece = invSlotContents[(int)armourPieceSlots[i]];
            if (piece != null)
            {
                armour[(int)armourPieceParts[i]] += Of(piece, asKnown);
            }
        }

        UUObject shield = GetShieldHandPiece(armourOnly: true);
        if (shield != null)
        {
            armour[(int)EBodyPart.Torso] += Of(shield, asKnown);
            armour[(int)EBodyPart.Arms] += Of(shield, asKnown);
        }

        // A Toughness enchantment lands in these same bytes in the original, by a rule of its own
        int[] toughness = GetToughnessByBodyPart(asKnown);
        for (int i = 0; i < armour.Length; ++i)
        {
            armour[i] += toughness[i];
        }

        // And so does a shield spell, flat on all four parts: the original keeps the largest
        // parameter among the active effects (UW.EXE 0x7e028) for every one of the four bytes
        // (0x7e31d), though the code there makes it add 0 - see Magic.GetSpellArmourValue().
        // It soaks damage, it does not make a blow harder to land, so it does not belong in
        // PlayerObject.GetDefence() where the remake used to spend it.
        int spellArmour = asKnown
            ? Magic.sMagic.GetKnownSpellArmourScore()
            : Magic.sMagic.GetSpellArmourScore();
        for (int i = 0; i < armour.Length; ++i)
        {
            armour[i] += spellArmour;
        }

        return armour;

        static int Of(UUObject piece, bool asKnown)
        {
            return asKnown ? piece.GetKnownDefence() : piece.GetDefence();
        }
    }

    /// <summary>
    /// Magic protection per body part - what a "of Protection" piece gives. It is kept apart from
    /// the armour above because the original spends it in a different place: armour comes off the
    /// damage of a blow that lands, this comes off the attack score of the creature swinging, so it
    /// stops the blow from landing (UW.EXE 0x24b8a).
    /// </summary>
    /// <remarks>
    /// The original rebuilds four bytes at DS:0x266a from the worn pieces every time the equipment
    /// changes (UW.EXE 0x7dea4 clears them, 0x7e1d0 fills them). Its loop walks slots 0 to 10 and
    /// asks 0x79c12 whether each one counts: the five armour slots and both rings always do, the
    /// shield hand only for a shield or one of five ids from plate boots to dragon skin boots
    /// (<see cref="GetShieldHandPiece"/>), and the weapon hand and shoulders never
    /// do. Only armour can carry this enchantment - on a weapon the same numbers 704-711 read as
    /// Accuracy instead - so asking every slot for <see cref="UUObject.GetMagicProtection"/> lands
    /// on the same set. A ring covers torso and arms, the way the shield hand does, because the
    /// original maps every slot past the fifth to those two parts (UW.EXE 0x7e181).
    /// </remarks>
    public int[] GetMagicProtectionByBodyPart(bool asKnown = false)
    {
        int[] protection = new int[4];
        for (int i = 0; i < armourPieceSlots.Length; ++i)
        {
            UUObject piece = invSlotContents[(int)armourPieceSlots[i]];
            if (piece != null)
            {
                protection[(int)armourPieceParts[i]] += Of(piece, asKnown);
            }
        }

        foreach (EInvSlot slot in torsoAndArmsSlots)
        {
            UUObject piece = invSlotContents[(int)slot];
            if (piece != null)
            {
                protection[(int)EBodyPart.Torso] += Of(piece, asKnown);
                protection[(int)EBodyPart.Arms] += Of(piece, asKnown);
            }
        }

        UUObject shield = GetShieldHandPiece(armourOnly: false);
        if (shield != null)
        {
            protection[(int)EBodyPart.Torso] += Of(shield, asKnown);
            protection[(int)EBodyPart.Arms] += Of(shield, asKnown);
        }

        return protection;

        static int Of(UUObject piece, bool asKnown)
        {
            return asKnown ? piece.GetKnownMagicProtection() : piece.GetMagicProtection();
        }
    }

    /// <summary>
    /// The one figure that stands for a quantity spread over the four body parts: the average,
    /// rounded to the nearest whole point, so half a point reads as one. A bonus sitting on one
    /// part must not swell the number as though it counted on every blow, but it must still move
    /// it, because having it is better than not having it. Flat terms are added whole by the caller
    /// and only the localised part comes through here, so with nothing localised the figure is the
    /// one shown before.
    /// </summary>
    /// <remarks>
    /// Used by <see cref="PlayerObject.GetDefence()"/> and not by the armour rating, which wants a
    /// coarser scale and carries its own reasoning - see <see cref="GetKnownArmourScore"/>. Defence
    /// has to keep this one because its terms sit beside the Defense skill in the same roll, where
    /// a point of protection and a point of Defense are worth exactly the same.
    /// </remarks>
    public static int AverageOverBodyParts(int[] perPart)
    {
        int total = 0;
        foreach (int part in perPart)
        {
            total += part;
        }

        return (total + perPart.Length / 2) / perPart.Length;
    }

    /// <summary>
    /// What the shield hand holds, if it counts. In the original its armour comes only from the five
    /// shields, tower shield to jeweled shield (ids 0x3b-0x3f, UW.EXE 0x7e4d4-0x7e527); protection and
    /// toughness also from plate boots to dragon skin boots (0x2b-0x2f, the gate at 0x79c12). Anything
    /// else held there - a ring, a crown, a vest - gives nothing. The shiny shield (0x37) counts here
    /// as a shield, which the original does not do: a choice of ours, so that it is worth holding.
    /// </summary>
    public UUObject GetShieldHandPiece(bool armourOnly)
    {
        UUObject piece = invSlotContents[(int)ShieldHandSlot];
        if (piece == null)
            return null;
        if (piece.type is >= EObjectType.TowerShield and <= EObjectType.JeweledShield or EObjectType.ShinyShield)
            return piece;
        if (!armourOnly && piece.type is >= EObjectType.PlateBoots and <= EObjectType.DragonskinBoots)
            return piece;
        return null;
    }

    // The slots the original maps to torso and arms both, apart from the shield hand.
    private static readonly EInvSlot[] torsoAndArmsSlots =
    {
        EInvSlot.RightFinger, EInvSlot.LeftFinger
    };

    /// <summary>
    /// Toughness per body part - what a "of Toughness" piece takes off a blow that lands there. It
    /// is summed into <see cref="GetArmourByBodyPart"/>, because the original puts it in the very
    /// same armour bytes the table protection goes into.
    /// </summary>
    /// <remarks>
    /// The same loop and the same slots as <see cref="GetMagicProtectionByBodyPart"/> - the two
    /// enchantments are one case in the original, told apart by bit 3 of the parameter. A ring or
    /// the shield hand covers torso and arms, and gives each its Toughness once, as it does its
    /// Protection. The original slips there: for a slot covering two parts, the write that lands
    /// Toughness indexes the part list at 0 instead of at the loop counter (UW.EXE 0x7e1d4 against
    /// 0x7e1af in the same case, player_affected_by, PLAYDATA.C), so both turns of the loop land on
    /// the torso and the arms get nothing. Copied on purpose until 29 November 2026 (fix 78), then
    /// mended as a bug by the user's decision (fix 665).
    /// </remarks>
    public int[] GetToughnessByBodyPart(bool asKnown = false)
    {
        int[] toughness = new int[4];
        for (int i = 0; i < armourPieceSlots.Length; ++i)
        {
            UUObject piece = invSlotContents[(int)armourPieceSlots[i]];
            if (piece != null)
            {
                // one part covered, so the loop turns once and lands on it
                toughness[(int)armourPieceParts[i]] += Of(piece, asKnown);
            }
        }

        foreach (EInvSlot slot in torsoAndArmsSlots)
        {
            UUObject piece = invSlotContents[(int)slot];
            if (piece != null)
            {
                toughness[(int)EBodyPart.Torso] += Of(piece, asKnown);
                toughness[(int)EBodyPart.Arms] += Of(piece, asKnown);
            }
        }

        UUObject shield = GetShieldHandPiece(armourOnly: false);
        if (shield != null)
        {
            toughness[(int)EBodyPart.Torso] += Of(shield, asKnown);
            toughness[(int)EBodyPart.Arms] += Of(shield, asKnown);
        }

        return toughness;

        static int Of(UUObject piece, bool asKnown)
        {
            return asKnown ? piece.GetKnownToughness() : piece.GetToughness();
        }
    }

    /// <summary>
    /// A creature's critical hit wears one piece of the player's armour by 2d4, chosen by the part
    /// struck (UW.EXE 0x24ac9, frp_check, COMBAT.C; the amount then goes through
    /// <see cref="UUObject.WearDown"/>). Legs and head are the original's: the leggings, the boots
    /// one time in five, and nothing when that slot is empty; the head, the helmet or the crown.
    /// </summary>
    /// <remarks>
    /// Torso and arms are ours. The original sends both to the shield hand, so a shield takes every
    /// critical on torso and arms, and body armour and gloves never wear at all; without a shield
    /// those criticals wear nothing. Here the torso wears the shield or the body armour, the arms the
    /// shield or the gloves, one of the two at even odds when both are there, else the one that is.
    /// The shield hand counts as it does for the enchantments (<see cref="GetShieldHandPiece"/>).
    /// </remarks>
    public void WearFromCriticalHit(EBodyPart part)
    {
        UUObject piece;
        switch (part)
        {
        case EBodyPart.Torso:
            piece = OneOf(GetShieldHandPiece(armourOnly: false), invSlotContents[(int)EInvSlot.Torso]);
            break;
        case EBodyPart.Arms:
            piece = OneOf(GetShieldHandPiece(armourOnly: false), invSlotContents[(int)EInvSlot.Hands]);
            break;
        case EBodyPart.Legs:
            piece = invSlotContents[(int)(Random.Range(0, 5) == 0 ? EInvSlot.Feet : EInvSlot.Legs)];
            break;
        default:
            piece = invSlotContents[(int)EInvSlot.Head];
            break;
        }

        if (piece != null)
        {
            piece.WearDown(Utils.DiceRoll(4, 2));
        }

        static UUObject OneOf(UUObject a, UUObject b)
        {
            if (a == null || b == null)
            {
                return a ?? b;
            }

            return Random.Range(0, 2) == 0 ? a : b;
        }
    }

    /// <summary>Whether the object sits in one of the paperdoll's slots: worn, wielded or on a shoulder.</summary>
    public bool IsInEquipmentSlot(UUObject obj)
    {
        return obj != null && System.Array.IndexOf(invSlotContents, obj) >= 0;
    }

    /// <summary>
    /// Makes an object of <paramref name="type"/> and puts it down beside the player, within about
    /// half a tile and short of any wall, as the original's near_mob_put_at does with the debris of
    /// a broken piece (UW.EXE 0x79c7f, DamageInventory, INVDATA.C). It falls to the floor from there.
    /// </summary>
    public void DropNearPlayer(EObjectType type)
    {
        UUObject obj = LevelLoader.CreateObjectOfType(type);
        if (obj == null || PlayerObject.Player == null)
        {
            return;
        }

        obj.PostLoadInitialize();
        PlayerObject.Player.GetBody(out float feet, out float _);
        Vector3 at = PlayerObject.Player.transform.position;
        Vector3 castStart = new Vector3(at.x, feet + 0.5f, at.z);
        Vector2 circle = Random.insideUnitCircle.normalized;
        Vector3 castDir = new Vector3(circle.x, 0.0f, circle.y);
        const float reach = 0.6f;
        float distance = Physics.Raycast(castStart, castDir, out RaycastHit hit, reach + 0.2f, LayerMasks.EnvironmentAndCeiling)
            ? Mathf.Max(0.0f, hit.distance - 0.2f)
            : reach;
        obj.WorldInitialize(castStart + distance * castDir);
    }

    public void DestroyEquippedItem(UUObject obj)
    {
        obj.Unequip();
        for (int i = 0; i < invSlotContents.Length; ++i)
        {
            if (invSlotContents[i] == obj)
            {
                invSlotContents[i] = null;
                Utils.DestroyItem(obj);
                break;
            }
        }
    }

    public bool Wearing(EObjectType type)
    {
        for (int i = 0; i < invSlotContents.Length; ++i)
        {
            if (invSlotContents[i] != null && invSlotContents[i].type == type)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The player's selected trade items, in the order of his four slots: what the original's
    /// player_barter_items (UW.EXE 0x6bd87, BARTER.C) hands the conversation built-ins.
    /// </summary>
    public List<UUObject> SelectedPlayerTradeItems()
    {
        List<UUObject> offered = new List<UUObject>();
        foreach (int i in playerTradeIndices)
        {
            if (tradeSlots[i] != null && tradeSlotSelected[i])
            {
                offered.Add(tradeSlots[i]);
            }
        }

        return offered;
    }

    /// <summary>Takes an object off the trade tray, for a conversation that gives it away; false if it is not there.</summary>
    public bool TakeOffTradeTray(UUObject obj)
    {
        for (int i = 0; i < tradeSlots.Length; ++i)
        {
            if (obj != null && tradeSlots[i] == obj)
            {
                tradeSlots[i] = null;
                tradeSlotSelected[i] = false;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The object joins a pile in <paramref name="list"/> by the pack's rule, and is destroyed; false, and nothing
    /// done, when there is no pile it can join.
    /// </summary>
    public static bool TryJoinStackIn(List<UUObject> list, UUObject obj)
    {
        UUObject pile = FindStackToJoin(list, obj, obj.quantity);
        if (pile == null)
        {
            return false;
        }

        JoinStack(pile, obj, obj.quantity);
        Utils.DestroyItem(obj);
        return true;
    }

    /// <summary>
    /// The script's x_obj_stuff (UW.EXE 0x6a0ca, BABLHACK.C) on any object the conversation has a handle for, not only
    /// on the trade tray: the item a script makes or finds is marked identified, or given its text, before it is handed over.
    /// </summary>
    public int Conversation_x_obj_stuff(ref short[] mem, UUObject o, int pMode, int pIdentify, int pOwner,
        int pFlags, int pLink, int pFlag1, int pFlag0, int pQuality)
    {
        if (o != null)
        {
            if (mem[pMode] == 0)
            {
                // get

                if (mem[pIdentify] != -1)
                {
                    // used 0-7
                    mem[pIdentify] = (short)(2 * (short)o.loreResult);
                }

                if (mem[pOwner] != -1)
                {
                    mem[pOwner] = (short) o.ownerIndex;
                }

                if (mem[pFlags] != -1)
                {
                    mem[pFlags] = (short)o.flags;
                }

                if (mem[pLink] != -1)
                {
                    mem[pLink] = (short)(o.link & 0x1ff);
                }

                if (mem[pFlag1] != -1)
                {
                    mem[pFlag1] = (short)((o.flags & 2) >> 1);
                }

                if (mem[pFlag0] != -1)
                {
                    mem[pFlag0] = (short)(o.flags & 1);
                }

                if (mem[pQuality] != -1)
                {
                    mem[pQuality] = (short)o.quality;
                }
            }
            else
            {
                // set
                if (mem[pIdentify] != -1)
                {
                    // used 0-7
                    o.loreResult = (Skills.ESkillTestResult)(mem[pIdentify] / 2);
                }

                if (mem[pOwner] != -1)
                {
                    o.ownerIndex = mem[pOwner];
                }
                
                if (mem[pFlags] != -1)
                {
                    o.flags = mem[pFlags];
                }

                if (mem[pLink] != -1)
                {
                    // with bit 9 set, as the original writes it: a book's or a scroll's text is its link less 512
                    o.link = 512 | (mem[pLink] & 0x1ff);
                }

                if (mem[pFlag1] != -1)
                {
                    o.flags &= ~2;
                    o.flags |= mem[pFlag1] != 0 ? 2 : 0;
                }

                if (mem[pFlag0] != -1)
                {
                    o.flags &= ~1;
                    o.flags |= mem[pFlag0] != 0 ? 1 : 0;
                }

                if (mem[pQuality] != -1)
                {
                    o.quality = mem[pQuality];
                }
            }
        }

        // not important
        return 0;
    }

    /// <summary>
    /// The seed of an object's barter draws: the original seeds them with its object index, so one object always draws
    /// the same number. A remake object made at run time has index 0, and takes its instance id instead.
    /// </summary>
    public static uint BarterSeed(LevelObject obj)
    {
        return (uint)(obj.objectIndex != 0 ? obj.objectIndex : obj.GetInstanceID());
    }

    /// <summary>
    /// UW.EXE 0x6bd49 (range, BARTER.C): base plus a random min..max % of it (max excluded), the draw being the next of
    /// Turbo C's rand() from <paramref name="seed"/>, which the original seeds before each barter draw.
    /// </summary>
    public static int BarterRange(ref uint seed, int baseValue, int min, int max)
    {
        seed = seed * 0x015A4E35u + 1;
        int draw = (int)((seed >> 16) & 0x7fff);
        int percent = min + (int)((long)draw * (max - min) / 0x8000);
        return baseValue + baseValue * percent / 100;
    }

    /// <summary>
    /// UW.EXE 0x6c53d (does_npc_like, BARTER.C): 1 when the NPC in the conversation likes an object, -1 when it dislikes
    /// it or the object is worthless, else 0. Entries of 1000 and up name a class, 1000 + type / 16. A liked type
    /// answers at once; a class only marks, and the dislikes, read after, override a liked class.
    /// </summary>
    public static int NpcLikes(UUObject obj)
    {
        if (DataLoader.sDataLoader.comObjProps[(int)obj.type].monetaryValue == 0)
        {
            return -1;
        }

        Critter npc = Conversations.runningConversation.npc;
        int id = (int)obj.type;
        int cls = 1000 + id / 16;
        int liked = 0;
        foreach (EObjectType entry in npc.likes)
        {
            int e = (int)entry;
            if (e < 1000)
            {
                if (e == id)
                {
                    return 1;
                }
            }
            else if (e == cls)
            {
                liked = 1;
            }
        }

        foreach (EObjectType entry in npc.dislikes)
        {
            int e = (int)entry;
            if (e < 1000)
            {
                if (e == id)
                {
                    return -1;
                }
            }
            else if (e == cls)
            {
                liked = -1;
            }
        }

        return liked;
    }

    /// <summary>
    /// An object's value in a trade, as UW.EXE 0x6bc41 (assess_value, BARTER.C) works it out: the class value times the
    /// quantity times quality / 64 (at least 1 when the quality is not 0), then blurred by up to
    /// <paramref name="accuracy"/> % either way, the same each time for the same object. With
    /// <paramref name="useLikes"/>, a liked object counts 1.5 times and a disliked one nothing.
    /// </summary>
    public static int AssessValue(UUObject obj, bool useLikes, int accuracy)
    {
        int value = DataLoader.sDataLoader.comObjProps[(int)obj.type].monetaryValue;
        if (useLikes)
        {
            int disposition = NpcLikes(obj);
            if (disposition == -1)
            {
                return 0;
            }
            if (disposition == 1)
            {
                value = value * 3 / 2;
            }
        }

        value *= obj.quantity;
        int quality = obj.quality & 63; // six bits in the original; a key of Tyball's carries 255 as a marker
        if (value > 0)
        {
            if (quality > 0)
            {
                value = Mathf.Max(1, value * quality >> 6);
            }
            else
            {
                value = 0;
            }
        }

        uint seed = BarterSeed(obj);
        return BarterRange(ref seed, value, -accuracy, accuracy);
    }

    private int GetValueOfTradeItems(bool useLikes, int accuracy, int[] indices)
    {
        int totalValue = 0;
        foreach (int i in indices)
        {
            UUObject obj = tradeSlots[i];
            if (tradeSlotSelected[i] && obj != null)
            {
                totalValue += AssessValue(obj, useLikes, accuracy);
            }
        }

        return totalValue;
    }

    public int GetValueOfNpcTrade(bool useLikes, int accuracy)
    {
        return GetValueOfTradeItems(useLikes, accuracy, npcTradeIndices);
    }

    public int GetValueOfPlayerTrade(bool useLikes, int accuracy)
    {
        return GetValueOfTradeItems(useLikes, accuracy, playerTradeIndices);
    }

    public int Conversation_identify_inv(int block, UUObject obj, int addArticle, int loreResult)
    {
        if (obj != null)
        {
            // TODO: depending on who calls this, identify differently
            // really just comes down to Dominus and Shak
            
            // shak: *pUnk1=0; *pUnk2=1; *pUnk3=2 (definitely trade slot, as I moved it and it moved)
            // dominus: *pUnk1=3; *pUnk2=1
            // goldthirst: *pUnk1=0; *pUnk2=0
            // guard: *pUnk1=0; *pUnk2=0
            // so I think unk1 is the lore result, unk2 is whether to write to a string, and unk3 is the trade slot
            // (unk3 is the object, as every built-in passes one: its handle, Conversation.ObjectFromHandle())

            if (loreResult == 3)
            {
                obj.loreResult = (Skills.ESkillTestResult)loreResult;
                StringLoader.SetString(block, 0, obj.GetLookName());
            }
            else if (addArticle > 0)
            {
                StringLoader.SetString(block, 0, obj.GetNonMagicalName());
            }
            else
            {
                StringLoader.SetString(block, 0, obj.singularName);
            }

            // the item's value to the NPC: UW.EXE 0x6fb46 (conv_inv_name, CONVERSE.C) asks assess_value with likes,
            // blurred by the NPC's appraisal
            return AssessValue(obj, true, Conversations.runningConversation.npc.TradeAssess);
        }

        return 0;
    }

    public bool DealPossible()
    {
        int mask = 0;
        for (int i = 0; i < 8; ++i)
        {
            if (tradeSlotSelected[i] && tradeSlots[i] != null)
            {
                mask |= (1 << i);
            }
        }
        // at least one item in 0145 and one item in 2367
        return (mask & 0x33) > 0 && (mask & 0xcc) > 0;
    }

    /// <summary>
    /// The player's own appraisal of the offer, as UW.EXE 0x6ba6e (do_judgement, BARTER.C) makes it: both sides valued
    /// without likes and blurred by 50 - Appraise * 1.5 % per item, the same each time for the same items, and the gain
    /// in % read on eight bands, from a terrible deal (the player gives over 50 % more) to an excellent one (50 % less).
    /// </summary>
    public string Conversation_do_judgement()
    {
        int appraiseSkill = Skills.GetSkill(ESkill.Appraise);
        int accuracy = 50 - appraiseSkill * 45 / 30;
        int playerValue = GetValueOfPlayerTrade(false, accuracy);
        int npcValue = GetValueOfNpcTrade(false, accuracy);
        int evaluation = npcValue > 0 ? (playerValue - npcValue) * 100 / npcValue : 100;
        int verdict = evaluation > 50 ? 0
            : evaluation > 35 ? 1
            : evaluation > 25 ? 2
            : evaluation > 10 ? 3
            : evaluation > -10 ? 4
            : evaluation > -25 ? 5
            : evaluation > -35 ? 6
            : evaluation > -50 ? 7
            : 8;
        // I guess...I know
        string message = "<color=#000000><i>" + StringLoader.GetString(7, Mathf.Clamp(3 + appraiseSkill / 6, 3, 7));
        // that I am getting
        message += StringLoader.GetString(7, 2);
        // a terrible deal...an excellent deal
        message += StringLoader.GetString(7, 8 + verdict) + "</i></color>";

        return message;
    }

    public UUObject GetCurrentItemIfInventoryActive()
    {
        if (holdTime > 1.8f && currentArea == EInventoryArea.Stuff)
        {
            return GetCurrentItem();
        }
        return null;
    }

    public int carryX = 160;
    public int carryY = 200;

    public Texture2D crackPatch;
    public float crackPatchHeight = 13.0f;

    /// <summary>
    /// The runes of the world's Name Enchantment effect (runes_tiled.png) white on a transparent ground, with the sheet's
    /// brightness as alpha: the world draws them additively on black, the interface can only lay them over (mod 1190).
    /// </summary>
    public Texture2D nameEnchantmentRunes;

    /// <summary>The mist of the same effect, its Glow (smoke001.png): four puffs, 2 by 2.</summary>
    public Texture2D nameEnchantmentMist;

    private Rect gr;

    private void DrawTex(float x, float y, float w, float h, Texture tex)
    {
        gr.x = x;
        gr.y = y;
        gr.width = w;
        gr.height = h;
        UiScale.DrawTexture(UiScale.R(gr), tex);
    }

    private void DrawChargeRingFill(Rect ringRect, float fill01)
    {
        if (xButtonChargeRing == null || chargeRingMatInstance == null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        chargeRingMatInstance.SetFloat("_Fill", Mathf.Clamp01(fill01));
        Graphics.DrawTexture(UiScale.R(ringRect), xButtonChargeRing, chargeRingMatInstance);
    }

    /// <summary>Fill for mouse LMB throw charge while <see cref="mouseCursorCarriedPortable"/> is active (for <see cref="SoftwareCursorOverlay"/>).</summary>
    public bool TryGetMouseCursorThrowChargeFill(out float fill01)
    {
        fill01 = 0f;
        if (mouseCursorCarriedPortable == null
            || mouseOutsideThrowItem != mouseCursorCarriedPortable
            || mouseOutsideThrowChargeTime <= 0f)
        {
            return false;
        }

        fill01 = Mathf.Clamp01(mouseOutsideThrowChargeTime);
        return true;
    }

    /// <summary>Draw throw charge ring at <paramref name="ringRect"/>, in screen pixels, using the same material as the gamepad X ring.</summary>
    public void DrawThrowChargeRingForFill(Rect ringRect, float fill01)
    {
        DrawChargeRingFill(UiScale.ToRef(ringRect), fill01);
    }

    private void DrawXButtonChargeRingOverlay(Rect ringRect)
    {
        bool gamepadCharge = throwItem != null && throwItem == GetCurrentItem() && throwTime > 0.0f;
        bool mouseCharge = mouseCursorCarriedPortable != null
            && mouseOutsideThrowItem == mouseCursorCarriedPortable
            && mouseOutsideThrowChargeTime > 0f;
        if (!gamepadCharge && !mouseCharge)
        {
            return;
        }

        float fill = gamepadCharge ? Mathf.Clamp01(throwTime) : Mathf.Clamp01(mouseOutsideThrowChargeTime);
        DrawChargeRingFill(ringRect, fill);
    }

    private void DrawYButtonUseChargeRingOverlay(Rect ringRect)
    {
        if (currentArea != EInventoryArea.Stuff
            || Conversations.runningConversation != null
            || !GameActions.PadInventory.SecondaryUse.IsPressed()
            || gamepadYUseChargeIndex < 0)
        {
            return;
        }

        DrawChargeRingFill(ringRect, Mathf.Clamp01(gamepadYUseChargeNormalized));
    }

    // ---------------------------------------------------------------- the runes of Name Enchantment (mod 1190)

    /// <summary>One item named in the pack, and when: its runes are worked out from the seed on every frame.</summary>
    private sealed class NamingRunes
    {
        public UUObject Item;
        public float Start;
        public int Seed;
    }

    private readonly List<NamingRunes> namingRunes = new List<NamingRunes>();

    // The world's effect, EF_Name_Enchantment_sm: 30 runes a second for a second, each living 1.5 to 2.5 s, rising from a
    // ring around the item and shrinking to nothing; its sheet holds 24 runes, 8 by 4. Here half as many (the user's,
    // 10 November 2026): over a cell the world's number crowds it.
    private const int NamingRuneCount = 15;

    // Its Glow: 20 puffs at once, in a box about the item, each living 1.5 to 2.5 s and fading out, turned at random,
    // drifting a little (its noise), lavender white. Here larger against the cell, as the runes are, and fainter, since
    // the world adds them up and the interface lays them over each other; and fading in over half a second (the user's,
    // 10 November 2026), where the world's starts at full.
    private const int NamingMistCount = 20;
    private const float NamingMistAlpha = 0.245f;
    private const float NamingMistFadeInSeconds = 0.5f;
    private static readonly Color NamingMistColour = new Color(0.67f, 0.64f, 1f);
    private const float NamingRunesEmitSeconds = 1f;
    private const float NamingRuneLifeMin = 1.5f;
    private const float NamingRuneLifeMax = 2.5f;
    private const int NamingRuneSheetColumns = 8;
    private const int NamingRuneSheetRows = 4;
    private const int NamingRuneSheetCount = 24;

    /// <summary>
    /// Shows the runes the world shows for Name Enchantment over <paramref name="item"/>, named in the pack: drawn over its
    /// cell or its slot on the paperdoll, while it is in view, for as long as the world's effect lasts.
    /// </summary>
    public void ShowNameEnchantmentRunes(UUObject item)
    {
        if (item == null || nameEnchantmentRunes == null)
        {
            return;
        }

        namingRunes.RemoveAll(r => r.Item == item);
        namingRunes.Add(new NamingRunes { Item = item, Start = Time.unscaledTime, Seed = Random.Range(int.MinValue, int.MaxValue) });
    }

    /// <summary>Where <paramref name="item"/> is drawn in the open pack, in reference pixels: its cell, or its paperdoll slot.</summary>
    private bool TryGetNamingRunesRect(UUObject item, float invPosition, List<UUObject> itemsToDisplay, out Rect rect)
    {
        float panelLeft = UiScale.Width - invPosition;
        int listIndex = itemsToDisplay.IndexOf(item);
        if (listIndex >= viewIndex && listIndex < viewIndex + 16)
        {
            int p = listIndex - viewIndex;
            rect = new Rect(panelLeft + ix + dx * (p % 4), iy + dy * (p / 4), 48, 58);
            return true;
        }

        for (int i = 0; i < invSlotContents.Length; i++)
        {
            if (invSlotContents[i] == item)
            {
                rect = PaperdollSlotHitRect(panelLeft, i);
                return true;
            }
        }

        rect = default;
        return false;
    }

    /// <summary>
    /// The runes of every item named in the pack that are still alive, over the item where it is drawn now. The same
    /// numbers as the world's effect, in the cell's measure: the ring is the cell's width, the runes rise about one
    /// and a half cells in their life.
    /// </summary>
    private void DrawNameEnchantmentRunes(float invPosition, List<UUObject> itemsToDisplay)
    {
        if (namingRunes.Count == 0)
        {
            return;
        }

        float now = Time.unscaledTime;
        namingRunes.RemoveAll(r => r.Item == null || now - r.Start > NamingRunesEmitSeconds + NamingRuneLifeMax);
        if (Event.current.type != EventType.Repaint || nameEnchantmentRunes == null)
        {
            return;
        }

        Color previous = GUI.color;
        foreach (NamingRunes effect in namingRunes)
        {
            if (!TryGetNamingRunesRect(effect.Item, invPosition, itemsToDisplay, out Rect cell))
            {
                continue;
            }

            System.Random rng = new System.Random(effect.Seed);
            float age = now - effect.Start;

            // the mist first, under the runes
            for (int k = 0; k < NamingMistCount; k++)
            {
                float life = Mathf.Lerp(NamingRuneLifeMin, NamingRuneLifeMax, (float)rng.NextDouble());
                float size = Mathf.Lerp(0.4f, 1.4f, (float)rng.NextDouble()) * cell.width;
                float x0 = cell.center.x + 0.3f * cell.width * (2f * (float)rng.NextDouble() - 1f);
                float y0 = cell.center.y + 0.3f * cell.width * (2f * (float)rng.NextDouble() - 1f);
                float driftX = 0.1f * cell.width * (2f * (float)rng.NextDouble() - 1f);
                float driftY = 0.1f * cell.width * (2f * (float)rng.NextDouble() - 1f);
                float turn = 360f * (float)rng.NextDouble();
                int frame = rng.Next(4);

                float t = age / life;
                if (nameEnchantmentMist == null || t >= 1f)
                {
                    continue;
                }

                float x = x0 + driftX * age;
                float y = y0 + driftY * age;
                Rect uv = new Rect(0.5f * (frame % 2), 0.5f * (frame / 2), 0.5f, 0.5f);
                Rect r = UiScale.R(x - 0.5f * size, y - 0.5f * size, size, size);
                Matrix4x4 matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(turn, r.center);
                float fadeIn = Mathf.Clamp01(age / NamingMistFadeInSeconds);
                GUI.color = new Color(NamingMistColour.r, NamingMistColour.g, NamingMistColour.b, NamingMistAlpha * fadeIn * (1f - t));
                GUI.DrawTextureWithTexCoords(r, nameEnchantmentMist, uv);
                GUI.matrix = matrix;
            }

            for (int k = 0; k < NamingRuneCount; k++)
            {
                // drawn for every rune, used or not, so each keeps its numbers from frame to frame
                float born = k * NamingRunesEmitSeconds / NamingRuneCount;
                float life = Mathf.Lerp(NamingRuneLifeMin, NamingRuneLifeMax, (float)rng.NextDouble());
                float angle = (float)(rng.NextDouble() * 2.0 * Mathf.PI);
                float size = Mathf.Lerp(0.43f, 1f, (float)rng.NextDouble()) * 0.5f * cell.width;
                int frame = rng.Next(NamingRuneSheetCount);

                float t = (age - born) / life;
                if (t < 0f || t >= 1f)
                {
                    continue;
                }

                float s = size * (1f - t);
                float x = cell.center.x + 0.45f * cell.width * Mathf.Cos(angle);
                float y = cell.y + 0.75f * cell.height + 0.12f * cell.height * Mathf.Sin(angle) - 0.6f * cell.height * (age - born);
                int column = frame % NamingRuneSheetColumns;
                int row = frame / NamingRuneSheetColumns;
                Rect uv = new Rect((float)column / NamingRuneSheetColumns, 1f - (float)(row + 1) / NamingRuneSheetRows,
                    1f / NamingRuneSheetColumns, 1f / NamingRuneSheetRows);
                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(UiScale.R(x - 0.5f * s, y - 0.5f * s, s, s), nameEnchantmentRunes, uv);
            }
        }
        GUI.color = previous;
    }

    protected void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.Inventory;

        if (PlayerObject.HudHidden)
        {
            return;
        }

        if (PlayerPanelState.IsEffectivelyExploringInventory)
        {
            GuiInput.RegisterBlockingRect(GetPanelGuiRectForOutsideClick());
        }

        if (Conversations.runningConversation != null)
        {
            GuiInput.RegisterBlockingRect(UiScale.R(GetTradeTraysBoundingRect()));
        }

        int x1 = (int)(Conversations.PanelLeft + Conversations.LeftTrayX) + 27;
        int x2 = (int)(Conversations.PanelLeft + Conversations.RightTrayX) + 27;

        if (Conversations.runningConversation != null)
        {
            for (int i = 0; i < 8; ++i)
            {
                float x = x1 + ddx * (i & 1) + (x2 - x1) * (i & 2) / 2;
                float y = y1 + ddy * (i / 4);

                UUObject tradeObj = tradeSlots[i];
                if (tradeObj != null)
                {
                    Texture2D tex = tradeObj.GetInventoryTex();

                    DrawArt(x, y, tex);

                    if (tradeSlotSelected[i])
                    {
                        int xoff = (i & 1) > 0 ? xo2 : xo1;
                        DrawArt(x + xoff, y + yo1, tradingLight);
                    }
                }
                if (lerpIn > 0.001f && currentArea == EInventoryArea.Trading && i == tradeSlot)
                {
                    DrawArt(x, y, cursor);
                }
                if (tradeObj != null && tradeObj.quantity > 1)
                {
                    GUI.Label(UiScale.R(x + 30, y, 20, 10), tradeObj.quantity.ToString(), UiScale.Style(descriptionStyle));
                }
            }
        }

        if (lerpIn > 0.001f)
        {
            // draw the inventory
            float invPosition = lerpIn * InvSlide;

            // panel
            {
                Texture2D tex = DataLoader.sDataLoader.panelsTex[0];
                float panelX = UiScale.Width - invPosition;
                // the panel's own picture, short, only if it cannot be read
                Texture2D longPanel = LongPanelTexture(tex);
                DrawArt(panelX, PanelTop, longPanel != null ? longPanel : tex);
                // finally draw the patch to cover the crack
                DrawArt(panelX + 9, PanelTop + 3.6f * (tex.height - crackPatchHeight) + PanelExtra, crackPatch);
            }
            // woman
            {
                Texture2D tex = DataLoader.sDataLoader.bodiesTex[(PlayerData.sData.female ? 5 : 0) + PlayerData.sData.portrait];
                DrawArt(UiScale.Width - invPosition + 72, PanelTop + 15, tex);
            }
            // carry weight remaining
            int remainingCarryWeight = Mathf.Max(0, PlayerObject.Player.remainingCarryWeight);
            GUI.Label(UiScale.R(UiScale.Width - invPosition + 196, PanelTop + 189, 20, 20), remainingCarryWeight.ToString(),
                UiScale.Style(PlayerObject.Player.overloaded ? OverloadedCarryStyle() : carryStyle));
            // weight in hand, on its own stone (mod 160)
            {
                Texture2D stone = HeldStoneTexture();
                float stoneX = UiScale.Width - invPosition + 3 * 62 - HeldStoneShift;
                DrawArt(stoneX, PanelTop + 3.6f * 50, stone);
                Rect held = HeldWeightRect(UiScale.Width - invPosition);
                GUI.Label(UiScale.R(held.x, PanelTop + 189, held.width, 20), HeldWeightText(HeldObject, GetHeldWeightHundredths()),
                    UiScale.Style(carryStyle));
            }

            // scroll indicators
            List<UUObject> itemsToDisplay = GetCurrentListInternal();
            float scrollIndicatorX = UiScale.Width - invPosition + 174;
            
            // Show up arrow if we can scroll up
            if (viewIndex > 0 && DataLoader.sDataLoader.buttonsTex != null && DataLoader.sDataLoader.buttonsTex.Length > 27)
            {
                Texture2D upArrow = DataLoader.sDataLoader.buttonsTex[27];
                if (upArrow != null)
                {
                    DrawArt(scrollIndicatorX, PanelTop + 226 + PanelExtra, upArrow);
                }
            }
            
            // Show down arrow if we can scroll down
            if (itemsToDisplay.Count >= viewIndex + 16 && DataLoader.sDataLoader.buttonsTex != null && DataLoader.sDataLoader.buttonsTex.Length > 28)
            {
                Texture2D downArrow = DataLoader.sDataLoader.buttonsTex[28];
                if (downArrow != null)
                {
                    DrawArt(scrollIndicatorX + downArrow.width * 3 + 6, PanelTop + 226 + PanelExtra, downArrow);
                }
            }

            if (stack.Count > 0)
            {
                UUObject stackObj = stack[^1].GetComponent<UUObject>();
                int texIndex = (int)stackObj.type;
                if (stackObj.type <= EObjectType.GoldCoffer) ++texIndex; // open icon, for everything except the urn, quiver, bowl, and runebag
                Texture2D tex = DataLoader.sDataLoader.objTex[texIndex];
                DrawArt(UiScale.Width - invPosition + ix, iy - 64, tex);
                
                // TODO: find the "internals" box and draw it stretched out
            }

            // visible inventory
            int firstIndex = viewIndex;
            for (int i = firstIndex; i < Mathf.Min(itemsToDisplay.Count, firstIndex + 16); ++i)
            {
                UUObject invItem = itemsToDisplay[i];
                if (invItem != null)
                {
                    Texture2D tex = invItem.GetInventoryTex();
                    int p = i - firstIndex;
                    float cx = UiScale.Width - invPosition + ix + dx * (p % 4);
                    float cy = iy + dy * (p / 4);
                    DrawArt(cx, cy, tex);
                }
            }

            for (int slotIndex = 0; slotIndex < 11; ++slotIndex)
            {
                int i = (int)slotDrawOrder[slotIndex];
                UUObject obj = invSlotContents[i];
                if (obj != null)
                {
                    if ((obj.getClass == UUObject.EClass.Armour || obj.getClass == UUObject.EClass.Armour2) && (int)obj.type < 51) // rings and shields above this
                    {
                        int armorType = (int)obj.type & 31;
                        int armorTexIndex;
                        if (armorType < 15)
                        {
                            armorTexIndex = armorType + 15 * Mathf.Clamp(obj.GetQualityIndex() - 1, 0, 3);
                        }
                        else
                        {
                            armorTexIndex = armorType - 47 + 60;
                        }

                        if ((int)obj.type >= 47) // dragonskin boots, crowns
                        {
                            armorTexIndex = (int)obj.type + 60 - 47;
                        }

                        Texture2D tex = PlayerData.sData.female
                            ? DataLoader.sDataLoader.armor_fTex[armorTexIndex]
                            : DataLoader.sDataLoader.armor_mTex[armorTexIndex];

                        float x = UiScale.Width - invPosition + 3 * invSlots[i].ax;
                        float y = PanelTop + 3.6f * invSlots[i].ay;
                        DrawArt(x, y, tex);
                    }
                    else
                    {
                        Texture2D tex = obj.GetInventoryTex();
                        float x = UiScale.Width - invPosition + 3 * invSlots[i].cx;
                        float y = PanelTop + 3.6f * invSlots[i].cy;
                        DrawArt(x, y, tex);
                    }
                }
            }

            DrawNameEnchantmentRunes(invPosition, itemsToDisplay);

            // attack and defence ratings
            {
                // Two numbers, because once armour is off the to-hit roll the panel is showing two
                // different things and one figure cannot honestly be both. On the left what keeps a
                // blow from landing - the Defense skill, half the skill of the weapon in hand and
                // magical protection, which is the side the original puts magic on too. On the
                // right what keeps a blow that lands from hurting: the armour worn. Together they
                // are the single number this used to show.
                EInvSlot shieldHandSlot = PlayerData.sData.leftHanded ? EInvSlot.RightHand : EInvSlot.LeftHand;
                float x = UiScale.Width - invPosition + 3 * invSlots[(int)shieldHandSlot].cx;
                float y = PanelTop + 3.6f * invSlots[(int)shieldHandSlot].cy;

                DrawRatingPair(x, y + 40, PlayerObject.Player.GetKnownDefence(), GetKnownArmourScore());
            }
            {
                // And two on the weapon hand, for the same reason: what gets the blow there and
                // what it does once it is there are not the same quantity either. On the left the
                // score the swing is rolled with - half of Attack, the weapon's own skill and a
                // seventh of Dexterity; on the right the largest damage one swing can roll, before
                // the charge scales it. The single number this used to show was the right-hand one.
                WeaponBase weapon = invSlotContents[(int)(PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand)] as WeaponBase;
                if (weapon == null)
                {
                    weapon = fist;
                }

                EInvSlot swordHandSlot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
                float x = UiScale.Width - invPosition + 3 * invSlots[(int)swordHandSlot].cx;
                float y = PanelTop + 3.6f * invSlots[(int)swordHandSlot].cy;

                DrawRatingPair(x, y + 40,
                    weapon != null ? weapon.GetKnownAttackScore() : 0,
                    weapon != null ? weapon.GetKnownMaxDamage() : 0);
            }

            // cursor: mouse/kb scheme follows pointer (drop target); gamepad uses index / equipSlot
            float panelLeftForCursor = UiScale.Width - invPosition;
            bool mouseInventoryCursor = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                && Mouse.current != null
                && (Conversations.runningConversation != null || currentArea != EInventoryArea.Trading);

            if (mouseInventoryCursor)
            {
                Vector2 guiMouse = UiScale.ToRef(GuiInput.ScreenToGuiMouse(Mouse.current.position.ReadValue()));
                if (Conversations.runningConversation != null
                    && TryGetTradeSlotUnderMouse(guiMouse, out int tradeHoverSlot)
                    && IsPlayerTradeSlotIndex(tradeHoverSlot))
                {
                    Rect tr = GetTradeSlotCellRect(tradeHoverSlot);
                    DrawCursorAt(tr);
                }
                else if (IsGuiMouseOverInventoryPanel(guiMouse, invPosition))
                {
                    if (TryGetPaperdollSlotUnderMouse(guiMouse, panelLeftForCursor, out int pdSlot, out bool handsSecond))
                    {
                        bool showPaperdollCursor = true;
                        UUObject pdPortable = mouseCursorCarriedPortable ?? usingItem;
                        if (pdPortable != null)
                        {
                            showPaperdollCursor = PaperdollSlotAcceptsFloatingEquip(pdPortable, pdSlot)
                                || (CanCraftInInventory()
                                    && invSlotContents[pdSlot] != null
                                    && TryGetIncenseBurnPair(pdPortable, invSlotContents[pdSlot], out _));
                        }

                        if (showPaperdollCursor)
                        {
                            float px = UiScale.Width - invPosition + 3 * invSlots[pdSlot].cx;
                            float py = PanelTop + 3.6f * invSlots[pdSlot].cy;
                            if (handsSecond)
                                px += 72;
                            DrawArt(px, py, cursor);
                        }
                    }
                    else if (CarryWeightRect(panelLeftForCursor).Contains(guiMouse))
                    {
                        // the frame that goes with the legend the hover shows
                        DrawCursorAt(CarryWeightCursorRect(panelLeftForCursor));
                    }
                    else if (HeldWeightRect(panelLeftForCursor).Contains(guiMouse))
                    {
                        DrawCursorAt(HeldWeightCursorRect(panelLeftForCursor));
                    }
                    else if (mouseCursorCarriedPortable != null
                             && inventoryInsertCursor != null
                             && TryGetStuffListInsertPreviewCenter(guiMouse, panelLeftForCursor, out Vector2 insertCtr))
                    {
                        float iw = 3f * inventoryInsertCursor.width;
                        float ih = 3.6f * inventoryInsertCursor.height;
                        DrawArt(insertCtr.x - iw * 0.5f, insertCtr.y - ih * 0.5f, inventoryInsertCursor);
                    }
                    else if (TryHitStuffGridForWorldPickup(guiMouse, panelLeftForCursor, out int listIndex))
                    {
                        int p = listIndex - viewIndex;
                        if (p >= 0 && p < 16)
                        {
                            float x = UiScale.Width - invPosition + ix + dx * (p % 4);
                            float y = iy + dy * (p / 4);
                            DrawArt(x, y, cursor);
                        }
                    }
                }
            }
            else
            {
                switch (currentArea)
                {
                case EInventoryArea.Paperdoll:
                    DrawArt(UiScale.Width - invPosition + 3 * invSlots[equipSlot].cx, PanelTop + 3.6f * invSlots[equipSlot].cy,
                        cursor);
                    if (equipSlot == (int)EInvSlot.Hands)
                    {
                        DrawArt(UiScale.Width - invPosition + 3 * invSlots[equipSlot].cx + 72,
                            PanelTop + 3.6f * invSlots[equipSlot].cy, cursor);
                    }

                    // An item picked up with A in the list stays picked up here, so its picture
                    // stays beside the cursor, as in the list.
                    if (usingItem != null && mouseCursorCarriedPortable == null)
                    {
                        float x = UiScale.Width - invPosition + 3 * invSlots[equipSlot].cx;
                        float y = PanelTop + 3.6f * invSlots[equipSlot].cy;
                        DrawHeldPicture(x, y, usingItem.GetInventoryTex());
                    }
                    break;
                case EInventoryArea.CarryWeight:
                    DrawCursorAt(CarryWeightCursorRect(UiScale.Width - invPosition));
                    break;
                case EInventoryArea.HeldWeight:
                    DrawCursorAt(HeldWeightCursorRect(UiScale.Width - invPosition));
                    break;
                case EInventoryArea.Stuff:
                    if (index != -1)
                    {
                        float x = UiScale.Width - invPosition + ix + dx * (index % 4);
                        float y = iy + dy * ((index - viewIndex) / 4);
                        DrawArt(x, y, cursor);

                        if (usingItem != null && mouseCursorCarriedPortable == null)
                        {
                            DrawHeldPicture(x, y, usingItem.GetInventoryTex());
                        }
                    }
                    break;
                }
            }
            
            // quantities

            // draw quantity on top of the cursor
            for (int i = firstIndex; i < Mathf.Min(itemsToDisplay.Count, firstIndex + 16); ++i)
            {
                UUObject invItem = itemsToDisplay[i];
                if (invItem != null && invItem.quantity > 1)
                {
                    int p = i - firstIndex;
                    float cx = UiScale.Width - invPosition + ix + dx * (p % 4);
                    float cy = iy + dy * (p / 4);

                    descriptionStyle.alignment = TextAnchor.UpperRight;
                    GUI.Label(UiScale.R(cx + 20, cy, 30, 10), invItem.quantity.ToString(), UiScale.Style(descriptionStyle));
                    descriptionStyle.alignment = TextAnchor.UpperLeft;
                }
            }

            bool mouseInventoryUi = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                && Mouse.current != null
                && (Conversations.runningConversation != null || currentArea != EInventoryArea.Trading);

            UUObject hoverDesc = null;
            bool hoverPaperdoll = false;
            int hoverPaperdollSlot = -1;
            // A hand under the pointer, whether or not it holds anything: the ratings under it are
            // there either way, and an empty hand still fights with the fist.
            int hoverHandSlot = -1;
            bool hoverCarryWeight = false;
            bool hoverHeldWeight = false;

            Vector2 guiMouseDesc = Mouse.current != null
                ? UiScale.ToRef(GuiInput.ScreenToGuiMouse(Mouse.current.position.ReadValue()))
                : Vector2.zero;
            float panelLeftDesc = UiScale.Width - invPosition;
            int tradeHoverDescSlot = -1;
            bool hoverTradeTray = Conversations.runningConversation != null
                && TryGetTradeSlotUnderMouse(guiMouseDesc, out tradeHoverDescSlot)
                && tradeHoverDescSlot >= 0
                && tradeSlots[tradeHoverDescSlot] != null;

            // Match Update() hybrid panel input: pointer can be over the paperdoll while LastActiveDevice is still Gamepad; hover must still resolve so RMB hints match actions.
            bool inventoryPointerHover = Mouse.current != null
                && (Conversations.runningConversation != null || currentArea != EInventoryArea.Trading)
                && (hoverTradeTray || IsGuiMouseOverInventoryPanel(guiMouseDesc, invPosition));

            if (inventoryPointerHover)
            {
                if (!hoverTradeTray)
                {
                    if (TryGetPaperdollSlotUnderMouse(guiMouseDesc, panelLeftDesc, out int pdSlot, out _))
                    {
                        if (pdSlot == (int)EInvSlot.LeftHand || pdSlot == (int)EInvSlot.RightHand)
                        {
                            hoverHandSlot = pdSlot;
                        }

                        if (pdSlot >= 0 && pdSlot < invSlotContents.Length && invSlotContents[pdSlot] != null)
                        {
                            hoverDesc = invSlotContents[pdSlot];
                            hoverPaperdoll = true;
                            hoverPaperdollSlot = pdSlot;
                        }
                    }
                    else if (CarryWeightRect(panelLeftDesc).Contains(guiMouseDesc))
                    {
                        hoverCarryWeight = true;
                    }
                    else if (HeldWeightRect(panelLeftDesc).Contains(guiMouseDesc))
                    {
                        hoverHeldWeight = true;
                    }
                    else if (TryGetStuffGridCellListIndex(guiMouseDesc, panelLeftDesc, out int cellIdx)
                             && cellIdx >= 0 && cellIdx < itemsToDisplay.Count)
                    {
                        hoverDesc = itemsToDisplay[cellIdx];
                    }
                }
                else
                {
                    hoverDesc = tradeSlots[tradeHoverDescSlot];
                }

                if (hoverDesc != null)
                {
                    if (hoverPaperdoll)
                    {
                        descriptionStyle.alignment = TextAnchor.LowerLeft;
                        Utils.DropShadowText(hoverDesc.GetLookName(), UiScale.Width - invPosition + ix, PanelTop - 20, 240, 40,
                            descriptionStyle);
                        descriptionStyle.alignment = TextAnchor.UpperLeft;
                    }
                    else if (hoverTradeTray)
                    {
                        Utils.DropShadowText(TradeSlotName(tradeHoverDescSlot),
                            ((tradeHoverDescSlot & 3) >= 2 ? x2 : x1) - 22, y1 + 121, 240, 40, descriptionStyle);
                    }
                    else
                    {
                        Utils.DropShadowText(hoverDesc.GetLookName(), UiScale.Width - invPosition + ix, iy + 250, 240,
                            20, descriptionStyle);
                    }
                }

                if (hoverHandSlot >= 0)
                {
                    DrawHandLegend(hoverHandSlot, invPosition);
                }

                // Nothing else on the panel says what this number is.
                if (hoverCarryWeight)
                {
                    DrawCarryWeightLegend(invPosition);
                }
                else if (hoverHeldWeight)
                {
                    DrawHeldWeightLegend(invPosition);
                }
            }

            switch (currentArea)
            {
            case EInventoryArea.Stuff:
                if (!mouseInventoryUi && index >= 0 && index < itemsToDisplay.Count)
                {
                    Utils.DropShadowText(itemsToDisplay[index].GetLookName(), UiScale.Width - invPosition + ix, iy + 250,
                        240, 20, descriptionStyle);
                }

                {
                    float x = UiScale.Width - invPosition + 20;
                    float y = PanelTop + 560 + PanelExtra;
                    if (holdTime > 1.8f && mouseInventoryUi && inventoryPointerHover && hoverDesc != null
                        && Conversations.runningConversation == null)
                    {
                        UUObject hintObj = hoverDesc;
                        UUObject carried = mouseCursorCarriedPortable;
                        float rowMouseLr = y;

                        string lookMoveStuff = null;
                        string useText = null;
                        bool showLmbHint = false;
                        bool showRmbHint = false;

                        if (carried != null && hoverPaperdoll)
                        {
                            if (TryGetMousePrimaryHint(carried, hintObj, hoverPaperdollSlot, true, out lookMoveStuff))
                            {
                                showLmbHint = true;
                            }
                        }
                        else if (carried != null && !hoverPaperdoll)
                        {
                            if (TryGetIncenseBurnPair(carried, hintObj, out _) && CanCraftInInventory())
                            {
                                lookMoveStuff = "Burn";
                                showLmbHint = true;
                            }
                            else if (hintObj.getClass == UUObject.EClass.Containers)
                            {
                                if (IsRuneBagDirectStowTarget(hintObj, carried)
                                    && ValidatePutUsingItemInContainer(hintObj, carried, playFeedback: false))
                                {
                                    lookMoveStuff = "Stow";
                                }
                                else
                                {
                                    lookMoveStuff = "Open";
                                    if (CanMouseStoreCarriedInContainer(hintObj, carried))
                                    {
                                        useText = "Store";
                                    }
                                }

                                showLmbHint = true;
                                showRmbHint = !string.IsNullOrEmpty(useText);
                            }
                            else
                            {
                                lookMoveStuff = $"{hintObj.GetLookText()}/Move";
                                showLmbHint = true;
                                showRmbHint = hintObj.SupportsStuffGridMouseSecondaryUse
                                    && TryGetStuffSecondaryUseHint(hintObj, false, out useText);
                            }
                        }
                        else
                        {
                            if (TryGetMousePrimaryHint(null, hintObj, hoverPaperdollSlot, hoverPaperdoll,
                                    out lookMoveStuff))
                            {
                                showLmbHint = true;
                            }

                            if (hoverPaperdoll)
                            {
                                useText = "Unequip";
                                showRmbHint = true;
                            }
                            else if (hintObj.SupportsStuffGridMouseSecondaryUse
                                     && TryGetStuffSecondaryUseHint(hintObj, false, out useText))
                            {
                                showRmbHint = true;
                            }
                        }

                        if (showLmbHint)
                        {
                            if (inventoryMouseLeftHint != null)
                            {
                                DrawTex(x, rowMouseLr, 24f, 24f, inventoryMouseLeftHint);
                            }

                            GUI.Label(UiScale.R(x + 28f, rowMouseLr, 98f, 20f), lookMoveStuff, UiScale.Style(descriptionStyle));
                        }

                        if (showRmbHint && !string.IsNullOrEmpty(useText))
                        {
                            float useCol = x + 120f;
                            if (inventoryMouseRightHint != null)
                            {
                                DrawTex(useCol, rowMouseLr, 24f, 24f, inventoryMouseRightHint);
                            }

                            GUI.Label(UiScale.R(useCol + 28f, rowMouseLr, 140f, 20f), useText, UiScale.Style(descriptionStyle));
                        }
                    }
                    else if (holdTime > 1.8f && !mouseInventoryUi)
                    {
                        if (GetCurrentItem() != null)
                        {
                            UUObject currentItem = GetCurrentItem();
                            bool hideLightSourceHintDuringTrade = Conversations.runningConversation != null
                                && currentItem is LightSource;
                            // a bag opens while the spell waits (fix 463)
                            bool names = PadSpellTakesAnItem() && currentItem.getClass != UUObject.EClass.Containers;
                            string lookText = names ? "Identify" : currentItem.GetLookText();
                            if (!string.IsNullOrEmpty(lookText) && !hideLightSourceHintDuringTrade)
                            {
                                // A held picks the item up, to carry it onto another or onto the figure: say so, as the
                                // mouse's hint says Move (the user's request of 17 November 2026)
                                if (!names && usingItem == null)
                                {
                                    lookText += "/Pick up";
                                }
                                PadGlyphs.DrawBound(UiScale.R(x + 80, y + 48, 24, 24), GameActions.PadInventory.Select);
                                GUI.Label(UiScale.R(x + 110, y + 48, 160, 20), lookText, UiScale.Style(descriptionStyle));
                            }
                            if (Conversations.runningConversation == null)
                            {
                                PadGlyphs.DrawBound(UiScale.R(x + 40, y + 24, 24, 24), GameActions.PadInventory.Throw);
                                DrawXButtonChargeRingOverlay(new Rect(x + 40, y + 24, 24, 24));
                                UUObject throwHintItem = GetCurrentItem();
                                if (throwHintItem.IsRepairable() && UUObject.FindAnvil())
                                {
                                    GUI.Label(UiScale.R(x + 70, y + 24, 100, 20), "Repair", UiScale.Style(descriptionStyle));
                                }
                                else
                                {
                                    string chargeVerb = throwHintItem.GetGamepadChargeThrowVerbOrNull();
                                    if (!string.IsNullOrEmpty(chargeVerb))
                                    {
                                        GUI.Label(UiScale.R(x + 70, y + 24, 100, 20), chargeVerb, UiScale.Style(descriptionStyle));
                                    }
                                    else
                                    {
                                        GUI.Label(UiScale.R(x + 70, y + 24, 100, 20), "Throw", UiScale.Style(descriptionStyle));
                                    }
                                }
                            }
                            if (TryGetStuffSecondaryUseHint(GetCurrentItem(), hoverPaperdoll: false, out string useText))
                            {
                                PadGlyphs.DrawBound(UiScale.R(x + 80, y, 24, 24), GameActions.PadInventory.SecondaryUse);
                                if (Conversations.runningConversation == null)
                                {
                                    DrawYButtonUseChargeRingOverlay(new Rect(x + 80, y, 24, 24));
                                }
                                GUI.Label(UiScale.R(x + 110, y, 100, 20), useText, UiScale.Style(descriptionStyle));
                            }
                        }
                        // with a spell readied on the pad the cancel button puts it away, and only that (mod 800)
                        // Back is Cancel only at the pack's top and outside a barter, where a readied spell waits (fix 473)
                        if (Magic.sMagic != null && Magic.sMagic.HasPadPrimedSpellAwaitingAim && stack.Count == 0
                            && Conversations.runningConversation == null)
                        {
                            PadGlyphs.DrawBound(UiScale.R(x + 120, y + 24, 24, 24), GameActions.PadInventory.Back);
                            GUI.Label(UiScale.R(x + 150, y + 24, 100, 20), "Cancel", UiScale.Style(descriptionStyle));
                        }
                        else if (stack.Count > 0)
                        {
                            PadGlyphs.DrawBound(UiScale.R(x + 120, y + 24, 24, 24), GameActions.PadInventory.Back);
                            GUI.Label(UiScale.R(x + 150, y + 24, 100, 20), "Close", UiScale.Style(descriptionStyle));
                        }
                    }
                }
                break;
            case EInventoryArea.Paperdoll:
                // the pad's hand legend, empty hand included, as the pointer's
                if (!mouseInventoryUi
                    && (equipSlot == (int)EInvSlot.LeftHand || equipSlot == (int)EInvSlot.RightHand))
                {
                    DrawHandLegend(equipSlot, invPosition);
                }

                // name the item
                if (!mouseInventoryUi && invSlotContents[equipSlot] != null)
                {
                    descriptionStyle.alignment = TextAnchor.LowerLeft;
                    Utils.DropShadowText(invSlotContents[equipSlot].GetLookName(), UiScale.Width - invPosition + ix, PanelTop - 20,
                        240, 40, descriptionStyle);
                    descriptionStyle.alignment = TextAnchor.UpperLeft;
                    if (holdTime > 1.8f)
                    {
                        float x = UiScale.Width - invPosition + 20;
                        float y = PanelTop + 560 + PanelExtra;
                        UUObject pdObj = invSlotContents[equipSlot];
                        if (PadSpellTakesAnItem())
                        {
                            PadGlyphs.DrawBound(UiScale.R(x + 80, y + 48, 24, 24), GameActions.PadInventory.Select);
                            GUI.Label(UiScale.R(x + 110, y + 48, 100, 20), "Identify", UiScale.Style(descriptionStyle));
                        }
                        else if (pdObj is LightSource && Conversations.runningConversation == null)
                        {
                            string lookText = pdObj.GetLookText();
                            if (!string.IsNullOrEmpty(lookText))
                            {
                                PadGlyphs.DrawBound(UiScale.R(x + 80, y + 48, 24, 24), GameActions.PadInventory.Select);
                                GUI.Label(UiScale.R(x + 110, y + 48, 100, 20), lookText, UiScale.Style(descriptionStyle));
                            }
                        }

                        PadGlyphs.DrawBound(UiScale.R(x + 80, y, 24, 24), GameActions.PadInventory.SecondaryUse);
                        GUI.Label(UiScale.R(x + 110, y, 100, 20), "Unequip", UiScale.Style(descriptionStyle));
                        // Back puts a readied spell away here too (fix 473)
                        if (Magic.sMagic != null && Magic.sMagic.HasPadPrimedSpellAwaitingAim && Conversations.runningConversation == null)
                        {
                            PadGlyphs.DrawBound(UiScale.R(x + 80, y + 24, 24, 24), GameActions.PadInventory.Back);
                            GUI.Label(UiScale.R(x + 110, y + 24, 100, 20), "Cancel", UiScale.Style(descriptionStyle));
                        }
                    }
                }
                if (mouseInventoryUi && inventoryPointerHover && hoverPaperdoll && hoverDesc != null && holdTime > 1.8f
                    && Conversations.runningConversation == null)
                {
                    float px = UiScale.Width - invPosition + 20;
                    float py = PanelTop + 560 + PanelExtra;
                    UUObject carried = mouseCursorCarriedPortable;
                    string lookMovePaper = null;
                    bool showLmbHint = false;
                    bool showRmbHint = false;
                    string useHint = null;

                    if (carried != null)
                    {
                        if (TryGetMousePrimaryHint(carried, hoverDesc, hoverPaperdollSlot, true, out lookMovePaper))
                        {
                            showLmbHint = true;
                        }
                    }
                    else
                    {
                        if (TryGetMousePrimaryHint(null, hoverDesc, hoverPaperdollSlot, true, out lookMovePaper))
                        {
                            showLmbHint = true;
                        }

                        useHint = "Unequip";
                        showRmbHint = true;
                    }

                    if (showLmbHint)
                    {
                        if (inventoryMouseLeftHint != null)
                        {
                            DrawTex(px, py, 24f, 24f, inventoryMouseLeftHint);
                        }

                        GUI.Label(UiScale.R(px + 28f, py, 98f, 20f), lookMovePaper, UiScale.Style(descriptionStyle));
                    }

                    if (showRmbHint)
                    {
                        float useCol = px + 120f;
                        if (inventoryMouseRightHint != null)
                        {
                            DrawTex(useCol, py, 24f, 24f, inventoryMouseRightHint);
                        }

                        GUI.Label(UiScale.R(useCol + 28f, py, 140f, 20f), useHint, UiScale.Style(descriptionStyle));
                    }
                }
                break;
            
            case EInventoryArea.CarryWeight:
                if (!mouseInventoryUi)
                {
                    DrawCarryWeightLegend(invPosition);
                }
                break;

            case EInventoryArea.HeldWeight:
                if (!mouseInventoryUi)
                {
                    DrawHeldWeightLegend(invPosition);
                }
                break;

            case EInventoryArea.Trading:
                // name the highlighted item
                if (tradeSlots[tradeSlot] != null)
                {
                    Utils.DropShadowText(TradeSlotName(tradeSlot), ((tradeSlot & 3) >= 2 ? x2 : x1) - 22, y1 + 121, 240, 40, descriptionStyle);
                }
                break;
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                && Mouse.current != null
                && !IsInventoryModalUiBlocking(PlayerObject.Player)
                && !MapScreen.IsMapScreenVisible()
                && (Conversations.runningConversation != null || currentArea != EInventoryArea.Trading))
            {
                bool carryingPortableMouseDown = mouseCursorCarriedPortable != null;
                if (carryingPortableMouseDown && floatingPlaceMouseDownHandledFrame == Time.frameCount)
                {
                    Event.current.Use();
                }
                else
                {
                    Vector2 guiMouse = UiScale.ToRef(Event.current.mousePosition);
                    bool handledClick = TryHandleInventoryScrollClick(guiMouse, invPosition, itemsToDisplay.Count)
                        || TryHandleOpenContainerCloseClick(guiMouse, invPosition);
                    if (!handledClick && TryHandleFloatingUsingItemClick(guiMouse, invPosition))
                    {
                        suppressStuffMousePrimaryOnNextLeftRelease = true;
                        suppressInventoryMouseArmAfterFloatingPlace = true;
                        handledClick = true;
                    }

                    if (handledClick)
                    {
                        Event.current.Use();
                        if (carryingPortableMouseDown)
                        {
                            floatingPlaceMouseDownHandledFrame = Time.frameCount;
                        }
                    }
                }
            }

            if (Event.current.type == EventType.ScrollWheel
                && currentArea == EInventoryArea.Stuff
                && !IsInventoryModalUiBlocking(PlayerObject.Player)
                && !MapScreen.IsMapScreenVisible())
            {
                float panelLeft = UiScale.Width - invPosition;
                Rect stuffGridRect = GetStuffGridHitRect(panelLeft);
                if (stuffGridRect.Contains(UiScale.ToRef(Event.current.mousePosition)))
                {
                    // An IMGUI wheel event has a positive delta.y when the wheel turns down, the
                    // opposite of the Input System's Mouse.scroll.
                    float scrollY = Event.current.delta.y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        int rowDelta = scrollY > 0f ? 1 : -1;
                        if (TryApplyStuffViewScroll(rowDelta, itemsToDisplay.Count))
                        {
                            Event.current.Use();
                        }
                    }
                }
            }
        }

#if false
       for (int i = 0; i < 64; ++i)
       {
           Texture2D tex = DataLoader.sDataLoader.armor_fTex[i];
           int x = 80 * (i % 15);
           int y = 200 * (i / 15);
           GUI.DrawTexture(new Rect(x, y, 3*tex.width, 3*tex.height), tex);
       }
#endif
    }
    
    public int y1 = 56;
    public int ddx = 63;
    public int ddy = 65;
    public int xo1 = -12;
    public int xo2 = 52;
    public int yo1 = 23;
}
