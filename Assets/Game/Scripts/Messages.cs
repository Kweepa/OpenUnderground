using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

[System.Serializable]
public class MessageClip
{
    public string contains;
    public AudioClip clip;
}

public class Messages : MonoBehaviour
{
    public GUIStyle fontStyle;
    public AudioClip newMessage;

    public MessageClip[] clips;

    private static Messages sMessages;
    private AudioSource currentSource;

    struct SDisplayMessage
    {
        public string message;
        public float time;
        public EHistoryKind kind;
    }

    private List<SDisplayMessage> messages = new ();

    struct SPendingMessage
    {
        public string message;
        public float time;
        public float delay;
    }

    /// <summary>Messages waiting for their delay to run out, in the order they were added.</summary>
    private List<SPendingMessage> pendingMessages = new ();

    /// <summary>While above zero, Add() holds every message back by this many seconds.</summary>
    private static float sAddDelay;

    /// <summary>
    /// How many past messages PageUp/PageDown can scroll back through, and the save keeps. A constant, not a field the
    /// inspector could hold at another value in a prefab or scene. 2000 since fix 715 (the user's choice, 3 and 8 December
    /// 2026; it was 200): Kweepa asked for everything from the start of the game, the user for a cap, since more would need
    /// a search to find anything; about 120 KB of text in the save, 30 to 40 KB once compressed.
    /// </summary>
    private const int HistoryCapacity = 2000;

    /// <summary>What a line of the history is, which decides its colour there.</summary>
    public enum EHistoryKind
    {
        /// <summary>A message of the game, in the pale yellow of the history.</summary>
        Message,
        /// <summary>A line someone says to the player in a conversation.</summary>
        Speaker,
        /// <summary>The player's own answer in a conversation.</summary>
        Player,
        /// <summary>A line of a conversation nobody says, the appraisal of a trade.</summary>
        Narration,
        /// <summary>Something that went wrong and the player has to know, in red: a quicksave that could not be written.</summary>
        Warning,
    }

    /// <summary>Pale yellow while browsing: without a cue there is no telling history from live text.</summary>
    private static readonly Color HistoryColor = new Color(1.0f, 0.85f, 0.4f, 1.0f);

    /// <summary>
    /// The text colour of each kind in the history, over the same black shadow as the rest: a
    /// brown for who speaks, an orange for the player, and a dark grey for the appraisal, black
    /// on the scroll. Chosen in play.
    /// </summary>
    private static readonly string[] KindColor = { null, "#874406", "#EA882E", "#292827", WarningColor };

    /// <summary>A warning's red, the one of the game menu's warnings (GameMenu.WarningColor), on screen and in the history.</summary>
    private const string WarningColor = "#EB4838";

    /// <summary>
    /// Scrollback of the last <see cref="HistoryCapacity"/> messages, oldest at index 0, with the
    /// kind of each in historyKinds. The lines of a conversation go in too (AddToHistory()), and
    /// the whole of it goes into the save.
    /// </summary>
    /// <remarks>
    /// A plain shifting array rather than a ring buffer: when it is full it copies the whole
    /// thing down by one, which happens at most once per message and costs nothing, and in
    /// exchange index 0 stays the oldest line so the window arithmetic in OnGUI is trivial.
    /// </remarks>
    private readonly string[] historyLines = new string[HistoryCapacity];
    private readonly EHistoryKind[] historyKinds = new EHistoryKind[HistoryCapacity];
    private int historyStored;

    /// <summary>
    /// Serial number of historyLines[0]. Each message recorded takes the next one, so a message
    /// keeps its number while older ones drop off the front of the buffer, and the view can be
    /// pinned to a message instead of to an index that shifts.
    /// </summary>
    private int historyFirstSerial;

    /// <summary>True while the history is on screen instead of the live messages.</summary>
    private bool historyOpen;

    /// <summary>
    /// Where the view sits: the bottom line on screen is line historyAnchorLine of the message
    /// numbered historyAnchorSerial, as wrapped in the box. Pinned to a message, a message arriving
    /// while you read does not move the text, and a new width keeps you on the same message.
    /// </summary>
    private int historyAnchorSerial;
    private int historyAnchorLine;

    /// <summary>
    /// Scrolling asked for by Update(), in steps: positive goes back, negative forward. Applied in
    /// OnGUI(), the only place that knows the width of the box and so how the messages wrap.
    /// </summary>
    private int historyPendingSteps;
    private bool historyOpenRequested;

    /// <summary>The history wrapped to the box: every line on screen, oldest first.</summary>
    private readonly List<string> wrappedLines = new ();

    /// <summary>Index in wrappedLines of each message's first line, plus one past the end.</summary>
    private readonly List<int> wrappedFirst = new ();

    /// <summary>The kind of the message each line of wrappedLines comes from.</summary>
    private readonly List<EHistoryKind> wrappedKinds = new ();
    private float wrappedWidth = -1.0f;

    /// <summary>Set when the history has to be wrapped again from scratch, after it was cleared.</summary>
    private bool wrappedDirty = true;

    /// <summary>
    /// The messages wrapped so far: wrappedCount of them, from the one numbered wrappedFromSerial.
    /// A message that arrives is wrapped alone, and one that drops off the front takes its lines
    /// with it, so two hundred messages, a conversation's long ones among them, are not wrapped
    /// again word by word each time a line arrives while the history is open.
    /// </summary>
    private int wrappedFromSerial;
    private int wrappedCount;

    /// <summary>The message style with no word wrap, to measure the lines and draw them.</summary>
    private GUIStyle referenceLineStyle;

    /// <summary>The line style at the interface scale, set at the start of every OnGUI(): the box is laid out in screen pixels.</summary>
    private GUIStyle lineStyle;

    /// <summary>The live messages wrapped to the box, rebuilt on every repaint.</summary>
    private readonly List<string> liveLines = new ();
    // the live lines without their colour, for the shadow under a warning
    private readonly List<string> liveLinesPlain = new ();

    private float historyRepeatTimer;

    // How long PageUp or PageDown has been held; past HistoryFastAfter seconds each repeat scrolls HistoryFastSteps steps,
    // so that two thousand messages are not a minute of holding (fix 715).
    private float historyHeldTime;
    private const float HistoryFastAfter = 1.5f;
    private const int HistoryFastSteps = 4;

    // Home and End while the history is open: -1 to its oldest lines, 1 to its newest, 0 for neither; applied in OnGUI().
    private int historyJump;

    /// <summary>Messages shown at once in the live view.</summary>
    private const int LiveMessageCount = 4;

    /// <summary>
    /// Messages kept while scrolled back. Higher than the live cap so that little is lost during
    /// a long browse, but the four newest are still all that reappear on returning to the live
    /// view; the rest stay readable in the history, which is the point of the feature.
    /// </summary>
    private const int BrowsingMessageCount = 40;

    private const float HistoryRepeatDelay = 0.35f;
    private const float HistoryRepeatInterval = 0.10f;

    /// <summary>
    /// Lines the history shows at once. The live view sizes its box to the text, and four messages
    /// that wrap can take a dozen lines there; the history keeps one fixed height.
    /// </summary>
    private const int HistoryLineCount = 8;

    /// <summary>
    /// Lines one press scrolls: less than the box holds, so the lines at the edge stay in sight.
    /// Lines, not messages - a message that wraps counts once for each line it takes.
    /// </summary>
    private const int HistoryScrollStep = 6;

    /// <summary>The box as tall as the history draws it: HistoryLineCount lines.</summary>
    private static readonly string FullBoxSample = "A" + string.Concat(System.Linq.Enumerable.Repeat("\nA", HistoryLineCount - 1));

    private const float BoxPadLeft = 10.0f;

    /// <summary>The right margin is wider, to hold the scroll arrows of the history.</summary>
    private const float BoxPadRight = 20.0f;
    private const float BoxPadY = 6.0f;
    private const float BoxBorder = 2.0f;

    /// <summary>Space between the scroll arrows and the border, at the side and at the top or bottom.</summary>
    private const float ArrowGap = 2.0f;

    /// <summary>
    /// Box width, in reference pixels (UiScale), on a screen 1280 of them wide: centred there, it
    /// stays 10 pixels clear of the bars of the timed spells, which end at x 312 (Magic.OnGUI():
    /// HudRowX 94, then 68 to the bar and 150 of bar). A screen is at least 1366 reference pixels
    /// wide; from there the box widens as much as the screen, so the gap stays 10 pixels.
    /// </summary>
    private const float MinBoxWidth = 1280 - 2 * (312 + 10);

    /// <summary>The width the box reaches at 1920, and keeps on any wider screen.</summary>
    private const float MaxBoxWidth = 1920 - 2 * (312 + 10);

    /// <summary>
    /// Seconds of no scrolling before the history closes itself and the live view comes back.
    /// </summary>
    /// <remarks>
    /// Browsing freezes the message countdowns, so without this the box stays on screen for as
    /// long as you leave it there, in front of the game. The seven seconds a live message lasts.
    /// </remarks>
    private const float HistoryIdleTimeout = 7.0f;

    private float historyIdleTimer;

    protected void Start()
    {
        sMessages = this;
    }

    protected void Update()
    {
        // BeginDelay() and EndDelay() come in pairs within one call, so by now the delay is off;
        // this only matters if a spell threw in between, which would leave every message late.
        sAddDelay = 0.0f;

        // Game time, not real time: with timeScale at 0 - paused, on the map, in a conversation,
        // on the save screen - a delayed message waits too, instead of turning up behind it.
        for (int i = 0; i < pendingMessages.Count; )
        {
            SPendingMessage pending = pendingMessages[i];
            pending.delay -= Time.deltaTime;
            if (pending.delay <= 0.0f)
            {
                pendingMessages.RemoveAt(i);
                AddMessageInternal(pending.message, pending.time);
            }
            else
            {
                pendingMessages[i] = pending;
                ++i;
            }
        }

        UpdateHistoryScrolling();

        // While scrolled back, hold more than the live cap so a burst of combat messages is not
        // thrown away behind your back.
        while (messages.Count > (historyOpen ? BrowsingMessageCount : LiveMessageCount))
        {
            messages.RemoveAt(0);
        }

        // Freeze the countdowns while browsing: text must not expire out from under the reader.
        if (historyOpen)
        {
            return;
        }

        for (int i = messages.Count - 1; i >= 0; --i)
        {
            SDisplayMessage mess = messages[i];
            mess.time -= Time.deltaTime;
            if (mess.time < 0.0f)
            {
                messages.RemoveAt(i);
            }
            else
            {
                messages[i] = mess;
            }
        }
    }

    /// <summary>
    /// PageUp and PageDown scroll the message history, with key repeat while held.
    /// </summary>
    /// <remarks>
    /// Uses unscaledDeltaTime, not deltaTime: browsing is a UI action and has to keep working
    /// when timeScale is 0, which it is on the map, in conversations and on the save screen.
    /// The presses are only counted here and applied in OnGUI(), which knows how the messages
    /// wrap. With nothing stored PageUp does nothing rather than opening an empty history.
    /// </remarks>
    private void UpdateHistoryScrolling()
    {
        if (SmallWindowWarning.BlocksInput)
        {
            // the small-window warning is modal: the history neither scrolls nor times out until it is closed and its keys let go
            return;
        }
        // The virtual keyboard and conversations both write into this same message area, so
        // leave the input to them while either is up.
        bool blocked = (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
            || Conversations.runningConversation != null
            // nor under the game menu, whose sections Page Up and Page Down step
            || (PlayerObject.Player != null && (PlayerObject.Player.controlsDisabled & EControlMask.SaveLoad) != 0);

        Keyboard keyboard = GameInput.CurrentKeyboard;

        // The d-pad is shared: the panels use it for their cursors, the map for its pages, the
        // quantity prompt for its count. controlsActive is exactly "nothing else has the
        // controls", so it is the condition under which the d-pad is ours. PageUp and PageDown
        // need no such test - nothing else in the game reads them - which is why the keyboard can
        // scroll the log with a panel open and the gamepad cannot.
        Gamepad pad = PlayerObject.Player != null && PlayerObject.Player.controlsActive
            ? GameInput.CurrentGamepad
            : null;

        if (blocked || (keyboard == null && pad == null))
        {
            // Drop back to the live view rather than leaving a frozen box on screen: a
            // conversation is about to write here itself, and with no device that can scroll
            // there is no way out of the history.
            CloseHistory();
            historyIdleTimer = 0.0f;
            return;
        }

        // the stats' cursor has the d-pad while the panel is kept open (mod 1930)
        bool padBack = pad != null && !StatsPanel.ClaimsPadButton(GameActions.PadWorld.MessagesBack);
        bool padForward = pad != null && !StatsPanel.ClaimsPadButton(GameActions.PadWorld.MessagesForward);
        bool upPressed = (keyboard != null && GameActions.KeysWorld.MessagesBack.WasPressedThisFrame())
            || (padBack && GameActions.PadWorld.MessagesBack.WasPressedThisFrame());
        bool downPressed = (keyboard != null && GameActions.KeysWorld.MessagesForward.WasPressedThisFrame())
            || (padForward && GameActions.PadWorld.MessagesForward.WasPressedThisFrame());
        bool up = (keyboard != null && GameActions.KeysWorld.MessagesBack.IsPressed())
            || (padBack && GameActions.PadWorld.MessagesBack.IsPressed());
        bool down = (keyboard != null && GameActions.KeysWorld.MessagesForward.IsPressed())
            || (padForward && GameActions.PadWorld.MessagesForward.IsPressed());
        int step = 0;
        historyHeldTime = up || down ? historyHeldTime + Time.unscaledDeltaTime : 0.0f;

        if (upPressed)
        {
            step = 1;
            historyRepeatTimer = HistoryRepeatDelay;
        }
        else if (downPressed)
        {
            step = -1;
            historyRepeatTimer = HistoryRepeatDelay;
        }
        else if (up || down)
        {
            historyRepeatTimer -= Time.unscaledDeltaTime;
            if (historyRepeatTimer <= 0.0f)
            {
                step = (up ? 1 : -1) * (historyHeldTime > HistoryFastAfter ? HistoryFastSteps : 1);
                historyRepeatTimer = HistoryRepeatInterval;
            }
        }
        else
        {
            historyRepeatTimer = 0.0f;
        }

        // Opening the history lands on the newest lines, whatever the step size is: going back a
        // step from the live view would skip straight past them.
        if (step > 0 && !historyOpen)
        {
            if (historyStored > 0)
            {
                historyOpen = true;
                historyOpenRequested = true;
            }
        }
        else if (historyOpen)
        {
            historyPendingSteps += step;
        }

        // Home and End, on the keyboard and only while the history is open: elsewhere the quantity prompt has them
        bool home = historyOpen && keyboard != null && keyboard.homeKey.wasPressedThisFrame;
        bool end = historyOpen && keyboard != null && keyboard.endKey.wasPressedThisFrame;
        if (home || end)
        {
            historyJump = home ? -1 : 1;
            historyPendingSteps = 0;
        }

        if (step != 0 || up || down || home || end)
        {
            historyIdleTimer = HistoryIdleTimeout;
        }
        else if (historyOpen)
        {
            // unscaledDeltaTime for the same reason as the key repeat above: the history has to
            // time out on the map and in the save screen too, where timeScale is 0.
            historyIdleTimer -= Time.unscaledDeltaTime;
            if (historyIdleTimer <= 0.0f)
            {
                CloseHistory();
            }
        }
    }

    private void CloseHistory()
    {
        historyOpen = false;
        historyOpenRequested = false;
        historyPendingSteps = 0;
        historyJump = 0;
    }

    protected void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.Messages;

        if (PlayerObject.HudHidden)
        {
            return;
        }

        if (Event.current.type != EventType.Repaint)
        {
            return;
        }

        referenceLineStyle ??= new GUIStyle(fontStyle) { wordWrap = false };
        lineStyle = UiScale.Style(referenceLineStyle);
        float s = UiScale.Factor;

        // The box is centred, widens with the screen from MinBoxWidth at 1280 to MaxBoxWidth at
        // 1920 reference pixels, and ends just above the row of flasks, rune shelf and worn
        // spells. From here on the box is in screen pixels, like the text measured in it.
        float boxWidth = s * Mathf.Clamp(MinBoxWidth + (UiScale.Width - 1280), MinBoxWidth, MaxBoxWidth);
        float textWidth = boxWidth - s * (BoxPadLeft + BoxPadRight);
        float boxX = (Screen.width - boxWidth) * 0.5f;
        float boxBottom = s * (Magic.HudRowTop - 4);

        bool moreAbove = false;
        bool moreBelow = false;
        string shadowMessages = null;
        string allMessages = historyOpen && historyStored > 0 ? HistoryWindow(textWidth, out moreAbove, out moreBelow, out shadowMessages) : null;
        bool browsing = allMessages != null;
        float boxHeight;
        if (browsing)
        {
            // The history is always as tall as its HistoryLineCount lines, however few there are.
            boxHeight = lineStyle.CalcHeight(new GUIContent(FullBoxSample), textWidth) + 2.0f * s * BoxPadY;
        }
        else
        {
            liveLines.Clear();
            bool anyWarning = false;
            for (int i = 0; i < messages.Count; ++i)
            {
                int first = liveLines.Count;
                WrapInto(messages[i].message, textWidth, liveLines);
                // a warning in red, line by line so that a tag never spans two (AppendColoured()); the shadow is
                // the same lines with no colour
                if (messages[i].kind == EHistoryKind.Warning)
                {
                    anyWarning = true;
                    for (int k = first; k < liveLines.Count; ++k)
                    {
                        liveLinesPlain.Add(liveLines[k]);
                        System.Text.StringBuilder red = new ();
                        AppendColoured(red, liveLines[k], WarningColor);
                        liveLines[k] = red.ToString();
                    }
                }
                else
                {
                    for (int k = first; k < liveLines.Count; ++k)
                    {
                        liveLinesPlain.Add(liveLines[k]);
                    }
                }
            }
            allMessages = string.Join("\n", liveLines).TrimEnd('\n');
            shadowMessages = anyWarning ? string.Join("\n", liveLinesPlain).TrimEnd('\n') : allMessages;
            liveLinesPlain.Clear();

            // Without this an empty box would sit on screen whenever there are no messages. A
            // label with empty text was simply invisible before.
            if (allMessages.Length == 0)
            {
                return;
            }
            boxHeight = 0.0f;
        }

        // The lines are already broken to the box, so the height is theirs. The bottom edge is
        // fixed: the text sits on it, and the live box grows upward as messages arrive and
        // shrinks back down as they expire.
        float textHeight = lineStyle.CalcHeight(new GUIContent(allMessages), textWidth);
        boxHeight = Mathf.Max(boxHeight, textHeight + 2.0f * s * BoxPadY);
        Rect boxRect = new Rect(boxX, boxBottom - boxHeight, boxWidth, boxHeight);

        Color previousGuiColor = GUI.color;
        GUI.color = new Color(0.5f, 0.5f, 0.5f, 0.2f);
        GUI.DrawTexture(boxRect, Texture2D.whiteTexture);
        GUI.color = new Color(0.0f, 0.0f, 0.0f, 0.7f);
        float border = s * BoxBorder;
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, boxRect.width, border), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.yMax - border, boxRect.width, border), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(boxRect.x, boxRect.y, border, boxRect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(boxRect.xMax - border, boxRect.y, border, boxRect.height), Texture2D.whiteTexture);
        GUI.color = previousGuiColor;

        Rect textRect = new Rect(boxX + s * BoxPadLeft, boxBottom - s * BoxPadY - textHeight, textWidth, textHeight);
        Color previousTextColor = lineStyle.normal.textColor;
        lineStyle.normal.textColor = new Color(0, 0, 0, 1.0f);
        GUI.Label(textRect, shadowMessages, lineStyle);
        lineStyle.normal.textColor = browsing ? HistoryColor : Color.white;
        GUI.Label(new Rect(textRect.x + s, textRect.y - s, textRect.width, textRect.height), allMessages, lineStyle);
        lineStyle.normal.textColor = previousTextColor;

        DrawScrollArrows(boxRect, moreAbove, moreBelow);
    }

    /// <summary>
    /// The lines of the history on screen, after applying the scrolling Update() asked for; null
    /// when a step forward from the newest lines has closed the history. Each line of a
    /// conversation is coloured by its kind on its own, so a tag never spans two lines; shadow is
    /// the same lines with no colour, for the black shadow drawn under them.
    /// </summary>
    private string HistoryWindow(float textWidth, out bool moreAbove, out bool moreBelow, out string shadow)
    {
        moreAbove = false;
        moreBelow = false;
        shadow = null;
        WrapHistory(textWidth);

        int last = wrappedLines.Count - 1;
        // the bottom line of the oldest window, the furthest back the view goes
        int oldest = Mathf.Min(HistoryLineCount, wrappedLines.Count) - 1;

        int bottom;
        int message = historyAnchorSerial - historyFirstSerial;
        if (historyOpenRequested || message >= historyStored)
        {
            bottom = last;
        }
        else if (message < 0)
        {
            // the message the view was on has dropped off the front of the buffer
            bottom = oldest;
        }
        else
        {
            bottom = Mathf.Min(wrappedFirst[message] + historyAnchorLine, wrappedFirst[message + 1] - 1);
        }
        historyOpenRequested = false;
        if (historyJump != 0)
        {
            bottom = historyJump < 0 ? oldest : last;
            historyJump = 0;
        }

        for (; historyPendingSteps > 0; --historyPendingSteps)
        {
            bottom -= HistoryScrollStep;
        }
        for (; historyPendingSteps < 0; ++historyPendingSteps)
        {
            if (bottom >= last)
            {
                CloseHistory();
                return null;
            }
            bottom = Mathf.Min(bottom + HistoryScrollStep, last);
        }
        bottom = Mathf.Max(bottom, oldest);

        // pin the view to the message that holds its bottom line
        int found = wrappedFirst.BinarySearch(bottom);
        int holder = found >= 0 ? found : ~found - 1;
        historyAnchorSerial = historyFirstSerial + holder;
        historyAnchorLine = bottom - wrappedFirst[holder];

        int top = Mathf.Max(0, bottom - (HistoryLineCount - 1));
        moreAbove = top > 0;
        moreBelow = bottom < last;
        System.Text.StringBuilder text = new ();
        System.Text.StringBuilder shadowText = new ();
        for (int i = top; i <= bottom; ++i)
        {
            if (i > top)
            {
                text.Append('\n');
                shadowText.Append('\n');
            }
            AppendColoured(text, wrappedLines[i], KindColor[(int)wrappedKinds[i]]);
            shadowText.Append(wrappedLines[i]);
        }
        shadow = shadowText.ToString();
        return text.ToString();
    }

    private static void AppendColoured(System.Text.StringBuilder text, string line, string colour)
    {
        if (colour == null || line.Length == 0)
        {
            text.Append(line);
        }
        else
        {
            text.Append("<color=").Append(colour).Append('>').Append(line).Append("</color>");
        }
    }

    /// <summary>
    /// Breaks the messages of the history into the lines they take in the box. All of them only
    /// when the width changes or the history was cleared; otherwise the lines of the messages
    /// that dropped off the front go, and only the messages that arrived since are wrapped.
    /// </summary>
    private void WrapHistory(float textWidth)
    {
        if (wrappedDirty || textWidth != wrappedWidth)
        {
            wrappedLines.Clear();
            wrappedKinds.Clear();
            wrappedFirst.Clear();
            wrappedFirst.Add(0);
            wrappedFromSerial = historyFirstSerial;
            wrappedCount = 0;
            wrappedWidth = textWidth;
            wrappedDirty = false;
        }

        int dropped = Mathf.Min(historyFirstSerial - wrappedFromSerial, wrappedCount);
        if (dropped > 0)
        {
            int droppedLines = wrappedFirst[dropped];
            wrappedLines.RemoveRange(0, droppedLines);
            wrappedKinds.RemoveRange(0, droppedLines);
            wrappedFirst.RemoveRange(0, dropped);
            for (int i = 0; i < wrappedFirst.Count; ++i)
            {
                wrappedFirst[i] -= droppedLines;
            }
            wrappedCount -= dropped;
        }
        // with wrappedCount at 0 the next message to wrap is the oldest stored, whatever dropped
        wrappedFromSerial = historyFirstSerial;

        for (int i = wrappedCount; i < historyStored; ++i)
        {
            WrapInto(historyLines[i], textWidth, wrappedLines);
            while (wrappedKinds.Count < wrappedLines.Count)
            {
                wrappedKinds.Add(historyKinds[i]);
            }
            wrappedFirst.Add(wrappedLines.Count);
        }
        wrappedCount = historyStored;
    }

    /// <summary>
    /// Breaks a message into the lines it takes in a box textWidth wide, at its own newlines and
    /// between words, and adds them to lines. A single word wider than the box keeps a line of
    /// its own. The live view and the history both wrap here, so a message breaks in the same
    /// places in both and the text keeps the same right margin; Unity's own word wrap breaks
    /// a little differently.
    /// </summary>
    private void WrapInto(string message, float textWidth, List<string> lines)
    {
        foreach (string paragraph in message.TrimEnd().Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' '))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && lineStyle.CalcSize(new GUIContent(longer)).x > textWidth)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = longer;
                }
            }
            lines.Add(line);
        }
    }

    /// <summary>
    /// The up and down arrows of the original's cursors, at the size the quantity prompt draws
    /// its left and right ones, in the right margin of the box: up in the top corner when there
    /// is more to read further back, down in the bottom corner when there is more further on.
    /// The box is in screen pixels.
    /// </summary>
    private static void DrawScrollArrows(Rect box, bool up, bool down)
    {
        float s = UiScale.Factor;
        float inset = s * (BoxBorder + ArrowGap);
        Texture2D[] cursors = DataLoader.sDataLoader != null ? DataLoader.sDataLoader.cursorTex : null;
        if (cursors == null || cursors.Length <= 2)
        {
            return;
        }

        Texture2D upArrow = cursors[1];
        if (up && upArrow != null)
        {
            float width = s * 1.5f * upArrow.width;
            GUI.DrawTexture(new Rect(box.xMax - inset - width, box.y + inset + s,
                width, s * 1.5f * upArrow.height), upArrow);
        }

        Texture2D downArrow = cursors[2];
        if (down && downArrow != null)
        {
            float width = s * 1.5f * downArrow.width;
            float height = s * 1.5f * downArrow.height;
            GUI.DrawTexture(new Rect(box.xMax - inset - width, box.yMax - inset - s - height,
                width, height), downArrow);
        }
    }

    public static void Add(string messageText, float time = 7.0f)
    {
        if (sAddDelay > 0.0f)
        {
            AddLater(messageText, sAddDelay, time);
        }
        else
        {
            sMessages.AddMessageInternal(messageText, time);
        }
    }

    /// <summary>
    /// Shows a message once delay seconds of game time have passed, on screen and in its place
    /// among the others, so it can follow a line that is printed after it is added.
    /// </summary>
    public static void AddLater(string messageText, float delay, float time = 7.0f)
    {
        sMessages.pendingMessages.Add(new SPendingMessage { message = messageText, time = time, delay = delay });
    }

    /// <summary>Until EndDelay(), every message added comes out delay seconds later.</summary>
    public static void BeginDelay(float delay)
    {
        sAddDelay = delay;
    }

    public static void EndDelay()
    {
        sAddDelay = 0.0f;
    }

    public static void Add(int block, int index)
    {
        Add(StringLoader.GetString(block, index));
    }

    /// <summary>
    /// Clears the messages currently on screen. The scrollback is deliberately left alone: this
    /// is called when a conversation starts, and losing the log at that point would defeat it.
    /// </summary>
    public static void Clear()
    {
        sMessages.messages.Clear();
        sMessages.pendingMessages.Clear();
    }

    /// <summary>
    /// Clears the screen and the scrollback both. Called when a game is loaded, before the save's
    /// own history goes in (SetHistory()): a load in the middle of a game keeps this scene, so
    /// without it Page Up would scroll back into the game just left.
    /// </summary>
    public static void ClearAll()
    {
        if (sMessages == null)
        {
            return;
        }
        Clear();
        sMessages.historyStored = 0;
        sMessages.wrappedDirty = true;
        sMessages.CloseHistory();
    }

    /// <summary>
    /// Puts a line in the history without showing it: a conversation's lines, which have their own
    /// scroll on screen while it lasts, so that they can be read again after it.
    /// </summary>
    public static void AddToHistory(string text, EHistoryKind kind)
    {
        if (sMessages == null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }
        sMessages.RecordInHistory(text, kind);
    }

    /// <summary>The history as it stands, oldest first, for the save, with the kind of each line.</summary>
    public static List<string> GetHistory(out List<int> kinds)
    {
        List<string> lines = new ();
        kinds = new ();
        if (sMessages != null)
        {
            for (int i = 0; i < sMessages.historyStored; ++i)
            {
                lines.Add(sMessages.historyLines[i]);
                kinds.Add((int)sMessages.historyKinds[i]);
            }
        }
        Debug.Log($"Messages: {lines.Count} lines of history into the save");
        return lines;
    }

    /// <summary>
    /// Replaces the history with a save's, so that Page Up after a load shows what was done
    /// before the save. A save made before the history was saved has none and leaves it empty;
    /// a line with no kind is a message.
    /// </summary>
    public static void SetHistory(List<string> lines, List<int> kinds)
    {
        if (sMessages == null)
        {
            return;
        }
        ClearAll();
        if (lines == null)
        {
            return;
        }
        for (int i = Mathf.Max(0, lines.Count - HistoryCapacity); i < lines.Count; ++i)
        {
            int kind = kinds != null && i < kinds.Count ? kinds[i] : 0;
            if (kind < 0 || kind > (int)EHistoryKind.Warning)
            {
                kind = 0;
            }
            if (!string.IsNullOrWhiteSpace(lines[i]))
            {
                sMessages.RecordInHistory(lines[i], (EHistoryKind)kind);
            }
        }
        Debug.Log($"Messages: {sMessages.historyStored} lines of history from the save");
    }

    private void RecordInHistory(string messageText, EHistoryKind kind)
    {
        if (historyStored >= HistoryCapacity)
        {
            for (int i = 1; i < HistoryCapacity; ++i)
            {
                historyLines[i - 1] = historyLines[i];
                historyKinds[i - 1] = historyKinds[i];
            }
            historyStored = HistoryCapacity - 1;
            ++historyFirstSerial;
        }

        historyLines[historyStored] = messageText.TrimEnd();
        historyKinds[historyStored] = kind;
        ++historyStored;

        // The view is pinned to a message, so the text on screen stays put; the next OnGUI() wraps
        // the new message alone (WrapHistory()).
    }

    /// <summary>A message in red, on screen and in the history: something went wrong that the player has to know.</summary>
    public static void AddWarning(string messageText, float time = 7.0f)
    {
        sMessages.AddMessageInternal(messageText, time, EHistoryKind.Warning);
    }

    void AddMessageInternal(string messageText, float time, EHistoryKind kind = EHistoryKind.Message)
    {
        float actualTime = time;
        
        AudioClip actualClip = newMessage;
        bool randomizePitch = true;
        
        #if false
        foreach (var clip in clips)
        {
            if (messageText.Contains(clip.contains))
            {
                if (clip.clip != null)
                {
                    actualTime = clip.clip.length;
                    actualClip = clip.clip;
                    randomizePitch = false;

                    if (currentSource != null)
                    {
                        currentSource.Stop();
                        Destroy(currentSource.transform.gameObject);
                    }
                }
                else
                {
                    Debug.LogWarning($"Messages clip list has missing clip reference for '{clip.contains}'.");
                }
                break;
            }
        }
        #endif

        currentSource = Utils.PlayClip2d(actualClip, randomizePitch);

        RecordInHistory(messageText, kind);

        SDisplayMessage mess = new SDisplayMessage { message = messageText, time = actualTime, kind = kind };
        messages.Add(mess);
    }
}
