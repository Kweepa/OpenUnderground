using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The game's input actions: every key and button the game reads during play, by name, so that they can be
/// rebound. One action map per context and per device - the pad and the keyboard each have their own, because
/// the code reads the two apart and a player rebinds one device at a time.
/// </summary>
/// <remarks>
/// Built in code at start-up rather than in an .inputactions asset: the same objects either way, and here every
/// change is a readable diff. <see cref="InputActionAsset.ToJson"/> writes the asset out if one is ever wanted.
///
/// What is not here, on purpose: the mouse (its buttons, wheel and pointer point at things, they are not bindings),
/// Esc and Start, which must always reach the menus, the menus themselves, and text entry - the on-screen keyboard,
/// typing runes, the flute's notes, conversation replies - which reads characters and stays on IMGUI events.
///
/// Every map is enabled all the time and the contexts are still decided where each action is read, by the control
/// masks and <see cref="GameInput.LastActiveDevice"/>, exactly as before the actions existed. The bindings written
/// here are the defaults; <see cref="GameBindings"/> rebuilds them from the player's own (mod 320), and silences the
/// keyboard's maps while the keyboard is writing.
/// </remarks>
public static class GameActions
{
    public static readonly InputActionAsset Asset = CreateAsset();

    public static readonly PadWorldActions PadWorld = new PadWorldActions(Asset.AddActionMap("Pad.World"));
    public static readonly KeysWorldActions KeysWorld = new KeysWorldActions(Asset.AddActionMap("Keys.World"));
    public static readonly PadInventoryActions PadInventory = new PadInventoryActions(Asset.AddActionMap("Pad.Inventory"));
    public static readonly PadMagicActions PadMagic = new PadMagicActions(Asset.AddActionMap("Pad.Magic"));
    /// <summary>The cursor over the stats panel's entries, which brings in the scroll that tells what each means.</summary>
    public static readonly CursorActions PadStats = new CursorActions(Asset.AddActionMap("Pad.Stats"));
    public static readonly PadMapActions PadMap = new PadMapActions(Asset.AddActionMap("Pad.Map"));
    public static readonly KeysMapActions KeysMap = new KeysMapActions(Asset.AddActionMap("Keys.Map"));

    static GameActions()
    {
        Asset.Enable();
    }

    private static InputActionAsset CreateAsset()
    {
        InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
        asset.name = "GameActions";
        return asset;
    }

    /// <summary>
    /// Called once a frame, before anything reads input (<see cref="InputDeviceRouter"/>): the player's own bindings,
    /// loaded the first time and following the character's weapon hand onto the triggers (<see cref="GameBindings"/>).
    /// </summary>
    public static void Refresh()
    {
        GameBindings.Refresh();
    }

    private static InputAction Button(InputActionMap map, string name, string binding)
    {
        return map.AddAction(name, InputActionType.Button, binding);
    }

    private static InputAction Stick(InputActionMap map, string name, string binding)
    {
        return map.AddAction(name, InputActionType.Value, binding, expectedControlLayout: "Vector2");
    }

    /// <summary>W, S, A and D, or the arrows, as one vector: each axis -1, 0 or 1, not normalised.</summary>
    private static InputAction KeyVector(InputActionMap map, string name, string up, string down, string left, string right)
    {
        InputAction action = map.AddAction(name, InputActionType.Value, expectedControlLayout: "Vector2");
        action.AddCompositeBinding("2DVector(mode=1)")
            .With("Up", up)
            .With("Down", down)
            .With("Left", left)
            .With("Right", right);
        return action;
    }

    /// <summary>Walking about: the pad.</summary>
    public sealed class PadWorldActions
    {
        public readonly InputAction Move;
        public readonly InputAction Look;
        public readonly InputAction Sprint;
        public readonly InputAction Jump;
        public readonly InputAction LookAt;
        public readonly InputAction Use;
        /// <summary>Cancels a weapon charge and drops the item in hand: one button, both at once.</summary>
        public readonly InputAction Cancel;
        public readonly InputAction Attack;
        /// <summary>A value, not a button: the stats panel pins on its own threshold of the trigger.</summary>
        public readonly InputAction Stats;
        public readonly InputAction MagicPanel;
        public readonly InputAction Inventory;
        public readonly InputAction Map;
        /// <summary>Held, not pressed: the map's notebook (MapScreen times the hold). On the Map's button, which it shares.</summary>
        public readonly InputAction Notebook;
        /// <summary>Held, not pressed: the caller times the hold.</summary>
        public readonly InputAction Quicksave;
        /// <summary>Held, not pressed: the caller times the hold.</summary>
        public readonly InputAction Sleep;
        public readonly InputAction Track;
        public readonly InputAction MessagesBack;
        public readonly InputAction MessagesForward;

        internal PadWorldActions(InputActionMap map)
        {
            Move = Stick(map, "Move", "<Gamepad>/leftStick");
            Look = Stick(map, "Look", "<Gamepad>/rightStick");
            Sprint = Button(map, "Sprint", "<Gamepad>/leftStickPress");
            Jump = Button(map, "Jump", "<Gamepad>/buttonSouth");
            LookAt = Button(map, "LookAt", "<Gamepad>/buttonWest");
            Use = Button(map, "Use", "<Gamepad>/buttonNorth");
            Cancel = Button(map, "Cancel", "<Gamepad>/buttonEast");

            // as for a right-handed character: GameBindings mirrors the triggers for a left-handed one
            Attack = Button(map, "Attack", "<Gamepad>/rightTrigger");
            Stats = map.AddAction("Stats", InputActionType.Value, "<Gamepad>/leftTrigger", expectedControlLayout: "Axis");

            MagicPanel = Button(map, "MagicPanel", "<Gamepad>/leftShoulder");
            Inventory = Button(map, "Inventory", "<Gamepad>/rightShoulder");
            Map = Button(map, "Map", "<Gamepad>/select");
            Notebook = Button(map, "Notebook", "<Gamepad>/select");
            Quicksave = Button(map, "Quicksave", "<Gamepad>/rightStickPress");
            Sleep = Button(map, "Sleep", "<Gamepad>/dpad/left");
            Track = Button(map, "Track", "<Gamepad>/dpad/right");
            MessagesBack = Button(map, "MessagesBack", "<Gamepad>/dpad/up");
            MessagesForward = Button(map, "MessagesForward", "<Gamepad>/dpad/down");
        }
    }

    /// <summary>Walking about: the keyboard. The mouse is read directly (see the remarks above).</summary>
    public sealed class KeysWorldActions
    {
        /// <summary>W, S, A, D.</summary>
        public readonly InputAction Move;
        /// <summary>The arrows, a second set of walking keys, with a panel open too: no panel's cursor moves on them.</summary>
        public readonly InputAction MoveAlternate;
        public readonly InputAction Sprint;
        public readonly InputAction WalkQuietly;
        /// <summary>Held with a panel open or a spell waiting for its target: the mouse turns the view.</summary>
        public readonly InputAction MouseLook;
        public readonly InputAction Jump;
        public readonly InputAction Use;
        public readonly InputAction CancelCharge;
        public readonly InputAction Cast;
        public readonly InputAction MagicPanel;
        public readonly InputAction Inventory;
        public readonly InputAction Stats;
        public readonly InputAction Map;
        /// <summary>The map opened on its notebook's page, the list of things to do (MapNotebook); there, the map closed.</summary>
        public readonly InputAction Notebook;
        public readonly InputAction Quicksave;
        public readonly InputAction Sleep;
        /// <summary>The Track skill, on the original's key (UW.EXE 0x7ebb6).</summary>
        public readonly InputAction Track;
        public readonly InputAction MessagesBack;
        public readonly InputAction MessagesForward;
        /// <summary>Opens the game menu on the control maps, the keyboard's or the pad's, whichever was used last.</summary>
        public readonly InputAction Controls;
        /// <summary>Steps the setting Pixel art round, Smooth, Medium, Sharp (UiScale.PixelArt).</summary>
        public readonly InputAction PixelArt;

        // The original's keys of its reference card that the remake had no action for, for the Classic keys of mod
        // 1080. Those with no key here start unbound: the player gives them one, or the Classic keys do.

        /// <summary>Held: turns at the original's 116 degrees a second (A and D there, UW.EXE 0x30d9a, 0x1d1bc).</summary>
        public readonly InputAction TurnLeft;
        public readonly InputAction TurnRight;
        /// <summary>Held: Move forward quietly, at the slow walk of the Walk quietly modifier, the original's S (UW.EXE 0x30d9a, throttle 50).</summary>
        public readonly InputAction WalkSlowly;
        /// <summary>A step of the view down, level, a step up: the original's 1, 2 and 3.</summary>
        public readonly InputAction LookDown;
        public readonly InputAction LookAhead;
        public readonly InputAction LookUp;
        /// <summary>Held, with Fly or Levitate: the climb or the descent at the flight's top speed (E and Q there).</summary>
        public readonly InputAction FlyUp;
        public readonly InputAction FlyDown;
        /// <summary>From standing, a jump forward; on the move, the ordinary jump (Shift-J there, command 6).</summary>
        public readonly InputAction LongJump;
        /// <summary>The inventory, then the stats, then closed: the original's F7, which turns the character panel over.</summary>
        public readonly InputAction CharacterPanel;
        /// <summary>Held: charges a blow of that stroke and strikes on release, the original's P, ; and . (WeaponBase.ChooseStroke()).</summary>
        public readonly InputAction Bash;
        public readonly InputAction Slash;
        public readonly InputAction Thrust;
        /// <summary>Held with the attack in a fight: the lower of the two strokes not the weapon's own, or the higher.</summary>
        public readonly InputAction AttackModifier1;
        public readonly InputAction AttackModifier2;

        internal KeysWorldActions(InputActionMap map)
        {
            Move = KeyVector(map, "Move", "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d");
            MoveAlternate = KeyVector(map, "MoveAlternate",
                "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow");
            Sprint = Button(map, "Sprint", "<Keyboard>/leftShift");
            WalkQuietly = Button(map, "WalkQuietly", "<Keyboard>/ctrl");
            MouseLook = Button(map, "MouseLook", "<Keyboard>/leftShift");
            Jump = Button(map, "Jump", "<Keyboard>/space");
            Use = Button(map, "Use", "<Keyboard>/f");
            CancelCharge = Button(map, "CancelCharge", "<Keyboard>/x");
            Cast = Button(map, "Cast", "<Keyboard>/c");
            MagicPanel = Button(map, "MagicPanel", "<Keyboard>/q");
            Inventory = Button(map, "Inventory", "<Keyboard>/e");
            Stats = Button(map, "Stats", "<Keyboard>/r");
            Map = Button(map, "Map", "<Keyboard>/tab");
            // N, free on the default keys and on the Classic ones (the reference card has no N)
            Notebook = Button(map, "Notebook", "<Keyboard>/n");
            Quicksave = Button(map, "Quicksave", "<Keyboard>/f5");
            Sleep = Button(map, "Sleep", "<Keyboard>/f10");
            Track = Button(map, "Track", "<Keyboard>/f9");
            MessagesBack = Button(map, "MessagesBack", "<Keyboard>/pageUp");
            MessagesForward = Button(map, "MessagesForward", "<Keyboard>/pageDown");
            Controls = Button(map, "Controls", "<Keyboard>/f1");
            // F2: the original's Talk icon, which the remake has not; free on the Classic keys too
            PixelArt = Button(map, "PixelArt", "<Keyboard>/f2");

            TurnLeft = Button(map, "TurnLeft", null);
            TurnRight = Button(map, "TurnRight", null);
            WalkSlowly = Button(map, "WalkSlowly", null);
            LookDown = Button(map, "LookDown", null);
            LookAhead = Button(map, "LookAhead", null);
            LookUp = Button(map, "LookUp", null);
            FlyUp = Button(map, "FlyUp", "<Keyboard>/t");
            FlyDown = Button(map, "FlyDown", "<Keyboard>/g");
            // the card's Shift-J moved onto the remake's jump key (the user's, 4 November 2026)
            LongJump = map.AddAction("LongJump", InputActionType.Button);
            LongJump.AddCompositeBinding("OneModifier(modifiersOrder=1)")
                .With("Modifier", "<Keyboard>/shift")
                .With("Binding", "<Keyboard>/space");
            CharacterPanel = Button(map, "CharacterPanel", "<Keyboard>/f7");
            // no key but on the Classic keys: the right click with Walk quietly or Sprint chooses the stroke instead
            Bash = Button(map, "Bash", null);
            Slash = Button(map, "Slash", null);
            Thrust = Button(map, "Thrust", null);
            // on the keys of Walk quietly and Sprint, which a fight leaves free
            AttackModifier1 = Button(map, "AttackModifier1", "<Keyboard>/ctrl");
            AttackModifier2 = Button(map, "AttackModifier2", "<Keyboard>/leftShift");
        }
    }

    /// <summary>
    /// A panel's cursor moved a cell at a time with the d-pad. The pad only: on the keyboard the panels are used
    /// with the mouse, and the arrows walk.
    /// </summary>
    public class CursorActions
    {
        public readonly InputAction Up;
        public readonly InputAction Down;
        public readonly InputAction Left;
        public readonly InputAction Right;

        internal CursorActions(InputActionMap map)
        {
            Up = Button(map, "Up", "<Gamepad>/dpad/up");
            Down = Button(map, "Down", "<Gamepad>/dpad/down");
            Left = Button(map, "Left", "<Gamepad>/dpad/left");
            Right = Button(map, "Right", "<Gamepad>/dpad/right");
        }
    }

    /// <summary>The inventory panel and the barter tray on the pad.</summary>
    public sealed class PadInventoryActions : CursorActions
    {
        /// <summary>Tapped, looks at the item or uses it; held, picks it up. The caller tells the two apart.</summary>
        public readonly InputAction Select;
        /// <summary>Equip, eat, unequip, offer in a trade; held on the pack, the caller times it.</summary>
        public readonly InputAction SecondaryUse;
        /// <summary>Held and released: throws the item, or repairs it at an anvil.</summary>
        public readonly InputAction Throw;
        public readonly InputAction Back;

        internal PadInventoryActions(InputActionMap map) : base(map)
        {
            Select = Button(map, "Select", "<Gamepad>/buttonSouth");
            SecondaryUse = Button(map, "SecondaryUse", "<Gamepad>/buttonNorth");
            Throw = Button(map, "Throw", "<Gamepad>/buttonWest");
            Back = Button(map, "Back", "<Gamepad>/buttonEast");
        }
    }

    /// <summary>The magic panel on the pad. The keyboard casts with Cast.</summary>
    public sealed class PadMagicActions : CursorActions
    {
        /// <summary>Lays the rune under the cursor, or dispels the active spell under it.</summary>
        public readonly InputAction Select;
        public readonly InputAction Clear;
        public readonly InputAction Cast;

        internal PadMagicActions(InputActionMap map) : base(map)
        {
            Select = Button(map, "Select", "<Gamepad>/buttonSouth");
            Clear = Button(map, "Clear", "<Gamepad>/buttonEast");
            Cast = Button(map, "Cast", "<Gamepad>/buttonWest");
        }
    }

    /// <summary>The map on the pad. Esc and the mouse work it from the keyboard side.</summary>
    public sealed class PadMapActions
    {
        /// <summary>
        /// The left stick's two axes apart, as the map has always read them: without the stick's dead zone, which
        /// the quill's own curve and its whole-pixel steps make up for.
        /// </summary>
        public readonly InputAction QuillX;
        public readonly InputAction QuillY;
        /// <summary>Places a note, edits the one under the quill, or presses the close button.</summary>
        public readonly InputAction Select;
        public readonly InputAction EraseNote;
        /// <summary>Moves the quill to the previous or next note of the page, in reading order.</summary>
        public readonly InputAction PreviousNote;
        public readonly InputAction NextNote;
        public readonly InputAction PreviousPage;
        public readonly InputAction NextPage;
        public readonly InputAction Close;
        /// <summary>Closes the map when released.</summary>
        public readonly InputAction Back;

        internal PadMapActions(InputActionMap map)
        {
            QuillX = map.AddAction("QuillX", InputActionType.Value, "<Gamepad>/leftStick/x", expectedControlLayout: "Axis");
            QuillY = map.AddAction("QuillY", InputActionType.Value, "<Gamepad>/leftStick/y", expectedControlLayout: "Axis");
            Select = Button(map, "Select", "<Gamepad>/buttonSouth");
            EraseNote = Button(map, "EraseNote", "<Gamepad>/buttonWest");
            PreviousNote = Button(map, "PreviousNote", "<Gamepad>/dpad/left");
            NextNote = Button(map, "NextNote", "<Gamepad>/dpad/right");
            PreviousPage = Button(map, "PreviousPage", "<Gamepad>/dpad/up");
            NextPage = Button(map, "NextPage", "<Gamepad>/dpad/down");
            Close = Button(map, "Close", "<Gamepad>/select");
            Back = Button(map, "Back", "<Gamepad>/buttonEast");
        }
    }

    /// <summary>The map on the keyboard.</summary>
    public sealed class KeysMapActions
    {
        public readonly InputAction Close;

        internal KeysMapActions(InputActionMap map)
        {
            Close = Button(map, "Close", "<Keyboard>/tab");
        }
    }
}
