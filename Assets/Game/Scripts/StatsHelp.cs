using UnityEngine;

/// <summary>
/// What each entry of the stats panel means, as the scroll beside it tells it (<see cref="HelpScroll"/>): the
/// printed manual's own sentences, trimmed of what repeats and of what this version does not have, with a few
/// lines of what the game does that the manual leaves out. Players today do not read the manual; the spell list
/// already brought one of its pages into the game.
/// </summary>
/// <remarks>
/// Every sentence was checked against the original's code and this one, so that none is false in play: the
/// manual is right on all twenty skills. Each skill also names its mantras: the group's, which the manual gives,
/// and its own, once a text that gives it has been read or heard, or it has been chanted at a shrine.
/// </remarks>
public static class StatsHelp
{
    /// <summary>The entries of the panel that have a text; the twenty skills follow <see cref="FirstSkill"/>.</summary>
    public enum EEntry
    {
        None,
        Class,
        Level,
        Strength,
        Dexterity,
        Intellect,
        Vitality,
        Mana,
        Experience,
        Condition,
        SkillPoints,
        FirstSkill
    }

    public static EEntry SkillEntry(int skill) => EEntry.FirstSkill + skill;

    public static bool IsSkill(EEntry entry) => entry >= EEntry.FirstSkill && entry < EEntry.FirstSkill + SkillCount;

    private const int SkillCount = 20;

    // The manual, p. 2: one line for each class.
    private static readonly string[] classLines =
    {
        "A warrior, trained in the military arts since youth.",
        "One born with the ability to cast spells.",
        "A traveling entertainer, perhaps a storyteller or a musician.",
        "A skilled craftsman, particularly with weapons and armor.",
        "A guardian of the woodlands, able in both combat and magic.",
        "A warrior who also has some grasp of the art of spellcasting.",
        "A woodsman, skilled at tracking, hunting and fighting.",
        "A resourceful sheep-tender, often a jack-of-all-trades."
    };

    // The manual, p. 18.
    private const string AttributeRange = "The maximum score for any attribute is 30, and the minimum is 12.";

    // The twenty skills, in the order of ESkill: the manual's page 30, with what its other pages add. Where a
    // sentence says what the game does beyond the manual, the code it was read in is named.
    private static readonly string[] skillTexts =
    {
        // Attack: UW.EXE 0x25406 (DoPlayerWeapon, COMBAT.C) adds half of it to the blow.
        "Your general fighting ability. It provides a bonus to your chance to hit when attacking.",
        "Your ability to defend yourself in combat. It provides a penalty to foes who are trying to strike you.",
        "Training in unarmed combat. It provides a bonus both to your chance to hit and to damage when attacking with only your fist.",
        "Training in swordsmanship. It increases your chance of defending against attack, and gives a bonus to hit with swords "
            + "and daggers. Daggers can be readied swiftly, but inflict only light damage.",
        "Training in the use of axes. It increases your ability to defend against attack, and gives a bonus to hit with any axe. "
            + "Axes do more damage than swords, but take longer to ready; the battle axe is the most damaging weapon, enchanted ones aside.",
        "Training in the use of blunt weapons. It increases your defense against attacks, and gives a bonus to hit with a mace "
            + "or cudgel.",
        // Missile: p. 22-23; Boulder breaks into sling stones.
        "Training in the use of missile weapons. It increases the damage you inflict with bows, crossbows and slings. Bows use "
            + "arrows, crossbows bolts, slings bullets: without the right ammunition you can't attack. When the power gem is green "
            + "your shot is ready; there is no bonus for delaying it further. Sling bullets are easy to find: you can always make "
            + "more by breaking a boulder.",
        // Mana: the regeneration is the original's world tick (PLAYTIME.C) and Magic.Update().
        "Your ability to manipulate magical energy. It increases your maximum number of Mana points, and helps your Mana come back "
            + "over time.",
        "The ability to correctly identify an item: it improves what you learn by Looking at an object. Enchanted items don't "
            + "look any different than ordinary ones; if you don't learn much the first time you Look at one, try again when your "
            + "lore skill goes up.",
        "The study of spells. It improves the likelihood of a spell being successfully cast. A failed attempt may backfire, "
            + "especially if your casting skill is low; a backfire damages the caster.",
        "The ability to disable a trap: it disarms the traps you find.",
        "Training which heightens your perceptions. It increases your chance of detecting hidden doors and traps, and is applied "
            + "automatically whenever you Look at something.",
        "The ability to perceive animal tracks: it tells you when creatures are near. {Track}",
        // Sneak: the last sentence is mod 170's perception, a creature that hears without seeing goes to look.
        "The ability to move quietly. It automatically reduces the noise you make, making it less likely that creatures will "
            + "notice you. An alerted creature can come closer to investigate the noise.",
        // Repair: UW.EXE 0x748c4 (repair_item, WORLDEV.C) makes noise and takes the time; Anvil does the same.
        "The ability to fix weapons and armor. It increases your chance of using an anvil to repair items successfully. It is "
            + "possible to ruin something by attempting to repair it; repairs also take time, and the noise attracts attention.",
        "Knack of making friends. It increases your chances of obtaining a good deal when bartering.",
        "The ability to use lock-picking tools. It increases your chances of using a lockpick to open a locked door or chest.",
        // Acrobat: the sprint is this version's own (PlayerObject.SprintDrainTime()).
        "The ability to move with grace. It reduces damage taken from falls and collisions. It also lets you sprint longer, and "
            + "recover sooner.",
        "Training in perceiving the value of goods. It helps you evaluate a deal offered you in barter: choose \"I must think "
            + "about this deal\" and its accuracy depends upon your appraise skill.",
        "Training in endurance swimming. It postpones drowning: how long you can swim depends on this skill and on how much you "
            + "carry. When you tire, the screen blinks blue as you sink, and your Vitality drops."
    };

    /// <summary>The entry's heading, as the scroll writes it.</summary>
    public static string Heading(EEntry entry)
    {
        PlayerData data = PlayerData.sData;
        switch (entry)
        {
        case EEntry.Class:
            return data != null ? data.playerClass.ToString() : "Class";
        case EEntry.SkillPoints:
            return "Skill points";
        default:
            if (IsSkill(entry))
            {
                return ((ESkill)(entry - EEntry.FirstSkill)).ToString();
            }

            return entry.ToString();
        }
    }

    /// <summary>A short line under the heading: the attribute that governs a skill, the manual's tag; else none.</summary>
    public static string Tag(EEntry entry)
    {
        if (IsSkill(entry))
        {
            return AttributeName(GoverningAttribute((ESkill)(entry - EEntry.FirstSkill))) + " skill";
        }

        return entry switch
        {
            EEntry.Strength => "ST",
            EEntry.Dexterity => "DX",
            EEntry.Intellect => "INT",
            _ => null
        };
    }

    /// <summary>The body of the entry's text, its bindings written in.</summary>
    public static string Body(EEntry entry)
    {
        string text;
        switch (entry)
        {
        case EEntry.Class:
            int c = PlayerData.sData != null ? (int)PlayerData.sData.playerClass : 0;
            text = c >= 0 && c < classLines.Length ? classLines[c] : "";
            break;
        case EEntry.Level:
            text = "As you gain experience you rise in level, up to the 16th. As a higher-level character you become harder to "
                + "kill (your Vitality rises) and you qualify to cast more powerful spells: your level, halved and rounded up, must "
                + "equal or exceed the Circle of the spell. You always qualify for a skill bonus after you gain a new level.";
            break;
        // The three attributes: the manual's tags of p. 30 say what each governs. What else they do, from the original's
        // UW.EXE 0x81305 (player_compute, SKILLS.C) and 0x25406 (DoPlayerWeapon, COMBAT.C), the same in this version.
        case EEntry.Strength:
            text = "Your strength. It governs Attack, Defense, Unarmed, Sword, Axe, Mace and Missile. It sets how much you can "
                + "carry, adds to your Vitality at every level, and adds to the damage of your blows.\n\n" + AttributeRange;
            break;
        case EEntry.Dexterity:
            text = "Your dexterity or quickness. It governs Traps, Search, Track, Sneak, Repair, Charm, Picklock, Acrobat, "
                + "Appraise and Swimming. It also adds a little to your chance to hit.\n\n" + AttributeRange;
            break;
        case EEntry.Intellect:
            text = "How smart your character is. It governs Mana, Lore and Casting. Your maximum Mana grows with both your "
                + "Intellect and your Mana skill.\n\n" + AttributeRange;
            break;
        case EEntry.Vitality:
            text = "The first number is your current Vitality, the second your maximum; when it reaches zero, you die. To regain "
                + "lost Vitality, sleep or cast healing magic: Lesser Heal, Heal and Greater Heal. If the Vitality flask turns "
                + "green, you are poisoned: poison gradually saps your vitality. One solution is an antidote potion, but the "
                + "resourceful adventurer can find other solutions.";
            break;
        case EEntry.Mana:
            text = "A measure of your magical energy: when you are out of Mana points, you can't cast spells. The cost of a spell "
                + "is triple its Circle, so a spell of the First Circle costs 3 Mana. A failed attempt to cast a spell uses no "
                + "Mana. Sleep restores it.";
            break;
        case EEntry.Experience:
            text = "Experience points are scored for exploring the Abyss, for slaying creatures which oppose you, and for "
                + "accomplishing other noble tasks. With enough of them you rise in level, and qualify for a skill increase at a "
                + "shrine.";
            break;
        // The last two sentences: UW.EXE 0x81f8f (player_sleep, SKILLS.C) gives a full rest only on a bedroll and fed, and
        // the sleep key sleeps on one carried (0x82345, player_key_sleep); Sleeping does the same.
        case EEntry.Condition:
            text = "If you are hungry or tired, consider eating or sleeping. To sleep, {Sleep}, or use a bedroll: your sleep will "
                + "be more restful. If you sleep on an empty stomach, you will recover fewer points. You will also sleep poorly if "
                + "too close to the lairs of beasts, and they might surprise you in your sleep. Spells fade during sleep, and may "
                + "have to be re-cast when you wake up.\n\n"
                + "The sleep uses a bedroll by itself if you carry one; without one, it is never fully restful.";
            break;
        // The last two sentences: UW.EXE 0x816fd (mantra_advance, SKILLS.C) and 0x814e1 (get_skill); Skills.AdvanceSkills()
        // and CanAdvanceSkill().
        case EEntry.SkillPoints:
            text = "Skills rise only through study and deep reflection: visit an ankh shrine, talk to it and chant a Mantra. You "
                + "need a skill point for it, and you gain one with every new level, and sometimes between levels. Three Mantras "
                + "are commonly known: Summ Ra improves some of your attack skills, Mu Ahm some of your magic skills, Om Cah some "
                + "of your other skills. As you explore, you will learn Mantras that improve a single skill dramatically.\n\n"
                + "Summ Ra draws from the Strength skills, Mu Ahm from the Intellect skills, Om Cah from the Dexterity skills. A "
                + "skill never rises above twice the attribute that governs it, nor above 30, and it rises faster while it is "
                + "below that attribute.";
            break;
        default:
            text = IsSkill(entry) ? skillTexts[entry - EEntry.FirstSkill] : "";
            break;
        }

        return WriteBindings(text);
    }

    /// <summary>The whole text of the scroll under the heading: the body, and for a skill its two mantra lines.</summary>
    public static string Text(EEntry entry)
    {
        string body = Body(entry);
        if (IsSkill(entry))
        {
            Mantras(entry, out string generic, out string own);
            body += $"\n\nGeneric mantra: <b>{generic}</b>\nSkill mantra: <b>{own}</b>";
        }

        return body;
    }

    /// <summary>
    /// The two mantra lines that end a skill's text: the group's, always, and its own, or "unknown" while the player
    /// has not found it.
    /// </summary>
    public static void Mantras(EEntry entry, out string generic, out string own)
    {
        ESkill skill = (ESkill)(entry - EEntry.FirstSkill);
        generic = GoverningAttribute(skill) switch
        {
            0 => "Summ Ra",
            2 => "Mu Ahm",
            _ => "Om Cah"
        };
        own = IsMantraKnown(skill) ? MantraOf(skill) : "unknown";
    }

    /// <summary>The skill's own mantra, from the strings file: block 2 lists them from 0x33 in the skills' order
    /// (UW.EXE 0x816fd, mantra_advance, SKILLS.C), so a translated file carries them.</summary>
    private static string MantraOf(ESkill skill)
    {
        return StringLoader.GetString(2, 0x33 + (int)skill).Trim().ToUpperInvariant();
    }

    /// <summary>0 strength, 1 dexterity, 2 intelligence: the original's prime() (SKILLS.C), Attack to Missile, Mana to
    /// Casting, and the rest.</summary>
    private static int GoverningAttribute(ESkill skill)
    {
        if (skill < ESkill.Mana)
        {
            return 0;
        }

        return skill < ESkill.Traps ? 2 : 1;
    }

    private static string AttributeName(int attribute) => attribute switch
    {
        0 => "Strength",
        2 => "Intellect",
        _ => "Dexterity"
    };

    /// <summary>The player's own keys and buttons for {Sleep} and {Track}, never the defaults.</summary>
    private static string WriteBindings(string text)
    {
        if (text.IndexOf('{') < 0)
        {
            return text;
        }

        bool pad = GameInput.LastActiveDevice == GameInputDevice.Gamepad;
        string sleep;
        string track;
        if (pad)
        {
            sleep = "hold " + GameBindings.PadText(GameActions.PadWorld.Sleep);
            track = "Press " + GameBindings.PadText(GameActions.PadWorld.Track) + " to use it.";
        }
        else
        {
            sleep = GameBindings.IsBound(GameActions.KeysWorld.Sleep) ? "press " + GameBindings.KeyText(GameActions.KeysWorld.Sleep) : "sleep";
            track = GameBindings.IsBound(GameActions.KeysWorld.Track) ? "Press " + GameBindings.KeyText(GameActions.KeysWorld.Track) + " to use it." : "";
        }

        return text.Replace("{Sleep}", sleep).Replace("{Track}", track).TrimEnd();
    }

    // ---- The skills' own mantras, as the player learns them ----------------------------------------------------

    private readonly struct MantraText
    {
        public readonly int block;
        public readonly int index;
        public readonly ESkill skill;

        public MantraText(int block, int index, ESkill skill)
        {
            this.block = block;
            this.index = index;
            this.skill = skill;
        }
    }

    /// <summary>
    /// Every text that gives a skill's mantra, searched for each mantra in every block of the strings file: scrolls
    /// and books (block 3), writings (block 8) and conversations (block 0x0e00 + the conversation). Each lies in a
    /// level or is said by someone the player can meet.
    /// </summary>
    private static readonly MantraText[] mantraTexts =
    {
        new(3, 33, ESkill.Attack),
        new(3, 34, ESkill.Search),
        new(3, 35, ESkill.Charm),
        new(3, 36, ESkill.Appraise),
        new(3, 68, ESkill.Track),
        new(3, 70, ESkill.Acrobat),
        new(3, 71, ESkill.Swimming),
        new(3, 128, ESkill.Picklock),
        new(3, 129, ESkill.Sneak),
        new(3, 131, ESkill.Traps),
        new(3, 133, ESkill.Lore),
        new(3, 174, ESkill.Mana),
        new(3, 175, ESkill.Casting),
        new(8, 139, ESkill.Unarmed),
        new(8, 140, ESkill.Defense),
        new(0x0e02, 8, ESkill.Repair),
        // the same four lines in four conversations
        new(0x0e92, 33, ESkill.Sword), new(0x0e92, 34, ESkill.Axe), new(0x0e92, 35, ESkill.Mace), new(0x0e92, 36, ESkill.Missile),
        new(0x0e93, 33, ESkill.Sword), new(0x0e93, 34, ESkill.Axe), new(0x0e93, 35, ESkill.Mace), new(0x0e93, 36, ESkill.Missile),
        new(0x0e94, 33, ESkill.Sword), new(0x0e94, 34, ESkill.Axe), new(0x0e94, 35, ESkill.Mace), new(0x0e94, 36, ESkill.Missile),
        new(0x0e95, 33, ESkill.Sword), new(0x0e95, 34, ESkill.Axe), new(0x0e95, 35, ESkill.Mace), new(0x0e95, 36, ESkill.Missile),
    };

    /// <summary>Whether a text of the strings file gives a skill's mantra: the writings ask before they watch.</summary>
    public static bool GivesMantra(int block, int index)
    {
        foreach (MantraText text in mantraTexts)
        {
            if (text.block == block && text.index == index)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Learns the mantra a text just read or heard gives, if any.</summary>
    public static void LearnMantrasFromText(int block, int index)
    {
        foreach (MantraText text in mantraTexts)
        {
            if (text.block == block && text.index == index)
            {
                LearnMantra(text.skill);
            }
        }
    }

    /// <summary>A skill's mantra is known: read, heard, or chanted at a shrine.</summary>
    public static void LearnMantra(ESkill skill)
    {
        PlayerData data = PlayerData.sData;
        if (data == null)
        {
            return;
        }

        EnsureKnownMantras(data);
        if (!data.knownMantras[(int)skill])
        {
            data.knownMantras[(int)skill] = true;
            mantraAnnouncements.Add(skill);
            Debug.Log($"[StatsHelp] mantra learned: {skill}");
        }
    }

    /// <summary>Mantras just learned, to be told once no conversation is running.</summary>
    private static readonly System.Collections.Generic.List<ESkill> mantraAnnouncements = new();

    /// <summary>
    /// Tells the mantras just learned in the message scroll, as a spell that joins the spell list is told. In a
    /// conversation the lines come one by one with a pause, so the message waits for its end, not to come before
    /// the line that gave the mantra.
    /// </summary>
    public static void AnnounceMantras()
    {
        if (mantraAnnouncements.Count == 0 || Conversations.runningConversation != null)
        {
            return;
        }

        foreach (ESkill skill in mantraAnnouncements)
        {
            Messages.Add($"{MantraOf(skill)}, the mantra of {skill}, has been added to your skills.");
        }

        mantraAnnouncements.Clear();
    }

    /// <summary>A load or a new game: what the game left was learned in another.</summary>
    public static void ForgetAnnouncements()
    {
        mantraAnnouncements.Clear();
    }

    private static bool IsMantraKnown(ESkill skill)
    {
        PlayerData data = PlayerData.sData;
        return data != null && data.knownMantras != null && (int)skill < data.knownMantras.Length && data.knownMantras[(int)skill];
    }

    /// <summary>An older save has none, and JsonUtility may give an empty array.</summary>
    public static void EnsureKnownMantras(PlayerData data)
    {
        if (data.knownMantras == null || data.knownMantras.Length != SkillCount)
        {
            bool[] known = new bool[SkillCount];
            if (data.knownMantras != null)
            {
                for (int i = 0; i < Mathf.Min(SkillCount, data.knownMantras.Length); i++)
                {
                    known[i] = data.knownMantras[i];
                }
            }

            data.knownMantras = known;
        }
    }
}
