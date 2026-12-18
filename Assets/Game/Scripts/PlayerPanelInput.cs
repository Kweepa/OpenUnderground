using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Keyboard Q/E/R magic/inventory/stats; gamepad shoulders; map on Tab.
/// Runs before Inventory/Magic (execution order).
/// </summary>
[DefaultExecutionOrder(-200)]
public class PlayerPanelInput : MonoBehaviour
{
    private const float WalkDismissDuration = 3f;
    private float continuousWalkDismissTime;

    private const float SleepHoldSeconds = 0.85f;
    private float sleepHoldTime;
    private bool sleepDoneThisHold;

    private static PlayerPanelInput sInstance;

    private void Awake()
    {
        sInstance = this;
    }

    private void OnDestroy()
    {
        if (sInstance == this)
        {
            sInstance = null;
        }
    }

    public static void ResetWalkDismissTimer()
    {
        if (sInstance != null)
        {
            sInstance.continuousWalkDismissTime = 0f;
        }
    }

    private void Update()
    {
        if (PlayerObject.Player == null || PlayerData.sData == null)
        {
            return;
        }
        if (LevelLoader.sLevelLoader == null || LevelLoader.sLevelLoader.loadedLevel == 0)
        {
            return;
        }
        if (PlayerData.sData.dead)
        {
            return;
        }

        // the game menu, and the small-window warning, which reads A, B and Start itself (fix 460); and the sleep,
        // which in the original takes no input from "You make camp" to the waking (UW.EXE 0x81f8f, player_sleep, SKILLS.C)
        if ((PlayerObject.Player.controlsDisabled & (EControlMask.SaveLoad | EControlMask.Warning | EControlMask.Resting)) != 0)
        {
            continuousWalkDismissTime = 0f;
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        // before the returns for the map and the panels: the key works over every one of them
        UpdatePixelArtKey();

        if ((PlayerObject.Player.controlsDisabled & EControlMask.Keyboard) != 0)
        {
            continuousWalkDismissTime = 0f;
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        if (MapScreen.IsMapScreenVisible())
        {
            continuousWalkDismissTime = 0f;
            if (GameInput.EscapePressedThisFrame())
            {
                // MapScreen handles close via select/B; Esc closes map — trigger same path
                MapScreen.RequestCloseFromKeyboard();
            }

            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        // Esc closes the repair dialog or the flute, which read it after this script (it runs first): it must not also
        // close the inventory behind them, as it did. The how-many box consumes its Esc itself.
        bool escapeForADialog = (PlayerObject.Player.controlsDisabled & (EControlMask.RepairDialog | EControlMask.Flute)) != 0;

        // Esc puts a spell waiting for its target away first; the next one closes the panels.
        if (!escapeForADialog && GameInput.EscapePressedThisFrame() && Magic.sMagic != null && Magic.sMagic.TryCancelMousePrimedSpell())
        {
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        if (!escapeForADialog && GameInput.EscapePressedThisFrame() && DismissActivePlayerPanels())
        {
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        if (GameInput.EscapePressedThisFrame()
            && (KeyboardGUI.sKeyboard == null || !KeyboardGUI.sKeyboard.IsVisible())
            && !IsModalInventoryUiBlocking())
        {
            SaveLoadGUI sl = SaveLoadGUI.InstanceOrFind();
            if (sl != null && sl.TryOpenFromGame())
            {
                GameplayCursorPolicy.Apply(PlayerObject.Player);
                return;
            }
        }

        if ((Gamepad.current?.startButton.wasPressedThisFrame ?? false)
            && (KeyboardGUI.sKeyboard == null || !KeyboardGUI.sKeyboard.IsVisible())
            && !IsModalInventoryUiBlocking())
        {
            if (AnyPlayerPanelVisible())
            {
                DismissActivePlayerPanels();
            }

            SaveLoadGUI sl = SaveLoadGUI.InstanceOrFind();
            if (sl != null && sl.TryOpenFromGame())
            {
                GameplayCursorPolicy.Apply(PlayerObject.Player);
                return;
            }
        }

        if (TryCloseActivePanelFromOutsideClick())
        {
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        // with a spell readied on the pad the trigger casts it, and the pack stays open (mod 800)
        if (GameActions.PadWorld.Attack.WasPressedThisFrame()
            && !IsModalInventoryUiBlocking()
            && !(Magic.sMagic != null && Magic.sMagic.HasPadPrimedSpellAwaitingAim)
            && DismissActivePlayerPanels())
        {
            GameplayCursorPolicy.Apply(PlayerObject.Player);
            return;
        }

        if (GameActions.PadWorld.MagicPanel.WasPressedThisFrame())
        {
            ToggleMagic();
        }
        if (GameActions.PadWorld.Inventory.WasPressedThisFrame())
        {
            ToggleInventory();
        }

        if (GameInput.KeyPressedThisFrame(GameActions.KeysWorld.MagicPanel))
        {
            ToggleMagic();
        }
        if (GameInput.KeyPressedThisFrame(GameActions.KeysWorld.Inventory))
        {
            ToggleInventory();
        }
        if (GameInput.KeyPressedThisFrame(GameActions.KeysWorld.Stats))
        {
            ToggleStatsPanel();
        }
        if (GameInput.KeyPressedThisFrame(GameActions.KeysWorld.CharacterPanel))
        {
            CycleCharacterPanel();
        }

        UpdateSleepInput();
        UpdateTrackInput();

        TryDismissPanelsFromContinuousWalk();

        GameplayCursorPolicy.Apply(PlayerObject.Player);
    }

    /// <summary>
    /// The sleep input: F10 at once, with a panel open as well as closed, and the gamepad's d-pad held
    /// left for <see cref="SleepHoldSeconds"/>, only while nothing else has the controls - the panels
    /// read the d-pad for their cursors. Once per hold, as the quicksave.
    /// </summary>
    private void UpdateSleepInput()
    {
        const EControlMask sleepKeyFree = EControlMask.Magic | EControlMask.Inventory;
        if ((PlayerObject.Player.controlsDisabled & ~sleepKeyFree) == 0 && PlayerInput.SleepKeyPressed())
        {
            Sleeping.TryFromKey();
        }

        // the stats' cursor has the d-pad while the panel is kept open (mod 1930)
        if (!PlayerObject.Player.controlsActive || !PlayerInput.SleepButtonHeld() || StatsPanel.ClaimsPadButton(GameActions.PadWorld.Sleep))
        {
            sleepHoldTime = 0.0f;
            sleepDoneThisHold = false;
            return;
        }

        if (sleepDoneThisHold)
        {
            return;
        }

        sleepHoldTime += Time.unscaledDeltaTime;
        if (sleepHoldTime >= SleepHoldSeconds)
        {
            sleepDoneThisHold = true;
            Sleeping.TryFromKey();
        }
    }

    /// <summary>
    /// The Track input: the key (F9) with a panel open as well as closed, as the sleep's, and the
    /// pad's button (d-pad right) only while nothing else has the controls - the panels read the
    /// d-pad for their cursors.
    /// </summary>
    private static void UpdateTrackInput()
    {
        const EControlMask trackKeyFree = EControlMask.Magic | EControlMask.Inventory;
        bool key = (PlayerObject.Player.controlsDisabled & ~trackKeyFree) == 0 && PlayerInput.TrackKeyPressed();
        bool button = PlayerObject.Player.controlsActive && PlayerInput.TrackButtonPressed()
            && !StatsPanel.ClaimsPadButton(GameActions.PadWorld.Track);
        if (key || button)
        {
            PlayerObject.Player.UseTrack();
        }
    }

    /// <summary>
    /// The key of the setting Pixel art (F2): the next of Smooth, Medium, Sharp, set as the menu sets it and said in
    /// the message scroll. Not while the on-screen keyboard is up, where a key is typing.
    /// </summary>
    private static void UpdatePixelArtKey()
    {
        if (!GameActions.KeysWorld.PixelArt.WasPressedThisFrame()
            || (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible()))
        {
            return;
        }

        GameOption pixelArt = System.Array.Find(GameOptions.All, o => o.Key == UiScale.PixelArtKey);
        if (pixelArt != null)
        {
            GameOptions.Step(pixelArt, 1);
            Messages.Add("Pixel art: " + UiScale.PixelArtNames[(int)UiScale.PixelArt]);
        }
    }

    private static void ToggleMagic()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        if (PlayerPanelState.ActivePanel == EPlayerPanel.Magic)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.None);
        }
        else if (Magic.HasRuneBag())
        {
            StatsPanel.sStatsPanel?.Hide();
            PlayerPanelState.SetPanel(EPlayerPanel.Magic);
        }
    }

    private static void ToggleInventory()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        if (PlayerPanelState.ActivePanel == EPlayerPanel.Inventory)
        {
            Inventory.HidePanel();
        }
        else
        {
            StatsPanel.sStatsPanel?.Hide();
            PlayerPanelState.SetPanel(EPlayerPanel.Inventory);
        }
    }

    /// <summary>
    /// Inventory and stats, the original's F7, which turns its character panel over (mod 1080, the user's of 4
    /// November 2026): with neither open the inventory, with the inventory the stats, with the stats closed.
    /// </summary>
    private static void CycleCharacterPanel()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        StatsPanel stats = StatsPanel.sStatsPanel;
        if (stats != null && (PlayerPanelState.ActivePanel == EPlayerPanel.Inventory || stats.IsPinnedOpen()))
        {
            // opening the stats puts the inventory away (StatsPanel.TogglePinnedOpen())
            stats.TogglePinnedOpen();
        }
        else
        {
            ToggleInventory();
        }
    }

    /// <summary>
    /// The magic panel from the inventory: a right click on the rune bag (mod 1080, the user's of 4 November 2026), the
    /// way to it when its key is taken away, as with the Classic keys.
    /// </summary>
    public static void OpenMagicPanel()
    {
        if (!PlayerPanelState.ArePanelsAvailable || PlayerPanelState.ActivePanel == EPlayerPanel.Magic || !Magic.HasRuneBag())
        {
            return;
        }

        StatsPanel.sStatsPanel?.Hide();
        PlayerPanelState.SetPanel(EPlayerPanel.Magic);
    }

    /// <summary>The inventory, for a spell that wants an item of the pack (Name Enchantment, Magic.OpenPackForNaming()).</summary>
    public static void OpenInventoryPanel()
    {
        if (!PlayerPanelState.ArePanelsAvailable || PlayerPanelState.ActivePanel == EPlayerPanel.Inventory)
        {
            return;
        }

        StatsPanel.sStatsPanel?.Hide();
        PlayerPanelState.SetPanel(EPlayerPanel.Inventory, fromUserToggle: false);
    }

    private static void ToggleStatsPanel()
    {
        if (!PlayerPanelState.ArePanelsAvailable)
        {
            return;
        }

        StatsPanel.sStatsPanel?.TogglePinnedOpen();
    }

    /// <summary>Mouse: right-click outside the magic/inventory/stats panel closes it (same as Esc); left does not dismiss. Gamepad: left- or right-click outside still closes.</summary>
    private static bool TryCloseActivePanelFromOutsideClick()
    {
        bool statsVisible = PlayerPanelState.ArePanelsAvailable
            && StatsPanel.sStatsPanel != null
            && StatsPanel.sStatsPanel.ShouldDismissWithEscape();
        if (!PlayerPanelState.IsEffectivelyExploringMagic
            && !PlayerPanelState.IsEffectivelyExploringInventory
            && !statsVisible)
        {
            return false;
        }
        if (IsModalInventoryUiBlocking())
        {
            return false;
        }
        if (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
        {
            return false;
        }
        if (MapScreen.IsMapScreenVisible())
        {
            return false;
        }
        // A cutscene or the flute over the panel owns the clicks: the right button held to hurry the anvil's
        // cutscene used to close the inventory behind it.
        if ((PlayerObject.Player.controlsDisabled & (EControlMask.Cutscene | EControlMask.Flute)) != 0)
        {
            return false;
        }

        Mouse m = GameInput.CurrentMouse;
        bool outsideClick = false;
        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
        {
            outsideClick = m?.rightButton.wasPressedThisFrame ?? false;
        }
        if (!outsideClick)
        {
            return false;
        }
        // With a spell waiting for its target the right click only puts the spell away (Magic).
        if (Magic.sMagic != null && Magic.sMagic.HasMousePrimedSpellAwaitingAim)
        {
            return false;
        }

        Vector2 gui = GuiInput.ScreenToGuiMouse(m.position.ReadValue());

        // A right click on the compass, a flask or a spell's icon asks what it tells (HudInfo).
        if (HudInfo.Contains(gui))
        {
            return false;
        }

        if (PlayerPanelState.IsEffectivelyExploringInventory && Inventory.sInv != null)
        {
            if (Conversations.runningConversation != null)
            {
                return false;
            }

            Rect r = Inventory.sInv.GetPanelGuiRectForOutsideClick();
            if (r.width <= 0f || r.height <= 0f)
            {
                return false;
            }
            if (r.Contains(gui))
            {
                return false;
            }
            Inventory.HidePanel();
            return true;
        }

        if (PlayerPanelState.IsEffectivelyExploringMagic && Magic.sMagic != null)
        {
            Rect r = Magic.sMagic.GetPanelGuiRectForOutsideClick();
            if (r.width <= 0f || r.height <= 0f)
            {
                return false;
            }
            if (r.Contains(gui) || Magic.sMagic.SpellListContains(gui))
            {
                return false;
            }
            Magic.HidePanel();
            return true;
        }

        if (statsVisible && StatsPanel.sStatsPanel != null)
        {
            Rect sr = StatsPanel.sStatsPanel.GetPanelGuiRectForOutsideClick();
            if (sr.width > 0f && sr.height > 0f && !sr.Contains(gui))
            {
                StatsPanel.sStatsPanel.Hide();
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A screen over the panels that keeps them: the how-many box, the yes/no question, and the flute and a cutscene,
    /// under which Start closed the pack they keep open (fix 459).
    /// </summary>
    private static bool IsModalInventoryUiBlocking()
    {
        PlayerObject player = PlayerObject.Player;
        return player != null
            && (player.controlsDisabled
                & (EControlMask.HowMany | EControlMask.RepairDialog | EControlMask.Flute | EControlMask.Cutscene)) != 0;
    }

    private static bool AnyPlayerPanelVisible()
    {
        return PlayerPanelState.IsEffectivelyExploringInventory
            || PlayerPanelState.IsEffectivelyExploringMagic
            || (PlayerPanelState.ArePanelsAvailable
                && StatsPanel.sStatsPanel != null
                && StatsPanel.sStatsPanel.ShouldDismissWithEscape());
    }

    private void TryDismissPanelsFromContinuousWalk()
    {
        if (!AnyPlayerPanelVisible())
        {
            continuousWalkDismissTime = 0f;
            return;
        }
        if (IsModalInventoryUiBlocking())
        {
            continuousWalkDismissTime = 0f;
            return;
        }
        if (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
        {
            continuousWalkDismissTime = 0f;
            return;
        }
        if (PlayerPanelState.IsEffectivelyExploringInventory && Conversations.runningConversation != null)
        {
            continuousWalkDismissTime = 0f;
            return;
        }

        PlayerObject player = PlayerObject.Player;
        if (player == null || !player.IsPanelWalkDismissMovement(out _))
        {
            continuousWalkDismissTime = 0f;
            return;
        }

        continuousWalkDismissTime += Time.deltaTime;
        if (continuousWalkDismissTime >= WalkDismissDuration)
        {
            continuousWalkDismissTime = 0f;
            DismissActivePlayerPanels();
        }
    }

    /// <summary>Close magic/inventory/stats (same paths as Esc). Returns true if anything was dismissed.</summary>
    private static bool DismissActivePlayerPanels()
    {
        if (!AnyPlayerPanelVisible())
        {
            return false;
        }

        if (PlayerPanelState.ActivePanel == EPlayerPanel.Inventory)
        {
            Inventory.HidePanel(fromUserToggle: false);
        }
        else if (PlayerPanelState.ActivePanel == EPlayerPanel.Magic)
        {
            Magic.HidePanel();
        }
        else if (PlayerPanelState.ActivePanel != EPlayerPanel.None)
        {
            PlayerPanelState.SetPanel(EPlayerPanel.None, fromUserToggle: false);
        }

        if (StatsPanel.sStatsPanel != null && StatsPanel.sStatsPanel.ShouldDismissWithEscape())
        {
            StatsPanel.sStatsPanel.Hide();
        }

        return true;
    }
}
