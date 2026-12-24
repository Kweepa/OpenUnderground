using UnityEngine;

/// <summary>
/// What each entry of the stats panel means, as the scroll beside it tells it (<see cref="HelpScroll"/>): the
/// printed manual's own sentences, word for word, with a few lines of what the game does that the manual leaves
/// out. Players today do not read the manual; the spell list already brought one of its pages into the game.
/// </summary>
/// <remarks>
/// The manual's sentences are kept whole, or cut at a clause with only its first letter raised; a sentence that is
/// not true in this game is left out, and the few that had to be reworded say so beside them. Every sentence was
/// checked against the original's code and this one, so that none is false in play: the manual is right on all
/// twenty skills. Each skill also names its mantras: the group's, which the manual gives, and its own, once a text
/// that gives it has been read or heard, or it has been chanted at a shrine.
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
    private const string AttributeRange = "The maximum score for any attribute is 30, and the minimum (for player characters) is 12.";

    // The twenty skills, in the order of ESkill: the manual's page 30 word for word, then the sentences its other
    // pages give on the skill. A sentence of ours, where the manual says nothing, has the code it was read in named.
    private static readonly string[] skillTexts =
    {
        "Your general fighting ability. This skill provides a bonus to your chance to hit when attacking.",
        "Your ability to defend yourself in combat. This skill provides a penalty to foes who are trying to strike you.",
        "Training in unarmed combat. This skill provides a bonus both to your chance to hit and to damage when attacking with only "
            + "your fist.",
        // Sword: p. 30, 23.
        "Training in swordsmanship. This skill increases your chance of defending against attack and provides a bonus to your "
            + "chance to hit when striking with swords and daggers. Daggers can be readied swiftly, but inflict only light damage.",
        // Axe: p. 30, 23.
        "Training in the use of axes. This skill increases your ability to defend against attack and provides a bonus to hit when "
            + "attacking with any form of axe. Axes do more damage than swords, but take longer to ready. The battle axe is the most "
            + "damaging weapon in the game (excluding enchanted or special weapons).",
        "Training in the use of blunt weapons. This skill increases your defense against attacks, and gives a bonus to hit when "
            + "using a mace or cudgel.",
        // Missile: p. 30, 22, 23; "When the power gem is green" stands for the manual's "When it is green", the gem named in
        // the sentence before. Boulder breaks into sling stones.
        "Training in the use of missile weapons. This skill increases the damage you inflict in attacks using bows, crossbows, "
            + "and slings. If you don't have the right type of projectile for the weapon, you can't attack. (Bows use arrows, "
            + "crossbows use bolts, and slings use bullets.) When the power gem is green, your missile weapon is ready to shoot - "
            + "unlike other attacks, there is no bonus for delaying your shot further. Sling bullets are easy to find. (You can "
            + "always make more by breaking a boulder.)",
        // Mana: the last sentence is ours; the regeneration is the original's world tick (PLAYTIME.C) and Magic.Update().
        "Your ability to manipulate magical energy. This skill increases your maximum number of Mana points. It also helps your "
            + "Mana come back over time.",
        // Lore: p. 30, 27.
        "The ability to correctly identify an item. This skill improves the accuracy of the information gained by Looking at an "
            + "object. Note that enchanted items don't look any different than ordinary ones. If your lore skill is high enough, "
            + "you may be able to determine an item's magical function when you Look at it. If you suspect an item is enchanted, "
            + "but don't learn much the first time you Look at it, try again when your lore skill goes up.",
        // Casting: p. 30, 26; left out between the two sentences of p. 26, "You don't use up Mana points - you just waste some
        // time.": a failure takes no time, in the original either (cast_spell, RUNES.C).
        "The study of spells. This skill improves the likelihood of a spell being successfully cast. In general, a failed attempt "
            + "to cast a spell has no effect. However, a failed spellcasting attempt may backfire (especially if your casting "
            + "level is low). A backfire damages the caster.",
        "The ability to disable a trap. This skill disarms traps you find.",
        "Training which heightens your perceptions. This skill increases your chance of detecting hidden doors and traps. This "
            + "skill is applied automatically whenever you Look at something.",
        // Track: the key is ours, the reference card's F9.
        "The ability to perceive animal tracks. This skill tells you when creatures are near. {Track}",
        // Sneak: the last two sentences are ours, mod 170's perception: a creature that hears without seeing goes to look;
        // and that it hides the noise and not the sight, as the spells' lines say (the user's request, 14 December 2026).
        "The ability to move quietly. This skill automatically reduces the noise you make, making it less likely that creatures "
            + "will notice you. An alerted creature can come closer to investigate the noise. You can creep up on a foe unheard, "
            + "though it can still see you unless Conceal, Invisibility or the dark hide you.",
        // Repair: p. 30, 25. UW.EXE 0x748c4 (repair_item, WORLDEV.C) makes the noise and takes the time; Anvil does the same.
        "The ability to fix weapons and armor. This skill increases your chance of using an anvil to repair items successfully. "
            + "Success depends upon your repair skill level - it is possible to ruin something by attempting to repair it! "
            + "Repairs also take time, and the noise attracts attention.",
        "Knack of making friends. This skill increases your chances of obtaining a good deal when bartering.",
        "The ability to use lock-picking tools. This skill increases your chances of using a lockpick to open a locked door or "
            + "chest.",
        // Acrobat: "with walls" and the last sentence are ours: a creature's blow is not a collision, walls are
        // (PlayerObject.StrikeWall()); the sprint is this version's own (PlayerObject.SprintDrainTime()).
        "The ability to move with grace. This skill reduces damage taken from falls and collisions with walls. It also lets "
            + "you sprint longer, and recover sooner.",
        // Appraise: p. 30, 25.
        "Training in perceiving the value of goods. This skill aids you in correctly evaluating a deal offered you in barter. To "
            + "avoid making bad offers, or getting a really bad deal, you may wish to evaluate the relative values of the items "
            + "being offered. To do this, click on a line that says something like \"I must think about this deal.\" The accuracy "
            + "of the evaluation depends upon your appraise skill.",
        // Swimming: p. 30, 21.
        "Training in endurance swimming. This skill postpones drowning. All characters can swim, but only for a limited time "
            + "(the actual amount of time is determined by your character's swimming skill and encumbrance level). As your "
            + "character tires, the screen blinks blue as you sink and begin to drown. Your Vitality level will begin to drop; "
            + "when it reaches zero, your character dies."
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
        // Level: p. 20, 26, 20.
        case EEntry.Level:
            text = "At the start of the game, you are a first-level character. As you gain experience, however, you will rise to "
                + "second level, third level and beyond (to a maximum of 16th level). As a higher-level character, you become harder "
                + "to kill (your Vitality rises) and you qualify to cast more powerful spells. To cast a spell, your character "
                + "level, halved and rounded up, must equal or exceed the Circle of the spell. You always qualify for a skill bonus "
                + "after you gain a new character level, but you can sometimes receive skill bonuses between level increases.";
            break;
        // The three attributes: the manual's words for each (p. 18), then ours: the tags of p. 30 say what each governs, and
        // what else they do is the original's UW.EXE 0x81305 (player_compute, SKILLS.C) and 0x25406 (DoPlayerWeapon,
        // COMBAT.C), the same in this version.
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
        // Vitality: p. 18; the second sentence is the manual's "when it reaches zero, your character dies" (p. 21, on
        // drowning) with Vitality named; then p. 19, the reference card (its Healing, and its key to the screen's flasks),
        // and p. 19 again.
        case EEntry.Vitality:
            text = "Both Vitality and Mana are represented by two numbers - the first is your current score, and the second is "
                + "your maximum score at the present time. When your Vitality reaches zero, your character dies. When you sleep, "
                + "you regain lost Vitality and Mana points. The healing spells are Lesser Heal, Heal and Greater Heal, in order "
                + "of the Vitality they restore. If the Vitality flask is green, you are poisoned. Being poisoned gradually saps "
                + "your vitality, so you want to take care of it quickly. One solution is to find an antidote potion, but the "
                + "resourceful adventurer can find other solutions.";
            break;
        // Mana: p. 18, 26, 19. Left out after the failed attempt, "- you just waste some time": a failure takes no time, in
        // the original either (cast_spell, RUNES.C, which also takes the Mana only after the roll).
        case EEntry.Mana:
            text = "Mana is like health, except that it is a measure of your magical energy. When you are out of Mana points, you "
                + "can't cast spells. The cost of a spell, in Mana points, is equal to triple the level of the spell - for example, "
                + "a spell of the First Circle costs 3 Mana points to cast. In general, a failed attempt to cast a spell has no "
                + "effect. You don't use up Mana points. When you sleep, you regain lost Vitality and Mana points.";
            break;
        // Experience: p. 18, 20.
        case EEntry.Experience:
            text = "To become a more powerful character in the game - and thus, more capable in combat or with magic, for "
                + "instance - you must accumulate EXP (experience points). These points are scored for exploring the Abyss, for "
                + "slaying creatures which oppose you, and for accomplishing other noble tasks. Increases in character level are "
                + "automatic with sufficient increase in experience points.";
            break;
        // Condition: p. 19. The first sentence is the manual's without "the message tells you", the status report the
        // panel's lines stand for here. Left out: putting out the lights before sleeping, which this version does itself
        // (Sleeping). The last paragraph is ours: UW.EXE 0x81f8f (player_sleep, SKILLS.C) gives a full rest only on a bedroll
        // and fed, and the sleep key sleeps on one carried (0x82345, player_key_sleep); Sleeping does the same.
        case EEntry.Condition:
            text = "If your character is hungry or tired, you should consider sleeping or eating. When you sleep, you regain lost "
                + "Vitality and Mana points. However, if you sleep on an empty stomach, your rest will be uneasy and you will "
                + "recover fewer points. You will also sleep poorly if too close to the lairs of beasts, and they might surprise "
                + "you in your sleep. {Sleep} Remember that spells fade after a time and may have to be re-cast when you wake "
                + "up.\n\n"
                + "Sleeping uses a bedroll by itself if you carry one; without one, your sleep is never fully restful."
                // ours, with the option Hunger and fatigue (Needs)
                + (Needs.Enabled
                    ? "\n\nHunger left too long wears your Vitality away and can kill you; tiredness makes you worse at "
                      + "striking, at defending and at sprinting."
                    : "");
            break;
        // Skill points: p. 20, whole sentences in its order but for "Skill increases", the manual's "Such increases" after its
        // "Another way in which you progress is through raising your skill scores.", and the three mantras' lines without
        // the manual's "some of your" (the user, 5 December 2026: the text ran off a screen 768 reference pixels high). The
        // line on the points is ours, the panel's own. Left out for the paper's length: what is said on the level's entry or
        // by each skill's tag and mantra lines. The last sentence is ours: UW.EXE 0x816fd (mantra_advance, SKILLS.C) and
        // 0x814e1 (get_skill); Skills.AdvanceSkills() and CanAdvanceSkill().
        case EEntry.SkillPoints:
            text = "Skill increases only come as the result of study and deep reflection, and so you must visit an ankh shrine and "
                + "recite the proper Mantra. Whenever you come upon a shrine, Talk to it. You always qualify for a skill bonus after "
                + "you gain a new character level, but you can sometimes receive skill bonuses between level increases. The skill "
                + "points count the bonuses you qualify for.\n\n"
                + "Three Mantras are commonly known:\n"
                + "<b>Summ Ra</b> - Improves attack skills.\n"
                + "<b>Mu Ahm</b> - Improves magic skills.\n"
                + "<b>Om Cah</b> - Improves other skills.\n"
                + "However, as you explore the dungeon, you will learn Mantras that apply not to categories of skills, but to "
                + "specific skills. Chant one of these Mantras and you will improve dramatically in the skill affected by the "
                + "Mantra.\n\n"
                + "A skill never rises above twice the attribute that governs it, nor above 30, and it rises faster while it is "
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

    /// <summary>
    /// The player's own keys and buttons for {Sleep} and {Track}, never the defaults. {Sleep} is the manual's sentence
    /// of p. 19, "To sleep, press F10 - or better yet, Use a bedroll (your sleep will be more restful).", with the
    /// player's key or button; with none bound, only the bedroll.
    /// </summary>
    private static string WriteBindings(string text)
    {
        if (text.IndexOf('{') < 0)
        {
            return text;
        }

        bool pad = GameInput.LastActiveDevice == GameInputDevice.Gamepad;
        string sleepKey;
        string track;
        if (pad)
        {
            sleepKey = "hold " + GameBindings.PadText(GameActions.PadWorld.Sleep);
            track = "Press " + GameBindings.PadText(GameActions.PadWorld.Track) + " to use it.";
        }
        else
        {
            sleepKey = GameBindings.IsBound(GameActions.KeysWorld.Sleep) ? "press " + GameBindings.KeyText(GameActions.KeysWorld.Sleep) : null;
            track = GameBindings.IsBound(GameActions.KeysWorld.Track) ? "Press " + GameBindings.KeyText(GameActions.KeysWorld.Track) + " to use it." : "";
        }

        string sleep = sleepKey != null
            ? "To sleep, " + sleepKey + " - or better yet, Use a bedroll (your sleep will be more restful)."
            : "To sleep, Use a bedroll (your sleep will be more restful).";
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
