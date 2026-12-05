using System.Collections.Generic;

public class ObjectsData
{
    public struct MeleeData
    {
        //0000   Int8   damage modifier for Slash attack
        //0001   Int8   damage modifier for Bash attack
        //0002   Int8   damage modifier for Stab attack
        //0003   int8   used in attack charge calculations  (min charge?)
        //0004   int8   attackSpeed - how quickly an attack charge builds up.
        //0005   int8   used in attack charge calculations  (max charge?)
        //0006   Int8   skill type (3: sword, 4: axe, 5: mace, 6: unarmed)
        //0007   Int8   durability	
        public short Slash;
        public short Bash;
        public short Stab;
        public short MinCharge;
        public short WeaponSpeed;
        public short MaxCharge;
        public short Skill;
        public short Durability;
    };

    public struct MissileData
    {
        /* One 16 x 3 table covering object types 16-31, indexed by type & 15 like the melee table:
           the eight projectiles (16-23) first, then the eight launchers (24-31).

           0000   Int8   damage, for a projectile; 3 for every launcher, so meaningless there
           0001   Int8   unknown
           0002   Int8   one byte read two ways, and the half it belongs to decides which

           The launcher half checks out: the ammunition values give sling -> sling stone,
           bow -> arrow, crossbow -> crossbow bolt and jewelled bow -> arrow, which is the mapping
           RangedWeapon.GetAmmoType() spells out by hand.

           On a projectile row the same byte is the kind of damage the missile does, kept negated:
           the original negates it (UW.EXE 0x2b355) and hands it to the routine that asks whether
           the target resists that kind, where acid's bit is the one poison uses too. It also
           tests the byte itself for exactly 0xC0 before letting the Missile skill scale the
           damage (0x2b2e6), and 0xC0 is what all four physical missiles carry - the sling stone,
           the crossbow bolt, the arrow and the stone - against 0xF5, 0xDD, 0xF0 and 0xBD on the
           fireball, the lightning bolt, the acid and the magic missile. That one test is how the
           original keeps the character out of a spell's damage. */
        public int damage;
        public int unk;
        public int ammo;
        public int marker;
    }

    public struct ArmourData
    {
        /*0000   Int8   protection
        0001   Int8   durability
        0002   Int8   unknown
        0003   Int8   category:
        00: shield
        01: body armour
        03: leggings
        04: gloves
        05: boots
        08: hat
        09: ring*/
        public short protection;
        public short durability;
        public short unk;
        public short category;
    }

    public struct ContainerData
    {
        /** Containers table (0x0080-0x008f)

        0000   Int8   capacity in 0.1 stones
        0001   Int8   objects accepted; 0: runes, 1: arrows, 2: scrolls, 3: edibles, 0xFF: any
        0002   Int8   number of slots available?; 2: , -1: any
        */

        public int capacity;
        public int objectsMask;
        public int slots;
    }

    public struct LightSourceData
    {
        //* Light source table (0x0090-0x009f)
        public int brightness;
        public int duration;
        //0000   Int8   light brightness (max. is 4; 0 means unlit)
        //0001   Int8   duration (00: doesn't go out, e.g. taper of sacrifice)
    }


    public class CritterData
    {
        /*
00h 	4 	uint8[4] 	Armour: 	Protection per body part, in the order torso, arms, legs, head.
Subtracted from the damage of a hit that lands on that part (UW.EXE 0x24dc1). 255 in bytes 1-3
means the creature has no distinct limbs and the original falls back to byte 0 (UW.EXE 0x24dcc):
humanoids carry four values (goblin 3 2 2 2, fighter 5 4 4 4, metal golem 7 7 7 7), worms and
bats carry "n 255 255 255". The player has an entry of his own in this table and the game fills
these four bytes from the armour he wears (UW.EXE 0x7e444).
04h 	1 	uint8 	HitPoints 	Average hit points. <is this meant to be uint8
05h     1    uint8 Strength  - for the player these values are copied at save load into the table.
06h 	1 	uint8 	Dexterity
07h 	1 	 uint8	 Intelligence
08h 	1 	uint8 	FluidAndRemains 	A combination of remains after death and the type of blood splatters this produces.
Mask 0x0F is the splatter type, 0 for dust, 8 for red blood. 
Mask 0xF0 is the remains; Nothing = 0x00, RotwormCorpse = 0x20, Rubble = 0x40, WoodChips = 0x60, Bones = 0x80, GreenBloodPool = 0xA0, RedBloodPool = 0xC0, RedBloodPoolGiantSpider = 0xE0.
09h 	1 	uint8 	GeneralType 	An index into the strings on page 8, offset 370. This string is the generic name for the creature, like "a creature" for "a goblin" or "a rat" for "a giant rat".
0Ah 	1 	uint8 	Passiveness 	Relative passiveness. 255 will never take a swing at you, even if you kill them.
Its bits are how the original decides how a creature moves: bit 7 flies and bit 6 swims, each on a movement record
of its own, and anything else walks (UW.EXE 0x1b270-0x1b2b0). Bit 5 lets a walker jump a tile in the path search
(0x16196).
0Bh 	1 	uint8 	WalkSpeed 	The speed a creature wanders at (UW.EXE 0x18cb1) and flees at from afar (0x1a0aa).
0Ch 	1 	uint8 	MovementSpeed 	Speed of movement; 0 is immobile, maxes out at 12 for vampire bat.
0Dh 	2 	 ?? 	 ?? 	 ??
0Fh 	1 	uint8 	PoisonDamage 	Amount of poison damage this is capable of on attack.
10h 	1 	uint8 	Category 	Ethereal = 0x00 (Ethereal critters like ghosts, wisps, and shadow beasts), Humanoid = 0x01 (Humanlike non-thinking forms like lizardmen, trolls, ghouls, and mages), Flying = 0x02 (Flying critters like bats and imps), Swimming = 0x03 (Swimming critters like lurkers), Creeping = 0x04 (Creeping critters like rats and spiders), Crawling = 0x05 (Crawling critters like slugs, worms, reapers (!), and fire elementals (!!)), EarthGolem = 0x11 (Only used for the earth golem), Human = 0x51 (Humanlike thinking forms like goblins, skeletons, mountainmen, fighters, outcasts, and stone and metal golems).
WARNING: the remake takes how a creature moves from the low nibble of this byte (Critter.GetMovementTypeFromData()),
and that is the wrong field: the original moves a creature by bits 7 and 6 of 0Ah and does not read this byte for it
(UW.EXE 0x1b270-0x1b2b0). The two agree on every type but two: category 0, which holds four flyers - the ghosts, the
dire ghost, the gazer and the wisp - beside the shadow beast, a walker, and the Ethereal Void's creatures; and Tyball,
a flyer of category 1. Anything new that asks how a creature moves should ask 0Ah.
11h 	1 	uint8 	EquipmentDamage 	Amount of equipment damage this is capable of on attack.
12h 	1 	uint8 	Defence: 	What an attack roll is made against (UW.EXE 0x24b96). For the
player the game writes his Defense skill plus half the skill of the weapon in his hand into
this byte of his own row (UW.EXE 0x7e535 and 0x7e5f8); armour is not part of it.
13h 	9 	Probability[3] 	Probabilities 	Each has the form (uint16 value, uint8 percent). What this means is unknown.
1Ch 	1 	uint8 	TerritoryAndCourage 	High nibble the territory in tiles, low nibble the courage (UW.EXE 0x19541, 0x1c033).
1Dh 	1 	uint8 	 ?? 	The creature's noise (low nibble) and visibility (high nibble) as a target of another creature's
perception; for the player the game rewrites them every frame (UW.EXE 0x31458).
1Eh 	1 	uint8 	 ?? 	Hearing (low nibble) and sight (high nibble), for perceiving a target (UW.EXE 0x1a99b).
1Fh 	1 	uint8 	 ?? 	High nibble: the chance in 16 of trying to perceive at an idle tick (UW.EXE 0x19360).
20h 	8 	 ?? 	 ?? 	 ??
28h 	2 	uint16 	Experience: 	Experience provided when killed.
2Ah 	5 	 ?? 	 ?? 	 ?? list of spells. Looks like 3 values?
2Dh     Bit 0: the creature can answer at range, so a blow from afar does not provoke it and it takes the morale
roll even there (UW.EXE 0x1b8fa); bits 1-7: its chance of a spell (0x19ca2, 0x19d4f).
2Fh 	1 	uint8 	 ?? 	Always 73.
*/
        public int[] Armour; // per body part, see EBodyPart
        public short AvgHit;//Is this defence?????
        public int Strength;
        public int Dexterity;
        public int Intelligence;
        public int Remains;
        public int Blood;
        public int Race;
        public int Passive; // byte 0Ah: bit 7 flies, bit 6 swims, see above
        public int WalkSpeed;
        public int Speed;
        public byte unk0c;
        public int TradeLevel;
        public int TradeAppraisal;
        public int TradeThreshold;
        public int TradePatience;
        public int Poison;
        public int Category; // NOT how the original decides how a creature moves: see 10h above
        public int EquipDamage;
        public int Defence;
        //public int ProbValue1;
        public int[] AttackChanceToHit; // What defence rolls against to save against this attack
        public int[] AttackDamage; // the damage value of the chosen attack.
        public int[] AttackProbability; // Probability of which attack/animation to execute

        // Byte 1Ch is two nibbles and the original never reads it whole: the high one is the
        // creature's territory in tiles, 2 to 8, and the low one its courage (UW.EXE 0x1928f, 0x19541,
        // 0x1c033, 0x1c0ba). It used to be read whole, as a detection radius and as the reach of a
        // wander; nothing reads it whole now. The courage decides when a creature flees (Morale).
        public byte TerritoryAndCourage;
        public byte unk1d;
        public byte unk1e;
        public byte TheftDetectionRange;
        public byte unk1f;

        /// <summary>The territory in tiles, the high nibble of byte 1Ch (UW.EXE 0x1928f, 0x19541).</summary>
        public int Territory => TerritoryAndCourage >> 4;

        /// <summary>The courage, 0 to 15, the low nibble of byte 1Ch (UW.EXE 0x1c033, 0x1a0aa).</summary>
        public int Courage => TerritoryAndCourage & 15;

        /// <summary>
        /// Bit 0 of byte 2Dh: the creature can answer a blow from afar, so it is not provoked by one and
        /// takes the morale roll even then, unless it stands where magic is forbidden (UW.EXE 0x1b8fa).
        /// The mages, the acid slug, the imp, the gazer, the fire elemental and Tyball have it.
        /// </summary>
        public bool AnswersAtRange => (unk2D & 1) != 0;

        /// <summary>How well the creature hears, 0 to 15: the low nibble of byte 1Eh (UW.EXE 0x1a99b).</summary>
        public int Hearing => unk1e & 15;

        /// <summary>How well the creature sees, 0 to 15: the high nibble of byte 1Eh (UW.EXE 0x1a99b).</summary>
        public int Sight => unk1e >> 4;

        /// <summary>
        /// The chance in 16 that an idle creature tries to perceive the player at a tick: the high nibble
        /// of byte 1Fh (UW.EXE 0x19360).
        /// </summary>
        public int Alertness => unk1f >> 4;

        /// <summary>
        /// The low nibble of byte 1Fh, 1 to 14, which the source calls lazy: how a confused creature's drunken
        /// walk stops, sets off and veers (UW.EXE 0x18cb1, crit_drunkwalk, AI.C): 9 for a goblin, 14 for a bat.
        /// </summary>
        public int Lazy => unk1f & 15;

        // The four loot slots at 0x20-0x25, which the original rolls in UW.EXE 0x83821 and 0x83942.
        public List<LootSlot> Loot;

        public byte treasureLoot;
        public byte foodLoot;

        public int Exp;

        // Spells this critter can cast. -1 is no spell.
        public int[] Spells;

        public byte unk2D;
        public byte unk2E;
        public byte unk2f;
    };

    /// <summary>
    /// One of the four loot slots of a creature. The two bytes are its equipment and always drop; the
    /// two words carry a chance out of 16.
    /// </summary>
    public readonly struct LootSlot
    {
        public const int Always = 16;

        public readonly EObjectType type;
        public readonly int chance;      // out of 16
        public readonly bool equipment;  // an equipment slot: ammunition there comes as a stack

        public LootSlot(EObjectType type, int chance, bool equipment)
        {
            this.type = type;
            this.chance = chance;
            this.equipment = equipment;
        }
    }

    public struct NutritionData
    {
        public int FoodValue;
    }
    
    public MeleeData[] weaponStats = new MeleeData[16];
    public MissileData[] missileStats = new MissileData[16];
    public ArmourData[] armourStats = new ArmourData[32];
    public ContainerData[] containerStats = new ContainerData[16];
    public LightSourceData[] lightSourceStats = new LightSourceData[8];
    public CritterData[] critterStats = new CritterData[64];

    public NutritionData[] nutritionStats = new NutritionData[16];

    public ObjectsData(string filename)
    {
        Stream stream = new Stream(filename);

        stream.Skip(2); // skip header

        for (int i = 0; i < weaponStats.Length; ++i)
        {
            weaponStats[i].Slash = stream.GetByte();
            weaponStats[i].Bash = stream.GetByte();
            weaponStats[i].Stab = stream.GetByte();
            weaponStats[i].MinCharge = stream.GetByte();
            weaponStats[i].WeaponSpeed = stream.GetByte();
            weaponStats[i].MaxCharge = stream.GetByte();
            weaponStats[i].Skill = stream.GetByte();
            weaponStats[i].Durability = stream.GetByte();
        }
        
        for (int i = 0; i < missileStats.Length; ++i)
        {
            missileStats[i].damage = stream.GetByte();
            missileStats[i].unk = stream.GetByte();
            missileStats[i].marker = stream.GetByte();
            missileStats[i].ammo = missileStats[i].marker + 16; // stored as an offset into them
        }

        for (int i = 0; i < armourStats.Length; ++i)
        {
            armourStats[i].protection = stream.GetByte();
            armourStats[i].durability = stream.GetByte();
            armourStats[i].unk = stream.GetByte();
            armourStats[i].category = stream.GetByte();
        }

        for (int i = 0; i < critterStats.Length; ++i)
        {
            critterStats[i] = new CritterData();
            critterStats[i].Armour = new int[4];
            for (int j = 0; j < 4; ++j)
            {
                critterStats[i].Armour[j] = stream.GetByte();
            }
            critterStats[i].AvgHit = stream.GetByte();//Average Hitpoints - changed from uint16 to uint8

            critterStats[i].Strength = stream.GetByte(); //Base damage calculations
            critterStats[i].Dexterity = stream.GetByte();// attackscore calculations
            critterStats[i].Intelligence = stream.GetByte(); //need to id usages. probably magic spell attacks

            int remainsAndBlood = stream.GetByte();
            critterStats[i].Remains = (remainsAndBlood & 0xE0) >> 5;//Remains body
            critterStats[i].Blood = remainsAndBlood & 0x1F;//Remains blood

            critterStats[i].Race = stream.GetByte();//Uwformats calls this General Type

            critterStats[i].Passive = stream.GetByte();//Passiveness
            critterStats[i].WalkSpeed = stream.GetByte();
            critterStats[i].Speed = stream.GetByte();//Speed
            int tradeLevelAndAppraisal = stream.GetByte();
            critterStats[i].TradeLevel = tradeLevelAndAppraisal & 0xf;
            critterStats[i].TradeAppraisal = tradeLevelAndAppraisal >> 4;
            int tradeThresholdAndPatience = stream.GetByte();
            critterStats[i].TradeThreshold = tradeThresholdAndPatience & 0xf;
            critterStats[i].TradePatience = tradeThresholdAndPatience >> 4;
            critterStats[i].Poison = stream.GetByte() & 0xF;//Poison Damage
            critterStats[i].Category = stream.GetByte();//& 0x1F);//Category
            critterStats[i].EquipDamage = stream.GetByte();//Equipment damage
            critterStats[i].Defence = stream.GetByte();

            critterStats[i].AttackChanceToHit = new int[3];
            critterStats[i].AttackDamage = new int[3];
            critterStats[i].AttackProbability = new int[3];

            for (int j = 0; j < 3; ++j)
            {
                critterStats[i].AttackChanceToHit[j] = stream.GetByte();
                critterStats[i].AttackDamage[j] = stream.GetByte();
                critterStats[i].AttackProbability[j] = stream.GetByte();
            }

            critterStats[i].TerritoryAndCourage = stream.GetByte();
            critterStats[i].unk1d = stream.GetByte();
            critterStats[i].unk1e = stream.GetByte();
            critterStats[i].TheftDetectionRange = (byte)(critterStats[i].unk1e >> 4);
            critterStats[i].unk1f = stream.GetByte();

            critterStats[i].Loot = new List<LootSlot>();

            // Two equipment bytes: bit 0 says the slot is there, bits 1-6 are the type (UW.EXE 0x83821
            // masks six bits). They always drop.
            for (int j = 0; j < 2; ++j)
            {
                int slot = stream.GetByte();
                if ((slot & 1) == 1)
                {
                    critterStats[i].Loot.Add(new LootSlot((EObjectType)((slot >> 1) & 0x3f), LootSlot.Always, equipment: true));
                }
            }

            // Two words: the type in bits 4-15, and in the low nibble the chance out of 16 that the
            // item drops at all (UW.EXE 0x83942).
            for (int j = 0; j < 2; ++j)
            {
                int slot = stream.GetUShort();
                if (slot != 0)
                {
                    critterStats[i].Loot.Add(new LootSlot((EObjectType)((slot >> 4) & 0x1ff), slot & 0xf, equipment: false));
                }
            }

            critterStats[i].treasureLoot = stream.GetByte();
            critterStats[i].foodLoot = stream.GetByte();

            critterStats[i].Exp = stream.GetUShort();
            
            critterStats[i].Spells = new int[8];

            for (int k = 0; k < 3; ++k)
            {
                critterStats[i].Spells[k] = stream.GetByte();
            }

            critterStats[i].unk2D = stream.GetByte();
            critterStats[i].unk2E = stream.GetByte();
            critterStats[i].unk2f = stream.GetByte();
        }
        
        for (int i = 0; i < containerStats.Length; ++i)
        {
            containerStats[i].capacity = stream.GetByte();
            containerStats[i].objectsMask = stream.GetByte();
            containerStats[i].slots = stream.GetByte();
        }

        for (int i = 0; i < lightSourceStats.Length; ++i)
        {
            lightSourceStats[i].duration = stream.GetByte();
            lightSourceStats[i].brightness = stream.GetByte();
        }

        stream.Seek(0xd82);

        for (int i = 0; i < nutritionStats.Length; ++i)
        {
            nutritionStats[i].FoodValue = stream.GetByte();
        }
    }
}
