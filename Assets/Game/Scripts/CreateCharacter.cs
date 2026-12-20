using System;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class CreateCharacter : MonoBehaviour
{
    private enum ERollState
    {
        Sex,
        Handedness,
        Class,
        Skills,
        Portrait,
        Difficulty,
        Name,
        Keep,
        Done
    }

    public enum EStat
    {
        None,
        Strength,
        Intellect,
        Dexterity
    }

    private ERollState rollState = ERollState.Sex;
    private int skillRollIndex;
    private int skillChoiceIndex;
    private bool keepChar = true;
    // the frame the name was confirmed and Keep this character? asked
    private int keepAskedFrame = -10;
    private float fadeAlpha;
    public static bool wasCancelled = false;
    
    // Track the skill state after RollStats() (after auto-rolled single-choice skills)
    // This is the state we restore to when rolling back
    private int[] skillsAfterRollStats = new int[20];

    public Font font;
    public GUIStyle labelStyle;
    public GUIStyle highlightedLabelStyle;
    public GUIStyle buttonStyle;
    public GUIStyle selectedButtonStyle;

    private Texture2D background;
    // the background enlarged by whole steps, as the setting Pixel art says (UiScale.PixelArtTexture())
    private readonly UiScale.PixelArtCanvas backgroundCanvas = new UiScale.PixelArtCanvas();
    public Texture2D[] buttons;
    public Texture2D[] headsTex;
    
    public AudioClip moveSelection;
    public AudioClip makeSelection;
    public AudioClip diceRoll;
    public AudioClip cancelSelection;
    public AudioClip startGame;

    public string[] classDescriptions;
    [EnumNamedArray(typeof(ESkill))]
    public string[] skillDescriptions;
    [EnumNamedArray(typeof(ESkill))]
    public EStat[] skillGoverningStat;
    public GUIStyle descriptionStyle;

    /// <summary>Most characters a character's name will take.</summary>
    /// <remarks>
    /// Twenty is well past what any save row shows - those cut at eight - but a name has to
    /// stop somewhere, and a field with no limit at all is an invitation.
    /// </remarks>
    private const int MaxPlayerNameLength = 20;

    // The sex and the hand each screen puts on top and lights first: those of the character played last (made or
    // loaded), and once chosen in this creation, the choice, so that going back with Esc or answering "Keep this
    // character? No" proposes them again (the user's, 22 November 2026; after No it lit Female, fix 590). With no
    // character played yet, Male, the original's first answer, and Right, the more common hand, where the original
    // proposes Left (the user's choice, 22 November 2026).
    private bool femaleFirst;
    private bool leftFirst;

    /// <summary>The keys of the sex and the hand of the character played last, written at the end of a creation and at a load.</summary>
    public const string LastSexKey = "LastCharacterSex";
    public const string LastHandKey = "LastCharacterHand";

    // the hand of the character played last: 1 left, 0 right, -1 not read yet
    private static int lastPlayedLeft = -1;

    /// <summary>
    /// Whether the character played last was left-handed; right-handed when none was. Before a game is in play the
    /// pad's triggers follow it too (GameBindings).
    /// </summary>
    public static bool LastPlayedLeftHanded
    {
        get
        {
            if (lastPlayedLeft < 0)
            {
                lastPlayedLeft = PlayerPrefs.GetString(LastHandKey, "right") == "left" ? 1 : 0;
            }
            return lastPlayedLeft == 1;
        }
    }

    /// <summary>The sex and the hand of the character in play, as the character played last.</summary>
    public static void RememberLastPlayed()
    {
        PlayerPrefs.SetString(LastSexKey, PlayerData.sData.female ? "female" : "male");
        PlayerPrefs.SetString(LastHandKey, PlayerData.sData.leftHanded ? "left" : "right");
        PlayerPrefs.Save();
        lastPlayedLeft = PlayerData.sData.leftHanded ? 1 : 0;
    }

    /// <summary>A new creation, or one started again after No: the sex and the hand proposed first.</summary>
    private void ProposeFirst()
    {
        PlayerData.sData.female = femaleFirst;
        PlayerData.sData.leftHanded = leftFirst;
    }

    /// <summary>The sex chosen, kept to be proposed first if the creation goes back to it.</summary>
    private void ChooseSex(bool female)
    {
        PlayerData.sData.female = female;
        femaleFirst = female;
    }

    /// <summary>The hand chosen, kept to be proposed first if the creation goes back to it.</summary>
    private void ChooseHand(bool left)
    {
        PlayerData.sData.leftHanded = left;
        leftFirst = left;
    }

    private void Start()
    {
        background = GraphicsLoader.ReadBYT("../Data/chargen.byt", 3);
        buttons = GraphicsLoader.GetTextures("../Data/chrbtns.gr", zeroAlpha: 0.0f, wrapMode: TextureWrapMode.Clamp, paletteIndex: 3);

        #if false
        for (int i = 17; i < 27; ++i)
        {
            byte[] b = buttons[i].EncodeToPNG();
            System.IO.File.WriteAllBytes($"{Application.dataPath}/Game/Textures/Portraits/paperdoll{i}.png", b);
        }
        #endif

        for (int b = 1; b <= 2; ++b)
        {
            Color[] c = buttons[b].GetPixels();
            for (int y = 2; y < buttons[b].height - 2; ++y)
            {
                for (int x = 2; x < buttons[b].width - 2; ++x)
                {
                    c[buttons[b].width * y + x].a = 0;
                }
            }

            buttons[b].SetPixels(c);
            buttons[b].Apply();
        }

        // reset character
        femaleFirst = PlayerPrefs.GetString(LastSexKey, "male") == "female";
        leftFirst = LastPlayedLeftHanded;
        ProposeFirst();
        PlayerData.sData.playerClass = EPlayerClass.Fighter;
        PlayerData.sData.strength = 0;
        PlayerData.sData.dexterity = 0;
        PlayerData.sData.knownMantras = new bool[20];
        PlayerData.sData.carryCeiling = true;
        StatsHelp.ForgetAnnouncements();
        PlayerData.sData.intellect = 0;
        PlayerData.sData.vitality = 0;
        PlayerData.sData.hp = 0;
        PlayerData.sData.mana = 0;
        PlayerData.sData.maxMana = 0;
        PlayerData.sData.xp = 0;
        // The original writes these three right beside the experience it has just zeroed
        // (UW.EXE 0x6c84e, 0x6c856 and 0x6c85e). They belong here rather than in the field's
        // initialiser: PlayerData is a component that survives from one game to the next,
        // and the value Unity has serialised in the scene wins over any initialiser, so a
        // new character was starting with whatever the scene held - three points - and a
        // high-water mark left over from the character before.
        PlayerData.sData.skillPoints = 1;
        PlayerData.sData.skillPointsXpTier = 0;
        // And the level with them, or a second character in the same session begins at the
        // level the first one reached, with its hit point maximum and its experience
        // thresholds. The original writes 1 here in the instruction next to those two.
        PlayerData.sData.charLevel = 1;
        // PlayerData survives from one game to the next, so a second character in the same
        // session would otherwise inherit the levels the first one had already saved.
        PlayerData.sData.autoSavedLevels = 0;
        PlayerData.sData.repopulationClock = null;
        for (int i = 0; i < 20; ++i)
        {
            PlayerData.sData.skill[i] = 0;
        }

        PlayerData.sData.hunger = 64;
        // UW.EXE 0x6c830 (init_char, CHARGEN.C): food_heal 0x40, so the first meal heals the full 8
        PlayerData.sData.foodHeal = 64;
        PlayerData.sData.fatigue = 0;
        PlayerData.sData.drunkenness = 0;

        PlayerData.sData.ResetDreams();

        PlayerData.sData.playerName = "";
    }

    private void FindFirstMultiChoiceSkillScreen()
    {
        // Find the first skill choice screen with multiple options (not auto-rolled)
        PlayerObject.ClassData data = PlayerObject.classData[(int)PlayerData.sData.playerClass];
        skillRollIndex = 0;
        byte[] skills = data.skills[skillRollIndex];
        while (skills.Length == 1 && skillRollIndex < data.skills.Count - 1)
        {
            skillRollIndex++;
            skills = data.skills[skillRollIndex];
        }
        // Ensure it's within bounds
        if (skillRollIndex >= data.skills.Count)
        {
            skillRollIndex = data.skills.Count - 1;
        }
    }

    // What a skill point is worth at creation, as the original has it (UW.EXE 0x8141f, read
    // whole; its only caller applies the picks). A skill not raised yet gets 3 + attribute / 9
    // and three rolls; one already raised gets 1 + attribute / 13 and two. On top go 0 to
    // rolls - 1 at random and one GetResult(attribute, 20) per roll, counted -1 to 2, so a
    // raised skill with a low attribute can even lose a point. The total stops at 30.
    // With an attribute of 20 the first point averages 7.4 and the second 3.4.
    private void IncreaseSkill(byte skill)
    {
        int curValue = PlayerData.sData.skill[skill];

        int governingStatValue = 0;
        EStat governingStat = skillGoverningStat[skill];
        switch (governingStat)
        {
        case EStat.Strength:
            governingStatValue = PlayerData.sData.strength;
            break;
        case EStat.Intellect:
            governingStatValue = PlayerData.sData.intellect;
            break;
        case EStat.Dexterity:
            governingStatValue = PlayerData.sData.dexterity;
            break;
        }
        bool firstPoint = curValue == 0;
        int rolls = firstPoint ? 3 : 2;
        int value = curValue + (firstPoint ? 3 + governingStatValue / 9 : 1 + governingStatValue / 13);
        value += UnityEngine.Random.Range(0, rolls);
        for (int i = 0; i < rolls; ++i)
        {
            // The enum runs from CriticalFailure to CriticalSuccess, 0 to 3; the original adds
            // its own result, -1 to 2.
            value += (int)Skills.GetResult(governingStatValue, 20) - 1;
        }

        PlayerData.sData.skill[skill] = Math.Min(value, 30);
    }

    private void RollStats()
    {
        PlayerObject.ClassData data = PlayerObject.classData[(int) PlayerData.sData.playerClass];

        PlayerData.sData.strength = data.minStrength;
        PlayerData.sData.intellect = data.minIntellect;
        PlayerData.sData.dexterity = data.minDexterity;

        Utils.PlayClip2d(diceRoll);

        // Roll up a random character. The class's points go out in chunks of 1 to 4, each on one
        // of the three attributes picked at random, and a chunk that would take an attribute
        // past 30 stops there, the rest staying to be handed out (UW.EXE 0x6cdb2, at 0x6ce18).
        // The means are those of one point at a time, but the spread is wider: an attribute
        // can stay at the class minimum, or reach 30.
        int pointsRemaining = data.pointsRemaining;
        while (pointsRemaining > 0)
        {
            int chunk = Math.Min(UnityEngine.Random.Range(1, 5), pointsRemaining);
            switch (UnityEngine.Random.Range(0, 3))
            {
            case 0:
                chunk = Math.Min(chunk, 30 - PlayerData.sData.strength);
                PlayerData.sData.strength += chunk;
                break;
            case 1:
                chunk = Math.Min(chunk, 30 - PlayerData.sData.dexterity);
                PlayerData.sData.dexterity += chunk;
                break;
            case 2:
                chunk = Math.Min(chunk, 30 - PlayerData.sData.intellect);
                PlayerData.sData.intellect += chunk;
                break;
            }
            pointsRemaining -= chunk;
        }
        PlayerData.sData.vitality = PlayerObject.GetMaxHitPoints();
        // A new character starts with full hit points. The original's reset writes the maximum
        // less 6 to 11 (UW.EXE 0x6ca5c), but that runs before this screen, and the class screen
        // then sets them to the maximum it has just worked out (0x6ce6b-0x6ce83).
        PlayerData.sData.hp = PlayerData.sData.vitality;

        for (int i = 0; i < PlayerData.sData.skill.Length; ++i)
        {
            PlayerData.sData.skill[i] = 0;
        }

        skillRollIndex = 0;
        byte[] skills = data.skills[0];
        while (skills.Length == 1 || skillRollIndex == 0)
        {
            foreach (var skill in skills)
            {
                IncreaseSkill(skill);
            }
            skills = data.skills[++skillRollIndex];
        }
        
        // Save the skill state after auto-rolling single-choice skills
        // This is the state we'll restore to when rolling back
        System.Array.Copy(PlayerData.sData.skill, skillsAfterRollStats, PlayerData.sData.skill.Length);
    }

    private void Update()
    {
        GameInput.RefreshLastActiveDevice();
        bool cancelPressedThisFrame =
            (Gamepad.current?.bButton.wasPressedThisFrame ?? false)
            || (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false);
        // The keyboard moves as the d-pad and Enter chooses as A: the original's cursor keys and ENTER (its manual,
        // Creating your character). Alt-Enter is the fullscreen switch, not a choice.
        Gamepad pad = Gamepad.current;
        Keyboard keys = Keyboard.current;
        // the left stick as the d-pad, as on the title menu (fix 475)
        bool up = (pad?.dpad.up.wasPressedThisFrame ?? false) || (pad?.leftStick.up.wasPressedThisFrame ?? false)
            || (keys?.upArrowKey.wasPressedThisFrame ?? false);
        bool down = (pad?.dpad.down.wasPressedThisFrame ?? false) || (pad?.leftStick.down.wasPressedThisFrame ?? false)
            || (keys?.downArrowKey.wasPressedThisFrame ?? false);
        bool left = (pad?.dpad.left.wasPressedThisFrame ?? false) || (pad?.leftStick.left.wasPressedThisFrame ?? false)
            || (keys?.leftArrowKey.wasPressedThisFrame ?? false);
        bool right = (pad?.dpad.right.wasPressedThisFrame ?? false) || (pad?.leftStick.right.wasPressedThisFrame ?? false)
            || (keys?.rightArrowKey.wasPressedThisFrame ?? false);
        bool accept = (pad?.aButton.wasPressedThisFrame ?? false) || GameInput.EnterPressedThisFrame();
        pointerTakesSelection = PointerTakesSelection();

        switch (rollState)
        {
        case ERollState.Sex:
            if (up || down)
            {
                PlayerData.sData.female = !PlayerData.sData.female;
                Utils.PlayClip2d(moveSelection);
            }
            else if (accept)
            {
                ChooseSex(PlayerData.sData.female);
                Utils.PlayClip2d(makeSelection);
                ++rollState;
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                wasCancelled = true;
                Destroy(gameObject);
            }
            break;
        case ERollState.Handedness:
            if (up || down)
            {
                PlayerData.sData.leftHanded = !PlayerData.sData.leftHanded;
                Utils.PlayClip2d(moveSelection);
            }
            else if (accept)
            {
                ChooseHand(PlayerData.sData.leftHanded);
                Utils.PlayClip2d(makeSelection);
                ++rollState;
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                --rollState;
            }
            break;
        case ERollState.Class:
            if (up)
            {
                PlayerData.sData.playerClass -= 2;
                if (PlayerData.sData.playerClass < EPlayerClass.Fighter)
                {
                    PlayerData.sData.playerClass += 8;
                }
                Utils.PlayClip2d(moveSelection);
            }
            else if (down)
            {
                PlayerData.sData.playerClass += 2;
                if (PlayerData.sData.playerClass > EPlayerClass.Shepherd)
                {
                    PlayerData.sData.playerClass -= 8;
                }
                Utils.PlayClip2d(moveSelection);
            }
            else if (left || right)
            {
                PlayerData.sData.playerClass = (EPlayerClass)((int)PlayerData.sData.playerClass ^ 1);
                Utils.PlayClip2d(moveSelection);
            }
            else if (accept)
            {
                PlayerObject.LoadSkills();

                RollStats();
                // skillsAfterRollStats is now set by RollStats()

                ++rollState;
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                --rollState;
            }
            break;
        case ERollState.Skills:
            {
                PlayerObject.ClassData data = PlayerObject.classData[(int)PlayerData.sData.playerClass]; 
                byte[] skills = data.skills[skillRollIndex];
            
                if (left || right)
                {
                    // across the row, when the row has a second choice: the last one of an odd count is alone, and
                    // went out of range (fix 467)
                    if ((skillChoiceIndex ^ 1) < skills.Length)
                    {
                        Utils.PlayClip2d(moveSelection);
                        skillChoiceIndex ^= 1;
                    }
                }
                else if (up)
                {
                    Utils.PlayClip2d(moveSelection);
                    skillChoiceIndex -= 2;
                    if (skillChoiceIndex < 0)
                    {
                        skillChoiceIndex += skills.Length;
                    }
                }
                else if (down)
                {
                    Utils.PlayClip2d(moveSelection);
                    skillChoiceIndex += 2;
                    if (skillChoiceIndex >= skills.Length)
                    {
                        skillChoiceIndex -= skills.Length;
                    }
                }
                else if (accept)
                {
                    Utils.PlayClip2d(diceRoll);
                    byte chosenSkill = skills[skillChoiceIndex];
                    // Increase the skill
                    IncreaseSkill(chosenSkill);
                    ++skillRollIndex;
                    skillChoiceIndex = 0;
                    if (skillRollIndex == 5 || data.skills[skillRollIndex].Length == 0)
                    {
                        ++rollState;
                    }
                }
                else if (cancelPressedThisFrame)
                {
                    Utils.PlayClip2d(cancelSelection);
                    // Restore all skills to the state after RollStats()
                    System.Array.Copy(skillsAfterRollStats, PlayerData.sData.skill, skillsAfterRollStats.Length);
                    // Reset skill selection state - find first multi-choice screen
                    FindFirstMultiChoiceSkillScreen();
                    skillChoiceIndex = 0;
                    // Go back to Class (skip Stats)
                    rollState = ERollState.Class;
                }
            }
            break;
        case ERollState.Portrait:
            if (up || left)
            {
                Utils.PlayClip2d(moveSelection);
                PlayerData.sData.portrait = (PlayerData.sData.portrait + 4) % 5;
            }
            else if (down || right)
            {
                Utils.PlayClip2d(moveSelection);
                PlayerData.sData.portrait = (PlayerData.sData.portrait + 1) % 5;
            }
            else if (accept)
            {
                Utils.PlayClip2d(makeSelection);
                ++rollState;
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                // Restore all skills to the state after RollStats()
                System.Array.Copy(skillsAfterRollStats, PlayerData.sData.skill, skillsAfterRollStats.Length);
                // Reset skill selection state - find first multi-choice screen
                FindFirstMultiChoiceSkillScreen();
                skillChoiceIndex = 0;
                --rollState;
            }
            break;
        case ERollState.Difficulty:
            if (up || down)
            {
                Utils.PlayClip2d(moveSelection);
                PlayerData.sData.easy = !PlayerData.sData.easy;
            }
            else if (accept)
            {
                Utils.PlayClip2d(makeSelection);
                ++rollState;
#if UNITY_EDITOR
                EditorApplication.ExecuteMenuItem("Window/General/Game");
#endif
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                --rollState;
            }
            break;
        case ERollState.Name:
            break;
        case ERollState.Keep:
            if (up || down)
            {
                Utils.PlayClip2d(moveSelection);
                keepChar = !keepChar;
            }
            // not the Enter that confirmed the name: the on-screen keyboard takes it from IMGUI, which may come a frame
            // before the Input System reports it here (fix 468)
            if (accept && Time.frameCount > keepAskedFrame + 1)
            {
                if (keepChar)
                {
                    Utils.PlayClip2d(startGame);
                    ++rollState;
                }
                else
                {
                    Utils.PlayClip2d(cancelSelection);
                    // try again
                    rollState = ERollState.Sex;

                    // reset character
                    ProposeFirst();
                    PlayerData.sData.playerClass = EPlayerClass.Fighter;
                    for (int i = 0; i < 20; ++i)
                    {
                        PlayerData.sData.skill[i] = 0;
                    }
                    PlayerData.sData.strength = 0;
                    PlayerData.sData.intellect = 0;
                    PlayerData.sData.dexterity = 0;
                    PlayerData.sData.portrait = 0;
                    PlayerData.sData.playerName = "";
                    PlayerData.sData.easy = false;
                    
                    keepChar = true;
                }
            }
            else if (cancelPressedThisFrame)
            {
                Utils.PlayClip2d(cancelSelection);
                --rollState;
            }
            break;
        case ERollState.Done:
            fadeAlpha += Time.deltaTime;
            if (fadeAlpha > 1.0f)
            {
                Skills.ManaAdvanced(refill: true);
                
                // the sex and the hand the next creation proposes first
                RememberLastPlayed();
                
                wasCancelled = false; // Character creation completed successfully
                Destroy(gameObject);
            }
            break;
        }
    }

    private int screenX(int x)
    {
        return Screen.width * x / 320;
    }

    private int screenY(int y)
    {
        return Screen.height * y / 200;
    }

    private void GuiLabel(int x, int y, string text, GUIStyle textStyle)
    {
        GUI.Label(new Rect(screenX(x), screenY(y), 400, 100), text, textStyle);
    }

    private void GuiLabel(int x, int y, int w, int h, string text, GUIStyle textStyle)
    {
        GUI.Label(new Rect(screenX(x), screenY(y), screenX(w), screenY(h)), text, textStyle);
    }

    private static Texture2D boxTex;
    private static Texture2D yellowBoxTex;

    private void GuiBlackBox(int x1, int x2, int y1, int y2)
    {
        if (boxTex == null)
        {
            boxTex = new Texture2D(1, 1);
            boxTex.SetPixel(0, 0, new Color(0.0f, 0.0f, 0.0f, 1.0f));
            boxTex.Apply();
        }
        int x = screenX(x1);
        int y = screenY(y1);
        int w = screenX(x2) - screenX(x1);
        int h = screenY(y2) - screenY(y1);
        GUI.DrawTexture(new Rect(x, y, w, h), boxTex, ScaleMode.StretchToFill);
    }

    private void GuiYellowBox(int x1, int x2, int y1, int y2)
    {
        if (yellowBoxTex == null)
        {
            yellowBoxTex = new Texture2D(1, 1);
            // Gold/bronze color matching the UI borders (more muted than bright yellow)
            yellowBoxTex.SetPixel(0, 0, new Color(0.6f, 0.4f, 0.1f, 1.0f));
            yellowBoxTex.Apply();
        }
        int x = screenX(x1);
        int y = screenY(y1);
        int w = screenX(x2) - screenX(x1);
        int h = screenY(y2) - screenY(y1);
        GUI.DrawTexture(new Rect(x, y, w, h), yellowBoxTex, ScaleMode.StretchToFill);
    }

    private void GuiButton(int x, int y, string text, bool selected)
    {
        int sx = screenX(x);
        int sy = screenY(y);
        int w = screenX(67);
        int h = screenY(16);

        GUI.DrawTexture(new Rect(sx,  sy, w, h), UiScale.PixelArtTexture(buttons[0], w, h), ScaleMode.StretchToFill);
        GUI.DrawTexture(new Rect(sx, sy, w, h), UiScale.PixelArtTexture(buttons[selected ? 2 : 1], w, h), ScaleMode.StretchToFill, true);
        GuiBlackBox(x + 2, x + 66, y, y + 1);
        GuiBlackBox(x + 2, x + 66, y + 14, y + 15);
        GuiBlackBox(x + 1, x + 2, y + 1, y + 14);
        GuiBlackBox(x + 66, x + 67, y + 1, y + 14);
        GUI.Label(new Rect(sx, sy, w, h), text, selected ? selectedButtonStyle : buttonStyle);
    }

    private Rect ButtonRect(int x, int y)
    {
        return new Rect(screenX(x), screenY(y), screenX(67), screenY(16));
    }

    // Set by Update() for the frame: the pointer moved, or one of its buttons went down, with the mouse and keyboard in use.
    // Only then does the button under it take the selection, so a pointer resting on a button does not take it back,
    // the frame after, from every arrow key (as FrontEnd.PointerTakesSelection() on the title menu).
    private bool pointerTakesSelection;
    private Vector2 lastPointer = new Vector2(float.NaN, float.NaN);

    private bool PointerTakesSelection()
    {
        Mouse m = Mouse.current;
        if (m == null || GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return false;
        }
        Vector2 now = m.position.ReadValue();
        bool moved = (now - lastPointer).sqrMagnitude > 0.25f || float.IsNaN(lastPointer.x);
        lastPointer = now;
        return moved || m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame;
    }

    /// <summary>
    /// True when the pointer is in rect and takes the selection this frame. The selection is then lit and
    /// described whatever moved it last, the pointer or the arrows; Enter and A take it, a click takes the button
    /// it is on.
    /// </summary>
    private bool PointerSelects(Rect rect, Vector2 mouseGui) => pointerTakesSelection && rect.Contains(mouseGui);

    private void PointerSelect<T>(ref T selection, T value)
    {
        if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(selection, value))
        {
            selection = value;
            Utils.PlayClip2d(moveSelection);
        }
    }

    private void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.CreateCharacter;

        labelStyle.fontSize = Screen.height / 20;
        highlightedLabelStyle.fontSize = labelStyle.fontSize;
        buttonStyle.fontSize = Screen.height / 20;
        selectedButtonStyle.fontSize = buttonStyle.fontSize;
        descriptionStyle.fontSize = Screen.height / 30;

        GuiInput.RegisterBlockingRect(Screen.safeArea);
        GUI.DrawTexture(Screen.safeArea, UiScale.PixelArtTexture(background, Screen.safeArea.width, Screen.safeArea.height, backgroundCanvas),
            ScaleMode.StretchToFill, false);

        Vector2 mouseGui = Event.current != null ? GuiInput.PointerPosition(Event.current) : Vector2.zero;

        switch (rollState)
        {
        case ERollState.Sex:
            GuiLabel(200, 75, "Choose character sex:", labelStyle);
            // the sex proposed first on top
            bool femaleOnTop = femaleFirst;
            if (PointerSelects(ButtonRect(207, 93), mouseGui))
                PointerSelect(ref PlayerData.sData.female, femaleOnTop);
            else if (PointerSelects(ButtonRect(207, 113), mouseGui))
                PointerSelect(ref PlayerData.sData.female, !femaleOnTop);
            GuiButton(207, 93, femaleOnTop ? "Female" : "Male", PlayerData.sData.female == femaleOnTop);
            GuiButton(207, 113, femaleOnTop ? "Male" : "Female", PlayerData.sData.female != femaleOnTop);
            GuiLabel(170, 160, 140, 40, "Gender has no effect on your character\u2019s strength or abilities.", descriptionStyle);
            break;
        case ERollState.Handedness:
            GuiLabel(200, 75, "Select handedness:", labelStyle);
            // the hand proposed first on top
            if (PointerSelects(ButtonRect(207, 93), mouseGui))
                PointerSelect(ref PlayerData.sData.leftHanded, leftFirst);
            else if (PointerSelects(ButtonRect(207, 113), mouseGui))
                PointerSelect(ref PlayerData.sData.leftHanded, !leftFirst);
            GuiButton(207, 93, leftFirst ? "Left" : "Right", PlayerData.sData.leftHanded == leftFirst);
            GuiButton(207, 113, leftFirst ? "Right" : "Left", PlayerData.sData.leftHanded != leftFirst);
            GuiLabel(170, 160, 140, 40, "Determines which hand you use to hold your primary weapon, and which is your shield-hand.", descriptionStyle);
            break;
        case ERollState.Class:
            GuiLabel(200, 15, "Pick a class:", labelStyle);
            for (int i = 0; i < 8; ++i)
            {
                if (PointerSelects(ButtonRect(170 + 74 * (i & 1), 32 + 20 * (i / 2)), mouseGui))
                    PointerSelect(ref PlayerData.sData.playerClass, (EPlayerClass)i);
            }
            for (int i = 0; i < 8; ++i)
            {
                int x = 170 + 74 * (i & 1);
                int y = 32 + 20 * (i / 2);
                GuiButton(x, y, ((EPlayerClass)i).ToString(), i == (int)PlayerData.sData.playerClass);
            }
            GuiLabel(170, 130, 140, 60, classDescriptions[(int)PlayerData.sData.playerClass].Replace(" - ", "\u2014").Replace("'", "\u2019"), descriptionStyle);
            break;
        case ERollState.Skills:
            GuiLabel(200, 20, "Pick a skill:", labelStyle);
            PlayerObject.ClassData classData = PlayerObject.classData[(int) PlayerData.sData.playerClass];
            // Ensure skillRollIndex is within bounds
            if (skillRollIndex < 0 || skillRollIndex >= classData.skills.Count)
            {
                skillRollIndex = Mathf.Max(0, Mathf.Min(skillRollIndex, classData.skills.Count - 1));
            }
            byte[] skills = classData.skills[skillRollIndex];
            // Ensure skills array is valid
            if (skills != null && skills.Length > 0)
            {
                for (int i = 0; i < skills.Length; ++i)
                {
                    if (PointerSelects(ButtonRect(170 + 74 * (i & 1), 37 + 20 * (i / 2)), mouseGui))
                        PointerSelect(ref skillChoiceIndex, i);
                }
                for (int i = 0; i < skills.Length; ++i)
                {
                    int x = 170 + 74 * (i & 1);
                    int y = 37 + 20 * (i / 2);
                    GuiButton(x, y, ((ESkill)skills[i]).ToString(), i == skillChoiceIndex);
                }
                GuiLabel(170, 160, 140, 40, skillDescriptions[skills[skillChoiceIndex]], descriptionStyle);
            }
            break;
        case ERollState.Portrait:
            GuiLabel(200, 5, "Pick a look:", labelStyle);
            
            for (int i = 0; i < 5; ++i)
            {
                Texture2D tex = headsTex[(PlayerData.sData.female ? 5 : 0) + i];

                int texWidth = tex.width * 5 / 6;
                
                // Draw portrait
                Rect headRect = new Rect(screenX(217), screenY(20 + 35 * i), screenX(texWidth), screenY(tex.height));
                GUI.DrawTexture(headRect, UiScale.PixelArtTexture(tex, headRect.width, headRect.height));
            }
            
            // Second pass: draw highlight on top of the selected portrait, which the pointer takes as it moves
            for (int hi = 0; hi < 5; ++hi)
            {
                Texture2D ht = headsTex[(PlayerData.sData.female ? 5 : 0) + hi];
                int tw = ht.width * 5 / 6;
                Rect portraitR = new Rect(screenX(217), screenY(20 + 35 * hi), screenX(tw), screenY(ht.height));
                if (PointerSelects(portraitR, mouseGui))
                {
                    PointerSelect(ref PlayerData.sData.portrait, hi);
                    break;
                }
            }
            int borderIndex = PlayerData.sData.portrait;
            if (borderIndex >= 0 && borderIndex < 5)
            {
                int borderThickness = 2;
                int x = 217;
                int y = 20 + 35 * borderIndex;
                int w = headsTex[0].width * 5 / 6;
                int h = headsTex[0].height;
                
                // Draw gold border around selected portrait
                int borderX1 = x - borderThickness;
                int borderX2 = x + w + borderThickness;
                int borderY1 = y - borderThickness;
                int borderY2 = y + h + borderThickness;
                
                // Top border
                GuiYellowBox(borderX1, borderX2, borderY1, y);
                // Bottom border
                GuiYellowBox(borderX1, borderX2, y + h, borderY2);
                // Left border
                GuiYellowBox(borderX1, x, borderY1, borderY2);
                // Right border
                GuiYellowBox(x + w, borderX2, borderY1, borderY2);
            }
            break;
        case ERollState.Difficulty:
            GuiLabel(200, 75, "Choose difficulty:", labelStyle);
            if (PointerSelects(ButtonRect(207, 93), mouseGui))
                PointerSelect(ref PlayerData.sData.easy, false);
            else if (PointerSelects(ButtonRect(207, 113), mouseGui))
                PointerSelect(ref PlayerData.sData.easy, true);
            GuiButton(207, 93, "Standard", !PlayerData.sData.easy);
            GuiButton(207, 113, "Easy", PlayerData.sData.easy);
            GuiLabel(170, 160, 140, 60, "In easy mode, monsters and hostile characters are less dangerous and are easier to defeat than in standard mode.", descriptionStyle);
            break;
        case ERollState.Name:
            // Show virtual keyboard if not already visible
            if (KeyboardGUI.sKeyboard != null && !KeyboardGUI.sKeyboard.IsVisible())
            {
                float keyboardX = screenX(180);
                float keyboardY = screenY(80);
                KeyboardGUI.sKeyboard.Show(PlayerData.sData.playerName, (result) =>
                    {
                        PlayerData.sData.playerName = result;
                        Utils.PlayClip2d(makeSelection);
                        keepChar = true;
                        keepAskedFrame = Time.frameCount;
                        ++rollState;
                    },
                    null,
                    new Vector2(keyboardX, keyboardY),
                    "Name:",
                    false,
                    false, // allowCancel = false (can't cancel or enter empty string)
                    MaxPlayerNameLength);
            }
            break;
        case ERollState.Keep:
            GuiLabel(200, 75, "Keep this character?", labelStyle);
            if (PointerSelects(ButtonRect(207, 93), mouseGui))
                PointerSelect(ref keepChar, true);
            else if (PointerSelects(ButtonRect(207, 113), mouseGui))
                PointerSelect(ref keepChar, false);
            GuiButton(207, 93, "Yes", keepChar);
            GuiButton(207, 113, "No", !keepChar);
            break;
        case ERollState.Done:
            GuiLabel(200, 85, PlayerData.sData.playerName, labelStyle);
            GuiLabel(200, 100, "enters the abyss...", labelStyle);
            break;
        }
        if (rollState > ERollState.Sex)
        {
            GuiLabel(20, 20, PlayerData.sData.female ? "Female" : "Male", labelStyle);
        }

        if (rollState > ERollState.Class)
        {
            EStat governingStat = EStat.None;
            if (rollState == ERollState.Skills)
            {
                PlayerObject.ClassData classData = PlayerObject.classData[(int) PlayerData.sData.playerClass];
                byte[] skills = classData.skills[skillRollIndex];
                governingStat = skillGoverningStat[skills[skillChoiceIndex]];
            }
            GuiLabel(90, 20, PlayerData.sData.playerClass.ToString(), labelStyle);
            GuiLabel(90, 48, $"Strength: {PlayerData.sData.strength}", governingStat == EStat.Strength ? highlightedLabelStyle : labelStyle);
            GuiLabel(90, 66, $"Dexterity: {PlayerData.sData.dexterity}", governingStat == EStat.Dexterity ? highlightedLabelStyle : labelStyle);
            GuiLabel(90, 84, $"Intellect: {PlayerData.sData.intellect}", governingStat == EStat.Intellect ? highlightedLabelStyle : labelStyle);
            GuiLabel(90, 102, $"Vitality: {PlayerData.sData.vitality}", labelStyle);

            int y = 133;
            for (int i = 0; i < 20; ++i)
            {
                if (PlayerData.sData.skill[i] > 0)
                {
                    GuiLabel(30, y, $"{((ESkill)i)}: {PlayerData.sData.skill[i]}", labelStyle);
                    y += 10;
                }
            }
        }

        if (rollState > ERollState.Portrait)
        {
            Texture2D tex = buttons[(PlayerData.sData.female ? 22 : 17) + PlayerData.sData.portrait];
            Rect chosenRect = new Rect(screenX(34), screenY(48), screenX(tex.width) * 0.833f, screenY(tex.height));
            GUI.DrawTexture(chosenRect, UiScale.PixelArtTexture(tex, chosenRect.width, chosenRect.height));
        }

        if (rollState > ERollState.Name)
        {
            GuiLabel(50, 10, PlayerData.sData.playerName, labelStyle);
        }

        if (rollState == ERollState.Done)
        {
            Utils.DrawFade(fadeAlpha);
        }

        HandleCreateCharacterMouseClicks();
    }

    private void HandleCreateCharacterMouseClicks()
    {
        if (!GuiInput.IsLeftMouseDownGui)
            return;

        switch (rollState)
        {
        case ERollState.Sex:
            {
                // the sex proposed first is on top
                bool firstFemale = femaleFirst;
                if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(93), screenX(67), screenY(16))))
                {
                    ChooseSex(firstFemale);
                    Utils.PlayClip2d(makeSelection);
                    ++rollState;
                }
                else if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(113), screenX(67), screenY(16))))
                {
                    ChooseSex(!firstFemale);
                    Utils.PlayClip2d(makeSelection);
                    ++rollState;
                }
            }
            break;
        case ERollState.Handedness:
            {
                // the hand proposed first is on top
                bool firstLeft = leftFirst;
                if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(93), screenX(67), screenY(16))))
                {
                    ChooseHand(firstLeft);
                    Utils.PlayClip2d(makeSelection);
                    ++rollState;
                }
                else if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(113), screenX(67), screenY(16))))
                {
                    ChooseHand(!firstLeft);
                    Utils.PlayClip2d(makeSelection);
                    ++rollState;
                }
            }
            break;
        case ERollState.Class:
            for (int i = 0; i < 8; ++i)
            {
                int bx = 170 + 74 * (i & 1);
                int by = 32 + 20 * (i / 2);
                if (!GuiInput.TryConsumeClickInRect(new Rect(screenX(bx), screenY(by), screenX(67), screenY(16))))
                    continue;
                PlayerData.sData.playerClass = (EPlayerClass)i;
                PlayerObject.LoadSkills();
                RollStats();
                Utils.PlayClip2d(makeSelection);
                ++rollState;
                break;
            }
            break;
        case ERollState.Skills:
            {
                PlayerObject.ClassData data = PlayerObject.classData[(int)PlayerData.sData.playerClass];
                if (skillRollIndex < 0 || skillRollIndex >= data.skills.Count)
                    break;
                byte[] skills = data.skills[skillRollIndex];
                if (skills == null || skills.Length == 0)
                    break;
                for (int i = 0; i < skills.Length; ++i)
                {
                    int bx = 170 + 74 * (i & 1);
                    int by = 37 + 20 * (i / 2);
                    if (!GuiInput.TryConsumeClickInRect(new Rect(screenX(bx), screenY(by), screenX(67), screenY(16))))
                        continue;
                    skillChoiceIndex = i;
                    Utils.PlayClip2d(diceRoll);
                    byte chosenSkill = skills[skillChoiceIndex];
                    IncreaseSkill(chosenSkill);
                    ++skillRollIndex;
                    skillChoiceIndex = 0;
                    if (skillRollIndex == 5 || skillRollIndex >= data.skills.Count || data.skills[skillRollIndex].Length == 0)
                        ++rollState;
                    break;
                }
            }
            break;
        case ERollState.Portrait:
            for (int i = 0; i < 5; ++i)
            {
                Texture2D headTex = headsTex[(PlayerData.sData.female ? 5 : 0) + i];
                int texWidth = headTex.width * 5 / 6;
                Rect pr = new Rect(screenX(217), screenY(20 + 35 * i), screenX(texWidth), screenY(headTex.height));
                if (GuiInput.TryConsumeClickInRect(pr))
                {
                    PlayerData.sData.portrait = i;
                    Utils.PlayClip2d(makeSelection);
                    ++rollState;
                    break;
                }
            }
            break;
        case ERollState.Difficulty:
            if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(93), screenX(67), screenY(16))))
            {
                PlayerData.sData.easy = false;
                Utils.PlayClip2d(makeSelection);
                ++rollState;
#if UNITY_EDITOR
                EditorApplication.ExecuteMenuItem("Window/General/Game");
#endif
            }
            else if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(113), screenX(67), screenY(16))))
            {
                PlayerData.sData.easy = true;
                Utils.PlayClip2d(makeSelection);
                ++rollState;
#if UNITY_EDITOR
                EditorApplication.ExecuteMenuItem("Window/General/Game");
#endif
            }
            break;
        case ERollState.Keep:
            if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(93), screenX(67), screenY(16))))
            {
                keepChar = true;
                Utils.PlayClip2d(startGame);
                ++rollState;
            }
            else if (GuiInput.TryConsumeClickInRect(new Rect(screenX(207), screenY(113), screenX(67), screenY(16))))
            {
                Utils.PlayClip2d(cancelSelection);
                rollState = ERollState.Sex;
                ProposeFirst();
                PlayerData.sData.playerClass = EPlayerClass.Fighter;
                for (int i = 0; i < 20; ++i)
                    PlayerData.sData.skill[i] = 0;
                PlayerData.sData.strength = 0;
                PlayerData.sData.intellect = 0;
                PlayerData.sData.dexterity = 0;
                PlayerData.sData.portrait = 0;
                PlayerData.sData.playerName = "";
                PlayerData.sData.easy = false;
                keepChar = true;
            }
            break;
        }

        GuiInput.TryConsumeClickInPanel(Screen.safeArea);
    }
}
