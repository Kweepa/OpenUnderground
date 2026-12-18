/// <summary>
/// What the help scroll tells of a spell on the spell list and of a rune on the rune panel (mod 1940): the printed
/// manual's description of each spell (p. 28-29), word for word where it holds in this game, and the meaning of each
/// rune (p. 32). Players today do not read the
/// manual, and the original shows neither in the game.
/// </summary>
/// <remarks>
/// The manual describes forty spells, five a circle, and leaves out the sixth of each circle: the scroll keeps those
/// eight a secret, *Effects unknown.*, until the player has cast the spell once, so what it does is a discovery and
/// not something read beforehand (the user's choice, 4 December 2026). The texts are English strings in the code,
/// like the stats panel's (<see cref="StatsHelp"/>).
/// </remarks>
public static class SpellHelp
{
    private enum EKind { Instantaneous, Duration, Targeted }

    /// <summary>The spell's kind and its description; a secret one is told only once it has been cast.</summary>
    private readonly struct Line
    {
        public readonly EKind kind;
        public readonly string text;
        public readonly bool secret;

        public Line(EKind kind, string text, bool secret = false)
        {
            this.kind = kind;
            this.text = text;
            this.secret = secret;
        }
    }

    private const EKind Duration = EKind.Duration;
    private const EKind Targeted = EKind.Targeted;
    private const EKind Instantaneous = EKind.Instantaneous;

    private static Line Secret(EKind kind, string text) => new(kind, text, secret: true);

    /// <summary>
    /// By the spell's place in block 6 of the strings file, from 256, six a circle: the order of the game, not the
    /// manual's alphabetical one. The manual's line word for word where it holds (its kind, in brackets there, is in
    /// the tag here); where it does not, by choice or by a defect still open, the line keeps as much of the manual's
    /// wording as is true and tells the rest as the player will see it, and a comment says what changed. A fix that
    /// changes a spell changes its line too. The kind is this game's: the manual's "permanent" is not a kind, and some
    /// spells it calls targeted take no aim here. How long a spell lasts is in the tag, from the spell's own duration
    /// (<see cref="HowLong"/>); the manual's "Briefly" stays where the tag agrees with it.
    /// </summary>
    private static readonly Line[] lines =
    {
        // First Circle
        new(Duration, "Illuminates a darkened area."),
        // the manual: "Has the same effect as wearing a suit of head-to-toe armor."; here it takes a little off every
        // blow, and nothing with the option off (OptionLine)
        new(Duration, "Softens every blow you take a little."),
        new(Targeted, "Fires a magic arrow at your opponent."),
        // the manual: "Causes a fine bounty of food to appear."; it is one piece
        new(Instantaneous, "Causes a piece of food to appear on the ground before you."),
        // the manual: "Briefly prevents you from making any noise, making it ..."; it is not silence. The second
        // sentence is ours, asked by the user on 14 December 2026, as are those of Conceal, Night Vision and
        // Invisibility: creatures notice by sight and by hearing apart, which the manual never says
        new(Duration, "Briefly makes you much quieter, making it less likely that creatures will notice you. You can creep up on a foe unheard, though it can still see you unless Conceal, Invisibility or the dark hide you."),
        Secret(Duration, "Lets you jump much farther, unless you carry too much."),
        // Second Circle
        // not in the manual; the original's ward, 3 off every blow's roll (Magic.CurseWard()). The name says nothing of
        // it, so the line does (the user's words, 18 December 2026)
        Secret(Duration, "Causes your foes to hit you less often, by raising your defense."),
        new(Duration, "Briefly allows you to float in the air like a feather."),
        new(Instantaneous, "Heals your minor wounds."),
        // the second sentence is ours, what the message tells
        new(Instantaneous, "Reveals the presence of hidden or unperceived enemies. It tells how many creatures are about and where; with skill, what they are."),
        // the second sentence is ours: the creature in front (Magic.CritterInFront())
        new(Instantaneous, "May cause an opponent to lose heart and flee. It takes the creature you face, a few paces ahead."),
        // the manual: "Places an enchantment in an area which will report if anything disturbs it."; here only a hostile
        // creature does, and it is wounded
        new(Instantaneous, "Places an enchantment in the area ahead which will report if a hostile creature disturbs it, and wound the first one that does."),
        // Third Circle
        new(Duration, "Slows down your enemies relative to your speed."),
        // the second sentence is ours
        new(Duration, "Briefly obscures you, so you might remain unseen. With your lights out you can creep up on a foe unseen, though it can still hear you unless you move quietly, with Sneak or Stealth."),
        // the second sentence is ours: the spell puts out the player's lights (PutOutLightsForNightVision())
        new(Duration, "Allows you to see without benefit of torch or candle. It puts out your lights, so you can creep up on a foe unseen, though it can still hear you unless you move quietly, with Sneak or Stealth."),
        new(Targeted, "Hurls a bolt of arcane energy at your opponent."),
        new(Targeted, "Spikes a door."),
        Secret(Duration, "Toughens your skin, so that every blow you take does less harm."),
        // Fourth Circle
        Secret(Duration, "Lets you walk on water."),
        new(Instantaneous, "Heals you of grievous wounds."),
        new(Duration, "Briefly allows you to rise vertically into the air."),
        new(Instantaneous, "Poisons your opponent with toxic venom."),
        // with the option Partial resistances off, as in the original; on, the manual's line (OptionLine)
        new(Duration, "Shields you from fire."),
        new(Targeted, "Negates the targeted snare."),
        // Fifth Circle
        // the second sentence is ours
        new(Targeted, "Hurls a mighty flaming missile at your opponent. It bursts where it strikes."),
        Secret(Instantaneous, "Destroys the undead creature you face, a few paces ahead."),
        new(Targeted, "Reveals the true nature of the object on which you cast the spell."),
        // the second sentence is ours: the manual calls a fireball a missile too
        new(Duration, "Renders you invulnerable to missiles. Fire and lightning can still harm you."),
        // the second sentence is ours
        new(Targeted, "Unlocks a locked door or chest. It must be within your reach, and the strongest locks resist it."),
        new(Instantaneous, "Acts as an antidote to any poison."),
        // Sixth Circle
        new(Instantaneous, "Brings you back to your original vigor (full Vitality)."),
        Secret(Instantaneous, "Sends bursts of lightning crackling across the area ahead of you."),
        new(Instantaneous, "Allows you to travel instantly to a moonstone."),
        // the second sentence is ours
        new(Instantaneous, "Prevents target from moving, until it is struck. It takes the creature you face, a few paces ahead."),
        new(Duration, "Provides bright illumination for extended periods of time."),
        new(Duration, "Allows you to pick up a single item and use it from a distance."),
        // Seventh Circle
        new(Duration, "Allows you to fly through the air for a time, and then glide gently to the ground."),
        // ours: the manual's "Causes the ensorcelled being to fight the last enemy he or she saw you attack." is one
        // creature and no more
        new(Instantaneous, "Makes the creature you face, a few paces ahead, your ally for a while: it fights the foes you strike, and resents being used or robbed."),
        // not in the manual; the kind comes from the Casting skill (Magic.SummonedType())
        Secret(Instantaneous, "Calls up a creature to fight on your side. The greater your skill in Casting, the mightier it may be."),
        // the second sentence is ours
        new(Duration, "Causes you to become nearly impossible to see. You can creep up on a foe unseen, though it can still hear you unless you move quietly, with Sneak or Stealth."),
        // the second sentence is ours
        new(Instantaneous, "Causes foes to act as if drunk. It affects a few of the creatures you can see ahead of you, until they are struck."),
        new(Instantaneous, "Reveals hidden objects and concealed exits from current location."),
        // Eighth Circle
        // the manual: "Greatly increases your resistance to damage."; here blows only, and nothing with the option off
        new(Duration, "Greatly increases your resistance to damage from blows."),
        // the second sentence is ours
        new(Instantaneous, "Causes the ground to quake and rocks to burst. Rocks fall on the area ahead of you, through walls, hurting and frightening every creature there."),
        // the second sentence is ours
        new(Duration, "Allows you to see the world from a bird's-eye view. Your body stays behind."),
        new(Instantaneous, "Casts multiple flaming missiles into the area."),
        new(Duration, "Stops the flow of time for all but you."),
        // not in the manual; doors, bridges and wall writings stay (Magic.CastArmageddon())
        Secret(Instantaneous, "Brings an end to everything: every creature and every thing, here and wherever you go after, all you carry and your runes too."),
    };

    // Lines that change with an option of the game: the shield spells soak nothing with it off, as in the original
    // (PlayerInput.ShieldSpellsSoak), and Resist Fire stops all fire with the partial resistances off
    // (PlayerInput.PartialResistances); on, it is the manual's partial resistance.
    private const int ResistBlows = 257;
    private const int ThickSkin = 273;
    private const int ResistFire = 278;
    private const int IronFlesh = 298;
    private const string NoSoak = "It has no effect while the option Shield spells absorbing blows is off.";

    private static string OptionLine(int stringIndex, string text)
    {
        switch (stringIndex)
        {
        case ResistBlows:
        case ThickSkin:
        case IronFlesh:
            return PlayerInput.ShieldSpellsSoak ? text : NoSoak;
        case ResistFire:
            return PlayerInput.PartialResistances ? "Briefly grants a partial resistance to damage from flame." : text;
        default:
            return text;
        }
    }

    // What the manual's p. 27 says of the duration and the targeted spells, as this game has it, closing each spell
    // of the kind: its words, but the symbol's place (left of the compass there) and the singular. A fourth duration
    // spell takes the place of one already running, so the manual's "more than three" is not said; and an aimed spell
    // can be put away for nothing, which the manual does not say.
    private const string DurationRule = "Its symbol appears by the rune shelf while it lasts; you can dispel it by clicking its symbol.";
    private const string TargetedRule = "It must be targeted like a missile weapon, and does not require Mana until it is released; it can be put away for nothing.";

    private const string UnknownText = "Effects unknown.";

    /// <summary>The meaning of each rune, in the rune bag's order, An to Ylem (the manual, p. 32).</summary>
    private static readonly string[] runeMeanings =
    {
        "Negate", "Small", "Death", "Down", "Freedom", "Flame", "Energy", "Wind", "Cause", "Harm", "Summon", "Light",
        "Life", "Poison", "Magic", "Movement", "Illusion", "Change", "Protection", "Time", "Raise", "Great", "Knowledge",
        "Matter"
    };

    /// <summary>The spell's line, if it has one and may tell it: a secret one only once the spell has been cast.</summary>
    private static bool TryGetLine(int stringIndex, bool cast, out Line line)
    {
        int i = stringIndex - 256;
        if (i < 0 || i >= lines.Length || (lines[i].secret && !cast))
        {
            line = default;
            return false;
        }

        line = lines[i];
        return true;
    }

    /// <summary>
    /// How long a duration spell lasts, in words and not in numbers (the user's choice, 4 December 2026), from its
    /// mean duration in seconds (<see cref="SSpell.duration"/>): a 2d3 spell of the original's is "a short interval"
    /// (the user's words, 14 December 2026), a 2d8 + 6 one "some minutes", a 3d20 + 24 one "several minutes".
    /// </summary>
    private static string HowLong(int seconds)
    {
        if (seconds <= 90)
        {
            return "for a short interval";
        }

        if (seconds <= 600)
        {
            return "for some minutes";
        }

        return seconds <= 3600 ? "for several minutes" : "for hours";
    }

    /// <summary>
    /// Under the spell's name, a line each: its circle, its Mana, and its kind with how long it lasts. A secret spell
    /// not yet cast shows its circle and Mana only.
    /// </summary>
    public static string Tag(int stringIndex, string circle, int mana, int durationSeconds, bool cast)
    {
        string tag = $"{circle}\n{mana} Mana";
        if (!TryGetLine(stringIndex, cast, out Line line))
        {
            return tag;
        }

        return line.kind switch
        {
            EKind.Duration => $"{tag}\nDuration spell, {HowLong(durationSeconds)}",
            EKind.Targeted => $"{tag}\nTargeted spell",
            _ => $"{tag}\nInstantaneous spell",
        };
    }

    /// <summary>
    /// The spell's description, closed by the rule of its kind; <paramref name="cannotCast"/>, when it is not null,
    /// says why the spell cannot be cast now.
    /// </summary>
    public static string Text(int stringIndex, bool cast, string cannotCast)
    {
        string text;
        if (TryGetLine(stringIndex, cast, out Line line))
        {
            text = OptionLine(stringIndex, line.text);
            if (line.kind == Duration)
            {
                text += "\n" + DurationRule;
            }
            else if (line.kind == Targeted)
            {
                text += "\n" + TargetedRule;
            }
        }
        else
        {
            text = UnknownText;
        }

        return cannotCast != null ? text + "\n\n<i>" + cannotCast + "</i>" : text;
    }

    public static string RuneMeaning(int rune) => rune >= 0 && rune < runeMeanings.Length ? runeMeanings[rune] : "";
}
