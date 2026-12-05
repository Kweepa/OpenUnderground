/// <summary>
/// What the help scroll tells of a spell on the spell list and of a rune on the rune panel (mod 1940): the printed
/// manual's description of each spell (p. 28-29) and the meaning of each rune (p. 32). Players today do not read the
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
    /// manual's alphabetical one. The manual's line where it holds, and otherwise what the spell does here: each was
    /// read against the original and against this game, and where the two differ, by choice or by a defect still
    /// open, the line tells what the player will see. A fix that changes a spell changes its line too. The kind is
    /// this game's: the manual's "permanent" is not a kind, and some spells it calls targeted take no aim here. How
    /// long a spell lasts is not in its line but in the tag, from the spell's own duration (<see cref="HowLong"/>).
    /// </summary>
    private static readonly Line[] lines =
    {
        // First Circle
        new(Duration, "Lights up the darkness around you."),
        new(Duration, "Softens every blow you take a little."),
        new(Targeted, "Fires a magic arrow where you aim."),
        new(Instantaneous, "Creates a piece of food on the ground before you."),
        new(Duration, "Makes you much quieter, so creatures are less likely to hear you."),
        Secret(Duration, "Lets you jump much farther, unless you carry too much."),
        // Second Circle
        Secret(Instantaneous, "Weakens the creatures just ahead of you for a little while: they strike and defend themselves less well."),
        new(Duration, "Slows your falls, so that you land unhurt."),
        new(Instantaneous, "Heals some of your wounds."),
        new(Instantaneous, "Tells how many creatures are about and where, even unseen ones; with skill, what they are."),
        new(Instantaneous, "May frighten the hostile creatures around you into flight."),
        new(Instantaneous, "Places a rune ahead that wounds the first hostile creature to cross it, and warns you."),
        // Third Circle
        new(Duration, "Makes you twice as fast as your enemies."),
        new(Duration, "Makes you harder to see, though not invisible."),
        new(Duration, "Lets you see in the dark without torch or candle."),
        new(Targeted, "Hurls a bolt of lightning where you aim."),
        new(Targeted, "Spikes shut the door you aim at."),
        Secret(Duration, "Toughens your skin, so that every blow you take does less harm."),
        // Fourth Circle
        Secret(Duration, "Lets you walk on water."),
        new(Instantaneous, "Heals a good part of your wounds at once."),
        new(Duration, "Lets you rise and sink at will."),
        new(Instantaneous, "Strikes one creature ahead with a dose of venom."),
        new(Duration, "Shields you from fire."),
        new(Instantaneous, "Disarms the traps on the objects around you."),
        // Fifth Circle
        new(Targeted, "Hurls a mighty fireball where you aim; it bursts where it strikes."),
        Secret(Instantaneous, "Destroys the undead creatures just ahead of you."),
        new(Targeted, "Reveals for good the enchantment of the object you aim at."),
        new(Duration, "Arrows, bolts, stones and magic arrows cannot harm you; fire and lightning still can."),
        new(Targeted, "Unlocks a door or chest within your reach; the strongest locks resist it."),
        new(Instantaneous, "Cures you at once of any poison."),
        // Sixth Circle
        new(Instantaneous, "Restores you to full health."),
        Secret(Instantaneous, "Sends bursts of lightning crackling across the area ahead of you."),
        new(Instantaneous, "Takes you at once to your moonstone, wherever you left it."),
        new(Instantaneous, "Holds the creatures just ahead of you in place until they are struck."),
        new(Duration, "Lights the dungeon brightly around you."),
        new(Duration, "Lets you take and use things from afar."),
        // Seventh Circle
        new(Duration, "Lets you fly, then glide gently to the ground."),
        new(Instantaneous, "Makes the creatures just ahead of you your allies for a while: they fight the foes you strike, and resent being used or robbed."),
        Secret(Instantaneous, "Calls up a creature of a kind you have met, to fight on your side."),
        new(Duration, "Makes you nearly impossible to see; creatures can still hear you."),
        new(Instantaneous, "Sets the creatures just ahead of you staggering about as if drunk until they are struck."),
        new(Instantaneous, "Reveals hidden things and concealed exits around you."),
        // Eighth Circle
        new(Duration, "Hardens your skin against blows."),
        new(Instantaneous, "Shakes the ground and brings rocks down around you, hurting and frightening the creatures nearby."),
        new(Duration, "Your sight leaves your body and roams the level from above; your body stays behind."),
        new(Instantaneous, "Sends bursts of flame raging across the area ahead of you."),
        new(Duration, "Stops every creature but you."),
        Secret(Instantaneous, "Brings an end to everything: every creature and every thing, all you carry and your runes too."),
    };

    // Lines that change with an option of the game: the shield spells soak nothing with it off, as in the original
    // (PlayerInput.ShieldSpellsSoak), and Resist Fire stops all fire with the partial resistances off
    // (PlayerInput.PartialResistances).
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
            return PlayerInput.PartialResistances ? "Shields you from most of the harm of fire." : text;
        default:
            return text;
        }
    }

    // What the manual's p. 27 says of the duration and the targeted spells, as this game has it, closing each spell
    // of the kind. A fourth duration spell takes the place of one already running, so "three at once" is not said.
    private const string DurationRule = "Its symbol stays by the rune shelf while it lasts; click the symbol to end the spell.";
    private const string TargetedRule = "Aimed after casting: its Mana is spent only when you release it, and it can be put away for nothing.";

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
    /// duration in seconds before the cast's own spread (<see cref="SSpell.duration"/>).
    /// </summary>
    private static string HowLong(int seconds)
    {
        if (seconds <= 90)
        {
            return "for a little while";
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
