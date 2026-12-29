using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Random = UnityEngine.Random;

[System.Serializable]
public class CritterSaveData : UUObjectSaveData
{
    public int hp;
    public int originalHp;
    public int goal;
    public int gtarg;
    public int critterLevel;
    public int talkedTo;
    public int attitude;
    public int yhome;
    public int xhome;
    public int heading;
    public int hunger;
    public int whoami;
    public bool elite;
    public bool lootAlreadyMade;

    // A trap's second or later creature (Trap.CountCreatureCopy()): absent in an older save, so false.
    public bool repeatTrapCopy;

    // The repopulation's mark, and the trap that made the creature (Repopulation): absent in an older
    // save, so false and 0, a creature like any other.
    public bool repopulationMark;
    public int repopulationTrap;

    // Which copy of its trap the repopulation made this creature, 1 for the first (Trap.DoCreateObjectTrap()):
    // absent in an older save, so 0, which pays like a first.
    public int repopulationCopy;

    // The last blow that hurt the creature was the player's (Critter.StruckByPlayer()): absent in an older
    // save, so false.
    public bool lastBlowByPlayer;

    public int movementType;
    public int state;
    public float stateTime;
    public bool playerAlly;
    /// <summary>The object index of the creature that summoned this one, 0 for none (Critter.summonerIndex).</summary>
    public int summonerIndex;
    /// <summary>
    /// The handle of the creature this one fights (Critter.attackTarget, UUObject.PersistentHandle()), 0 for the
    /// player or none: absent in an older save, so 0, and a creature fighting another lost its target at a load.
    /// </summary>
    public int attackTargetHandle;
    /// <summary>
    /// The alliance's account (Critter.BeginAlliance()): the attitude before it plus one, so that 0, as in an
    /// older save, is none; whether the player robbed the ally and whether it fought for him; and whether the
    /// player summoned it. Absent in an older save: no account, and a summoned creature like any ally.
    /// </summary>
    public int allyAttitudeBefore;
    public bool allyRobbed;
    public bool allyFought;
    public bool summonedByPlayer;
    public List<Vector3> path;

    // The lists set_likes_dislikes gave this NPC in a conversation, as types and classes (1000 + type / 16): absent
    // in an older save, so null.
    public List<int> barterLikes;
    public List<int> barterDislikes;

    // What the creature knows of the player (Critter.PerceivePlayer()): absent in an older save, so false.
    public bool awareOfPlayer;
    public bool alertedByPlayer;
    public bool provokedFromRange;

    // The flight (Critter.Retaliate()): absent in an older save, so a creature that has never fled.
    public bool afraid;
    public bool cornered;

    // When the player left the creature's level, by PlayerData.gameTime, if he has not come back since.
    public bool playerAway;
    public double playerLeftAt;
    
    // Animator state
    public int animatorStateHash; // fullPathHash from AnimatorStateInfo
    public float animatorNormalizedTime;
    public float animatorSpeed;
    public string currentAnimation; // Bookkeeping variable for current animation name
    
    // Status effect timers. The two clocks of Paralyze and Confusion are read only from an older save: the
    // spells now hold until the creature is struck (Critter.paralyzed, Critter.confused).
    public float paralyzeTime;
    public float confusionTime;
    public bool paralyzed;
    public bool confused;
    public float curseTime;
    public float damagedTimer;

    // A guard confused off its post walks back to it (Critter.returnToPost): absent in an older save, so false.
    public bool returnToPost;
    
    // State machine variables
    public bool actionDone;
    public bool deathProcessed;
    public bool remainsSpawned;
    public float wallRubTime;
    public float initialTurnAngle;
    
    // Attack lunge state
    public float mLungeTime;
    public Vector3 mLungeDirection;
    public Vector3 mLungeDestination;
    
    // Sprite animation state (for non-Animator critters)
    public float frameTime;
    public int frameIndex;
    
    // Loot
    public List<ObjectSaveData> loot;
    
    // Conversation state/memory between conversations
    public short[] charGlobals;
}

// Player detection mechanics
// stealth - move quietly
// conceal - hard to see
// invisibility - both stealth and conceal
// Detection based on line of sight and making sound (e.g., footsteps, swimming, attack sounds)
// I wonder if the armour type you wear should affect the sounds you make (at least as far as detection goes)
// If someone is attacked and calls for support, response should be to get closer, then reevaluate
// 

public enum EWhoAmI
{
    None,
    Corby,
    Shak,
    Goldthirst,
    Shanklick,
    Eyesnack,
    Marrowsuck,
    Ketchaval,
    Retichall,
    Vernix,
    Lanugo,
    Thorlson,
    DornaIronfist,
    Morlock,
    DrOwl,
    Sseetharee,
    Ishtass,
    SetharStrongarm,
    LakshiLongtooth,
    Hagbard,
    Gulik,
    Steeltoe,
    Golem,
    Judy,
    Prisoner,
    Door,
    Celaven,
    Garamon,
    Zak,
    Jaacar = 64,
    Eb,
    Drog,
    Bragit,
    Brawnclan = 88,
    Hewstone,
    Ironwit,
    Janus,
    Gazer = 110,
    Bandit = 112,
    HeadBandit,
    Issleek,
    Oradinar = 136,
    Linnet,
    Derek,
    Trisch,
    Ree,
    Feznor,
    Rodrick,
    Biden,
    Rawstag,
    Doris = 146,
    Kyle,
    Cecil,
    Meredith,
    Anjor = 161,
    Kneenibble,
    Delanrey = 184,
    Nilpont,
    Folina,
    Illomo,
    Gralwart,
    Shenilor,
    Bronus,
    Ranthru,
    Fyrgen,
    Louvnon,
    Dominus,
    Warren = 207,
    Cardon,
    Guard209,
    Naruto,
    Dantes,
    Kallistan,
    Fintor,
    Bolinard,
    Smonden,
    Jailor,
    Gurstang,
    Griffle,
    Guard219,
    Guard220,
    Imp,
    Guard222,
    
    Tyball = 231,
    Carasso,
    
    Count
}

[System.Serializable]
public struct CritterEncounterData
{
    public int level;
    public int objectIndex;
    public int originalHp;
}

public class Critter : UUObject
{
    private int slot;
    private int frameIndex;
    private float frameTime;
    protected CritterLoader.Critter crit;

    static readonly float kXScale = 0.04f;
    static readonly float kYScale = 0.048f;

    static readonly float kWakeUpRange = 50.0f;

    /// <summary>
    /// How near something has to be for noticing the player to be worth a warning, in metres.
    /// </summary>
    /// <remarks>
    /// Six tiles, the user's choice of 10 October 2026: creatures notice the player from up to ten
    /// tiles (Perception.MaxTiles), and at three the warning lasted less than a second before the
    /// fight took over. And only for a creature that can see him (SeesPlayerFromEyes()), the user's
    /// choice of 3 December 2026: hearing goes through walls, and a noisy player heard the warning from
    /// creatures he never saw. Once started, it lasts while any creature that knows of him is coming,
    /// at any distance. The original has no such warning: its track plays only while the weapon is
    /// drawn (UW.EXE 0x2058d (change_music_maybe, SOUND.C)).
    /// </remarks>
    private const float alertRange = 6.0f * Tile.xzScale;

    // Static cache for string -> enum conversion (zero allocations)
    private static readonly Dictionary<string, CritterSoundType> soundTypeCache;

    static Critter()
    {
        // Initialize sound type cache
        soundTypeCache = new Dictionary<string, CritterSoundType>();
        foreach (CritterSoundType soundType in System.Enum.GetValues(typeof(CritterSoundType)))
        {
            soundTypeCache[soundType.ToString()] = soundType;
        }
    }

    [Tooltip("ScriptableObject containing critter sounds. If assigned, this will be used instead of the sounds array above.")]
    public CritterSoundData soundData;

    public float meleeAttackRange = 4.0f;
    public float meleeAttackHysteresis = 1.0f;

    public List<EObjectType> likes = new();
    public List<EObjectType> dislikes = new();

    public short[] charGlobals;

    public Font debugFont;

    public CutscenePlayer tyballDeath;

    // Confused: it staggers about (DrunkWalk()) until it, or one of its kind within hearing, is struck
    // (EndMindSpells()), as the original's Confusion holds (UW.EXE 0x34d13, sp_confusion, SPELLS.C; UW.EXE
    // 0x1b8fa, critter_mv, AI.C). Saved.
    private bool confused;

    // A creature that holds a post (HoldsPost()) and was confused off it: once the confusion is over, it
    // walks back to its post and faces the way it was placed (WalkBackToPost()). Ours.
    private bool returnToPost;

    private float curseTime;
    private float curseMultiplier = 1.0f;

    private float bobTime;

    private float damagedTimer;

    private float theftDetectedTimer;

    public int range;

    private Renderer eyeGlowRenderer;
    private static readonly Color[] eyeColors = { Color.green, Color.yellow, Color.red };

    // The renderers that paint a glow, and the block that turns it off. Both are set up once,
    // when the creature is initialized.
    private Renderer[] glowingRenderers;
    private MaterialPropertyBlock glowBlock;
    private bool glowHidden;

    // The reach of the player's light, worked out once a frame rather than once per creature.
    private static int glowFrame = -1;
    private static float glowRangeSquared;

    /// <summary>How far past the edge of the player's light a pair of eyes still catches it.</summary>
    /// <remarks>
    /// Eyes shine because they throw light back, so they answer a lamp from a little further off
    /// than the lamp itself reaches. Two tiles is what that looks like in play.
    /// </remarks>
    private const float eyeGlowMarginTiles = 2.0f;

    /// <summary>
    /// True for a renderer that paints a glow on the creature rather than being a light itself.
    /// </summary>
    /// <remarks>
    /// Two kinds carry it. Most creatures have an emission map on their own material -
    /// Rat_Emission, Skeleton_Warrior_Emission and the rest - which paints the eyes and nothing
    /// else. The mongbat and the imp instead wear a particle system for eyes, a pair of electric
    /// sparks on the Particles/Standard Unlit shader, which the mage and the sorceress use too.
    ///
    /// A particle is the glow, so it counts however bright it is. A mesh is a body that happens
    /// to have a glow painted on it, and there the brightness tells the two apart: over white
    /// means the body itself burns - the fire elemental at 2.3, the reaper at 1.3 - and a
    /// creature made of fire should be visible in the dark.
    /// </remarks>
    private static bool PaintsAGlow(Renderer rend)
    {
        Material material = rend.sharedMaterial;
        if (material == null
            || !material.HasProperty(emissionColorPropertyId)
            || !material.IsKeywordEnabled("_EMISSION"))
        {
            return false;
        }

        if (rend is ParticleSystemRenderer)
        {
            return true;
        }

        float brightest = material.GetColor(emissionColorPropertyId).maxColorComponent;
        return brightest > 0.0f && brightest <= 1.0f;
    }

    /// <summary>
    /// Shows the glow of the eyes only as far as the player's light reaches, and two tiles past.
    /// </summary>
    /// <remarks>
    /// The glow is emissive, so darkness does not dim it: in an unlit corridor a pair of eyes
    /// reads from the far end of the level, and a torch in hand made no difference to how far
    /// away you could pick creatures out. The reach is where the player's light ends in black,
    /// taken from FlickerLight, so putting the torch out pulls the eyes in.
    ///
    /// The switch is the emission colour, taken to black through a property block, which leaves
    /// the material alone and instantiates nothing; it is written only when the answer changes.
    /// eyeGlowRenderer is not what carries the glow and cannot be: nothing in the game is tagged
    /// EyeGlow, so that field is null on every creature.
    /// </remarks>
    /// <param name="squaredDistanceToPlayer">Squared, so no root is taken that is not needed.</param>
    private void UpdateEyeGlow(float squaredDistanceToPlayer)
    {
        if (eyeGlowRenderer == null && (glowingRenderers == null || glowingRenderers.Length == 0))
        {
            return;
        }

        if (glowFrame != Time.frameCount)
        {
            glowFrame = Time.frameCount;
            float reach = FlickerLight.PlayerLightReach() + eyeGlowMarginTiles * Tile.xzScale;
            glowRangeSquared = reach * reach;
        }

        bool hide = squaredDistanceToPlayer > glowRangeSquared;
        bool changed = hide != glowHidden || glowBlock == null;
        glowHidden = hide;

        if (!changed && !hide)
        {
            return;
        }

        glowBlock ??= new MaterialPropertyBlock();

        if (eyeGlowRenderer != null && changed)
        {
            // A model that does carry the tag has a renderer of its own for the eyes, and the
            // colour of that one follows the creature's health: it goes off whole, rather than
            // having its colour written over.
            eyeGlowRenderer.enabled = !hide;
        }

        foreach (Renderer rend in glowingRenderers)
        {
            if (rend == null)
            {
                continue;
            }

            if (rend is ParticleSystemRenderer)
            {
                // The particle is the glow rather than a body with a glow on it, so it goes off
                // whole: its shader is unlit, and taking the emission to black would leave the
                // sparks drawn at full brightness. Past the light it is held off every frame,
                // because these are effects the creature switches on and off for itself and one
                // it turns on out there would otherwise light up; inside the light it is handed
                // back on the way in and then left alone.
                if (hide)
                {
                    rend.enabled = false;
                }
                else if (changed)
                {
                    rend.enabled = true;
                }
                continue;
            }

            if (!changed)
            {
                continue;
            }

            rend.GetPropertyBlock(glowBlock);
            glowBlock.SetColor(emissionColorPropertyId,
                hide ? Color.black : rend.sharedMaterial.GetColor(emissionColorPropertyId));
            rend.SetPropertyBlock(glowBlock);
        }
    }

    public bool removeTalker;

    public enum EState
    {
        Initialize,
        Enable,
        Crouch,
        Idle,
        Fidget,
        TurnToWander,
        Wander,
        Converse,
        TurnToApproach,
        Approach,
        CombatIdle,
        CombatTurn,
        Attack,
        ProjectileIdle,
        ProjectileAttack,
        TurnToFlee,
        Flee,
        Flinch,
        Die,
        Dead,
        Cleanup
    }

    public enum EGoal
    {
        Stand0,
        GoTo,
        Wander2,
        FollowTarget,
        Wander4,
        AttackTarget5,
        FleeTarget,
        Stand7,
        Wander8,
        AttackTarget9,
        AwaitConversation,
        Stand11,
        Stand12
    }

    public enum EAttitude
    {
        Hostile,
        Upset,
        Mellow,
        Friendly
    }

    public enum EMovementType
    {
        TwilightZone,
        Walking,
        Flying,
        Swimming,
        Creeping,
        Crawling
    }

    public EState state;
    protected float stateTime;
    private float wallRubTime;

    public int hp;
    public EGoal goal;
    public int gtarg;
    public int critterLevel;
    public int talkedTo;

    public EAttitude attitude;

    /// <summary>
    /// When this creature last kept the combat music going - came into reach, swung, shot or was
    /// hit - on the music's clock. Not saved: after a load the next blow sets it again.
    /// </summary>
    [NonSerialized] public float lastFightTime = float.NegativeInfinity;

    //public int height;
    public int yhome;
    public int xhome;
    public int heading;
    public int hunger;
    public EWhoAmI whoami;

    // Bit 2 of critterData[6]: a marker the level designers put on 138 of the 872 placed creatures,
    // and which nothing in UW.EXE ever sets or clears. One branch of the original (0x25a7b) gates
    // two bonuses on it, +7..12 on the attack score and +4..15 on the damage; the other 84% get
    // neither. It also multiplies the creature's own armour by 5/3, in GetArmourByBodyPart().
    public bool elite;

    // Bit 4 of critterData[6], bit 12 of the original's word at 0x0d: the loot of this creature is
    // already made, so none is made for it (UW.EXE 0x83a16). The designers set it on 33 of the 595
    // creatures, most of them named characters whose belongings were placed by hand. It is public so
    // that Instantiate() carries it into a create-object trap's copy, which copies the whole record
    // in the original too (0x8418f).
    public bool lootAlreadyMade;

    // Ours: the second or later creature a trap has made because the player set it off
    // (Trap.CountCreatureCopy()). Nothing in the original tells such a creature apart.
    public bool repeatTrapCopy;

    // Whether this creature gives the player nothing when it dies: no experience, and no loot,
    // neither its own nor the template's inventory. The option is read when each reward would come,
    // so the loot follows it at the creature's first run and the experience at its death.
    private bool WithholdsReward => repeatTrapCopy && PlayerInput.RewardOnlyFirstTrapCopy;

    // Bit 0 of critterData[6], bit 8 of the original's word at 0x0d: a creature the repopulation made
    // (UW.EXE 0x85066 marks the template, and the copy inherits it). While one stands near a template,
    // its trap makes nothing (Repopulation.MarkedCreatureNear()). The designers left it on one creature.
    public bool repopulationMark;

    // Ours: the index of the trap whose repopulation made this creature, 0 for any other. That trap
    // makes nothing more while this creature is alive (Repopulation).
    public int repopulationTrap;

    // Ours: which copy of its trap the repopulation made this creature, 1 for the first and 0 for a
    // creature it did not make. From the second on a copy carries no loot and the n-th pays 1/n of its
    // experience, so that a trap the dungeon refills by itself is no endless well of either.
    public int repopulationCopy;

    // Whether this creature carries no loot: a repeat of a trap the player set off, when the option
    // asks for it, or a repopulation copy after the first.
    private bool WithholdsLoot => WithholdsReward || repopulationCopy > 1;

    /// <summary>Whether the creature is alive: not dying, dead or being cleared away.</summary>
    public bool IsAlive => hp > 0 && state is not (EState.Die or EState.Dead or EState.Cleanup);

    // Whether the last blow that hurt this creature was the player's: his weapon, missile or spell
    // (StruckByPlayer()). Only then does its death pay experience, as in the original, which pays
    // only when the attacker's index is 1, the player (UW.EXE 0x1c409). Another creature's blow,
    // lava and the Rune of Warding, which strikes with no attacker, leave it false.
    private bool lastBlowByPlayer;

    // Bit 7 of critterData[2], byte 0x0a of the original's record: a creature with it set neither
    // raises the pack alarm when struck nor answers one (UW.EXE 0x1c383, 0x1ba43). Nothing in UW.EXE
    // sets it, and the creature initializer 0x7010e clears it on a creature made from nothing, so it
    // is level data: 149 of the 595 creatures a player can reach have it, 122 of them hostile from the
    // start, spread over every type and every level but the last. Read and kept, but obeyed only
    // while honourDeafToPackAlarm is on.
    public bool deafToPackAlarm;

    // Off: every creature takes part in the pack alarm, the user's choice of 12 October 2026. What the
    // designers meant by the bit is not known, and as data it looks arbitrary - two goblins of one camp
    // can differ by it - so it is not obeyed until a reason turns up. Turn it on to have the original's
    // rule whole: a marked creature then sounds no alarm when struck, and stays put, neither turned
    // hostile nor told where the player is, when its kin are.
    private const bool honourDeafToPackAlarm = false;

    // Whether this creature is out of the pack alarm both ways (see deafToPackAlarm).
    private bool OutOfPackAlarm => honourDeafToPackAlarm && deafToPackAlarm;

    // The speeds the Walk and the Run clips were animated for, in metres a second at the animator's speed 1, its
    // state's multiplier included: the creature moved at 1 and 3 until mod 2220 (Kweepa fitted the walk of the ghoul,
    // 0.6, and of the outcast, 1.25), and now moves at its data's (WalkSpeed, RunSpeed) with the clip sped up or slowed
    // to match (ScaleGait()). The prefabs' values were measured on the clips (9 December 2026): how fast the toes slide
    // back while on the ground, by forward kinematics of the skeleton in the FBX; a goblin's walk 1.29 and run 3.82.
    // Flyers, swimmers and crawlers, with no foot on the ground, keep 1 and 3. They are the model's as it was made:
    // one drawn bigger takes longer steps (clipGrowth).
    [UnityEngine.Serialization.FormerlySerializedAs("walkSpeed")]
    public float walkClipSpeed = 1.0f;
    [UnityEngine.Serialization.FormerlySerializedAs("runSpeed")]
    public float runClipSpeed = 3.0f;

    // How much longer the model's steps are than as made, 1 for most: how much bigger it is drawn (CreatureBodies),
    // and stretched forwards (ModelStretch). Set with the growth, in ApplyOwnBody().
    private float clipGrowth = 1.0f;

    // The fastest the Walk clip may be played, as a share of walkClipSpeed, for a creature whose walk is made to be
    // slow; 0 for none. 1.3 on the ghoul, whose shamble (0.59 m/s) looked wrong at its data's walk, 2.8 times as
    // fast: the user's choice of 9 December 2026. It caps WalkSpeed, so the ghoul walks at 0.77 m/s, not 1.65.
    public float maxWalkClipRate = 0.0f;

    public float flyerBobMagnitude = 0.5f; // 0.1 on the bats and the imp, 0.2 on the gazer, 0 on Tyball
    public float flyerBobSpeed = 1.0f; // 3 on the bats and the imp, 4 on the gazer

    public int originalHp;

    public EMovementType movementType;

    private float flyerBobTime;
    private float mLungeTime;
    private float mLungeIdealRange = 1.0f;
    private Vector3 mLungeDestination;
    private Vector3 mLungeDirection;

    /// <summary>
    /// The creature this one fights, null for the player. Set for a player's ally by the fight it
    /// joins (AllyJoinsFight()), and for any creature by a blow across the ally divide
    /// (StruckByCreature()): the original's goal target (gtarg), written by UW.EXE 0x1b8fa (critter_mv,
    /// AI.C). Set through SetTarget(). Saved as the target's handle (UUObject.PersistentHandle()), since a
    /// creature made in play, summoned or spawned, has no object index.
    /// </summary>
    public Critter attackTarget;

    // The handle of attackTarget read from a save, resolved at the creature's first update
    // (ResolveSavedTarget()), when every object of the level is there; 0 for none.
    private int savedTargetIndex;

    /// <summary>
    /// The creature now fights <paramref name="target"/>, which is given its handle at once: saved later, its
    /// own record may already be written, so the handle cannot wait for the save.
    /// </summary>
    private void SetTarget(Critter target)
    {
        target.PersistentHandle();
        attackTarget = target;
    }

    /// <summary>
    /// The player's ally: the original's bit 6 of byte 0x19, set by the Ally spell (UW.EXE 0x34c98,
    /// sp_charm, SPELLS.C), by the player's Summon Monster (UW.EXE 0x351e5, creat_spell) and by a
    /// conversation that leaves the attitude at 6. Saved. Begun by BeginAlliance(), ended by EndAlliance().
    /// </summary>
    public bool playerAlly;

    // The alliance's account (BeginAlliance(), EndAlliance()), saved: the attitude the creature had when it
    // began, and whether the player robbed it in a trade or it had to fight for him meanwhile.
    private EAttitude allyAttitudeBefore = EAttitude.Mellow;
    private bool allyRobbed;
    private bool allyFought;

    /// <summary>
    /// Made by the player's Summon Monster (Magic.CastSummonMonster()): it never talks or trades, and when
    /// its alliance ends it is left upset (EndAlliance()). The user's rule, 5 December 2026. Saved.
    /// </summary>
    public bool summonedByPlayer;

    /// <summary>
    /// The object index of the creature that summoned this one, 0 for none. The original's summoning
    /// mage has its own missiles strike what it summoned, which stands in its line of fire (UW.EXE
    /// 0x351e5, creat_spell, SPELLS.C, puts it 1.5 tiles ahead; a missile has no side test, UW.EXE
    /// 0x258cf, missile_thwack, COMBAT.C); here they pass through it (Projectile.SparedBy()), the user's
    /// choice of 30 November 2026. Saved.
    /// </summary>
    public int summonerIndex;

    // Track whether alert sound has been played for current detection session
    private bool hasPlayedAlertForCurrentDetection;

    // And whether this creature has started the warning music in it: one that noticed the player
    // from farther than alertRange starts it when it comes within it.
    private bool hasStartedAlertMusicForCurrentDetection;

    // the lurker's prefab sets 90 for wander, approach, combat and flee, 60 and 360 for the two turn turns
    public float wanderTurnSpeed = 180.0f;
    public float approachTurnSpeed = 360.0f;
    public float combatTurnSpeed = 360.0f;
    public float combatTurnTurnSpeed = 120.0f;
    public float projectileTurnSpeed = 360.0f;
    public float fleeTurnTurnSpeed = 540.0f;
    public float fleeTurnSpeed = 180.0f;

    public float minCeilingDistance = 1.0f; // 1.5 on the gazer

    [Tooltip("Game objects to hide when dead (e.g., helmet, non-lootable items) to avoid confusion with loot")]
    public GameObject[] nonLoot;

    private float initialTurnAngle;

    private static int ExtractBits(byte[] data, byte i, int b0, int b1)
    {
        int v = (data[i + 1] << 8) | data[i];
        return (v >> b0) & ((1 << (1 + b1 - b0)) - 1);
    }

    /// <summary>
    /// Bit 2 of critterData[6]. Nothing in UW.EXE ever sets or clears it, so it is level data:
    /// 138 of the 872 placed creatures carry it (UW.EXE 0x25a7b).
    /// </summary>
    private static bool IsEliteInData(byte[] critterData)
    {
        return critterData != null && (critterData[6] & (1 << 2)) != 0;
    }

    /// <summary>
    /// Bit 4 of critterData[6]: the loot is already made. UW.EXE 0x83a16 tests it, sets it once the
    /// loot is made, and the creature initializer 0x7010e clears it on a creature made from nothing.
    /// </summary>
    private static bool IsLootMadeInData(byte[] critterData)
    {
        return critterData != null && (critterData[6] & (1 << 4)) != 0;
    }

    /// <summary>Bit 0 of critterData[6]: see <see cref="repopulationMark"/>.</summary>
    private static bool IsRepopulationMarkInData(byte[] critterData)
    {
        return critterData != null && (critterData[6] & 1) != 0;
    }

    /// <summary>Bit 7 of critterData[2]: see <see cref="deafToPackAlarm"/>.</summary>
    private static bool IsDeafToPackAlarmInData(byte[] critterData)
    {
        return critterData != null && (critterData[2] & 0x80) != 0;
    }

    /// <summary>
    /// Reads the four markers, <see cref="elite"/>, <see cref="lootAlreadyMade"/>,
    /// <see cref="deafToPackAlarm"/> and <see cref="repopulationMark"/>, back from the level rather
    /// than trusting the save. They are static data, and a save written before a marker existed
    /// answers false for every creature already on a level the player had visited - which would leave
    /// it dead for anyone carrying on an old game. Creatures with no level of origin, summoned ones and
    /// a trap's copies, keep what they were given.
    /// </summary>
    private void RefreshMarkersFromLevel()
    {
        if (originalLevel <= 0 || objectIndex <= 0 || objectIndex >= 256 || LevelLoader.sLevelLoader == null)
        {
            return;
        }

        byte[] fromLevel = LevelLoader.sLevelLoader.ReadCritterDataFromLevel(originalLevel, objectIndex);
        if (fromLevel != null)
        {
            elite = IsEliteInData(fromLevel);
            lootAlreadyMade = IsLootMadeInData(fromLevel);
            deafToPackAlarm = IsDeafToPackAlarmInData(fromLevel);
            repopulationMark = IsRepopulationMarkInData(fromLevel);
        }
    }

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);

        // get all properties from critterData
        // some levels have critters that are never spawned, with object index >= 256
        // these critters won't have critterData, and can probably be deleted
        if (critterData != null)
        {
            hp = critterData[0];
            goal = (EGoal)(critterData[3] & 15);
            gtarg = ExtractBits(critterData, 3, 4, 11);
            critterLevel = critterData[5] & 15;
            talkedTo = critterData[6] & (1 << 5);
            attitude = (EAttitude)(critterData[6] >> 6);
            //height = ExtractBits(critterData, 7, 6, 12);
            yhome = ExtractBits(critterData, 14, 4, 9);
            xhome = ExtractBits(critterData, 14, 10, 15);
            heading = critterData[16] & 31;
            hunger = critterData[17] & 127;
            whoami = (EWhoAmI)critterData[18];
            elite = IsEliteInData(critterData);
            lootAlreadyMade = IsLootMadeInData(critterData);
            deafToPackAlarm = IsDeafToPackAlarmInData(critterData);
            repopulationMark = IsRepopulationMarkInData(critterData);

            movementType = GetMovementTypeFromData();
        }

        originalHp = hp;

        // try to keep rodrick in the hall area
        range = (whoami == EWhoAmI.Rodrick) ? 15 : 20;
    }

    /// <summary>
    /// Adds <see cref="VisibilityGroup"/> when missing. Called from <see cref="Start"/>,
    /// <see cref="PostLoadInitialize"/>, and <see cref="PrepareVisibilityAfterTemplateClone"/>.
    /// </summary>
    private void EnsureVisibilityGroup()
    {
        cachedVisibilityGroup = GetComponent<VisibilityGroup>();
        if (cachedVisibilityGroup == null)
        {
            cachedVisibilityGroup = gameObject.AddComponent<VisibilityGroup>();
            cachedVisibilityGroup.Initialize();
        }
    }

    /// <summary>
    /// Call immediately after Instantiate from a scene template (<see cref="Trap.DoCreateObjectTrap"/>).
    /// Resets VisibilityGroup defaults so PVS-culled templates do not produce clones with all-false logical mesh state.
    /// </summary>
    public void PrepareVisibilityAfterTemplateClone()
    {
        EnsureVisibilityGroup();
        cachedVisibilityGroup.ReinitializeLogicalDefaultsAllVisible();
    }

    public void Start()
    {
        EnsureVisibilityGroup();
    }

    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);
        // look up the critter
        crit = CritterLoader.GetCritter(type);

        cachedCharacterController = GetComponent<CharacterController>();
        cachedAnimator = GetComponent<Animator>();
        EnsureVisibilityGroup();

        // Flush visibility state to ensure it's correctly synced after load
        // This ensures the first Update() frame will have correct visibility
        cachedVisibilityGroup.FlushVisibilityState();

        // Only set slot for critters without Animators (legacy sprite-based critters)
        if (cachedAnimator == null)
        {
            slot = 32; // idle
        }

        switch (movementType)
        {
        case EMovementType.TwilightZone:
            if (isTwilightZone)
            {
                // type/slot - character
                // 79/32 - bat
                // 79/40 - teeth
                // 79/80 - spiral
                // 79/128 - devil panther
                // 125/32 - lightning
                // 125/80 - fish              
                // 126/32 - eyeball
                // 126/80 - skull

                // these rules don't seem quite right, but
                // importantly they work for the lightning.
                int[] slots = { 32, 40, 80, 128 };
                slot = slots[((int)whoami) & 3];
                if (crit.slots[slot, 0] == null)
                {
                    slot = slots[((int)whoami) & 2];
                }
            }
            break;
        case EMovementType.Flying:
            switch (type)
            {
            case EObjectType.Imp:
            case EObjectType.Mongbat:
            case EObjectType.CaveBat:
            case EObjectType.VampireBat:
            case EObjectType.Tyball:
            case EObjectType.Gazer:
            case EObjectType.GhostA:
            case EObjectType.GhostB:
            case EObjectType.GhostC:
            case EObjectType.DireGhost:
            case EObjectType.Wisp:
                // don't want the defaults
                break;
            default:
                cachedCharacterController.center = Vector3.zero;
                cachedCharacterController.height = 1.0f;
                break;
            }
            break;
        case EMovementType.Creeping:
        case EMovementType.Crawling:
            switch (type)
            {
            case EObjectType.Reaper: // reaper is crawling :O
                // don't want the defaults
                break;
            default:
                cachedCharacterController.center = 0.5f * Vector3.up;
                cachedCharacterController.height = 1.0f;
                break;
            }
            break;
        }

        ApplyOwnBody();

        if (cachedCharacterController != null)
        {
            if ((movementType is EMovementType.Crawling or EMovementType.Creeping or EMovementType.Walking && type != EObjectType.Wisp)
                || type == EObjectType.Tyball)
            {
                // steps are 0.75m: the way is sought over one floor step whatever the body
                // (PathStep), and the controller climbs as much of it as Unity lets it, never more
                // than its height: a higher step offset is refused with "Step offset can't be greater
                // than the height of the character controller" and cut to the height (measured on
                // the worms and slugs, 0.5 m tall and 0.25 m of radius, the radius not counted; fix
                // 744). A hair under it, so the equal value is not left to the rounding. A body
                // shorter than a step climbs it on its way (IsClimbingStep()).
                takesFloorStep = true;
                cachedCharacterController.stepOffset = Mathf.Min(FloorStep, cachedCharacterController.height - 0.01f);
                // recommendation is skin width is 10% of radius
                cachedCharacterController.skinWidth = 0.1f * cachedCharacterController.radius;
                Vector3 center = cachedCharacterController.center;
                center.y += cachedCharacterController.skinWidth;
                cachedCharacterController.center = center;

                // Ceiling layer exclusion - allows large stepOffset in tight vertical spaces
                int ceilingLayer = LayerMask.NameToLayer("Ceiling");
                if (ceilingLayer >= 0)
                {
                    cachedCharacterController.excludeLayers |= (LayerMask)(1 << LayerMask.NameToLayer("Ceiling"));
                }
            }
        }

        name += " " + GetGivenName();

        if (whoami == EWhoAmI.Tyball)
        {
            singularName = "mage";
        }

        // Any renderer, and inactive ones too: the eyes are not always a skinned mesh, and on a
        // model where they start switched off this search came back empty.
        eyeGlowRenderer = GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.CompareTag("EyeGlow"));

        // What actually glows, which is not the same thing: the eyes are painted by an emission
        // map on the creature's own material, so the renderer to reach for is whichever one wears
        // a material with emission on.
        glowingRenderers = GetComponentsInChildren<Renderer>(true)
            .Where(r => r != eyeGlowRenderer && PaintsAGlow(r)).ToArray();

        // Defer animator restore to LateUpdate so it runs after any Start() (e.g. BaseCritterSM) that would overwrite it
        if (restoredFromSave && cachedAnimator != null && savedAnimatorStateHash != 0)
        {
            pendingAnimatorRestore = true;
        }

        // A creature saved dying or dead comes back without what SetState() did on the way in - its
        // CharacterController on over the body, a goblin's weapons back in its hand, a fire elemental
        // crackling - so it goes at once and leaves its remains, as when the player comes back to its
        // level (OnEnable()); from Update(), since the load walks the level's objects (fix 567). So does
        // a body a build of 24-28 November 2026 stood up and saved standing (fix 652): its death is
        // counted and it has no hit points, whatever its state says. Restored as a creature, it died
        // again with the victory fanfare when the player came near (fix 667).
        if (restoredFromSave && (state is EState.Die or EState.Dead || (deathProcessed && hp <= 0)))
        {
            SetState(EState.Cleanup);
        }

        // a human cannot see in the dark, and carries a light (mod 2310)
        CarriedLight.Attach(this);
    }

    private List<Vector3> path;
    protected CharacterController cachedCharacterController;
    protected Animator cachedAnimator;
    protected VisibilityGroup cachedVisibilityGroup;

    // Temporary storage for animator state during load
    private int savedAnimatorStateHash = 0;
    private float savedAnimatorNormalizedTime = 0f;
    private float savedAnimatorSpeed = 1f;
    private bool pendingAnimatorRestore = false;

    // Reusable arrays for step height checking to avoid allocations
    private readonly int[] fromHeights = new int[4];
    private readonly int[] toHeights = new int[4];

    // Maximum drop height in meters that the critter can safely drop down
    public float maxDropHeight = 2.0f;

    /// <summary>
    /// One floor step, 0.75 m, with a margin: what a walker, crawler or creeper goes up or down on its
    /// way, whatever the size of its body, as the original's walkers do: their path search refuses
    /// only a step up of more than one floor unit (UW.EXE 0x16196, hyp_move, PATHFIND.C).
    /// </summary>
    private const float FloorStep = 0.8f;

    /// <summary>Whether this creature walks over one floor step (FloorStep): the walkers, crawlers and creepers, and Tyball.</summary>
    private bool takesFloorStep;

    /// <summary>
    /// The step this creature's way is sought over, up and, unless fleeing, down: one floor step for
    /// those that walk it (takesFloorStep), whatever their controller takes by itself; for the rest
    /// the controller's own step. Since mod 2230 a worm or a slug is 0.5 m tall, and its controller's
    /// step can be no more than that, so its way had stopped at every step (fix 744).
    /// </summary>
    private float PathStep => takesFloorStep ? FloorStep : cachedCharacterController.stepOffset;

    // Cached current tile - updated each frame in Update()
    private Tile cachedCurrentTile;

    Vector3 GetLookahead(float a)
    {
        // No way left to look along: straight ahead (a state entered without a path threw here every frame, fix 497)
        if (path == null || path.Count == 0)
        {
            return transform.position + a * transform.forward;
        }

        Vector3 to = path[0] - transform.position;
        float d = to.magnitude;
        if (d > a)
        {
            return transform.position + a * to.normalized;
        }
        else if (path.Count < 2)
        {
            return path[0];
        }
        else
        {
            a -= d;
            to = path[1] - path[0];
            return path[0] + a * to.normalized;
        }
    }

    bool TurnTo(Vector3 point, float turnSpeed, float doneAngle)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0.0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            direction.Normalize();
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                turnSpeed * WorldTime.DeltaTime);
            return Vector3.Angle(transform.forward, direction) < doneAngle;
        }

        return true;
    }

    /// <summary>
    /// Checks if a bridge is at approximately the correct height for the critter.
    /// Returns true if the bridge is at the critter's height (within PathStep tolerance).
    /// </summary>
    private bool IsBridgeAtHeight(Bridge bridge, float critterHeight)
    {
        if (bridge == null)
            return false;

        float bridgeWorldHeight = bridge.z * yScale;
        float heightDifference = Mathf.Abs(bridgeWorldHeight - critterHeight);
        return heightDifference < PathStep;
    }

    /// <summary>
    /// Checks if a tile has a bridge at approximately the correct height for the critter.
    /// Returns true if a bridge is found at the critter's height (within PathStep tolerance).
    /// </summary>
    private bool HasBridgeAtHeight(Tile tile, float critterHeight)
    {
        if (tile == null)
            return false;

        return IsBridgeAtHeight(tile.bridge, critterHeight) || IsBridgeAtHeight(tile.upperBridge, critterHeight);
    }

    private void UpdateLunge()
    {
        if (mLungeTime <= 0.0f)
            return;

        Vector3 targetPos = GetTargetFootPos();
        TurnTo(targetPos, combatTurnSpeed, 20.0f);

        // Check if we've reached the ideal location (plane crossing check)
        Vector3 fromDest = transform.position - mLungeDestination;
        float dotProduct = Vector3.Dot(fromDest, mLungeDirection);
        float distanceToPlayer = Vector3.Distance(transform.position, targetPos);

        if (dotProduct > 0.0f || distanceToPlayer < mLungeIdealRange)
        {
            // Reached ideal location or close enough to player, stop lunging
            mLungeTime = 0.0f;
            return;
        }

        mLungeTime -= WorldTime.DeltaTime;

        // Check tile one character radius ahead for dangerous terrain
        Vector3 checkAheadPos = transform.position + mLungeDirection * cachedCharacterController.radius;
        Tile checkAheadTile = LevelLoader.GetTile(Tile.GetTileX(checkAheadPos.x), Tile.GetTileY(checkAheadPos.z));
        bool safeTerrain = true;

        if (checkAheadTile != null && movementType != EMovementType.Flying)
        {
            ETerrainType terrainType = checkAheadTile.GetFloorTerrain();
            if (movementType == EMovementType.Swimming)
            {
                // Swimmers can only go through water
                safeTerrain = terrainType == ETerrainType.Water;
            }
            else
            {
                // Non-swimmers and non-flyers avoid water, and lava unless fire does not hurt them
                safeTerrain = terrainType != ETerrainType.Water
                    && (terrainType != ETerrainType.Lava || !AvoidsLava());

                // Check if there's a bridge at approximately the correct height
                // If so, mark as safe terrain even if the floor below is water or lava
                if (HasBridgeAtHeight(checkAheadTile, transform.position.y))
                {
                    safeTerrain = true;
                }
            }
        }

        // Check the final destination tile
        Tile finalTile = LevelLoader.GetTile(Tile.GetTileX(mLungeDestination.x), Tile.GetTileY(mLungeDestination.z));
        bool finalTileAcceptable = false;

        if (finalTile != null && cachedCurrentTile != null && finalTile.type != 0)
        {
            // Check if there's a bridge at approximately the correct height
            // Swimmers and flyers don't check bridges (swimmers stay in water, flyers ignore terrain)
            if (movementType != EMovementType.Flying && movementType != EMovementType.Swimming)
            {
                float critterHeight = transform.position.y;
                finalTileAcceptable = HasBridgeAtHeight(finalTile, critterHeight);
            }

            // If no bridge at right height, check floor height
            if (!finalTileAcceptable)
            {
                finalTileAcceptable = finalTile.floorHeight >= cachedCurrentTile.floorHeight - 2;
            }
        }

        if (finalTileAcceptable && safeTerrain)
        {
            Vector3 move = mLungeDirection * (LungeSpeed * WorldTime.DeltaTime);
            if (movementType != EMovementType.Flying)
            {
                move.y += Physics.gravity.y * WorldTime.DeltaTime;
            }

            // Apply overlap avoidance to prevent moving into other critters
            move = ApplyOverlapAvoidance(move, updateWallRubTime: false);

            RememberPushSpeed(move);
            cachedCharacterController.Move(move);
        }
    }

    private ObjectsData.CritterData stats => DataLoader.sDataLoader.objectsData.critterStats[(int)type & 63];

    /// <summary>
    /// Attack charge scale from the original executable, sixteen entries at 0x5619:0000 in UW1
    /// and 0x609e:0000 in UW2. The creature builds charge while it winds up and the strike
    /// multiplies its rolled damage by scale / 128, from 0.39x uncharged to 1.99x fully wound up.
    /// </summary>
    private static readonly int[] attackChargeScale =
    {
        50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 155, 170, 185, 205, 230, 255
    };

    private int attackIndex;

    /// <summary>
    /// Charge the creature built before it committed to the swing. A creature within reach spends
    /// each tick either starting an attack - one chance in four, which picks the attack, writes
    /// the action code and begins the swing - or building charge; the blow then clears it. So the
    /// charge at the blow is the run of ticks before that one in four came up: a geometric draw
    /// with a mean of 3, capped at the top of the table.
    /// </summary>
    private int RollAttackCharge()
    {
        int charge = 0;
        while (charge < attackChargeScale.Length - 1 && Random.value >= 0.25f)
        {
            ++charge;
        }

        return charge;
    }

    private int attackChanceToHit => stats.AttackChanceToHit[attackIndex];

    private int attackDamage => stats.AttackDamage[attackIndex];

    /// <summary>
    /// Weighted roulette over the three attacks, the way the original does it: the probability
    /// bytes of the triple sum to 100 for every creature in the data.
    /// </summary>
    private void ChooseAttack()
    {
        int ticket = Random.Range(0, 100);
        for (attackIndex = 0; attackIndex < 2; ++attackIndex)
        {
            if (stats.AttackProbability[attackIndex] > ticket)
            {
                return;
            }
            ticket -= stats.AttackProbability[attackIndex];
        }
    }

    private int strength => (int)(stats.Strength * curseMultiplier);

    private int equipDamage => (int)(stats.EquipDamage * curseMultiplier);

    public int race => stats.Race;

    /// <summary>
    /// Bit 0 of the record's byte 0x0a, the passive bit of the original's creature record: the
    /// player's critical miss on such a creature does not wear his weapon (UW.EXE 0x24ac9,
    /// frp_check, COMBAT.C). The beasts, slugs, bats, spiders, lurkers, ghosts and the wisp have it.
    /// </summary>
    public bool IsPassive => (stats.Passive & 1) != 0;

    private int blood => stats.Blood;

    private int poison => stats.Poison;

    public int height => DataLoader.sDataLoader.comObjProps[(int)type].height;

    private bool canOpenDoors => DataLoader.sDataLoader.comObjProps[(int)type].canOpenDoors;

    /// <summary>
    /// How far from home, in tiles, a hostile creature keeps to when nothing draws it: its territory, the
    /// high nibble of byte 0x1c, beyond which the original walks a creature on a wander leash home
    /// (UW.EXE 0x1928f), and never less than the 3 tiles the remake's wander picks its points within
    /// (FindWanderPoint()). The remake used to read byte 0x1c whole for this, and for a detection radius,
    /// which the original never does: its low nibble is the courage.
    /// </summary>
    private int homeZone => Mathf.Max(stats.Territory, 3);

    /// <summary>
    /// How far from home, in tiles, a creature's paths may go: the remake's range, 20 tiles (15 for
    /// Rodrick), except for a free wanderer, goal 2, which has no home in the original - no leash in a
    /// chase (UW.EXE 0x19541 asks only of a creature whose saved goal is 4) and none at rest (0x1928f is
    /// goals 4 and 8) - and here goes anywhere on the level. The user's choice, 11 October 2026. A
    /// fleeing creature's paths go anywhere too, so that the range does not corner it (RunAway()).
    /// </summary>
    private int pathRange => goal == EGoal.Wander2 || fleePathing ? 64 : range;

    // Whether the creature stands farther from home than homeZone.
    private bool OutsideHomeZone()
    {
        Vector2Int ownTile = TileOf(transform.position);
        int dx = ownTile.x - xhome;
        int dy = ownTile.y - yhome;
        return dx * dx + dy * dy > homeZone * homeZone;
    }

    private int baseDefence => stats.Defence;

    private int treasureProb => stats.treasureLoot >> 4;
    private int treasureStackProb => stats.treasureLoot & 15;

    private int foodProb => stats.foodLoot & 15;
    private EObjectType foodItem => EObjectType.PieceOfMeat + (stats.foodLoot >> 4);

    public override int GetDefence()
    {
        // a frozen creature keeps it: UW.EXE 0x24ac9 (frp_check, COMBAT.C) never looks at Freeze Time (fix 601)
        return (int)(baseDefence * curseMultiplier);
    }

    private bool isTwilightZone => type is EObjectType.TwilightZoneA or EObjectType.TwilightZoneB or EObjectType.TwilightZoneC;

    /// <summary>
    /// How this creature moves. The original picks it from critterStats byte 0x0a: bit 7 flies and
    /// bit 6 swims, on movement records of their own, and anything else walks (UW.EXE 0x1b270 to
    /// 0x1b2b0). WARNING: here it comes from the category, byte 0x10, which is the wrong field: the
    /// original does not read it for this. The two agree but for category 0, the ethereal, and for
    /// Tyball, a flyer of category 1 whose path picks walking or flying (GetPath()). Read as
    /// TwilightZone, category 0 kept the ghosts, the dire ghost, the gazer and the wisp - flyers
    /// all four - on the ground, where a step that a walker climbs stopped them; so a category-0
    /// type with bit 7 flies here too. The shadow beast, of the same category and no flyer, and the
    /// creatures of the Ethereal Void keep TwilightZone, which counts as airborne (IsAirborne()):
    /// for the shadow beast, a walker in the original, that is a choice and not this rule.
    /// </summary>
    private EMovementType GetMovementTypeFromData()
    {
        EMovementType fromCategory = (EMovementType)(stats.Category & 0xf);
        if (fromCategory == EMovementType.TwilightZone && !isTwilightZone && (stats.Passive & 0x80) != 0)
        {
            return EMovementType.Flying;
        }
        return fromCategory;
    }

    public static bool canBeSummoned(EObjectType type)
    {
        return DataLoader.sDataLoader.comObjProps[(int)type].canBeSummoned;
    }

    public static ObjectsData.CritterData getStats(EObjectType type)
    {
        return DataLoader.sDataLoader.objectsData.critterStats[(int)type - 64];
    }

    private readonly Collider[] sphereOverlapCache = new Collider[12];

    protected Vector3 swimmerDesiredMotion;

    // The step a walking creature takes in its combat stance when it is crowded: where to, how
    // fast, how long it has left, and how long until it decides again. See UpdateCombatStep().
    private Vector3 combatStepDirection;
    private float combatStepSpeed;
    private float combatStepTime;
    private float combatStepDecisionTime;

    /// <summary>
    /// How often a crowded creature decides its step again: on every tick, as the original does,
    /// and a creature in a fight ticks every 4/16 s (UW.EXE 0x197af sets its counter to 4 on every
    /// exit, 0x1b8bb adds it).
    /// </summary>
    private const float CombatStepPeriod = 0.25f;

    /// <summary>
    /// The longest a creature stands in its combat stance before it swings again. In the original
    /// a swing is five ticks from the decision to the blow (UW.EXE 0x1b138), the tick after the blow
    /// decides again, and each deciding tick swings one time in four (0x197af, 0x19a09): blow to
    /// blow is 0.25 * (5 + N) s with N geometric, 2.25 s on average, 1.5 s at least. Here the
    /// swing's clip runs 1.85 s to its FinishedEvent(), so a stance of up to 0.8 s gives the same
    /// average, 2.25 s, with a narrower spread; ending the swing a tick after its blow and rolling
    /// on every tick would give the spread as well, but cuts the clip's follow-through. The stance
    /// was 0.5-2.5 s, 3.35 s blow to blow, and the creatures swung 1.4 times more slowly.
    /// </summary>
    private const float StanceMaxSeconds = 0.8f;

    /// <summary>
    /// One unit of a creature's speed in metres a second. The original moves a creature only on its
    /// tick, by speed * 47 (0x2b799 in 0x2b5dc) over the tick's 64 timer units (0x1616b), in sixteenths
    /// of an eighth of a tile (0x2c9a0, 0x2c621): 47/256 of a tile a second.
    /// </summary>
    private const float CreatureSpeedUnit = 47.0f / 256.0f * Tile.xzScale;

    /// <summary>
    /// The creature's walk, in metres a second: critterStats byte 0x0b, the original's <c>speed</c>, at which it
    /// wanders (UW.EXE 0x18cb1, crit_drunkwalk, AI.C), goes anywhere but to an attack (UW.EXE 0x18441,
    /// crit_head_for_loc, PATHFIND.C) and flees from afar (UW.EXE 0x1a0aa, crit_flee, AI.C): a slug 0.55, a
    /// goblin 2.2, a bat 4.4. At the original's own unit, CreatureSpeedUnit, not scaled to the remake's slower
    /// walk: the user's choice of 9 December 2026, since the sprint's top is the original's walk.
    /// </summary>
    private float WalkSpeed => maxWalkClipRate > 0.0f
        ? Mathf.Min(DataWalkSpeed, maxWalkClipRate * walkClipSpeed)
        : DataWalkSpeed;

    private float DataWalkSpeed => (stats.WalkSpeed > 0 ? stats.WalkSpeed : NoDataSpeed) * CreatureSpeedUnit;

    /// <summary>
    /// The creature's run, in metres a second: critterStats byte 0x0c, the original's <c>run</c>, at which it
    /// chases (UW.EXE 0x18441, crit_head_for_loc, PATHFIND.C, with goal 5) and flees within 8 tiles (UW.EXE
    /// 0x1a0aa), and runs home or for cover: a goblin 4.4, a bat or a mongbat 6.6; a slug 0.55 in the data, 1.0
    /// here (SlugRunSpeed). Same unit and fallback as WalkSpeed.
    /// </summary>
    private float RunSpeed => type is EObjectType.FleshSlug or EObjectType.AcidSlug
        ? Mathf.Max(DataRunSpeed, SlugRunSpeed)
        : DataRunSpeed;

    private float DataRunSpeed => (stats.Speed > 0 ? stats.Speed : NoDataSpeed) * CreatureSpeedUnit;

    /// <summary>
    /// The slugs' run, in metres a second: at least 1 m/s, where the original's data gives them 0.55 m/s
    /// walking and running alike, so slow that one never caught a player who walked away. Ours, the user's
    /// choice of 12 December 2026, tried in play: the remake moves more briskly than the original. Their
    /// walk, at which they wander and step in a fight, stays the data's.
    /// </summary>
    private const float SlugRunSpeed = 1.0f;

    /// <summary>
    /// The creature's speed when it closes in to attack: its run, but a lurker's and a deep lurker's
    /// LurkerChaseSpeed.
    /// </summary>
    private float ChaseSpeed => type is EObjectType.Lurker or EObjectType.DeepLurker
        ? Mathf.Max(RunSpeed, LurkerChaseSpeed)
        : RunSpeed;

    /// <summary>
    /// A lurker's chase, in metres a second, a quarter above the player's swim of 2.88 (the original's 246,
    /// PlayerObject.ModeForwardSpeed()). Ours, the user's choice and value of 20 December 2026: the original's
    /// lurkers chase at their data's run, 3 units for a lurker and 4 for a deep lurker (1.65 and 2.2 m/s), and here
    /// a swimmer left either behind without trying, so a fight in the water was over as soon as he turned away. A
    /// tenth above the swim was tried first: the lurker fell too far behind each time it stopped to strike.
    /// </summary>
    private const float LurkerChaseSpeed = 3.6f;

    /// <summary>
    /// The speed, in the original's units, of the three types whose data has none, 79, 125 and 126, all of them on
    /// level 9 and all but one with goal 11. The original moves them only there: every tick a new heading at random
    /// and a speed of 0 or 1 (UW.EXE 0x1b8fa (critter_mv, AI.C), <c>SET_SPEED(meptr, rand() % 2)</c>); with their
    /// data's 0 anything else leaves them still. Its top, 1, is taken as their walk and run here, the user's choice
    /// of 9 December 2026; before mod 2220 they moved at 1 and 3 m/s.
    /// </summary>
    private const int NoDataSpeed = 1;

    /// <summary>
    /// A fleeing creature's speed: its run within 8 tiles of the player, its walk beyond (UW.EXE 0x1a0aa,
    /// crit_flee, AI.C, <c>tdistsqr &lt; 0x40</c> in whole tiles). The original's flight also veers by up to 45
    /// degrees at random; not carried, the user's choice of 9 December 2026: here the flight follows a path,
    /// which a veer would turn into a wall.
    /// </summary>
    private float FleeSpeed()
    {
        Vector2Int own = TileOf(transform.position);
        Vector2Int player = TileOf(PlayerObject.Player.transform.position);
        int dx = player.x - own.x;
        int dy = player.y - own.y;
        return dx * dx + dy * dy < 64 ? RunSpeed : WalkSpeed;
    }

    /// <summary>
    /// The lunge's speed, ours: twice the run every creature had before mod 2220, kept apart from the data's
    /// run so a slug does not creep at a swing and a bat does not leap 4 m.
    /// </summary>
    private const float LungeSpeed = 6.0f;

    /// <summary>
    /// The clip for moving at <paramref name="speed"/>: the Walk up to WalkToRunRate times its own speed, the Run
    /// beyond. A goblin wanders (2.2 m/s) on its Walk at 1.7 and chases (4.4) on its Run at 1.15. The user's rule
    /// of 9 December 2026: the run slowed down looked wrong on the goblin, the walk sped up does not. The ghoul's
    /// walk is held down instead (maxWalkClipRate).
    /// </summary>
    private string GaitClip(float speed)
    {
        return speed > WalkToRunRate * walkClipSpeed * clipGrowth ? "Run" : "Walk";
    }

    // The fastest the Walk clip is played before the Run takes over (GaitClip()).
    private const float WalkToRunRate = 2.5f;

    // The bounds of a clip's rate in ScaleGait(): a bat's run at 6.6 m/s is 2.2 times its clip's.
    private const float MinGaitRate = 0.4f;
    private const float MaxGaitRate = 3.0f;

    /// <summary>
    /// Plays the Walk or Run clip at the rate that matches <paramref name="speed"/>, so the feet keep to the
    /// ground at the data's speeds. Only on a frame whose animator still runs at 1, as Update() sets it before
    /// the state machine: a walk backwards (PlayWalkBackward()) holds it at 0 and keeps it.
    /// </summary>
    private void ScaleGait(float speed)
    {
        if (cachedAnimator == null || cachedAnimator.speed != WorldTime.CreatureScale || speed <= 0.0f)
        {
            return;
        }

        // the speed is in the creatures' time, the animator plays in the player's (WorldTime)
        float clipSpeed = currentAnimation == "Run" ? runClipSpeed : currentAnimation == "Walk" ? walkClipSpeed : 0.0f;
        if (clipSpeed > 0.0f)
        {
            cachedAnimator.speed = Mathf.Clamp(speed / (clipSpeed * clipGrowth), MinGaitRate, MaxGaitRate) * WorldTime.CreatureScale;
        }
    }

    /// <summary>
    /// The longest a creature with a missile goes on backing away when its swing comes due during a
    /// step back (BacksOnInsteadOfSwinging()); it stops as soon as it is out of its melee band. In the
    /// original a swing writes no speed or heading, and the physics step goes on moving the creature
    /// with those of the tick it started on for the swing's five ticks and one more (UW.EXE 0x1b138,
    /// critter_ai, AI.C): a creature that strikes while it backs away goes on backing, 1.6 m at the
    /// step's speed, and that is what takes a sling goblin out of the melee band to shoot. Here it
    /// starts back from where its lunge left it, nearer its target than the original's creature, with
    /// the same band to leave, so it gets twice those six ticks at most. Ours.
    /// </summary>
    private const float BackOnMaxTime = 12 * CombatStepPeriod;

    /// <summary>What is left of a step back that goes on until the creature is out of its melee band (BackOnMaxTime).</summary>
    private float backOnTime;

    /// <summary>
    /// How far out of its melee band a creature backs on. The original's carried step ends up to 1.4
    /// eighths of a tile, half a metre, beyond the band. Ending on the band's very edge, a fire
    /// elemental shot once and was within the band again at its next thought, so it came back in to
    /// strike: the user saw it back off a little and then advance again (28 December 2026).
    /// </summary>
    private const float BackOnMargin = 0.5f;

    /// <summary>
    /// Whether a creature whose swing is due during a step goes on backing away instead of swinging.
    /// A choice, not the original's rule: there every creature's swing carries on the step it starts
    /// in, with the attack's frames. No creature here has a clip that walks and strikes at once, so it
    /// slid with its legs still for as long as the swing lasted. Kweepa's choice of 26 December 2026:
    /// a creature without a missile stands to strike, and nothing goes on moving aside. The user's of
    /// 28 December 2026: one with a missile, which needs the room to shoot, backs on with the walk
    /// played backwards and strikes no blow; the original's blow there is thrown while the creature
    /// slides out of its reach (UW.EXE 0x24876, resolve_attack, COMBAT.C) and seldom lands.
    /// </summary>
    private bool BacksOnInsteadOfSwinging()
    {
        return !backedOn && combatStepTime > 0.0f && HasProjectileWeapon && !CastsFromRange && IsSteppingBack() && IsCrowdedInCombat();
    }

    /// <summary>
    /// Whether the creature has backed on since its last swing or shot: it does not twice running, so
    /// a target that keeps walking into it gets a blow between one retreat and the next.
    /// </summary>
    private bool backedOn;

    /// <summary>
    /// Keeps the step back going in place of the swing that was due, and the stance with it, until
    /// UpdateCombatStep() finds the creature out of its melee band by BackOnMargin, where it takes up
    /// its missile, or out of room or of time (BackOnMaxTime), where it strikes.
    /// </summary>
    private void BackOn()
    {
        backedOn = true;
        backOnTime = BackOnMaxTime;
        combatStepTime = BackOnMaxTime;
        combatStepDecisionTime = BackOnMaxTime;
        stateTime = BackOnMaxTime;
    }

    /// <summary>Whether the combat step goes away from the target, not aside.</summary>
    private bool IsSteppingBack()
    {
        Vector3 toTarget = GetTargetFootPos() - transform.position;
        toTarget.y = 0.0f;
        return Vector3.Dot(combatStepDirection, toTarget.normalized) < -0.5f;
    }

    /// <summary>
    /// A creature that its target has come too close to steps away, as the original's does.
    /// UW.EXE 0x197af, read whole, runs on every thinking tick of a creature in its combat stance.
    /// It points the heading at the target and, closer than 7/8 of a tile, one time in four sets the
    /// move 90 degrees to the left or the right at two thirds of the creature's walking speed, and
    /// the other three times straight back at speed 2 (0x1981c-0x198d6). The speeds are in the units
    /// of critterStats byte 0x0b, the walking speed (0x18cb1), CreatureSpeedUnit each. So every
    /// creature steps back at the same speed, 1.1 m/s, while the step aside depends on the type:
    /// for a goblin both are half its walk, and a slug does not move aside at all. As the decision
    /// is taken again on every tick, the creature keeps stepping while it is too close and stops
    /// as soon as it is not, and its attack roll goes on meanwhile (0x19a01); a swing started
    /// during the step carries it on there, and here stops it (BacksOnInsteadOfSwinging()). It keeps
    /// facing the target, as the user saw in the original. Too close is TooCloseRange here. A step
    /// that turns from the last one stands a decision first (TryStartCombatStep()). A creature that
    /// is not too close may shift where it stands instead (Dodges()), and one whose target has stepped
    /// away goes after it (MustCloseIn()). Only where IsCombatStepSafe() finds room, and only for the
    /// creatures of StepsInCombat().
    /// </summary>
    /// <returns>Whether the creature steps this frame.</returns>
    private bool UpdateCombatStep()
    {
        bool wasStepping = combatStepTime > 0.0f;
        combatStepDecisionTime -= WorldTime.DeltaTime;
        combatStepTime -= WorldTime.DeltaTime;
        backOnTime -= WorldTime.DeltaTime;
        bool backingOn = backOnTime > 0.0f && IsWithinMelee(MeleeBand + BackOnMargin);
        if (combatStepTime > 0.0f && (backingOn || dodging || (closingIn ? MustCloseIn(0.0f) : IsCrowdedInCombat()))
            && IsCombatStepSafe(combatStepDirection))
        {
            MoveCombatStep();
            return true;
        }
        if (combatStepTime > 0.0f && backOnTime > 0.0f)
        {
            // Out of its melee band, or no more room behind it: it decides again at once, and its
            // shot or its swing is due.
            combatStepDecisionTime = 0.0f;
            stateTime = 0.0f;
        }
        combatStepTime = 0.0f;
        backOnTime = 0.0f;

        if (combatStepDecisionTime <= 0.0f)
        {
            combatStepDecisionTime = CombatStepPeriod;
            if (TryStartCombatStep())
            {
                MoveCombatStep();
                return true;
            }
        }

        if (wasStepping)
        {
            ChangeAnimation("CombatIdle");
        }
        return false;
    }

    /// <summary>
    /// How far from its target's feet a swing's lunge leaves a creature: every attack clip asks for it
    /// in its OnLunge event, and SetState() for the clips that have none.
    /// </summary>
    private const float LungeRange = 2.0f;

    /// <summary>
    /// Where a creature stands to fight, on the floor, feet to feet: where its lunge leaves it. One
    /// with a missile keeps the original's one tile instead, though it too strikes from LungeRange: so
    /// its own blow leaves it too close, it backs away after it, and that takes it out of its melee
    /// band to shoot (BackOn()). With the lunge's distance for it as well, a sling goblin went on
    /// fighting hand to hand until its target walked into it, which the user saw at once (28 December
    /// 2026); the original's gets out against a target that stands still, about every other time in
    /// ten seconds.
    /// </summary>
    private float StandRange => HasProjectileWeapon ? Tile.xzScale : LungeRange;

    /// <summary>
    /// Too close, on the floor, feet to feet. In the original a creature closes in to one tile, stands
    /// between 7 and 8 eighths of it and steps back under 7 (UW.EXE 0x19b0d, crit_offense_find_target,
    /// and UW.EXE 0x197af, crit_attack, AI.C), so only a target that comes nearer than where it stands
    /// makes it give ground. Here a creature strikes from where its lunge ends, LungeRange, nearer than
    /// the original's 7 eighths, 2.63 m: with that distance kept it stepped back after every blow of
    /// its own. So too close is the original's 7/8 of where the creature stands (StandRange). The
    /// user's choice of 28 December 2026.
    /// </summary>
    private float TooCloseRange => 7.0f / 8.0f * StandRange;

    /// <summary>Whether this creature takes the step and its target is too close (TooCloseRange).</summary>
    private bool IsCrowdedInCombat()
    {
        if (!StepsInCombat() || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return false;
        }

        if (CastsFromRange)
        {
            // A caster starts backing away within CasterBackOffStart and goes on until it is
            // CasterBackOffEnd away again.
            keepingAway = GetDistanceToTarget() < (keepingAway ? CasterBackOffEnd : CasterBackOffStart);
            return keepingAway;
        }
        return FloorDistanceToTarget() < TooCloseRange;
    }

    /// <summary>How far the target's feet are, on the floor.</summary>
    private float FloorDistanceToTarget()
    {
        Vector3 toTarget = GetTargetFootPos() - transform.position;
        toTarget.y = 0.0f;
        return toTarget.magnitude;
    }

    /// <summary>
    /// Who takes the step. In the original every creature does: 0x197af looks at the type only to
    /// set a flyer's height. Here the shadow beast moves on the ground (EMovementType.TwilightZone),
    /// so it steps as a walker does; a swimmer keeps its stance, as its moves are those of the
    /// water, and so do the Ethereal Void's creatures, which only idle.
    /// </summary>
    private bool StepsInCombat()
    {
        return movementType switch
        {
            EMovementType.Walking or EMovementType.Creeping or EMovementType.Crawling or EMovementType.Flying => true,
            EMovementType.TwilightZone => !isTwilightZone,
            _ => false,
        };
    }

    /// <summary>
    /// The speed, in the original's units, of the step the last decision started; 0 when it started none.
    /// </summary>
    private int lastStepUnits;

    /// <summary>Whether the step in progress is a dodge (Dodges()), which lasts its decision however far the target is.</summary>
    private bool dodging;

    /// <summary>
    /// How much farther than LungeRange a swing may start: its lunge covers that much. Farther off the
    /// creature goes nearer on its feet first (MustCloseIn()).
    /// </summary>
    private const float LungeSlack = 0.5f;

    /// <summary>Whether the step in progress closes in on the target (MustCloseIn()); it ends at LungeRange.</summary>
    private bool closingIn;

    /// <summary>
    /// Whether a creature in its stance has to go nearer its target before it swings: farther than
    /// its lunge's distance by more than <paramref name="slack"/>, still within its melee band, and
    /// with room to go. In the original a creature in a fight runs at a target more than one tile
    /// away, and a swing rolled on that tick is cancelled (UW.EXE 0x19b0d, crit_offense_find_target,
    /// AI.C): it strikes from where it stands. Here a swing started from up to 5 m away and its lunge
    /// slid the creature up to 3 m under the attack clip, which the user found ugly whenever he stepped
    /// back from a creature (28 December 2026). Where it cannot go nearer - a ledge, water, a wall,
    /// another creature in its way, a target that backs off as fast as it comes (closeInBlockedAt) -
    /// it strikes from where it is, as before.
    /// </summary>
    private bool MustCloseIn(float slack)
    {
        if (CastsFromRange || !StepsInCombat() || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return false;
        }
        Vector3 toTarget = GetTargetFootPos() - transform.position;
        toTarget.y = 0.0f;
        float distance = toTarget.magnitude;
        if (closeInBlockedAt >= 0.0f && Mathf.Abs(distance - closeInBlockedAt) < LungeSlack)
        {
            return false;
        }
        return distance > LungeRange + slack && IsWithinMelee(MeleeBand) && IsCombatStepSafe(toTarget / distance);
    }

    /// <summary>The distance on the floor at which the closing step in progress began its decision.</summary>
    private float closeInFrom;

    /// <summary>
    /// The distance on the floor at which a closing step got no nearer, negative for none: while the
    /// target stays about that far the creature does not try again, and strikes from where it is.
    /// </summary>
    private float closeInBlockedAt = -1.0f;

    /// <summary>
    /// Whether a creature that is where it fights from, neither too close nor farther than it stands
    /// (StandRange), shifts this decision. In the original a creature between backing off and closing in
    /// takes a random heading at speed 1 with chance Dexterity in 64 on every tick, and otherwise
    /// stands (UW.EXE 0x197af, crit_attack, AI.C): the nimbler it is, the more it shifts about between
    /// its blows. Not a creature that casts from range, which keeps its own distance.
    /// </summary>
    private bool Dodges()
    {
        if (CastsFromRange || !StepsInCombat() || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return false;
        }
        return FloorDistanceToTarget() <= StandRange && Random.Range(0, 64) < stats.Dexterity;
    }

    private bool TryStartCombatStep()
    {
        int unitsBefore = lastStepUnits;
        bool wasClosingIn = closingIn;
        lastStepUnits = 0;
        dodging = false;
        closingIn = false;
        float floorDistance = FloorDistanceToTarget();
        if (wasClosingIn && floorDistance > LungeRange && floorDistance > closeInFrom - 0.25f * ChaseSpeed * CombatStepPeriod)
        {
            // A whole decision of closing in, still short of the place and hardly nearer: something is in the way.
            closeInBlockedAt = floorDistance;
        }
        else if (closeInBlockedAt >= 0.0f && Mathf.Abs(floorDistance - closeInBlockedAt) >= LungeSlack)
        {
            closeInBlockedAt = -1.0f;
        }
        // One that is closing in goes on to where its lunge would leave it, not only to within its slack,
        // and through the distance it would step back from. One with a missile, which stands farther
        // off than it strikes from (StandRange), sets out only when its swing is due.
        bool goesOnClosingIn = wasClosingIn && MustCloseIn(0.0f);
        bool tooClose = !goesOnClosingIn && IsCrowdedInCombat();
        bool tooFar = goesOnClosingIn
            || (!tooClose && (!HasProjectileWeapon || stateTime < 0.0f) && MustCloseIn(LungeSlack));
        if (!tooClose && !tooFar && !Dodges())
        {
            return false;
        }

        Vector3 toTarget = GetTargetFootPos() - transform.position;
        toTarget.y = 0.0f;
        if (toTarget.sqrMagnitude < 1e-6f)
        {
            return false;
        }
        toTarget.Normalize();

        if (CastsFromRange)
        {
            // A caster backs straight away at its walk, a third of its run, or aside when its back
            // is to a wall or a drop. Ours.
            Vector3 side = Quaternion.AngleAxis(Random.Range(0, 2) == 0 ? 90.0f : -90.0f, Vector3.up) * toTarget;
            Vector3 away = IsCombatStepSafe(-toTarget) ? -toTarget
                : IsCombatStepSafe(side) ? side
                : IsCombatStepSafe(-side) ? -side
                : Vector3.zero;
            if (away == Vector3.zero)
            {
                return false;
            }

            combatStepDirection = away;
            combatStepSpeed = WalkSpeed;
            combatStepTime = CombatStepPeriod;
            ChangeAnimation("Walk");
            return true;
        }

        if (tooFar)
        {
            // At its run, as the original's creature goes at a target that has stepped away; after a
            // step the other way it stands this decision first, as below.
            int runUnits = Mathf.RoundToInt(ChaseSpeed / CreatureSpeedUnit);
            if (unitsBefore > 1 && runUnits > 1 && Vector3.Angle(combatStepDirection, toTarget) > 67.5f)
            {
                return false;
            }

            combatStepDirection = toTarget;
            combatStepSpeed = ChaseSpeed;
            combatStepTime = CombatStepPeriod;
            lastStepUnits = runUnits;
            closingIn = true;
            closeInFrom = floorDistance;
            ChangeAnimation(GaitClip(ChaseSpeed));
            return true;
        }

        if (!tooClose)
        {
            // The dodge: one of the eight headings, at speed 1, for this decision.
            Vector3 shift = Quaternion.AngleAxis(45.0f * Random.Range(0, 8), Vector3.up) * toTarget;
            if (!IsCombatStepSafe(shift))
            {
                return false;
            }

            combatStepDirection = shift;
            combatStepSpeed = CreatureSpeedUnit;
            combatStepTime = CombatStepPeriod;
            lastStepUnits = 1;
            dodging = true;
            ChangeAnimation("Walk");
            return true;
        }

        bool aside = Random.Range(0, 4) == 0;
        Vector3 direction = aside
            ? Quaternion.AngleAxis(Random.Range(0, 2) == 0 ? 90.0f : -90.0f, Vector3.up) * toTarget
            : -toTarget;
        int units = aside ? 2 * stats.WalkSpeed / 3 : 2;
        // A creature moving above speed 1 that would turn 90 degrees or more at a speed above 1 stands
        // this tick instead, and moves on the next (UW.EXE 0x1ac8c, constrain_movement, AI.C): so a step
        // aside after a step back, or the other way, costs a decision standing, and of the original's
        // too-close ticks 2 in 30 move aside, not 1 in 4.
        bool turnsAtSpeed = unitsBefore > 1 && units > 1 && Vector3.Angle(combatStepDirection, direction) > 67.5f;
        if (units == 0 || turnsAtSpeed || !IsCombatStepSafe(direction))
        {
            return false;
        }

        combatStepDirection = direction;
        combatStepSpeed = units * CreatureSpeedUnit;
        combatStepTime = CombatStepPeriod;
        lastStepUnits = units;
        ChangeAnimation("Walk");
        return true;
    }

    /// <summary>Moves one frame of the step, facing the target.</summary>
    private void MoveCombatStep()
    {
        TurnTo(GetTargetFootPos(), combatTurnSpeed, 30.0f);
        if (IsSteppingBack())
        {
            PlayWalkBackward(combatStepSpeed);
        }
        ScaleGait(combatStepSpeed);
        Vector3 motion = combatStepDirection * (combatStepSpeed * WorldTime.DeltaTime);
        if (movementType != EMovementType.Flying)
        {
            motion -= 3.0f * WorldTime.DeltaTime * Vector3.up;
        }
        motion = ApplyOverlapAvoidance(motion, updateWallRubTime: false);
        RememberPushSpeed(motion);
        cachedCharacterController.Move(motion);
    }

    /// <summary>The horizontal speed of the creature's last move: nothing it pushes goes faster.</summary>
    private float pushSpeed;

    private void RememberPushSpeed(Vector3 motion)
    {
        pushSpeed = new Vector3(motion.x, 0.0f, motion.z).magnitude / Mathf.Max(WorldTime.DeltaTime, 0.0001f);
    }

    /// <summary>A creature walking into a chair, an orb, a boulder or a nightstand pushes it, as the player does.</summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        PushOnContact(hit, pushSpeed, this);
    }

    /// <summary>
    /// Plays the walk backwards, for a creature that backs away facing its target. Ours: no
    /// creature has a clip for it. The animator is held still and the walk's time is run down by
    /// hand; Update() sets the animator's speed back to 1 every frame, so it resumes by itself as
    /// soon as the creature stops backing. The walk is blended in first, playing forwards, and turns back from
    /// the pose it has then: set at once, it cut the blend from a swing short, and the creature jumped.
    /// The clip runs at the rate that matches <paramref name="speed"/>, as a walk forwards does (ScaleGait()).
    /// </summary>
    private void PlayWalkBackward(float speed)
    {
        if (cachedAnimator == null)
        {
            return;
        }
        int walk = Animator.StringToHash("Walk");
        ChangeAnimation("Walk");
        AnimatorStateInfo info = cachedAnimator.GetCurrentAnimatorStateInfo(0);
        if (info.shortNameHash != walk || cachedAnimator.IsInTransition(0))
        {
            return;
        }

        float length = info.length > 0.01f && !float.IsInfinity(info.length) ? info.length : 1.0f;
        float rate = walkClipSpeed > 0.0f ? Mathf.Clamp(speed / (walkClipSpeed * clipGrowth), MinGaitRate, MaxGaitRate) : 1.0f;
        cachedAnimator.Play(walk, 0, Mathf.Repeat(info.normalizedTime - rate * WorldTime.DeltaTime / length, 1.0f));
        cachedAnimator.speed = 0.0f;
    }

    /// <summary>
    /// Room for a step: nothing solid within a body's width along it, and at half that width and
    /// at all of it a floor to stand on. In the original a walker that moves without a path - as
    /// this step does - is stopped by its contact callback at a step up, a drop, water and lava
    /// (UW.EXE 0x15ed1), lava only for one that fire hurts (0x1b2c7). Here the floor is the tile's,
    /// slopes included, or a bridge at the creature's height, and it has to be within half a floor
    /// step of its feet, which also keeps it from backing off the edge of a bridge. A flyer needs
    /// room only: the original's is not stopped at a drop, water or lava (its callback 0x1609e is
    /// not asked about them). The shadow beast, which hovers on the ground, keeps the floor test.
    /// </summary>
    private bool IsCombatStepSafe(Vector3 direction)
    {
        float radius = cachedCharacterController.radius;
        Vector3 center = transform.TransformPoint(cachedCharacterController.center);
        if (Physics.SphereCast(center, 0.9f * radius, direction, out _, 2.0f * radius, LayerMasks.EnvironmentAndCeiling))
        {
            return false;
        }
        if (movementType == EMovementType.Flying)
        {
            return true;
        }

        GetBody(out float feet, out _);
        return IsCombatStepFloor(transform.position + radius * direction, feet)
            && IsCombatStepFloor(transform.position + 2.0f * radius * direction, feet);
    }

    private bool IsCombatStepFloor(Vector3 point, float feet)
    {
        Tile tile = LevelLoader.GetTile(point);
        if (tile == null || tile.type == 0)
        {
            return false;
        }
        if (HasBridgeAtHeight(tile, feet))
        {
            return true;
        }
        if (Mathf.Abs(tile.GetFloorY(point.x, point.z) - feet) > 0.5f * Tile.yScale)
        {
            return false;
        }

        ETerrainType terrain = tile.GetFloorTerrain();
        return terrain != ETerrainType.Water && (terrain != ETerrainType.Lava || !AvoidsLava());
    }

    /// <summary>
    /// Applies overlap avoidance to prevent critters from moving into each other/separate critters.
    /// </summary>
    /// <param name="motion">The motion vector to adjust</param>
    /// <param name="updateWallRubTime">Whether to update wallRubTime when overlaps occur</param>
    /// <returns>The adjusted motion vector with overlap avoidance applied</returns>
    private Vector3 ApplyOverlapAvoidance(Vector3 motion, bool updateWallRubTime = true)
    {
        int numOverlaps = Physics.OverlapSphereNonAlloc(transform.position, 2.0f * cachedCharacterController.radius,
            sphereOverlapCache, 1 << LayerMask.NameToLayer("Characters"));

        for (int i = 0; i < numOverlaps; ++i)
        {
            Collider col = sphereOverlapCache[i];
            CharacterController cc = col as CharacterController;
            if (cc != null && cc != cachedCharacterController && cc.enabled)
            {
                Vector3 centerA = transform.TransformPoint(cachedCharacterController.center) + motion;
                Vector3 centerB = col.transform.TransformPoint(cc.center);
                Vector3 bToA = centerA - centerB;

                // For non-flyers, only consider horizontal overlap
                if (movementType != EMovementType.Flying)
                {
                    bToA.y = 0.0f;
                }

                float overlap = cachedCharacterController.radius + cc.radius - bToA.magnitude;
                if (overlap > 0.0f)
                {
                    bToA.Normalize();
                    motion += overlap * bToA;
                    if (updateWallRubTime)
                    {
                        wallRubTime += WorldTime.DeltaTime;
                    }

                    // A fleeing one does not stop: it would go idle beside the player it runs from, and notice
                    // him there at once (mod 48). Stuck, it picks another way (RunAway()).
                    if (state is EState.Wander or EState.Approach)
                    {
                        // if walking into someone, stop so we don't look ridiculous running on the spot
                        if (Vector3.Dot(bToA, transform.forward) > 0.0f)
                        {
                            SetState(EState.Idle);
                        }
                    }
                }
            }
        }

        return motion;
    }

    /// <summary>
    /// Detects doors ahead and returns a steering vector towards the door center.
    /// </summary>
    private Vector3 GetSteeringForDoors(Vector3 movementDir, float lookaheadDistance)
    {
        // Flyers steer too: a ghost is as wide as a man, and the frame catches it as it does him.
        Vector3 currentPos = transform.position;

        // Check if we're approaching a door by looking at upcoming path points
        if (path == null || path.Count == 0)
        {
            return Vector3.zero;
        }

        Door door = cachedCurrentTile.door;
        if (door == null)
        {
            // Check the next path point and a bit ahead
            Vector3 nextPathPoint = path[0];
            Tile nextTile = LevelLoader.GetTile(Tile.GetTileX(nextPathPoint.x), Tile.GetTileY(nextPathPoint.z));
            if (nextTile != null)
            {
                door = nextTile.door;
            }
            if (door == null)
            {
                return Vector3.zero;
            }
        }

        // Only steer if door is open or can be opened
        if (!door.isOpen)
        {
            // Check if critter can open doors
            bool canOpen = DataLoader.sDataLoader.comObjProps[(int)type].canOpenDoors && !door.Locked(out _) && !door.spiked;
            if (!canOpen)
            {
                return Vector3.zero;
            }
        }

        Vector3 doorCenter = door.transform.position;
        doorCenter.y = currentPos.y; // Use current height for horizontal steering

        // If door is closed and openable, check if it would open towards the critter
        Vector3 steeringTarget = doorCenter;
        bool doorWillSwingIntoUs = false;
        if (!door.isOpen && door.type != EObjectType.Portcullis)
        {
            // Check if door would open towards the critter
            float openDirection = door.OpenDirection;
            Vector3 critterLocalPos = Utils.InverseTransformPointNoScale(door.transform, currentPos);

            // If critter is on the side the door will swing into (would open towards critter)
            if (critterLocalPos.z * openDirection < 0.0f)
            {
                doorWillSwingIntoUs = true;
                // Steer towards the side opposite the hinge
                // The hinge is on negative X, so steer towards positive X (right/red vector)
                steeringTarget = doorCenter + door.transform.right;
            }
        }

        // Check if we're close enough to the door to need steering
        Vector3 toTarget = steeringTarget - currentPos;
        toTarget.y = 0.0f;
        float distanceToTarget = toTarget.magnitude;

        // Only apply steering when within threshold (e.g., 2 meters)
        float steeringThreshold = 4.0f;
        if (distanceToTarget > steeringThreshold)
        {
            return Vector3.zero;
        }

        // also open door if we're in the correct location
        if (!door.isOpen)
        {
            if (!doorWillSwingIntoUs)
            {
                door.Open();
            }
            else
            {
                // check we're out of the way of the swinging door
                Vector3 offsetFromHinge = transform.position - door.hinge.transform.position;
                offsetFromHinge.y = 0.0f;
                if (offsetFromHinge.magnitude > 1.5f)
                {
                    door.Open();
                }
            }
        }

        // Calculate steering vector towards target
        if (distanceToTarget > 0.1f && distanceToTarget < steeringThreshold)
        {
            // Weight by distance - stronger steering when closer
            float weight = Mathf.Clamp01(1.0f - distanceToTarget / steeringThreshold);
            return toTarget.normalized * weight * 0.6f; // Scale down to avoid oversteering
        }

        return Vector3.zero;
    }

    bool MoveAlongPath(float moveSpeed, float doneDistance)
    {
        // No way left: there already (fix 497)
        if (path == null || path.Count == 0)
        {
            return true;
        }

        bool done = false;
        bool climbFirst = false;
        Vector3 off = path[0] - transform.position;
        if (movementType != EMovementType.Flying)
        {
            off.y = 0.0f;
        }
        else
        {
            Tile next = LevelLoader.GetTile(path[0]);
            float targetY = path[0].y;
            if (GetFlightLimitByDoors(cachedCurrentTile) < float.PositiveInfinity || GetFlightLimitByDoors(next) < float.PositiveInfinity)
            {
                // by a door: no bob, so as to pass under the frame
            }
            else
            {
                // bob
                flyerBobTime += WorldTime.DeltaTime;
                targetY += flyerBobMagnitude * Mathf.Sin(flyerBobTime * flyerBobSpeed);
            }

            float currentY = transform.position.y;
            float deckTop = GetBridgeDeckUnder(path[0], path[0].y);
            float overDeck = deckTop + FlyerBodyBelow + 0.25f;
            if (currentY < overDeck - 0.05f && !IsUnderBridge(transform.position, currentY))
            {
                // the next point is over a bridge and this flyer is lower, beside it: it rises
                // where it is first, or it would fly in under the deck and stay there
                climbFirst = true;
                targetY = Mathf.Min(overDeck, GetFlightLimit(cachedCurrentTile, currentY));
            }
            else
            {
                targetY = Mathf.Min(targetY, GetFlightLimit(cachedCurrentTile, currentY), GetFlightLimit(next, currentY));
            }
            off.y = targetY - currentY;
        }

        float distanceToNextPathPoint = Mathf.Sqrt(off.x * off.x + off.z * off.z);
        if (distanceToNextPathPoint < doneDistance)
        {
            path.RemoveAt(0);
            if (path.Count == 0)
            {
                done = true;
            }
        }
        else if (WorldTime.DeltaTime > 1e-7f)
        {
            ScaleGait(moveSpeed);
            float distance = Mathf.Min(moveSpeed * WorldTime.DeltaTime, off.magnitude);
            Vector3 motion = distance * off.normalized;
            if (climbFirst)
            {
                motion = Mathf.Min(moveSpeed * WorldTime.DeltaTime, Mathf.Max(0.0f, off.y)) * Vector3.up;
            }

            // Apply steering corrections for doors
            float lookaheadDistance = Mathf.Min(off.magnitude, 2.0f);
            Vector3 doorSteering = GetSteeringForDoors(off.normalized, lookaheadDistance);

            // Blend steering correction into movement direction
            if (doorSteering.sqrMagnitude > 0.01f && !climbFirst)
            {
                // Blend the steering correction with the original direction
                // Use a weighted average to avoid completely overriding path following
                Vector3 blendedDir = Vector3.Slerp(off.normalized, (off.normalized + doorSteering).normalized, 0.4f);
                motion = distance * blendedDir;
            }

            bool climbing = false;
            if (movementType != EMovementType.Flying)
            {
                climbing = IsClimbingStep(motion);
                if (!climbing)
                {
                    // push down hard to keep on ground
                    motion -= 3.0f * WorldTime.DeltaTime * Vector3.up;
                }
            }

            // find nearby characters and prevent moving into them
            motion = ApplyOverlapAvoidance(motion, updateWallRubTime: true);

            if (movementType == EMovementType.Swimming)
            {
                swimmerDesiredMotion = motion;
            }
            else
            {
                Vector3 oldPos = transform.position;
                RememberPushSpeed(motion);
                if (climbing)
                {
                    HopUpStep();
                }
                else
                {
                    cachedCharacterController.Move(motion);
                }
                Vector3 actualMovement = transform.position - oldPos;
                actualMovement.y = 0.0f;
                motion.y = 0.0f;
                // held against the face of a step while it climbs it: not rubbing a wall
                if (actualMovement.magnitude < 0.5f * motion.magnitude && !climbing)
                {
                    wallRubTime += WorldTime.DeltaTime;
                }
            }
        }

        return done;
    }

    /// <summary>
    /// Whether this walker climbs a floor step this frame, as HopUpStep() does it: one whose
    /// controller cannot take the step by itself - a worm or a slug, whose step Unity holds to its 0.5 m
    /// height - on a way that crosses one (PathStep; fix 744). The climb starts when the floor just ahead
    /// along <paramref name="motion"/> is higher than the controller steps and no more than a floor step
    /// up, and the next point of the way is up there too; it goes on, frame after frame, until the
    /// creature stands over the upper floor, and is given up after StepClimbLimit seconds or as soon as
    /// a frame passes without it (the creature stopped, or does something else). Down a step a walker
    /// walks off the edge and the push down brings it to the floor, as any walker.
    /// </summary>
    private bool IsClimbingStep(Vector3 motion)
    {
        CharacterController body = cachedCharacterController;
        if (!takesFloorStep || body.stepOffset >= FloorStep || WorldTime.DeltaTime <= 1e-7f)
        {
            return false;
        }

        float feet = transform.position.y;
        bool going = !float.IsNaN(stepClimbTop) && stepClimbFrame >= Time.frameCount - 1
            && WorldTime.Now - stepClimbStart < StepClimbLimit;
        if (going)
        {
            if (FloorUnderWalker(transform.position, feet) >= stepClimbTop - 0.05f)
            {
                // over the upper floor: it walks on, and the push down sets it on it
                stepClimbTop = float.NaN;
                return false;
            }
        }
        else
        {
            stepClimbTop = float.NaN;
            Vector3 ahead = new Vector3(motion.x, 0.0f, motion.z);
            if (ahead.sqrMagnitude < 1e-10f || path == null || path.Count == 0)
            {
                return false;
            }

            float top = FloorUnderWalker(transform.position + (body.radius + 0.1f) * ahead.normalized, feet);
            float rise = top - feet;
            if (rise <= 0.9f * body.stepOffset || rise > FloorStep
                || FloorUnderWalker(path[0], feet) - feet <= 0.9f * body.stepOffset)
            {
                return false;
            }

            stepClimbTop = top;
            stepClimbStart = WorldTime.Now;
            stepClimbWay = ahead.normalized;
        }

        stepClimbFrame = Time.frameCount;
        return true;
    }

    /// <summary>
    /// One frame of the climb of IsClimbingStep(), a hop at the lunge's speed (LungeSpeed): until its
    /// feet are just over the step, the body is lifted straight up; then it is carried over the edge,
    /// the way it faced the step when the climb began (stepClimbWay), until it stands over the upper
    /// floor. At its pace, 1.5 m a second at least, the climb looked like a levitation; the user asked
    /// for a jerk, like the lunge of an attack (12 December 2026): 0.75 m in an eighth of a second.
    /// Both parts set the position itself, wherever the space is free of the level's walls and
    /// ceilings, because the controller would not do either. Three tries at the lift through it failed
    /// in play (12 December 2026): a lift given in one move with the step forward, a lift on its own
    /// followed by the step forward, and the same with no step offset all left the feet going up and
    /// down within 0.12 m of the lower floor; pressed sideways against the step's face, steeper than
    /// its slope limit, the controller took the body back down. And the move over the edge through it,
    /// with no step offset, left the body hanging just over the step for seconds now and then, until
    /// the climb was given up and it fell back (why exactly is not determined).
    /// </summary>
    private void HopUpStep()
    {
        float lift = Mathf.Min(LungeSpeed * WorldTime.DeltaTime, stepClimbTop + 0.02f - transform.position.y);
        Vector3 hop = lift > 0.001f ? lift * Vector3.up : LungeSpeed * WorldTime.DeltaTime * stepClimbWay;
        CharacterController body = cachedCharacterController;
        Vector3 centre = transform.TransformPoint(body.center) + hop;
        Vector3 half = Mathf.Max(0.0f, 0.5f * body.height - body.radius) * Vector3.up;
        if (!Physics.CheckCapsule(centre - half, centre + half, 0.9f * body.radius, LayerMasks.EnvironmentOnly,
                QueryTriggerInteraction.Ignore))
        {
            transform.position += hop;
        }
    }

    // The climb of IsClimbingStep(): the floor it climbs to (NaN when none), the last frame it went on, when it began
    // and the way it goes over the edge.
    private float stepClimbTop = float.NaN;
    private Vector3 stepClimbWay;
    private int stepClimbFrame;
    private float stepClimbStart;

    /// <summary>
    /// The longest a climb of a floor step goes on, in seconds, before it is given up (IsClimbingStep()):
    /// the hop takes about a fifth of a second, and one stopped by a wall falls back at once and may try again.
    /// </summary>
    private const float StepClimbLimit = 0.5f;

    /// <summary>
    /// The floor a walker would stand on at <paramref name="p"/>: its tile's, or the deck of a bridge
    /// there no more than a floor step above <paramref name="feet"/>, as the path search takes a bridge
    /// (RaiseToBridgeDeck()). Minus infinity in a wall.
    /// </summary>
    private float FloorUnderWalker(Vector3 p, float feet)
    {
        Tile t = LevelLoader.GetTile(p);
        if (t == null || t.type == 0)
        {
            return float.NegativeInfinity;
        }

        float floor = t.GetStandingFloorY(p.x, p.z);
        for (int j = 0; j < 2; ++j)
        {
            Bridge bridge = j == 0 ? t.bridge : t.upperBridge;
            float deck = bridge != null ? bridge.z * yScale + BridgeDeckThickness : float.NegativeInfinity;
            if (deck > floor && deck <= feet + FloorStep)
            {
                floor = deck;
            }
        }

        return floor;
    }

    /// <summary>
    /// Brings a flyer down, smoothly, when it is above GetFlightLimit(): one put too high by what
    /// spawned it - a trap, a summoning, the creature cheat lifts a flyer 2 m - or one whose tile
    /// has just changed to one under a lower ceiling.
    /// </summary>
    private void KeepFlyerUnderLimit()
    {
        if (movementType != EMovementType.Flying || state is EState.Die or EState.Dead or EState.Cleanup
            || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return;
        }

        float excess = transform.position.y - GetFlightLimit(cachedCurrentTile, transform.position.y);
        if (excess > 0.05f)
        {
            cachedCharacterController.Move(Mathf.Min(excess, 3.0f * WorldTime.DeltaTime) * Vector3.down);
        }
    }

    /// <summary>
    /// Puts a flyer just spawned under GetFlightLimit() at once, so that it does not appear inside
    /// the ceiling and drop out of it.
    /// </summary>
    public void FitFlightHeight()
    {
        if (movementType != EMovementType.Flying)
        {
            return;
        }

        Vector3 p = transform.position;
        p.y = Mathf.Min(p.y, GetFlightLimit(LevelLoader.GetTile(p), p.y));
        transform.position = p;
    }

    /// <summary>
    /// In its combat stance a flyer rises or sinks to GetFlyerCombatY(), at 1 m a second (ours), and
    /// keeps still within one unit of it, as the original's does.
    /// </summary>
    private void UpdateFlyerCombatHeight()
    {
        if (movementType != EMovementType.Flying || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return;
        }

        float currentY = transform.position.y;
        float wanted = Mathf.Min(GetFlyerCombatY(), GetFlightLimit(cachedCurrentTile, currentY));
        float dz = wanted - currentY;
        if (Mathf.Abs(dz) > yScale)
        {
            cachedCharacterController.Move(Mathf.Sign(dz) * Mathf.Min(Mathf.Abs(dz), 1.0f * WorldTime.DeltaTime) * Vector3.up);
        }
    }

    private static readonly int[] sideX = { 0, 1, 0, -1 };
    private static readonly int[] sideY = { 1, 0, -1, 0 };

    /// <summary>How far a flyer's body reaches above its position, and how far it hangs below.</summary>
    private float FlyerBodyTop => cachedCharacterController.center.y + 0.5f * cachedCharacterController.height;
    private float FlyerBodyBelow => Mathf.Max(0.0f, 0.5f * cachedCharacterController.height - cachedCharacterController.center.y);

    /// <summary>The ceiling of every level but the Ethereal Void, as Flyer.AdjustWanderPoint() takes it.</summary>
    private const float CeilingY = 12.0f;

    /// <summary>
    /// The height of a flyer's combat stance: its position 14 units above its target's, which is
    /// where the original's rises or sinks to in its stance (UW.EXE 0x19988-0x199fd: up when the
    /// difference is over one unit, down when under minus one). A unit is an eighth of a floor step.
    /// </summary>
    private float FlyerCombatHeight => 14.0f * yScale;

    /// <summary>
    /// Where a flyer holds its position in a fight: the original's 14 units over its target's feet,
    /// but no higher than puts the middle of its body at the target's chest (ours). The original
    /// measures from an object's base; here a body sits on its position as its model was made -
    /// a ghost's reaches 1.7 m above it and 0.5 m below - so at 14 units over the player's feet a
    /// ghost fought with its head 3 m up, above his. The bound is the chest, raised for the tall
    /// flyers by FlyerCombatLift.
    /// </summary>
    private float GetFlyerCombatY()
    {
        return Mathf.Min(GetTargetFootPos().y + FlyerCombatHeight,
            GetTargetPos().y + FlyerCombatLift - cachedCharacterController.center.y);
    }

    /// <summary>
    /// How far over the target's chest a flyer holds the middle of its body, set by eye in play
    /// (ours): a ghost a little higher, a gazer higher still, so that its eye meets the player's;
    /// a bat at the chest.
    /// </summary>
    private float FlyerCombatLift => type switch
    {
        EObjectType.GhostA or EObjectType.GhostB or EObjectType.GhostC or EObjectType.DireGhost => 0.25f,
        EObjectType.Gazer => 0.7f,
        _ => 0.0f,
    };

    /// <summary>
    /// What a flyer at height <paramref name="flightY"/> flies over on <paramref name="t"/>: the
    /// top of a bridge's deck it is not below, or else the tile's floor. A ghost over the water
    /// beside a bridge took the floor of the water for its own and flew under the deck to reach a
    /// player on it, and stayed there.
    /// </summary>
    protected float GetFlightSurfaceY(Tile t, float flightY)
    {
        float surface = t.GetCenter().y;
        for (int i = 0; i < 2; ++i)
        {
            Bridge bridge = i == 0 ? t.bridge : t.upperBridge;
            if (bridge != null)
            {
                float deck = bridge.z * yScale;
                if (flightY >= deck - 0.5f && deck + BridgeDeckThickness > surface)
                {
                    surface = deck + BridgeDeckThickness;
                }
            }
        }

        return surface;
    }

    /// <summary>
    /// The lowest a wandering flyer may aim on <paramref name="t"/>: a quarter of a metre over the
    /// floor, or over a bridge's deck there - never under it.
    /// </summary>
    protected float GetLowestWanderY(Tile t)
    {
        return GetFlightSurfaceY(t, float.PositiveInfinity) + FlyerBodyBelow + 0.25f;
    }

    /// <summary>How thick a bridge's deck is: the cube of 356Bridge.prefab, 0.1875 high, on the bridge's position.</summary>
    private const float BridgeDeckThickness = 0.1875f;

    /// <summary>
    /// The top of the highest bridge deck under this flyer's body at <paramref name="p"/> - on the
    /// tile of its centre or of any side of it - that a flyer at <paramref name="flightY"/> is not
    /// below; negative infinity where there is none.
    /// </summary>
    private float GetBridgeDeckUnder(Vector3 p, float flightY)
    {
        float deckTop = float.NegativeInfinity;
        for (int i = -1; i < sideX.Length; ++i)
        {
            Tile t = GetFootprintTile(p, i);
            for (int j = 0; t != null && j < 2; ++j)
            {
                Bridge bridge = j == 0 ? t.bridge : t.upperBridge;
                if (bridge != null && flightY >= bridge.z * yScale - 0.5f)
                {
                    deckTop = Mathf.Max(deckTop, bridge.z * yScale + BridgeDeckThickness);
                }
            }
        }

        return deckTop;
    }

    /// <summary>Whether this flyer's body at <paramref name="p"/> and <paramref name="flightY"/> is under a bridge's deck.</summary>
    private bool IsUnderBridge(Vector3 p, float flightY)
    {
        for (int i = -1; i < sideX.Length; ++i)
        {
            Tile t = GetFootprintTile(p, i);
            for (int j = 0; t != null && j < 2; ++j)
            {
                Bridge bridge = j == 0 ? t.bridge : t.upperBridge;
                if (bridge != null && flightY < bridge.z * yScale - 0.5f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The tile under <paramref name="p"/> for -1, and for 0..3 the tile one body radius and a bit to that side of it.</summary>
    private Tile GetFootprintTile(Vector3 p, int side)
    {
        if (side >= 0)
        {
            float reach = cachedCharacterController.radius + 0.1f;
            p += new Vector3(sideX[side] * reach, 0.0f, sideY[side] * reach);
        }
        return LevelLoader.GetTile(p);
    }

    /// <summary>
    /// The highest a flyer at height <paramref name="flightY"/> may be over <paramref name="t"/>,
    /// so that its body stays under the ceiling, under a bridge's deck it is below, and under the
    /// top of a door's frame on that tile or beside it; with 0.1 m to spare. The paths kept 1.5 m up, and
    /// higher at the edges of tiles, and Flyer.AdjustWanderPoint() up to the ceiling less a metre:
    /// a ghost's body, 1.7 m above its position, went into the ceiling where a floor is high, into
    /// a door's frame, and into a bridge from below.
    /// </summary>
    private float GetFlightLimit(Tile t, float flightY)
    {
        if (t == null || cachedCharacterController == null)
        {
            return float.PositiveInfinity;
        }

        float limit = Mathf.Min(GetFlightLimitByDoors(t), CeilingY - FlyerBodyTop - 0.1f);
        for (int i = 0; i < 2; ++i)
        {
            Bridge bridge = i == 0 ? t.bridge : t.upperBridge;
            if (bridge != null && flightY < bridge.z * yScale - 0.5f)
            {
                limit = Mathf.Min(limit, bridge.z * yScale - FlyerBodyTop - 0.1f);
            }
        }

        return limit;
    }

    /// <summary>
    /// The highest this flyer may be over <paramref name="t"/> for its body to pass under the top
    /// of a door's frame on that tile or on one beside it; infinity where there is no door. A
    /// flyer's path keeps 1.5 m up, which put a ghost's or a gazer's head into the frame, and
    /// there it stopped.
    /// </summary>
    private float GetFlightLimitByDoors(Tile t)
    {
        float limit = float.PositiveInfinity;
        if (t == null || cachedCharacterController == null)
        {
            return limit;
        }

        float bodyTop = cachedCharacterController.center.y + 0.5f * cachedCharacterController.height;
        for (int i = -1; i < sideX.Length; ++i)
        {
            Tile n = i < 0 ? t : LevelLoader.GetTile(t.x + sideX[i], t.y + sideY[i]);
            if (n != null && n.door != null)
            {
                limit = Mathf.Min(limit, n.door.OpeningTop - bodyTop - 0.1f);
            }
        }

        return limit;
    }

    private string currentAnimation = "Idle";

    protected virtual string[] GetAttackCandidateStates()
    {
        string[] candidateStates;
        switch (type)
        {
        case EObjectType.FleshSlug:
        case EObjectType.AcidSlug:
            candidateStates = new[] { "Attack_Bash" };
            break;
        case EObjectType.GiantRatBrown:
        case EObjectType.GiantRatGrey:
        case EObjectType.GiantSpider:
        case EObjectType.WolfSpider:
        case EObjectType.DreadSpider:
            candidateStates = new[] { "Attack_Bite", "Attack_Jump" };
            break;
        case EObjectType.GhoulA:
        case EObjectType.GhoulB:
        case EObjectType.DarkGhoul:
            candidateStates = new[] { "Attack_Left", "Attack_Right", "Attack_Both" };
            break;
        case EObjectType.Headless:
        case EObjectType.Gazer:
        case EObjectType.GreenLizardman:
        case EObjectType.GreyLizardman:
        case EObjectType.RedLizardman:
        case EObjectType.Troll:
        case EObjectType.FeralTroll:
        case EObjectType.GreatTroll:
        case EObjectType.Reaper:
        case EObjectType.EarthGolem:
        case EObjectType.StoneGolem:
        case EObjectType.MetalGolem:
        case EObjectType.ShadowBeast:
            candidateStates = new[] { "Attack_Left", "Attack_Right" };
            break;
        case EObjectType.Outcast:
        case EObjectType.FighterA:
        case EObjectType.FighterB:
        case EObjectType.FighterC:
        case EObjectType.FighterD:
        case EObjectType.FighterE:
        case EObjectType.GoblinA:
        case EObjectType.GoblinB:
        case EObjectType.GoblinC:
        case EObjectType.GoblinD:
        case EObjectType.GoblinE:
        case EObjectType.GoblinF:
        case EObjectType.Skeleton:
        case EObjectType.MountainmanA:
        case EObjectType.MountainmanB:
            candidateStates = new[] { "Attack_Bash_Prepare", "Attack_Slash_Prepare", "Attack_Thrust_Prepare" };
            break;
        case EObjectType.Lurker:
        case EObjectType.DeepLurker:
            candidateStates = new[] { "Attack_Bite", "Attack_SwipeL", "Attack_SwipeR" };
            break;
        case EObjectType.Imp:
        case EObjectType.Mongbat:
            candidateStates = new[] { "SlashAttack" };
            break;
        default:
            candidateStates = new[] { "Attack" };
            break;
        }
        return candidateStates;
    }

    /// <summary>The attack clip of the rats and the spiders that leaps at the target; their other one bites in place.</summary>
    private const string LeapState = "Attack_Jump";

    /// <summary>The farthest a lunge may slide a creature that has a leap before the leap is used for it.</summary>
    private const float LeapFrom = 0.2f;

    /// <summary>
    /// Whether the swing that is starting has ground to cover, more than LeapFrom: a creature with a
    /// leap then leaps (LeapState), which hides the lunge under it; its bite, legs still, showed it as a
    /// slide. The user's choice of 28 December 2026. Close enough, the two are drawn at random as before.
    /// </summary>
    private bool leapsIntoBlow;

    protected virtual void ChangeAnimation(string animationName)
    {
        if (cachedAnimator != null && animationName != currentAnimation)
        {
            if (animationName == "Attack")
            {
                string[] candidateStates = GetAttackCandidateStates();
                string chosenState = candidateStates[Random.Range(0, candidateStates.Length)];
                if (leapsIntoBlow && System.Array.IndexOf(candidateStates, LeapState) >= 0)
                {
                    chosenState = LeapState;
                }
                cachedAnimator.CrossFadeInFixedTime(chosenState, 0.15f);
            }
            else
            {
                if (cachedAnimator.HasState(0, Animator.StringToHash(animationName)))
                {
                    cachedAnimator.CrossFadeInFixedTime(animationName, animationName == "Flinch" ? 0.05f : 0.15f);
                }
                else
                {
                    //Debug.LogWarning($"{name} has no animation {animationName}.");
                }
            }
            currentAnimation = animationName;
        }
    }

    private void PlayAttackSound()
    {
        PlaySoundByEnum(CritterSoundType.Attack);
    }

    protected virtual void PlayAlertSound()
    {
        PlaySoundByEnum(CritterSoundType.Alert);
        hasPlayedAlertForCurrentDetection = true;
    }

    /// <summary>
    /// Get the sounds array
    /// </summary>
    private CritterSoundCategory[] GetSounds()
    {
        if (soundData != null)
        {
            return soundData.sounds;
        }
        return null;
    }

    /// <summary>
    /// Play a sound of the specified type from this critter's sound library.
    /// Picks a random clip from the category.
    /// </summary>
    public void PlaySoundByEnum(CritterSoundType soundType)
    {
        if (GetSounds() != null)
        {
            // Find the sound category
            foreach (var category in GetSounds())
            {
                if (category.soundType == soundType)
                {
                    if (Random.value <= category.chance)
                    {
                        AudioClip clip = category.GetRandomClip();
                        if (clip != null)
                        {
                            AudioSource src = Utils.PlayClipOccluded(clip, SoundOrigin, category.volume);
                            if (src != null)
                            {
                                float basePitch = category.pitch;
                                // Apply random pitch variation if configured
                                if (category.pitchVariation > 0f)
                                {
                                    basePitch += Random.Range(-category.pitchVariation, category.pitchVariation);
                                }
                                src.pitch = basePitch;
                            }
                        }
                    }
                    return;
                }
            }
        }
    }

    /// <summary>
    /// The cry of a creature that takes a critical blow and lives, so that the player hears the
    /// critical: its Flinch sound, or its Alert where it has none. Ours: the original's one sign of
    /// the player's critical is a second blood splat (UW.EXE 0x24f88-0x24fc7), and a creature that
    /// does not bleed shows nothing. A flinch whose clip plays the sound itself is left to the clip.
    /// </summary>
    private void PlayCriticalCry(bool flinching)
    {
        if (!HasSound(CritterSoundType.Flinch))
        {
            PlaySoundByEnum(CritterSoundType.Alert);
        }
        else if (!flinching || !FlinchClipPlaysSound())
        {
            PlaySoundByEnum(CritterSoundType.Flinch);
        }
    }

    /// <summary>Whether this creature's sound data has a clip for the sound.</summary>
    private bool HasSound(CritterSoundType soundType)
    {
        CritterSoundCategory[] sounds = GetSounds();
        if (sounds != null)
        {
            foreach (CritterSoundCategory category in sounds)
            {
                if (category.soundType == soundType)
                {
                    return category.clips != null && category.clips.Length > 0;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Where this creature's own sounds start: a little above its feet. The transform is at the feet, on
    /// the floor (a lurker's on the water's surface, where Lurker.Update() lays its ripple), and the ray
    /// Utils.PlayClipOccluded() casts from the camera to a point on the floor's plane can meet the floor
    /// at its very end, which muffles a creature in plain sight as if it stood behind a wall.
    /// </summary>
    private Vector3 SoundOrigin => transform.position + SoundLift * Vector3.up;

    private const float SoundLift = 0.25f;

    // The volume of the original's hit: SOUNDS.DAT's velocity, 72, over the MIDI maximum, 127.
    private const float BlowLandedVelocity = 72.0f;

    /// <summary>How a blow or a missile ended, for its sound.</summary>
    public enum EBlowEnd
    {
        Evaded,   // the roll failed: the defence turned it aside
        Absorbed, // it landed and the armour took all of it
        Landed,   // it landed and hurt, or was too weak to hurt at all
    }

    /// <summary>The end of a blow whose damage was <paramref name="beforeArmour"/> before armour and <paramref name="afterArmour"/> after.</summary>
    public static EBlowEnd BlowEnd(int beforeArmour, int afterArmour)
    {
        return afterArmour <= 0 && beforeArmour > 0 ? EBlowEnd.Absorbed : EBlowEnd.Landed;
    }

    /// <summary>
    /// The sound of a blow or a missile meeting someone, the player (<paramref name="onPlayer"/>, heard
    /// centred) or a creature at <paramref name="at"/>. The user's rule of 28 November 2026, for both sides:
    /// a blow the defence turns aside whooshes; one the armour takes whole rings on metal (a clink or a
    /// clang at random) and thumps on anything else (one of two thumps at random); one that hurts strikes
    /// flesh (one of four punches at random), louder with the damage as the original's sound 4, Hit
    /// (velocity 72 plus four times the damage,
    /// UW.EXE 0x24cb5 (do_damage, COMBAT.C)). The original itself plays the hit on every blow that lands
    /// and a clink or a thump on one that misses (UW.EXE 0x25039 (do_miss)).
    /// </summary>
    public static void PlayBlowSound(Vector3 at, bool onPlayer, EBlowEnd end, bool metal, int damage)
    {
        DataLoader data = DataLoader.sDataLoader;
        AudioClip clip;
        float volume;
        switch (end)
        {
        case EBlowEnd.Evaded:
            clip = data.blowEvaded.clip;
            volume = data.blowEvaded.volume;
            break;
        case EBlowEnd.Absorbed:
            DataLoader.VolumedClip[] choices = metal ? data.blowOnMetal : data.blowOnArmour;
            if (choices == null || choices.Length == 0)
            {
                return;
            }

            DataLoader.VolumedClip pick = choices[Random.Range(0, choices.Length)];
            clip = pick.clip;
            volume = pick.volume;
            break;
        default:
            if (data.blowLanded == null || data.blowLanded.Length == 0)
            {
                return;
            }

            DataLoader.VolumedClip hurt = data.blowLanded[Random.Range(0, data.blowLanded.Length)];
            clip = hurt.clip;
            volume = hurt.volume * Mathf.Min(BlowLandedVelocity + 4.0f * Mathf.Max(0, damage), 127.0f) / 127.0f;
            break;
        }

        if (onPlayer)
        {
            Utils.PlayClip2d(clip, volume, false);
        }
        else
        {
            Utils.PlayClipOccluded(clip, at, volume);
        }
    }

    /// <summary>
    /// The sound of a blow or a missile meeting this creature. Its armour rings as metal when its armour
    /// kind, bits 4-5 of critterStats byte 0x10, is 1 - the goblins, mountainmen, fighters and outcast in
    /// mail or plate, the stone and metal golems - the original's own split of hard targets; except for the
    /// skeleton, the earth golem and the Slasher of Veils, which have that kind and no metal to ring
    /// (bone, earth, a demon's hide: the user's exception of 28 November 2026, for the sound only).
    /// </summary>
    public void PlayBlowSound(EBlowEnd end, int damage)
    {
        bool metal = ((stats.Category >> 4) & 3) == 1
            && type is not (EObjectType.Skeleton or EObjectType.EarthGolem or EObjectType.SlasherOfVeils);
        PlayBlowSound(SoundOrigin, false, end, metal, damage);
    }

    /// <summary>The same for the player, struck on <paramref name="bodyPart"/>.</summary>
    public static void PlayBlowSoundOnPlayer(EBlowEnd end, EBodyPart bodyPart, int damage)
    {
        PlayBlowSound(Vector3.zero, true, end, PlayerWearsMetalOn(bodyPart), damage);
    }

    /// <summary>
    /// Whether metal covers a body part of the player: mail, plate, a chain cowl, the helmet or a crown on it,
    /// or a buckler, tower, shiny or jeweled shield in the shield hand for the torso and the arms, which a
    /// shield covers (Inventory.GetArmourByBodyPart()); the wooden and the small shield are wood. The
    /// user's list, 28 November 2026.
    /// </summary>
    private static bool PlayerWearsMetalOn(EBodyPart bodyPart)
    {
        UUObject[] worn = Inventory.sInv.invSlotContents;
        bool metal = bodyPart switch
        {
            EBodyPart.Head => IsMetal(worn[(int)EInvSlot.Head]),
            EBodyPart.Torso => IsMetal(worn[(int)EInvSlot.Torso]),
            EBodyPart.Arms => IsMetal(worn[(int)EInvSlot.Hands]),
            _ => IsMetal(worn[(int)EInvSlot.Legs]) || IsMetal(worn[(int)EInvSlot.Feet]),
        };
        return metal || (bodyPart is EBodyPart.Torso or EBodyPart.Arms && IsMetal(Inventory.sInv.GetShieldHandPiece()));
    }

    private static bool IsMetal(UUObject piece)
    {
        return piece != null && piece.type is EObjectType.MailShirt or EObjectType.Breastplate or EObjectType.MailLeggings
            or EObjectType.PlateLeggings or EObjectType.ChainGauntlets or EObjectType.PlateGauntlets or EObjectType.ChainBoots
            or EObjectType.PlateBoots or EObjectType.ChainCowl or EObjectType.Helmet or EObjectType.CrownA or EObjectType.CrownB
            or EObjectType.CrownC or EObjectType.Buckler or EObjectType.TowerShield or EObjectType.ShinyShield
            or EObjectType.JeweledShield;
    }

    private bool flinchSoundChecked;
    private bool flinchClipSounds;

    /// <summary>Whether a clip of this creature's animator plays its Flinch sound, as a flinch clip does.</summary>
    private bool FlinchClipPlaysSound()
    {
        if (!flinchSoundChecked)
        {
            flinchSoundChecked = true;
            RuntimeAnimatorController controller = cachedAnimator != null ? cachedAnimator.runtimeAnimatorController : null;
            if (controller != null)
            {
                foreach (AnimationClip clip in controller.animationClips)
                {
                    foreach (AnimationEvent clipEvent in clip.events)
                    {
                        flinchClipSounds |= clipEvent.functionName == nameof(PlaySound)
                            && clipEvent.stringParameter == nameof(CritterSoundType.Flinch);
                    }
                }
            }
        }

        return flinchClipSounds;
    }

    private bool attackLungeChecked;
    private bool attackHasLunge;

    /// <summary>Whether any clip of this creature's animator calls OnLunge(), as an attack clip does.</summary>
    private bool AttackHasLungeEvent()
    {
        if (!attackLungeChecked)
        {
            attackLungeChecked = true;
            RuntimeAnimatorController controller = cachedAnimator != null ? cachedAnimator.runtimeAnimatorController : null;
            if (controller != null)
            {
                foreach (AnimationClip clip in controller.animationClips)
                {
                    foreach (AnimationEvent clipEvent in clip.events)
                    {
                        attackHasLunge |= clipEvent.functionName == nameof(OnLunge);
                    }
                }
            }
        }

        return attackHasLunge;
    }

    /// <summary>
    /// Animation event callback to start the lunge forward during attack.
    /// </summary>
    /// <param name="idealRange">The ideal minimum distance from target (in meters)</param>
    public void OnLunge(float idealRange)
    {
        mLungeTime = 0.5f;
        mLungeIdealRange = idealRange;

        // Calculate lunge destination and direction
        Vector3 targetPos = GetTargetFootPos();

        // For flyers, the height of their combat stance, under the ceiling
        if (movementType == EMovementType.Flying)
        {
            targetPos.y = Mathf.Min(GetFlyerCombatY(), GetFlightLimit(LevelLoader.GetTile(targetPos), transform.position.y));
        }
        else
        {
            // On the floor: with the player on a ledge the distance in space sent a creature at its foot, near
            // enough already, against the ledge's face (fix 803).
            targetPos.y = transform.position.y;
        }

        float dist = Vector3.Distance(transform.position, targetPos);

        if (dist > idealRange)
        {
            Vector3 dir = (targetPos - transform.position).normalized;

            // Calculate final destination (clamp to max 3m from start)
            float lungeDistance = Mathf.Min(dist - idealRange, 3.0f);
            mLungeDestination = transform.position + dir * lungeDistance;
            mLungeDirection = dir;
        }
        else
        {
            // Already at ideal range, no lunge needed
            mLungeTime = 0.0f;
        }
    }

    /// <summary>
    /// Play a sound by string name (for animation events).
    /// Uses cached dictionary for zero-allocation lookup.
    /// </summary>
    public void PlaySound(string soundTypeName)
    {
        if (soundTypeCache.TryGetValue(soundTypeName, out CritterSoundType soundType))
        {
            PlaySoundByEnum(soundType);
        }
        else
        {
            Debug.LogWarning($"Unknown sound type: {soundTypeName} for {name}");
        }
    }

    public void AttackEvent()
    {
        // Stop the lunge forward movement when attack event fires (with a little follow through)
        mLungeTime = Mathf.Min(mLungeTime, 0.15f);
        TryDamageTarget();
    }

    private void ProjectileEvent()
    {
        // A shot or a cast is the creature's answer too, a summoning included: a critical can make it
        // flinch again (TryDamage()).
        flinchSpent = false;

        // Tyball casts from the clips of his attack too, in the melee band: there the spell is rolled here
        // from his row's first two, Fireball eleven times in sixteen and Sheet Lightning five, as the
        // original's attack rolls them (UW.EXE 0x19d4f, crit_magik_attack, AI.C); his third, a heal, does
        // nothing from a creature and is not an attack. From afar his cast state rolls it (ChooseCastSpell()).
        if (type == EObjectType.Tyball && state != EState.ProjectileAttack)
        {
            castSpell = Random.Range(0, 16) < 11 ? stats.Spells[0] : stats.Spells[1];
        }

        // Sheet Lightning and Flame Wind are no missiles: the storm of the player's spell, from the creature
        // towards the player (CascadingSpellEffect), cast by mage 115 and Tyball (UW.EXE 0x19d4f,
        // crit_magik_attack, AI.C, through cast() and do_spell, SPELLS.C)
        if ((state == EState.ProjectileAttack || type == EObjectType.Tyball) && castSpell is SpellSheetLightning or SpellFlameWind)
        {
            if (!IsOnNoMagicTile())
            {
                bool flameWind = castSpell == SpellFlameWind;
                Utils.PlayClipOccluded(Magic.sMagic.castSpellSound[(int)(flameWind ? Magic.ESpell.FlameWind : Magic.ESpell.SheetLightning)],
                    transform.position);
                if (flameWind)
                {
                    Magic.sMagic.CastFlameWind(this);
                }
                else
                {
                    Magic.sMagic.CastSheetLightning(this);
                }
            }
            return;
        }

        LaunchProjectile();
    }

    protected bool actionDone;
    /// <summary>
    /// A critical blow has made the creature flinch and it has not thrown a blow or a shot since: until
    /// it does, another critical does not make it flinch (TryDamage()). Not saved: a load clears it.
    /// </summary>
    private bool flinchSpent;
    /// <summary>When the current state began (WorldTime.Now), for LeftClip().</summary>
    private float stateStartTime;
    private bool deathProcessed;
    private bool remainsSpawned;
    private BloodStain deathStain;

    /// <summary>
    /// The experience this creature pays when the player kills it, in the remake's units, which are
    /// half the original's (the level thresholds are twice its own, so the pace is the same).
    /// </summary>
    /// <remarks>
    /// The original pays 4 * Exp + 2d(Exp), 4 * Exp + 2 to 6 * Exp, and multiplies a marked creature's
    /// by (rand() % 24 + 24) / 16, 1.5 to 2.94 (UW.EXE 0x25b35, the bonus at 0x25b98). It works that
    /// product out in 16 bits, which wraps above Exp 116 and can then take experience away: Dorna
    /// Ironfist, marked with Exp 325, costs experience seven kills in ten. Above 116 the gain stays
    /// plain. Ours on top: the n-th copy of a repopulation trap pays 1/n.
    /// </remarks>
    private int KillExperience()
    {
        int exp = stats.Exp;
        int gain = 4 * exp + Utils.DiceRoll(exp, 2);
        if (elite && exp <= 116)
        {
            gain = gain * Random.Range(24, 48) / 16;
        }

        gain *= 2;
        if (repopulationCopy > 1)
        {
            gain /= repopulationCopy;
        }

        return gain;
    }

    private void EnsureDeathProcessedOnce(bool drowned = false)
    {
        if (deathProcessed)
        {
            return;
        }

        // Mark first to ensure idempotence even if any downstream work triggers reentry.
        deathProcessed = true;

        SpawnInventory();
        SpawnCorpseContents();
        if (!drowned)
        {
            deathStain = BloodStain.TrySpawnDeathStain(transform.position, type, stats.Remains, blood);

            // PlayerObject.AddXP() halves it when the player is too far above the depth
            if (!WithholdsReward && lastBlowByPlayer)
            {
                PlayerObject.AddXP(KillExperience());
            }
        }

        if (whoami == EWhoAmI.Gazer)
        {
            PlayerData.SetQuestFlag(EQuestFlag.GazerKilled, 1);
        }
        else if (whoami == EWhoAmI.Rodrick)
        {
            PlayerData.SetQuestFlag(EQuestFlag.RodrickKilled, 1);
        }
        else if (whoami == EWhoAmI.Prisoner)
        {
            // Murgo: his death sets the quest flag Sseetharee's conversation reads (UW.EXE 0x7460f,
            // death_check, WORLDEV.C, at 0x74731)
            PlayerData.SetQuestFlag(EQuestFlag.BefriendedLizardmen, 1);
        }
        else if (whoami == EWhoAmI.Tyball)
        {
            PlayerObject.Player.StartCoroutine(TyballDead(this));
        }
        else if (type == EObjectType.WolfSpider && LevelLoader.sLevelLoader.loadedLevel == 1)
        {
            PlayerData.sData.navreyKilled = true;
        }

        PlayerData.sData.SetDefeatedCritter(typeNum - 64, true);

        // Hide non-loot objects when dead to avoid confusion with loot
        if (nonLoot != null)
        {
            foreach (GameObject obj in nonLoot)
            {
                if (obj != null)
                {
                    cachedVisibilityGroup.SetGameObjectState(obj, false);
                }
            }
        }
    }

    /// <summary>
    /// A creature that goes at once, dying or dead: its death done if it was not, its remains left, and
    /// it is gone for good, also from its level's list (activeInLevel).
    /// </summary>
    protected void CleanUpBody()
    {
        EnsureDeathProcessedOnce();
        EnsureRemainsSpawnedOnce();
        activeInLevel = false;
        Utils.DestroyCritter(this);
    }

    private void EnsureRemainsSpawnedOnce()
    {
        if (remainsSpawned)
        {
            return;
        }

        remainsSpawned = true;
        SpawnRemains();

        // the blood dries as the body goes; the rotworm leaves no body, and its blood is fresh until the player leaves
        if (deathStain != null && type != EObjectType.Rotworm)
        {
            deathStain.Dry();
        }
    }

    /// <summary>
    /// How long a body lies, in seconds of play, and how far the player has to be from it, in tiles,
    /// before it may go (the user's rule of 24 November 2026). It used to go as soon as it was out of
    /// the camera's view, so a turn of the head took it away. Ours: the original leaves no body, only
    /// the remains SpawnRemains() puts down, as the rotworm still does here (and a creature with no
    /// animator, which no model of today is).
    /// </summary>
    private const float CorpseSeconds = 600.0f;
    private const float CorpseTiles = 10.0f;
    private const float CorpseCheckPeriod = 0.5f;
    private static readonly Plane[] corpseFrustum = new Plane[6];
    private float corpseCheckTime;

    /// <summary>
    /// A body lying where it fell: no collider, and an animator that stops when no one sees it, since
    /// the death clip is over.
    /// </summary>
    private void LieDead()
    {
        if (cachedCharacterController != null)
        {
            cachedCharacterController.enabled = false;
        }

        if (cachedAnimator != null)
        {
            cachedAnimator.cullingMode = AnimatorCullingMode.CullCompletely;
        }
    }

    /// <summary>
    /// The body goes once it has lain CorpseSeconds of play (stateTime), the player is
    /// CorpseTiles away, and he cannot see it: its tile is out of those he can see, or behind a closed
    /// door, or it is out of the camera's view. Checked twice a second.
    /// </summary>
    private void UpdateCorpse(float squaredDistanceToPlayer, bool inPvs)
    {
        stateTime += WorldTime.DeltaTime;
        corpseCheckTime -= WorldTime.DeltaTime;
        if (corpseCheckTime > 0.0f)
        {
            return;
        }

        corpseCheckTime = CorpseCheckPeriod;
        const float reach = CorpseTiles * Tile.xzScale;
        if (stateTime < CorpseSeconds || squaredDistanceToPlayer < reach * reach)
        {
            return;
        }

        if (inPvs)
        {
            Camera mainCam = PlayerObject.Player.mainCamera;
            if (mainCam == null)
            {
                return;
            }

            // a box around the body, wide enough for the mesh
            GeometryUtility.CalculateFrustumPlanes(mainCam, corpseFrustum);
            if (GeometryUtility.TestPlanesAABB(corpseFrustum, new Bounds(transform.position, Vector3.one * 3.0f)))
            {
                return;
            }
        }

        EnsureRemainsSpawnedOnce();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
        // make sure it doesn't come back (eg during level transition)
        activeInLevel = false;
        Utils.DestroyCritter(this);
    }

    private static readonly Collider[] nearBodyCache = new Collider[32];

    /// <summary>
    /// A dying creature drops its things from a metre up (UUObject.PositionPossessedObject()), and those
    /// that fall on it come to rest on its CharacterController, which the layer Objects collides with,
    /// and sleep there. When the body lies down (SetState(Dead)) the controller goes, and nothing wakes
    /// them: they hung in the air until something touched them. Every rigidbody of a thing near the body
    /// is woken, so it falls with it.
    /// </summary>
    private void WakeLootAroundBody()
    {
        int mask = (1 << LayerMask.NameToLayer("Objects")) | (1 << LayerMask.NameToLayer("NonBlockingObject"))
            | (1 << LayerMask.NameToLayer("PhysicsDebris"));
        int count = Physics.OverlapBoxNonAlloc(transform.position + 1.5f * Vector3.up, new Vector3(2.0f, 1.75f, 2.0f),
            nearBodyCache, Quaternion.identity, mask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; ++i)
        {
            Rigidbody rb = nearBodyCache[i].attachedRigidbody;
            if (rb != null && !rb.isKinematic)
            {
                rb.WakeUp();
            }
        }
    }

    /// <summary>
    /// Whether the animator has gone on by itself from the clip the state asked for, which then
    /// ends as on its FinishedEvent. Some clips never send it: the imp's controller leaves its
    /// Flinch for Idle at 0.75 of the clip, over a quarter of a second, and the event at 0.85 falls
    /// inside that transition, where FinishedEvent() ignores it (the imp stayed in its flinch for
    /// good, hovering in front of the player); the gazer's Fidget does the same at 0.95, and six
    /// creatures' Fidget clips have no event at all (so a standing creature fidgeted only once).
    /// The first quarter of a second is the crossfade into the clip, when the animator may still
    /// show what came before it.
    /// </summary>
    private bool LeftClip()
    {
        return cachedAnimator != null && WorldTime.Now - stateStartTime > 0.25f && !cachedAnimator.IsInTransition(0)
            && !cachedAnimator.GetCurrentAnimatorStateInfo(0).IsName(currentAnimation);
    }

    public void FinishedEvent()
    {
        // if we're crossfading out to a new state, don't want to interrupt that state
        if (!cachedAnimator.IsInTransition(0))
        {
            if (DebugPrintThis)
            {
                Debug.Log($"{name} {Time.realtimeSinceStartup:F3} {currentAnimation} finished");
            }
            actionDone = true;
        }
    }

    protected virtual void SetState(EState newState)
    {
        if (DebugPrintThis)
        {
            Debug.Log($"{name} {Time.realtimeSinceStartup:F3} state -> {newState}");
        }
        bool afterShot = state == EState.ProjectileAttack;
        // The advance after a missed shot ends with a blow in melee, and when the fight ends.
        if (newState is not (EState.Idle or EState.TurnToApproach or EState.Approach or EState.CombatIdle
            or EState.CombatTurn or EState.ProjectileIdle or EState.ProjectileAttack or EState.Flinch))
        {
            advancingAfterMiss = false;
        }
        // A run for cover is a wander; whatever else the creature turns to ends it.
        if (newState is not (EState.TurnToWander or EState.Wander))
        {
            coverRun = ECoverRun.None;
        }
        // An idle wander is marked after its turn starts (Update()); every other wander, and every other
        // state, ends the mark.
        if (newState is not EState.Wander)
        {
            idleWander = false;
        }
        if (newState is not (EState.Idle or EState.Fidget))
        {
            inCover = false;
        }
        state = newState;
        stateStartTime = WorldTime.Now;
        frameTime = 0.0f;
        frameIndex = 0;
        actionDone = false;
        switch (state)
        {
        case EState.Crouch:
            ChangeAnimation("Crouched_Idle");
            break;
        case EState.Idle:
        case EState.Converse:
            if (!isTwilightZone)
            {
                slot = 32;
            }
            ChangeAnimation("Idle");
            stateTime = Random.Range(2.0f, 4.0f);
            break;
        case EState.Fidget:
            ChangeAnimation("Fidget");
            stateTime = Random.Range(2.0f, 4.0f);
            break;
        case EState.TurnToWander:
        case EState.TurnToApproach:
            slot = 128;
            ChangeAnimation("Walk");
            break;
        case EState.Wander:
            wallRubTime = 0.0f;
            if (confused)
            {
                // The drunken walk picks its own clip, walking or standing (DrunkWalk()).
                slot = 128;
                drunkTick = 0.0f;
                drunkStanding = false;
                drunkFrame = 0;
                drunkBumped = false;
                drunkYaw = transform.eulerAngles.y;
                ChangeAnimation(GaitClip(WalkSpeed));
            }
            else
            {
                ChangeAnimation(GaitClip(returningHome || coverRun != ECoverRun.None ? RunSpeed : WalkSpeed));
            }
            break;
        case EState.Approach:
            slot = 7;
            advanceShotTime = 0.0f;
            ChangeAnimation(GaitClip(ChaseSpeed));
            wallRubTime = 0.0f;
            flyerBobTime = 0.0f;
            break;
        case EState.CombatIdle:
            slot = 0;
            stateTime = Random.Range(0.0f, StanceMaxSeconds);
            stanceAfterShot = afterShot;
            ChangeAnimation("CombatIdle");
            combatStepTime = 0.0f;
            combatStepDecisionTime = 0.0f;
            backOnTime = 0.0f;
            lastStepUnits = 0;
            dodging = false;
            closingIn = false;
            PlayerObject.Player.RegisterEncounteredCritter(type, levelIndex, objectIndex, originalHp);
            break;
        case EState.CombatTurn:
            ChangeAnimation(initialTurnAngle < 0.0f ? "Turn_L" : "Turn_R");
            stateTime = 1.0f;
            break;
        case EState.Attack:
            // slot is determined by caller
            ChooseAttack();
            {
            // The animation slot is the attack: 1 is bash, 2 slash, 3 thrust, one per row of the
            // triple. Fall back only when the creature has no frames for the one the data chose.
            List<int> slots = new List<int>();
            if (crit.frameCount[1] > 0) slots.Add(1);
            if (crit.frameCount[2] > 0) slots.Add(2);
            if (crit.frameCount[3] > 0) slots.Add(3);
            slot = crit.frameCount[attackIndex + 1] > 0
                ? attackIndex + 1
                : (slots.Count > 0 ? slots[Random.Range(0, slots.Count)] : 0);
            }
            leapsIntoBlow = FloorDistanceToTarget() > LungeRange + LeapFrom;
            ChangeAnimation("Attack");
            stateTime = 1.0f; // one second is more time for the player to dodge
            mLungeTime = 0.0f; // Reset lunge timer - will be set by animation event
            mLungeDirection = Vector3.zero;
            mLungeDestination = Vector3.zero;
            backedOn = false;
            if (cachedAnimator != null && movementType != EMovementType.Swimming && !CastsFromRange && !AttackHasLungeEvent())
            {
                // The ghosts' and the fire elemental's attacks have no lunge of their own, so they
                // struck from wherever they stood, up to meleeAttackRange away; this lunges as the
                // other creatures' clips do, to the 2 m every one of them asks for.
                OnLunge(LungeRange);
            }
            Music.InCombat(this);
            break;
        case EState.ProjectileIdle:
            slot = 0;
            // A slinger rolls on every tick; another creature with a missile that has moved since its
            // last shot shoots at once (ShootAtOnceAfter), the user's rule of 24 October 2026.
            shootsAtOnce = !Slings && HasProjectileWeapon && MovedSinceLastShot();
            stateTime = Slings || shootsAtOnce ? 0.0f : Random.Range(0.5f, 1.5f);
            slingWaitTicks = 0;
            ChangeAnimation("Idle");
            PlayerObject.Player.RegisterEncounteredCritter(type, levelIndex, objectIndex, originalHp);
            break;
        case EState.ProjectileAttack:
            slot = crit.frameCount[5] > 0 ? 5 : 1;
            travelSinceShot = 0.0f;
            backedOn = false;
            // the spell first: a caster's clip follows it (Caster.ChangeAnimation()). Not for a slinger,
            // whose shot is a stone: its row's spell bytes are 0, which is Light, and a cast of it took
            // the place of the stone.
            castSpell = Slings ? -1 : forcedCastSpell >= 0 ? forcedCastSpell : ChooseCastSpell();
            forcedCastSpell = -1;
            ChangeAnimation("ProjectileAttack");
            stateTime = 1.0f; // when the projectile is generated
            Music.InCombat(this);
            break;
        case EState.TurnToFlee:
            slot = 128;
            ChangeAnimation("Walk");
            break;
        case EState.Flinch:
            ChangeAnimation("Flinch");
            break;
        case EState.Flee:
            ChangeAnimation(GaitClip(FleeSpeed()));
            break;
        case EState.Die:
            slot = 12;
            ChangeAnimation("Death");
            stateTime = 0.0f;
            // The victory fanfare is the player's kill only: the original asks for it in the kill's
            // experience, reached only when the player struck the last blow, his missiles and spells
            // included (UW.EXE 0x25b35, player_killed_a, COMBAT.C, from 0x1c2d2, damage_critter, AI.C).
            // A death by another creature, a trap, lava or a fall plays nothing.
            // Once: a death already counted is a creature dying a second time, which nothing should make
            // (fixes 400 and 667), and if anything does, the fanfare is not played for it again.
            if (lastBlowByPlayer && !deathProcessed)
            {
                Music.EnemyDied();
            }
            if (cachedCharacterController != null)
            {
                // prevent the dead character from stepping up onto spawned inventory
                cachedCharacterController.stepOffset = 0.0f;
            }
            EnsureDeathProcessedOnce();
            break;
        case EState.Dead:
            LieDead();
            WakeLootAroundBody();
            // from here the seconds the body has lain (UpdateCorpse())
            stateTime = 0.0f;
            // 3d critters leave a body, which UpdateCorpse() takes away in time, and their remains with it
            if (cachedAnimator == null || type == EObjectType.Rotworm)
            {
                EnsureRemainsSpawnedOnce();
                Utils.DestroyCritter(this);
            }
            break;
        }
    }

    private IEnumerator TyballDead(Critter tyball)
    {
        PlayerData.sData.SetTyballDead();

        PlayerObject.Player.fadeIn = false;

        while (PlayerObject.Player.fade < 1.0f)
        {
            PlayerObject.Player.fade += Time.unscaledDeltaTime;
            yield return null;
        }

        PlayerObject.Player.fade = 1.0f;

        CutscenePlayer soliloquy = Instantiate(tyballDeath);
        // ReSharper disable once LoopVariableIsNeverChangedInsideLoop
        while (soliloquy != null)
        {
            yield return null;
        }

        // Snap to floor height at current XZ (Tyball may still be airborne after flying combat).
        Vector3 pos = tyball.transform.position;
        Tile tile = LevelLoader.GetTile(pos);
        if (tile != null && tile.type != 0 && tyball.cachedCharacterController != null)
        {
            float floorY = tile.GetFloorY(pos.x, pos.z);
            CharacterController cc = tyball.cachedCharacterController;
            pos.y = floorY - cc.center.y + 0.5f * cc.height;
            tyball.transform.position = pos;
        }

        tyball.cachedAnimator.Play("Death_Land");

        while (PlayerObject.Player.fade > 0.0f)
        {
            PlayerObject.Player.fade -= Time.unscaledDeltaTime;
            yield return null;
        }

        PlayerObject.Player.fade = 0.0f;
    }

    public bool DebugThis;
    public bool DebugPrintThis;

    protected virtual Vector3 GetProjectileLaunchPosition(bool estimated)
    {
        float localHeight;
        switch (type)
        {
        case EObjectType.FireElemental:
            localHeight = 0.5f * cachedCharacterController.height;
            break;
        case EObjectType.AcidSlug:
            localHeight = 0.3f;
            break;
        default:
            localHeight = cachedCharacterController.height - cachedCharacterController.radius;
            break;
        }
        return transform.position + localHeight * Vector3.up + cachedCharacterController.radius * transform.forward;
    }

    private Vector3 GetMeleeAttackPos()
    {
        return transform.position + 0.5f * cachedCharacterController.height * Vector3.up;
    }

    private Vector3 GetTargetPos()
    {
        if (attackTarget != null && attackTarget.hp > 0)
        {
            return attackTarget.transform.TransformPoint(attackTarget.cachedCharacterController.center);
        }

        return PlayerPointBelowEye(0.5f, PlayerBodyMiddle());
    }

    /// <summary>
    /// A point of the player's body <paramref name="belowEye"/> metres under his eye, but never lower
    /// than <paramref name="lowest"/>. Swimming, the eye goes down to just above the water
    /// (PlayerObject.SwimEyeY()) while his capsule stays standing on the water's floor, so a point
    /// half a metre under the eye was under that floor: every line to it met the floor, and no
    /// creature struck a swimmer or shot at one, though it came close (fix 768). On land the eye
    /// is high enough that the floor never applies.
    /// </summary>
    private static Vector3 PlayerPointBelowEye(float belowEye, float lowest)
    {
        Vector3 point = PlayerObject.Player.mainCamera!.transform.position + belowEye * Vector3.down;
        point.y = Mathf.Max(point.y, lowest);
        return point;
    }

    /// <summary>The height of the middle of the player's capsule.</summary>
    private static float PlayerBodyMiddle()
    {
        PlayerObject player = PlayerObject.Player;
        CharacterController body = player.cachedCharacterController;
        return body != null ? player.transform.TransformPoint(body.center).y : player.transform.position.y;
    }

    /// <summary>The height of the bottom of the player's capsule.</summary>
    private static float PlayerBodyBottom()
    {
        PlayerObject player = PlayerObject.Player;
        CharacterController body = player.cachedCharacterController;
        return body != null ? PlayerBodyMiddle() - 0.5f * body.height : player.transform.position.y;
    }

    private Vector3 GetTargetFootPos()
    {
        if (attackTarget != null && attackTarget.hp > 0)
        {
            // The feet are half the capsule below its centre: the whole height put them half a body
            // under the floor, and the stance's angle test sent an ally through CombatTurn before
            // every swing.
            return attackTarget.transform.TransformPoint(attackTarget.cachedCharacterController.center)
                   + 0.5f * attackTarget.cachedCharacterController.height * Vector3.down;
        }

        return PlayerPointBelowEye(1.5f, PlayerBodyBottom());
    }

    /// <summary>
    /// A mage or a sorceress, which casts from afar and keeps its distance. In the original a caster
    /// never starts a spell within 1.25 tiles of its target: there it fights hand to hand
    /// (UW.EXE 0x19541, 0x197af), and beyond it casts while it sees and faces the target
    /// (0x19d4f, 0x1add3). Here it throws its knife or strikes with its staff in that band, and
    /// backs away at its walk (CasterBackOffStart), so that a player who closes in is still under
    /// fire for a while and can reach it: the user's choice of 14 October 2026.
    /// </summary>
    protected virtual bool CastsFromRange => false;

    /// <summary>
    /// A mage on level 7 while Tyball's orb is whole: it casts nothing, and so closes in to fight hand to hand.
    /// The original refuses the race of the six mages, 0x13, both its casts there (UW.EXE 0x19ca2,
    /// maybe_cast_defensive_spell, and UW.EXE 0x19d4f, crit_magik_attack, AI.C), and its attack then asks
    /// for melee reach (UW.EXE 0x19541, crit_offense): the orb takes the magic from the mages as it does from
    /// the player (fix 123). Tyball is of another race and casts on.
    /// </summary>
    protected bool MagicTakenByTheOrb => race == MageRace && LevelLoader.sLevelLoader != null
        && LevelLoader.sLevelLoader.loadedLevel == 7 && Magic.OrbOfLevel7Whole();

    private const int MageRace = 0x13;

    /// <summary>
    /// Within this of its target a creature fights hand to hand and shoots nothing: 10/8 of a tile in
    /// the original, for every creature (UW.EXE 0x19541, d² < 100 eighths²), beyond which it tries its
    /// shot or its spell on every tick. A creature with no missile keeps the remake's reach and its
    /// hysteresis. Measured on the floor, and only where a blow could land in height (IsWithinMelee()):
    /// the original's creature four floor steps under its target shoots, however near on the floor.
    /// </summary>
    private float MeleeBand => CastsFromRange || HasProjectileWeapon ? 1.25f * Tile.xzScale : meleeAttackRange + meleeAttackHysteresis;

    /// <summary>
    /// Whether the creature has a missile of its own. Of the goblins only types 77 and 78 sling: their
    /// first piece of equipment in critterStats (byte 0x20) is a sling stone, which is what the
    /// original's shot asks for (UW.EXE 0x19661-0x19675); type 76 carries a cudgel there.
    /// </summary>
    private bool HasProjectileWeapon => type switch
    {
        EObjectType.AcidSlug or EObjectType.GoblinD or EObjectType.GoblinE
            or EObjectType.Imp or EObjectType.Gazer or EObjectType.FireElemental => true,
        _ => false,
    };

    /// <summary>
    /// A caster backs away from a target closer than the first, fighting on, until it is as far as
    /// the second, a little within the 12 m it can cast from. Ours, the user's choice of 14
    /// October 2026: the original's caster only stops coming closer at four tiles (UW.EXE 0x19b0d).
    /// </summary>
    private const float CasterBackOffStart = 9.0f;
    private const float CasterBackOffEnd = 11.5f;

    private bool keepingAway;

    /// <summary>
    /// Whether the creature is coming closer because its last missile missed: it goes on shooting
    /// as it walks, and stands to shoot only once a missile strikes its target (MissileMissed()).
    /// </summary>
    private bool advancingAfterMiss;

    /// <summary>The wait before the next shot of a creature coming closer (TryShotWhileAdvancing()).</summary>
    private float advanceShotTime;

    /// <summary>
    /// How far the creature has walked since its last shot, along its way, and where it was on the
    /// last frame (MovedSinceLastShot()).
    /// </summary>
    private float travelSinceShot = float.MaxValue;
    private Vector3 travelLastPosition;

    /// <summary>
    /// How far a creature with a missile has to have moved since its last shot to shoot at once,
    /// with no roll or wait: after a step back, a swing that carried it, or a walk. Not the casters,
    /// who back away while they wait. Measured along the way, not from where the last shot left,
    /// so a goblin that fights hand to hand and backs off to the same spot has moved all the same.
    /// Ours, the user's rule of 24 October 2026.
    /// </summary>
    private const float ShootAtOnceAfter = 1.0f;

    private void CountTravelSinceShot()
    {
        Vector3 step = transform.position - travelLastPosition;
        step.y = 0.0f;
        travelLastPosition = transform.position;
        if (travelSinceShot < float.MaxValue)
        {
            travelSinceShot += step.magnitude;
        }
    }

    private bool MovedSinceLastShot()
    {
        return travelSinceShot >= ShootAtOnceAfter;
    }

    /// <summary>
    /// Called by the creature's own missile when it misses: it stops against a wall, a floor or a
    /// slope, or strikes someone other than the target. Rather than shooting again from where it
    /// stands, the creature comes closer, shooting on the way (TryShotWhileAdvancing()), and goes on
    /// coming closer after every missile that misses; it stands where it has got to once one
    /// strikes its target (MissileHit()). Ours, the user's rules of 13 and 24 October 2026: the
    /// original's shot keeps nothing of the last one (UW.EXE 0x19eab), so its creature shoots again
    /// from the same place while its eye line holds.
    /// </summary>
    public void MissileMissed(Vector3 contact)
    {
        // The mages keep their distance: shy by nature, afraid of melee (the user, 24 October 2026).
        if (hp > 0 && !CastsFromRange)
        {
            advancingAfterMiss = true;
        }
    }

    /// <summary>
    /// Called by the creature's own missile when it strikes someone: its target stops the advance,
    /// anyone else is a miss. A burst calls it for everyone it catches, and only the target counts
    /// (otherIsMiss false): a fireball that bursts on the wall beside the player and burns him has
    /// struck him.
    /// </summary>
    public void MissileHit(Transform struck, bool otherIsMiss = true)
    {
        bool target = attackTarget == null
            ? struck.GetComponentInParent<PlayerObject>() != null
            : struck.root == attackTarget.transform.root;
        if (target)
        {
            advancingAfterMiss = false;
        }
        else if (otherIsMiss)
        {
            MissileMissed(struck.position);
        }
    }

    private bool CanDoProjectileAttack(float distanceOffset)
    {
        return !advancingAfterMiss && HasShotLine(distanceOffset);
    }

    /// <summary>Whether the creature has a missile and a clear line to its target within 12 m.</summary>
    private bool HasShotLine(float distanceOffset)
    {
        // No spell is started on a tile that forbids magic: UW.EXE 0x19d4f (crit_magik_attack, AI.C) asks
        // UW.EXE 0x343a4 (anti_magic_p, SPELLS.C) of the creature's own tile. A sling or a bow is no spell.
        if (CastsSpellMissile && IsOnNoMagicTile())
        {
            return false;
        }

        if (HasProjectileWeapon || CastsFromRange)
        {
            // also needs to be close enough and have line of sight to the target
            if (GetDistanceToTarget() + distanceOffset < 12.0f)
            {
                Vector3 startPos = GetProjectileLaunchPosition(true);
                Vector3 endPos = GetTargetPos();
                int mask = LayerMasks.EnvironmentAndCeiling;
                // The whole way to the target: a ray of 10 m stopped short of a wall or a door between
                // 10 and 12 m, and the creature shot into it.
                Vector3 toTarget = endPos - startPos;
                if (!Physics.Raycast(startPos, toTarget, out _, toTarget.magnitude, mask))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether what the creature throws from afar is a spell: a cast, or a spell's missile.</summary>
    private bool CastsSpellMissile => CastsFromRange
        || GetProjectileType() is EObjectType.Fireball or EObjectType.LightningBolt or EObjectType.MagicMissile or EObjectType.Acid;

    private bool IsOnNoMagicTile()
    {
        Vector2Int ownTile = TileOf(transform.position);
        Tile here = LevelLoader.GetTile(ownTile.x, ownTile.y);
        return here != null && here.NoMagic;
    }

    protected virtual EObjectType GetProjectileType()
    {
        switch (type)
        {
        case EObjectType.GoblinD:
        case EObjectType.GoblinE:
            return EObjectType.SlingStone;
        case EObjectType.AcidSlug:
        case EObjectType.Imp:
        case EObjectType.Gazer:
        case EObjectType.FireElemental:
            // Their missiles are spells, from the creature's own row of OBJECTS.DAT: the one rolled
            // for the cast under way, or before a cast the first slot's, which the questions about a
            // shot (HasShotLine(), CastsSpellMissile) ask after.
            return MissileOfSpell(state == EState.ProjectileAttack && castSpell >= 0 ? castSpell : stats.Spells[0]);
        }

        return 0;
    }

    // ---- The spells a creature casts: its row of OBJECTS.DAT, as the original reads it

    /// <summary>No spell in a slot of the creature's row, byte 0x2a, 0x2b or 0x2c.</summary>
    protected const int NoSpell = 0xff;

    /// <summary>The original's spells by number: the four missile spells and Summon Monster.</summary>
    private const int SpellMagicArrow = 2;
    private const int SpellElectricalBolt = 15;
    private const int SpellFireball = 24;
    protected const int SpellSummonMonster = 38;
    private const int SpellAcid = 49;
    private const int SpellLight = 0;
    private const int SpellLesserHeal = 8;
    private const int SpellThickSkin = 17;
    private const int SpellHeal = 19;
    private const int SpellTremor = 43;
    private const int SpellSheetLightning = 31;
    private const int SpellFlameWind = 45;

    /// <summary>
    /// The spell of the cast under way, by the original's number, rolled as the cast starts
    /// (ChooseCastSpell()); -1 when the creature does not choose, and its clip decides.
    /// </summary>
    protected int castSpell = -1;

    /// <summary>The spell the next cast is to be, chosen before it starts (TryDefensiveCastInMelee()); -1 for none.</summary>
    private int forcedCastSpell = -1;

    /// <summary>A defensive cast rolled in the close fight, waiting for the stance after the swing.</summary>
    private bool defensiveCastDue;

    /// <summary>
    /// The roll of TryDefensiveCastInMelee(), on every tick a creature fights in melee reach: swinging, in its
    /// stance or turning to its target.
    /// </summary>
    private void RollDefensiveCastInMelee()
    {
        if (!perceptionTick || defensiveCastDue || !PlayerInput.CreatureDefensiveSpells || MagicTakenByTheOrb
            || state is not (EState.Attack or EState.CombatIdle or EState.CombatTurn)
            || type == EObjectType.Tyball || stats.Spells[2] == NoSpell || SpellChance == 0
            || !IsWithinMelee(MeleeBand))
        {
            return;
        }
        defensiveCastDue = Random.Range(0, 256) < SpellChance;
    }

    /// <summary>
    /// The missile a creature's spell throws, none for any other spell. The original's spell table
    /// gives each spell its class, and the missile class's minor picks the missile (UW.EXE 0x343c7,
    /// cast, and UW.EXE 0x3488e, release_missile, SPELLS.C): Magic Arrow 1, the magic missile;
    /// Electrical Bolt 2, the lightning bolt; Fireball 3; the acid 4. Of the other spells in the
    /// creatures' rows the heals have no target from a creature and the light and the class 11 spells
    /// act for the player alone, so they do nothing (UW.EXE 0x34418, do_spell; UW.EXE 0x359e5,
    /// xt_spells); Summon Monster is the summoning mage's (Mage.LaunchProjectile()).
    /// </summary>
    protected static EObjectType MissileOfSpell(int spell)
    {
        return spell switch
        {
            SpellMagicArrow => EObjectType.MagicMissile,
            SpellElectricalBolt => EObjectType.LightningBolt,
            SpellFireball => EObjectType.Fireball,
            SpellAcid => EObjectType.Acid,
            _ => 0,
        };
    }

    /// <summary>The creature's chance of a spell, p in 128 a tick: bits 1-7 of byte 0x2d.</summary>
    private int SpellChance => stats.unk2D >> 1;

    /// <summary>
    /// Whether the creature casts its first two spells in a fight. The original casts them only for a
    /// creature with bit 0 of byte 0x2d (UW.EXE 0x19541, crit_offense, AI.C), and for one without it only
    /// when cornered (UW.EXE 0x19f76, crit_defense); the sorceress, type 107, has no bit 0 and in the
    /// original closes in to fight hand to hand: here she casts as the other mages do, the user's choice
    /// of 30 November 2026.
    /// </summary>
    private bool CastsFirstSpells => stats.AnswersAtRange || type == EObjectType.Sorceress;

    /// <summary>
    /// The spell of a cast that starts, as the original picks it. On every tick beyond melee reach it
    /// first rolls the third slot at p in 256 (UW.EXE 0x19ca2, maybe_cast_defensive_spell, AI.C), and
    /// only then, with a clear line, the first two at p in 128, the first eleven times in sixteen (UW.EXE
    /// 0x19d4f, crit_magik_attack). The remake casts at its own pace (fix 394), so the two rolls become
    /// shares of the casts: the third slot takes 256 / (768 - 2p) of them, a third for every creature
    /// that has one. -1 for a creature whose clip chooses (Caster).
    /// </summary>
    protected virtual int ChooseCastSpell()
    {
        int[] spells = stats.Spells;
        int p = SpellChance;
        bool third = spells[2] != NoSpell && p > 0;
        if (third && (!CastsFirstSpells || Random.Range(0, 768 - 2 * p) < 256))
        {
            return spells[2];
        }
        return Random.Range(0, 16) < 11 ? spells[0] : spells[1];
    }

    /// <summary>
    /// How long a creature stands for a cast that does nothing: the cast sequence's four frame ticks and
    /// the fifth, a quarter of a second each (UW.EXE 0x1b138, critter_ai, AI.C).
    /// </summary>
    private const float BlankCastSeconds = 1.25f;

    /// <summary>
    /// A creature that casts nothing from afar but has a third spell rolls it on every tick it chases
    /// beyond melee reach, at p in 256, and stands for the cast (UW.EXE 0x19ca2, from 0x19541): the
    /// trolls' heals have no target and the wisp's spell is the player's alone, so nothing comes of it
    /// but the pause. Not on a tile that forbids magic, which the roll asks first.
    /// </summary>
    private bool TryBlankCast()
    {
        if (!perceptionTick || CastsFromRange || HasProjectileWeapon || stats.Spells[2] == NoSpell || SpellChance == 0
            || MagicTakenByTheOrb || Random.Range(0, 256) >= SpellChance || IsOnNoMagicTile())
        {
            return false;
        }
        SetState(EState.CombatIdle);
        stateTime = BlankCastSeconds;
        CastDefensiveSpell(stats.Spells[2]);
        return true;
    }

    /// <summary>
    /// A new creature of a type, built from the type's own row of OBJECTS.DAT, so it needs no creature of
    /// that type met before: what the Cheats panel spawns, and a mage's summoning (Mage). Not yet in the
    /// world: the caller places it and adds it. Its hit points are the type's average unless given.
    /// </summary>
    public static Critter CreateFromStats(EObjectType type, EAttitude attitude, int hitPoints = -1)
    {
        ObjectsData.CritterData stats = getStats(type);
        byte[] critterData = new byte[19];
        critterData[0] = (byte)Mathf.Clamp(hitPoints >= 0 ? hitPoints : stats.AvgHit, 1, 255);
        critterData[3] = (byte)EGoal.Wander2;
        critterData[5] = 1;                                          // level
        critterData[6] = (byte)((int)attitude << 6);
        ushort[] objData = { (ushort)((int)type | (1 << 15)), 0, 40, 0 };
        return LevelLoader.sLevelLoader.CreateObjectOfType(objData, critterData) as Critter;
    }

    // ---- The defensive spell of the third slot, as its makers meant it (an option)

    /// <summary>
    /// The third slot's spell, the defensive one (the sequel's name for the routine that rolls it,
    /// maybe_cast_defensive_spell), cast when the creature's cast comes. In the original it does nothing:
    /// the heals are cast with no target and heal only a target (UW.EXE 0x34418, do_spell, SPELLS.C, called
    /// as cast(spell, creature, 0) by UW.EXE 0x1b138, critter_ai, AI.C), and Light, Tremor and Local
    /// Teleport act for the player alone or not at all (UW.EXE 0x359e5, xt_spells). With the option
    /// (PlayerInput.CreatureDefensiveSpells, the user's choice of 30 November 2026) they work: the heals
    /// heal the caster and Tremor shakes the ground, as the sequel mended them (its do_spell heals the
    /// caster, its xt_spells lets a creature's Tremor through); and the gazer's third slot, 0 where every
    /// other empty slot is 0xFF, is taken for Thick Skin, of its Electrical Bolt's circle. Ours, all of it.
    /// The wisp's Local Teleport, written in neither game, is left doing nothing: the remake's wisp is a
    /// peaceful being fixed in place that never fights (Wisp), so its spell would never come.
    /// </summary>
    private void CastDefensiveSpell(int spell)
    {
        if (!PlayerInput.CreatureDefensiveSpells)
        {
            return;
        }
        if (type == EObjectType.Gazer && spell == SpellLight)
        {
            spell = SpellThickSkin;
        }
        switch (spell)
        {
        case SpellLesserHeal:
            HealSelf(Utils.DiceRoll(8, 2), Magic.ESpell.LesserHeal);
            break;
        case SpellHeal:
            HealSelf(Utils.DiceRoll(8, 4), Magic.ESpell.Heal);
            break;
        case SpellThickSkin:
            thickSkinUntil = WorldTime.Now + ThickSkinSeconds;
            PlaySpellSound(Magic.ESpell.ThickSkin);
            ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, transform.position + Vector3.up);
            break;
        case SpellTremor:
            Magic.sMagic.CastTremorByCreature(this);
            break;
        }
    }

    private void PlaySpellSound(Magic.ESpell spell)
    {
        if (Magic.sMagic.castSpellSound != null && (int)spell < Magic.sMagic.castSpellSound.Length)
        {
            Utils.PlayClipOccluded(Magic.sMagic.castSpellSound[(int)spell], transform.position);
        }
    }

    /// <summary>
    /// A heal on the caster: Lesser Heal 2d8, Heal 4d8 (the sequel's healing(), as the first game's,
    /// SPELLS.C), up to the creature's average hit points as get_hp_back caps it, or the hit points it
    /// was placed with if more, which it never loses by it.
    /// </summary>
    private void HealSelf(int amount, Magic.ESpell spell)
    {
        int most = Mathf.Max(stats.AvgHit, originalHp);
        if (hp < most)
        {
            hp = Mathf.Min(hp + amount, most);
        }
        PlaySpellSound(spell);
        ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, transform.position + Vector3.up);
    }

    /// <summary>
    /// How long the gazer's Thick Skin lasts: about the time between two of its casts of it. The original
    /// rolls the third slot at 8/256 a tick and the first two at 8/128, a cast every 4 s or so with the cast
    /// itself, and one in three is the third slot: one every 12 s. The user's choice of 30 November 2026,
    /// so that it is cast again about when it runs out.
    /// </summary>
    private const float ThickSkinSeconds = 12.0f;

    /// <summary>What Thick Skin takes off every blow: the 2 points the remake's gives the player (Magic).</summary>
    private const int ThickSkinPoints = 2;

    private float thickSkinUntil;

    private int ThickSkinSoak()
    {
        return WorldTime.Now < thickSkinUntil ? ThickSkinPoints : 0;
    }

    /// <summary>
    /// The target a save named by its handle (savedTargetIndex), found among the level's objects in the world
    /// at the first update after the load, when they are all there: a creature fighting another goes on
    /// fighting it.
    /// </summary>
    private void ResolveSavedTarget()
    {
        if (savedTargetIndex == 0)
        {
            return;
        }

        int handle = savedTargetIndex;
        savedTargetIndex = 0;
        LevelLoader loader = LevelLoader.sLevelLoader;
        if (levelIndex < 1 || levelIndex >= loader.levels.Length || loader.levels[levelIndex] == null)
        {
            return;
        }

        // walked to the end: leaving the list's walk early leaves it marked as being walked (ObservableLinkedList)
        foreach (LevelObject obj in loader.levels[levelIndex].worldObj)
        {
            if (attackTarget == null && obj is Critter target && target != this && target.hp > 0
                && target.conversationHandle == handle)
            {
                attackTarget = target;
            }
        }
    }

    /// <summary>Whether the creature that summoned this one is dead or gone.</summary>
    private bool SummonerGone()
    {
        Critter summoner = LevelLoader.GetObj(summonerIndex, levelIndex) as Critter;
        return summoner == null || summoner.hp <= 0 || summoner.state is EState.Die or EState.Dead;
    }

    /// <summary>
    /// A summoned creature goes when its summoner dies, in the flash it came in with, leaving nothing.
    /// Ours, the user's choice of 30 November 2026: the original's stays, a creature like any other
    /// (UW.EXE 0x351e5, creat_spell, SPELLS.C, ties it to no one).
    /// </summary>
    private void VanishWithSummoner()
    {
        ParticleSpawner.SpawnParticle(EParticleType.MagicCreateFood, transform.position);
        Utils.DestroyCritter(this);
    }

    // ---- The crackle between a caster's hands, in the colour of its spell

    /// <summary>
    /// The violet of Magic Arrow for the crackle. The magic missile's own light (0.86, 0.73, 1.0, in
    /// 023MagicMissile.prefab) came out white there: the crackle's material is HDR, its colour at strength 2
    /// and its emission in the thousands, so a channel that is not near zero saturates - its cyan has no red
    /// at all. This one has almost no green (the user, 30 November 2026).
    /// </summary>
    protected static readonly Color MagicArrowColour = new(0.5f, 0.05f, 1.0f, 1.0f);

    private static readonly int ShaderColour = Shader.PropertyToID("_Color");
    private static readonly int ShaderEmission = Shader.PropertyToID("_EmissionColor");

    /// <summary>One particle system of a crackle and its own colours, to give back.</summary>
    private struct CrackleLook
    {
        public ParticleSystem particles;
        public ParticleSystem.MinMaxGradient start;
        public Material material;
        public Color colour;
        public Color emission;
    }

    private List<CrackleLook> crackleLooks;

    /// <summary>
    /// Tints the crackle between the hands, or gives it back its own colours when <paramref name="colour"/>
    /// is null. Its material is as much its colour as the particles' start colour is - the imp's is an HDR
    /// cyan they multiply, so a violet start colour alone came out cyan - so both change, the material on
    /// the renderer's own copy of it, at the strength the material had.
    /// </summary>
    protected void TintCrackle(GameObject effect, Color? colour)
    {
        if (effect == null)
        {
            return;
        }
        if (crackleLooks == null)
        {
            crackleLooks = new List<CrackleLook>();
            foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
                Material material = renderer != null ? renderer.material : null;
                crackleLooks.Add(new CrackleLook
                {
                    particles = particles,
                    start = particles.main.startColor,
                    material = material,
                    colour = material != null && material.HasProperty(ShaderColour) ? material.GetColor(ShaderColour) : Color.white,
                    emission = material != null && material.HasProperty(ShaderEmission) ? material.GetColor(ShaderEmission) : Color.black,
                });
            }
        }
        foreach (CrackleLook look in crackleLooks)
        {
            if (look.particles == null)
            {
                continue;
            }
            ParticleSystem.MainModule main = look.particles.main;
            main.startColor = colour.HasValue ? new ParticleSystem.MinMaxGradient(colour.Value) : look.start;
            if (look.material == null)
            {
                continue;
            }
            if (look.material.HasProperty(ShaderColour))
            {
                look.material.SetColor(ShaderColour, colour.HasValue ? Recolour(look.colour, colour.Value) : look.colour);
            }
            if (look.material.HasProperty(ShaderEmission))
            {
                look.material.SetColor(ShaderEmission, colour.HasValue ? Recolour(look.emission, colour.Value) : look.emission);
            }
        }
    }

    /// <summary>A hue at the strength of the colour it replaces: an HDR colour carries its intensity above 1.</summary>
    private static Color Recolour(Color own, Color hue)
    {
        float strength = Mathf.Max(own.r, Mathf.Max(own.g, own.b));
        return new Color(hue.r * strength, hue.g * strength, hue.b * strength, own.a);
    }

    /// <summary>
    /// With the option on (PlayerInput.CreatureDefensiveSpells), the defensive spell is rolled in melee reach
    /// too, at the same p in 256 a tick: the original rolls it only beyond melee reach (UW.EXE 0x19541,
    /// crit_offense, AI.C), so a creature the player fights hand to hand would almost never cast it. Ours,
    /// the user's rule of 30 November 2026. The roll is made on every tick of the close fight, swings
    /// included (RollDefensiveCastInMelee()), and the cast waits for the stance after the swing: rolled only
    /// in that stance, under a second between swings, a troll cast it once in some twenty blows. A creature
    /// with a cast of its own casts it so - the summoning mage summons, its creature placed beside it when
    /// the spot ahead is taken (Mage.SummonMonster()); one without stands for it as beyond reach. Not
    /// Tyball, whose third spell, a heal, does nothing from a creature and would only stop his attack.
    /// </summary>
    private bool TryDefensiveCastInMelee()
    {
        if (!defensiveCastDue)
        {
            return false;
        }
        defensiveCastDue = false;
        if (!IsWithinMelee(MeleeBand) || IsOnNoMagicTile())
        {
            return false;
        }
        if (CastsFromRange || HasProjectileWeapon)
        {
            forcedCastSpell = stats.Spells[2];
            SetState(EState.ProjectileAttack);
            return true;
        }
        SetState(EState.CombatIdle);
        stateTime = BlankCastSeconds;
        CastDefensiveSpell(stats.Spells[2]);
        return true;
    }

    /// <summary>The creatures this one summoned that still live on the level.</summary>
    protected List<Critter> LivingSummons()
    {
        List<Critter> summons = new();
        if (objectIndex <= 0)
        {
            return summons;
        }
        foreach (LevelObject obj in LevelLoader.worldObj)
        {
            if (obj is Critter c && c != this && c.summonerIndex == objectIndex && c.hp > 0)
            {
                summons.Add(c);
            }
        }
        return summons;
    }

    // ---- How the creature perceives the player, as the original does (UW.EXE 0x1a99b and its callers)

    /// <summary>
    /// How often the creature thinks about the player: the original runs a creature's tick every four
    /// sixteenths of a second while it moves (byte@0x14 &amp; 7 against the clock of UW.EXE 0x1c518).
    /// </summary>
    private const float perceptionTickSeconds = 0.25f;

    private float perceptionClock = -1.0f;
    private bool perceptionTick;

    /// <summary>
    /// The original's seen bit, bit 0 of byte@0x19: the creature knows the player is there. A sensed
    /// or seen answer sets it and a lost one clears it (UW.EXE 0x1a99b); while it is on, an idle hostile
    /// creature attacks at its next tick without a roll (0x19360). The original clears it when the player
    /// leaves the level (0x70c05); here it is kept (PlayerLeftLevel()).
    /// </summary>
    private bool awareOfPlayer;

    /// <summary>
    /// Whether the creature has noticed the player in any way: it knows he is there (the seen bit), or it
    /// heard him near and has turned or gone to look. A surprise blow needs neither (WeaponBase.Attack()).
    /// </summary>
    public bool NoticedPlayer => awareOfPlayer || alertedByPlayer || investigatingPlayer;

    /// <summary>Bit 1: it heard the player but not where, and turns toward him (UW.EXE 0x19360, 0x1abca).</summary>
    private bool alertedByPlayer;

    /// <summary>
    /// Bit 5: hit from more than a tile away by a player it cannot answer at range, so it chases with
    /// no leash until he leaves the level (UW.EXE 0x1bc73, 0x19541).
    /// </summary>
    private bool provokedFromRange;

    /// <summary>
    /// The creature has fled from the player and runs again whenever it notices him (FleesOnNotice()).
    /// Ours: the original's flight never ends (UW.EXE 0x1a0aa). Nothing clears it but a blow it answers
    /// by fighting (Retaliate()); the healing of fix 126, when it comes, should clear it too.
    /// </summary>
    private bool afraid;

    /// <summary>Bit 4: cornered, a fighter that no blow makes run again until the player leaves the level (Corner()).</summary>
    private bool cornered;

    // The damage taken since the creature last answered one of the player's blows, and the frame of the
    // last of it (UW.EXE 0x1c2d2, byte@0x11): StruckByPlayer() answers only a blow that landed.
    private int pendingDamage;
    private int lastDamageFrame = -1;
    // What that last blow took, for OffendedByPlayer() when the blow turns out to be the player's.
    private int lastDamageTaken;

    // A fleeing creature that has lost the player, and where it was then (UpdateFlight()).
    private bool fleeLostPlayer;
    private Vector3 fleeLostAt;

    // Seeking a flight's path, which may go anywhere on the level (pathRange).
    private bool fleePathing;

    // The backing off of a flight, next to the player (the Flee state): negative while it may still
    // start, the seconds left while it lasts, 0 once it is spent. Once a flight (RunAway()).
    private float backOffLeft = -1.0f;
    private const float BackOffSeconds = 1.5f;

    // The player's tile at the chase's last tick: the chase asks only when he has moved (UW.EXE 0x19b0d).
    private Vector2Int chasePlayerTile = new(-1, -1);

    // A chase that found no way to the player: the creature mills about and tries again one tick in
    // eight (UW.EXE 0x18441, bit 6 of byte@0x18). The user's choice is the original's, 10 October 2026.
    private bool chaseBlocked;

    // A blocked chase in the player's sight (MoveWhileBlocked()): the creature runs out of it, to a tile
    // he cannot see, or, struck with nowhere to hide, from tile to tile until its next retry. Ours, the
    // user's request of 4 October 2026 and his rules of 7 December 2026: the original's creature mills
    // about where it is, a target for missiles.
    private enum ECoverRun { None, Hide, Dodge }
    private ECoverRun coverRun;

    // At the end of a run to cover, and still there: it waits out of sight for the retry.
    private bool inCover;

    // The search for cover was made in this blocked chase and found none: not again until the retry.
    private bool noCoverFound;

    // Struck by the player since the last retry: with no cover it runs rather than mills.
    private bool dodgeAfterBlow;

    // Where the last dodge went, so the next goes another way.
    private Vector3 lastDodgeHeading;

    // How far, in steps from tile to tile, a creature looks for cover or a place to shoot from (the
    // user's 8 tiles, 7 December 2026), and for a place to dodge to.
    private const int PlaceSearchSteps = 8;
    private const int DodgeMinSteps = 2;
    private const int DodgeMaxSteps = 4;

    // The heading an alerted creature turns to, one octant toward the player (UW.EXE 0x1abca).
    private float? alertTurnYaw;

    // Whether a creature waiting to talk has noticed the player close enough to face him.
    private bool facingTalker;

    // Walking to the player's tile after hearing him near (WalkToPlayersTile()).
    private bool investigatingPlayer;

    // Running home after a chase ended at the edge of the creature's reach (RunHome()): it takes no
    // notice of the player until it is halfway there, runHomeHalfway metres from home.
    private bool returningHome;
    private float runHomeHalfway;

    // The chance of SneaksPastNearHearing() at Sneak 0, 10, 20 and 30.
    private static readonly float[] sneakPastChance = { 0.0f, 0.25f, 0.5f, 0.7f };

    // The sneak roll against a near hearing (SneaksPastNearHearing()): its outcome, and until when it holds.
    private bool sneakingPast;
    private float sneakRollUntil;

    // When the creature last knew of the player or heard him near, for OutOfHomeZoneAfterPlayer().
    private float lastPerceivedTime;

    // How long a creature left far from home stays there once it has lost the player. Ours.
    private const float strayForgetSeconds = 20.0f;

    // The growl of noticing the player plays once a detection, and not twice within this long.
    private const float alertSoundSpacing = 10.0f;
    private float nextAlertSoundTime;

    /// <summary>Sets <see cref="perceptionTick"/> for this frame, four times a second.</summary>
    private void AdvancePerceptionClock()
    {
        if (perceptionClock < 0.0f)
        {
            // Not every creature on the same frame.
            perceptionClock = Random.Range(0.0f, perceptionTickSeconds);
        }

        perceptionClock -= WorldTime.DeltaTime;
        perceptionTick = perceptionClock <= 0.0f;
        if (perceptionTick)
        {
            perceptionClock = Mathf.Max(perceptionClock + perceptionTickSeconds, 0.0f);
        }
    }

    /// <summary>
    /// The player has left the creature's level. The original makes every creature of it forget him
    /// (UW.EXE 0x70c05), so a creature on his heels at the stairs was caught unawares when he came
    /// straight back. Here it keeps the seen and alerted bits, so it knows him when he returns within
    /// <see cref="memorySeconds"/> of game time, and drops the rest, the chase with no leash among them:
    /// the user's choice, 11 October 2026. A cornered creature is no longer one (0x70c9f), and an afraid
    /// one stays afraid, as the original's flight outlives the level (0x70c05 leaves the goal alone).
    /// </summary>
    public void PlayerLeftLevel()
    {
        playerAway = true;
        playerLeftAt = PlayerData.sData.gameTime;
        provokedFromRange = false;
        cornered = false;
        chaseBlocked = false;
        EndCover();
        alertTurnYaw = null;
        investigatingPlayer = false;
        hasStartedAlertMusicForCurrentDetection = false;
    }

    // How long, in game time, a creature remembers a player who has left its level. Ours.
    private const double memorySeconds = 60.0;

    // Whether the player has left the creature's level and not been back since, and when he left, by
    // PlayerData.gameTime (PlayerLeftLevel()).
    private bool playerAway;
    private double playerLeftAt;

    // On the first frame back on its level: forgets the player if he was away too long (PlayerLeftLevel()).
    private void ForgetIfPlayerLongGone()
    {
        if (!playerAway)
        {
            return;
        }

        playerAway = false;
        if (PlayerData.sData.gameTime - playerLeftAt > memorySeconds)
        {
            ForgetPlayer();
        }
    }

    /// <summary>The creature forgets the player.</summary>
    public void ForgetPlayer()
    {
        awareOfPlayer = false;
        alertedByPlayer = false;
        provokedFromRange = false;
        chaseBlocked = false;
        EndCover();
        alertTurnYaw = null;
        investigatingPlayer = false;
        hasPlayedAlertForCurrentDetection = false;
        hasStartedAlertMusicForCurrentDetection = false;
    }

    /// <summary>Ends whatever a blocked chase was doing about the player's sight (MoveWhileBlocked()).</summary>
    private void EndCover()
    {
        coverRun = ECoverRun.None;
        inCover = false;
        noCoverFound = false;
        dodgeAfterBlow = false;
    }

    /// <summary>
    /// Whether a creature stops the player from lying down: one within two tiles that knows he is there
    /// and hunts him (UW.EXE 0x711e1 over the 6x6 tiles the original walks around him, 0x7116e). The
    /// original asks for goal 4, 5 or 9 with the seen bit; the remake has no goal machine, and a hostile
    /// creature with the seen bit is the one that would be on those goals.
    /// </summary>
    public static bool HuntsPlayerNear()
    {
        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        foreach (Critter c in FindObjectsByType<Critter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector2Int tile = TileOf(c.transform.position);
            if (Utils.InOriginalArea(playerTile, 2, tile)
                && c.hp > 0 && c.awareOfPlayer && c.attitude == EAttitude.Hostile && !c.playerAlly)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The ambush on a sleeping player (UW.EXE 0x71670, 0x7120c): the creatures in the 18x18 tiles the
    /// original walks around him with radius 8, walked as it walks them, x outer and y inner, and the
    /// first that accepts comes and wakes him. Whether one did.
    /// </summary>
    public static bool AmbushSleeper()
    {
        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        var near = new List<Critter>();
        foreach (Critter c in FindObjectsByType<Critter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector2Int tile = TileOf(c.transform.position);
            if (Utils.InOriginalArea(playerTile, 8, tile))
            {
                near.Add(c);
            }
        }

        near.Sort((a, b) =>
        {
            Vector2Int ta = TileOf(a.transform.position);
            Vector2Int tb = TileOf(b.transform.position);
            return ta.x != tb.x ? ta.x.CompareTo(tb.x) : ta.y.CompareTo(tb.y);
        });

        foreach (Critter c in near)
        {
            if (c.TryAmbush(playerTile))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// One creature's answer to the ambush (UW.EXE 0x7120c): a hostile creature, on a coin toss, within
    /// √3 territories of the player and with a way to him, is put two steps short of his tile, knowing
    /// where he is. The original's way may cost nothing at all, no drop and no jump; here it is the
    /// creature's own path, kept off lava. The original also sets off the wards on that way, but with
    /// no one to hurt they do nothing (0x846ec).
    /// </summary>
    private bool TryAmbush(Vector2Int playerTile)
    {
        if (hp <= 0 || state is EState.Die or EState.Dead or EState.Cleanup
            || attitude != EAttitude.Hostile || playerAlly || cachedCharacterController == null)
        {
            return false;
        }

        if (Random.Range(0, 2) == 0)
        {
            return false;
        }

        Vector2Int ownTile = TileOf(transform.position);
        int dx = ownTile.x - playerTile.x;
        int dy = ownTile.y - playerTile.y;
        int territory = stats.Territory;
        if (3 * territory * territory < dx * dx + dy * dy)
        {
            return false;
        }

        Tile source = LevelLoader.GetTile(ownTile.x, ownTile.y);
        Tile target = LevelLoader.GetTile(playerTile.x, playerTile.y);
        if (source == null || target == null
            || !GetTilePath(out List<Tile> tiles, source, target, mayCrossLava: false))
        {
            return false;
        }

        // tiles[0] is its own tile and the last the player's: one already next to him is not taken.
        int n = tiles.Count - 1;
        if (n < 2)
        {
            return false;
        }

        Tile spot = tiles[n - 2];
        if (spot != source)
        {
            CharacterController cc = cachedCharacterController;
            Vector3 pos = spot.GetCenter();
            pos.y = spot.GetFloorY(pos.x, pos.z) - cc.center.y + 0.5f * cc.height;
            if (!FitsAt(pos))
            {
                return false;
            }

            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            FitFlightHeight();
        }

        returningHome = false;
        chaseBlocked = false;
        EndCover();
        awareOfPlayer = true;
        SetState(EState.Idle);
        return true;
    }

    // Whether the creature's body fits with its transform at pos (UW.EXE 0x29498 for the ambush).
    private bool FitsAt(Vector3 pos)
    {
        CharacterController cc = cachedCharacterController;
        float radius = cc.radius;
        Vector3 centre = pos + cc.center;
        Vector3 axis = Vector3.up * Mathf.Max(0.5f * cc.height - radius, 0.0f);
        // A little off the floor, so that standing on it is not an overlap.
        Vector3 lift = Vector3.up * 0.05f;
        int mask = LayerMasks.EnvironmentOnly | (1 << LayerMask.NameToLayer("Characters"));
        return !Physics.CheckCapsule(centre - axis + lift, centre + axis + lift, 0.9f * radius, mask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// Finds room for a create-object trap's copy as the original's placer does (UW.EXE 0x297cf): the
    /// point it was put at first, then up to 23 points within half a tile of it, x8 - 4 + rand() % 9
    /// in eighths of a tile, each through the fit test (0x29498). The creature goes to the first that
    /// fits, and that tile becomes its home, as the placer writes the home of a mobile. Whether one did.
    /// </summary>
    public bool PlaceCopy()
    {
        CharacterController cc = cachedCharacterController;
        if (cc == null)
        {
            return true;
        }

        // Its own body stands at the first point: out of the test.
        cc.enabled = false;
        Vector3 exact = transform.position;
        Vector3? found = null;
        for (int i = 0; i < 24 && found == null; ++i)
        {
            Vector3 pos = exact;
            if (i > 0)
            {
                pos.x += (Random.Range(0, 9) - 4) * Tile.xzScale / 8.0f;
                pos.z += (Random.Range(0, 9) - 4) * Tile.xzScale / 8.0f;
                Tile tile = LevelLoader.GetTile(Tile.GetTileX(pos.x), Tile.GetTileY(pos.z));
                if (tile == null || tile.type == 0)
                {
                    continue;
                }

                pos.y = tile.GetFloorY(pos.x, pos.z) - cc.center.y + 0.5f * cc.height;
            }

            if (FitsAt(pos))
            {
                found = pos;
            }
        }

        if (found != null)
        {
            transform.position = found.Value;
            Vector2Int home = TileOf(found.Value);
            xhome = home.x;
            yhome = home.y;
        }

        cc.enabled = true;
        return found != null;
    }

    public static Vector2Int TileOf(Vector3 position)
    {
        return new Vector2Int(Tile.GetTileX(position.x), Tile.GetTileY(position.z));
    }

    /// <summary>
    /// What the creature makes of the player now, UW.EXE 0x1a99b on whole tiles with the changes listed
    /// in <see cref="Perception"/>. A sight sets the seen bit and a loss clears it, as there.
    /// </summary>
    /// <param name="assumeFacing">Sees as though it faced the player: a fleeing creature's test (UpdateFlight()).</param>
    private Perception.EResult PerceivePlayer(bool assumeFacing = false)
    {
        if (PlayerData.sData.dead)
        {
            return Perception.EResult.Lost;
        }

        // Kweepa's, kept: a blow just taken, the Slasher of Veils, and Tyball once he has talked.
        if (damagedTimer > 0.0f
            || LevelLoader.sLevelLoader.loadedLevel == 9
            || (whoami == EWhoAmI.Tyball && talkedTo != 0))
        {
            awareOfPlayer = true;
            return Perception.EResult.Sensed;
        }

        PlayerObject player = PlayerObject.Player;
        Vector2Int playerTile = TileOf(player.transform.position);
        Vector2Int ownTile = TileOf(transform.position);
        int dx = playerTile.x - ownTile.x;
        int dy = playerTile.y - ownTile.y;
        if (!Perception.WithinThinkingRange(dx, dy))
        {
            // The original does not think at all this far from the player: nothing changes.
            return Perception.EResult.Lost;
        }

        int d2 = dx * dx + dy * dy;
        Perception.EResult heard = Perception.Hear(player.NoiseLevel, stats.Hearing, d2);
        if (heard == Perception.EResult.Near)
        {
            lastPerceivedTime = WorldTime.Now;
        }
        if (heard == Perception.EResult.Sensed)
        {
            awareOfPlayer = true;
            return Perception.EResult.Sensed;
        }

        if (Perception.WithinSight(player.Visibility, stats.Sight, d2)
            && (assumeFacing || Perception.InFront(dx, dy, Perception.CoarseHeading(transform.eulerAngles.y)))
            && SeesPlayerFromEyes())
        {
            awareOfPlayer = true;
            return Perception.EResult.Sensed;
        }

        if (heard == Perception.EResult.Near)
        {
            return Perception.EResult.Near;
        }

        awareOfPlayer = false;
        // Lost: the next notice is a new one, with its growl and its warning.
        hasPlayedAlertForCurrentDetection = false;
        hasStartedAlertMusicForCurrentDetection = false;
        return Perception.EResult.Lost;
    }

    /// <summary>
    /// The line of sight, from the top of the creature to the player's eye. The original's goes eye to
    /// eye over the tiles' walls and floors (UW.EXE 0x17671); this one stops at the level's geometry,
    /// closed doors included, which the original's does not: the user's choice, 10 October 2026.
    /// </summary>
    private bool SeesPlayerFromEyes()
    {
        Vector3 eye = EyePosition();
        Vector3 playerEye = PlayerObject.Player.mainCamera!.transform.position;
        Vector3 ray = playerEye - eye;
        return !Physics.Raycast(eye, ray, ray.magnitude, LayerMasks.EnvironmentAndCeiling);
    }

    /// <summary>
    /// An idle hostile creature's look for the player, at a tick (UW.EXE 0x19360): with the seen bit it
    /// attacks; the alerted bit turns it an octant toward him, kept with a chance of (n + 1) in 16; and
    /// with a chance of n in 16 it perceives - sensed or seen starts the attack, near alerts it and half
    /// the time sends it to his tile. n is critterStats byte 0x1f >> 4.
    /// </summary>
    private bool IdleNoticesPlayer()
    {
        if (returningHome)
        {
            return false;
        }

        if (awareOfPlayer)
        {
            return true;
        }

        if (!perceptionTick)
        {
            return false;
        }

        int alertness = stats.Alertness;
        if (alertedByPlayer)
        {
            if (Random.Range(0, 16) > alertness)
            {
                alertedByPlayer = false;
            }
            else
            {
                TurnAlertTowardPlayer();
            }
        }

        if (Random.Range(0, 16) >= alertness)
        {
            return false;
        }

        switch (PerceivePlayer())
        {
        case Perception.EResult.Sensed:
            awareOfPlayer = true;
            return true;
        case Perception.EResult.Near:
            if (SneaksPastNearHearing())
            {
                break;
            }

            // An afraid creature takes a near hearing for the player himself, and runs (FleesOnNotice()),
            // instead of turning to the sound until it senses him at its side. Ours: the original's fleeing
            // creature does not perceive at all, knowing where its target is (UW.EXE 0x1a0aa (crit_flee,
            // AI.C)); only the guard walks to a sound (UW.EXE 0x19360 (crit_guard, AI.C)).
            if (afraid && !cornered)
            {
                awareOfPlayer = true;
                return true;
            }

            alertedByPlayer = true;
            // The growl that says it has noticed something, once (Kweepa's sound, given to the near
            // answer too at the user's request of 10 October 2026).
            PlayNoticeSound();
            // A cornered one that is still afraid does not come to see what it heard either.
            if (Random.Range(0, 2) == 0 && !afraid)
            {
                WalkToPlayersTile();
            }
            break;
        }

        return false;
    }

    /// <summary>
    /// Whether an idle creature lets a near hearing pass, the player's Sneak against it: ours, the user's
    /// choice of 11 October 2026, since by the original's rule alone a quiet player was turned on from
    /// several tiles at Sneak 20. The chance is 1 in 4 at Sneak 10, 1 in 2 at 20 and 7 in 10 at 30,
    /// straight lines between them and from none at 0 (sneakPastChance). Rolled at the first near hearing
    /// and held for 2 to 3 seconds, then rolled again at the next, so staying close is heard sooner or
    /// later. Sensing or seeing him is not rolled against, nor is a chase.
    /// </summary>
    private bool SneaksPastNearHearing()
    {
        if (WorldTime.Now >= sneakRollUntil)
        {
            float step = Mathf.Clamp(PlayerObject.SneakForNoise(), 0, 30) / 10.0f;
            int below = Mathf.Min((int)step, 2);
            float chance = Mathf.Lerp(sneakPastChance[below], sneakPastChance[below + 1], step - below);
            sneakingPast = Random.value < chance;
            sneakRollUntil = WorldTime.Now + Random.Range(2.0f, 3.0f);
        }

        return sneakingPast;
    }

    /// <summary>
    /// The alert sound when the creature first notices the player, by hearing him near or by sensing or
    /// seeing him: once until a perception loses him again, and never twice within alertSoundSpacing.
    /// </summary>
    private void PlayNoticeSound()
    {
        if (attitude != EAttitude.Hostile || hasPlayedAlertForCurrentDetection || WorldTime.Now < nextAlertSoundTime)
        {
            return;
        }

        PlayAlertSound();
        nextAlertSoundTime = WorldTime.Now + alertSoundSpacing;
    }

    /// <summary>Turns the alerted creature one octant toward the player (UW.EXE 0x1abca).</summary>
    private void TurnAlertTowardPlayer()
    {
        Vector3 toPlayer = PlayerObject.Player.transform.position - transform.position;
        int toward = Perception.CoarseHeading(Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg);
        int heading = Perception.CoarseHeading(transform.eulerAngles.y);
        int rel = (toward - heading + 8) % 8;
        if (rel != 0)
        {
            alertTurnYaw = transform.eulerAngles.y + (rel <= 4 ? 45.0f : -45.0f);
        }
    }

    /// <summary>A creature that heard the player walks to his tile to see (UW.EXE 0x19360, 0x18441).</summary>
    private void WalkToPlayersTile()
    {
        Tile tile = LevelLoader.GetTile(PlayerObject.Player.transform.position);
        if (tile == null)
        {
            return;
        }

        // Into a path of its own: called from the Wander state, an empty one would leave it walking none.
        GetPath(out List<Vector3> toTile, transform.position, AdjustWanderPoint(tile), mayCrossLava: false);
        if (toTile.Count > 0)
        {
            path = toTile;
            SetState(EState.TurnToWander);
            investigatingPlayer = true;
        }
    }

    /// <summary>
    /// Whether a chase is given up at this tick: beyond its leash (UW.EXE 0x19541, with the user's
    /// limit), or, when the player has moved to another tile, one time in eight on a perception that
    /// loses him, or half the time on one that only hears him (0x19b0d). In melee it never asks.
    /// </summary>
    private bool ChaseGivesUp()
    {
        if (StopsFightingPlayer())
        {
            return true;
        }

        if (!perceptionTick || attackTarget != null || !awareOfPlayer)
        {
            return false;
        }

        // At its leash it goes home, unless it can shoot the player from there.
        if (LeashBreaks() && !CanDoProjectileAttack(0.0f))
        {
            RunHome();
            return true;
        }

        if (IsWithinMelee(meleeAttackRange + meleeAttackHysteresis))
        {
            return false;
        }

        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        bool moved = playerTile != chasePlayerTile;
        chasePlayerTile = playerTile;
        if (!moved || Random.Range(0, 8) != 0)
        {
            return false;
        }

        switch (PerceivePlayer())
        {
        case Perception.EResult.Lost:
            // Also when he is out of reach of any perception, which does not clear the bit by itself.
            awareOfPlayer = false;
            alertedByPlayer = false;
            hasPlayedAlertForCurrentDetection = false;
            hasStartedAlertMusicForCurrentDetection = false;
            SetState(EState.Idle);
            return true;
        case Perception.EResult.Near:
            if (Random.Range(0, 2) == 0)
            {
                // It still hears him, but no longer knows where he is: seeing him again starts the
                // warning music anew, since the one it started may have ended meanwhile.
                awareOfPlayer = false;
                alertedByPlayer = true;
                hasStartedAlertMusicForCurrentDetection = false;
                SetState(EState.Idle);
                return true;
            }
            break;
        }

        return false;
    }

    /// <summary>
    /// A creature fighting the player that is no longer set against him - neither hostile nor on goal
    /// 5, as after Ally or a calming word - stops and goes back to idle, where only those two start a
    /// fight. In the original the fight is goal 5 itself (UW.EXE 0x19541, crit_offense); here a
    /// creature in the fight's states went on swinging at any attitude once it knew of the player.
    /// </summary>
    private bool StopsFightingPlayer()
    {
        if (attackTarget != null || hp <= 0 || attitude == EAttitude.Hostile || goal == EGoal.AttackTarget5)
        {
            return false;
        }

        SetState(EState.Idle);
        return true;
    }

    /// <summary>
    /// The leash of the chase. The original drops it more than 2 tiles from the player when the creature
    /// is farther from home than twice its territory, 4 to 16 tiles by type, for a creature that was
    /// wandering on its leash when it started (goals 4 and 8) and was not provoked from range (UW.EXE
    /// 0x19541). The limit here is the original's plus 10 tiles, held to 20, the remake's old reach of
    /// every chase: the user's choice, 10 October 2026, since the original's alone made creatures give
    /// up much sooner than players are used to.
    /// </summary>
    private bool LeashBreaks()
    {
        if ((goal != EGoal.Wander4 && goal != EGoal.Wander8) || provokedFromRange)
        {
            return false;
        }

        Vector3 toPlayer = PlayerObject.Player.transform.position - transform.position;
        toPlayer.y = 0.0f;
        if (toPlayer.magnitude <= 2.0f * Tile.xzScale)
        {
            return false;
        }

        Vector2Int ownTile = TileOf(transform.position);
        int dx = ownTile.x - xhome;
        int dy = ownTile.y - yhome;
        int limit = Mathf.Min(2 * stats.Territory + 10, 20);
        return dx * dx + dy * dy > limit * limit;
    }

    /// <summary>
    /// Whether a hostile creature is out of its home zone at rest: a chase lost or a look that found
    /// nobody left it there. The original walks a creature on a wander leash home at once from beyond its
    /// territory (UW.EXE 0x1928f). Here, the user's choice of 11 October 2026, it stays where it is while
    /// it still hears the player, and once it has heard nothing of him for strayForgetSeconds it runs
    /// home (RunHome()). The Slasher of Veils keeps to no zone.
    /// </summary>
    private bool OutOfHomeZoneAfterPlayer()
    {
        return attitude == EAttitude.Hostile && !playerAlly && !awareOfPlayer && !confused
               && goal != EGoal.AwaitConversation && type != EObjectType.SlasherOfVeils && OutsideHomeZone();
    }

    /// <summary>Whether the player is within this many tiles on the ground.</summary>
    private bool PlayerWithinTiles(float tiles)
    {
        Vector3 toPlayer = PlayerObject.Player.transform.position - transform.position;
        toPlayer.y = 0.0f;
        return toPlayer.magnitude < tiles * Tile.xzScale;
    }

    /// <summary>How far the creature is from the centre of its home tile, on the ground, in metres.</summary>
    private float HomeDistance()
    {
        Vector3 toHome = LevelLoader.GetTile(xhome, yhome)?.GetCenter() - transform.position ?? Vector3.zero;
        toHome.y = 0.0f;
        return toHome.magnitude;
    }

    /// <summary>Whether the creature stands at the edge of <see cref="range"/>, the farthest from home GetTilePath() goes.</summary>
    private bool AtRangeEdge()
    {
        Vector2Int ownTile = TileOf(transform.position);
        int dx = ownTile.x - xhome;
        int dy = ownTile.y - yhome;
        return dx * dx + dy * dy >= (pathRange - 1) * (pathRange - 1);
    }

    /// <summary>
    /// The chase has ended at the edge of the creature's reach - its leash (UW.EXE 0x19541, which sends
    /// it home with 0x1928f) or the range its paths keep to: it forgets the player, turns and runs home,
    /// and takes no notice of him, nor of his blows, until it is halfway there; then it walks the rest
    /// and perceives him as any creature does. Only when it cannot shoot him from where it stands.
    /// Running and deaf on the way are ours, the user's choice of 10 October 2026: walking, or milling at
    /// the edge, it was an easy mark for missiles, and it turned on every one; the walk from halfway is
    /// the user's of 11 October.
    /// </summary>
    private void RunHome()
    {
        // Resumed after an interruption, the run keeps the halfway mark it had.
        if (!returningHome)
        {
            runHomeHalfway = 0.5f * HomeDistance();
        }

        ForgetPlayer();
        returningHome = false;
        Tile home = LevelLoader.GetTile(xhome, yhome);
        if (home != null && TileOf(transform.position) != new Vector2Int(xhome, yhome))
        {
            GetPath(out List<Vector3> toHome, transform.position, AdjustWanderPoint(home), mayCrossLava: false);
            if (toHome.Count > 0)
            {
                path = toHome;
                returningHome = true;
                SetState(EState.TurnToWander);
                return;
            }
        }

        SetState(EState.Idle);
    }

    /// <summary>
    /// Whether a path that does not reach the player ends within a melee reach of him. The original's
    /// failed search mills about (UW.EXE 0x18441); one that can strike from the end of its way comes
    /// and strikes instead, ours, the user's choice of 11 October 2026: lurkers milled about in the
    /// water while the player stood on the shore beside them. Measured on the ground alone, a player on
    /// a high ledge above the end of the way drew the creature to its foot, where it stood and never
    /// landed a blow (mod 2140, 7 December 2026): see CouldStrikePlayerFrom().
    /// </summary>
    private bool PathEndsWithinReach()
    {
        return CouldStrikePlayerFrom(path[^1]);
    }

    /// <summary>
    /// Whether this creature, standing at <paramref name="at"/>, could strike the player: within the
    /// reach the Approach state strikes from, on the floor (IsWithinMelee()), and with one of its swings
    /// meeting his body in height, as TryDamageTarget() asks of a blow (SwingCouldMeetTarget()). A walker stands
    /// on the floor there, which a creature still falling from a ledge has not reached; a swimmer keeps
    /// its height above the floor. A player in the air, jumping, falling or flying, is taken as within
    /// reach, so a jump does not turn a fight into a search for cover. Ours (mod 2140, 7 December 2026).
    /// </summary>
    private bool CouldStrikePlayerFrom(Vector3 at)
    {
        if (IsAirborne() || !PlayerObject.Player.wasGrounded)
        {
            return true;
        }

        Tile there = LevelLoader.GetTile(Tile.GetTileX(at.x), Tile.GetTileY(at.z));
        Tile here = LevelLoader.GetTile(GetTileX(), GetTileY());
        if (there == null || here == null)
        {
            return true;
        }

        float ownFeet = GetFeetY();
        Vector3 p = transform.position;
        float aboveFloor = movementType == EMovementType.Swimming ? ownFeet - here.GetStandingFloorY(p.x, p.z) : 0.0f;
        float feet = there.GetStandingFloorY(at.x, at.z) + aboveFloor;
        Vector3 toTarget = GetTargetFootPos() - at;
        toTarget.y = 0.0f;
        return toTarget.magnitude < meleeAttackRange && SwingCouldMeetTarget(feet);
    }

    /// <summary>The height of this creature's feet (GetBody()).</summary>
    private float GetFeetY()
    {
        GetBody(out float feet, out _);
        return feet;
    }

    /// <summary>
    /// The most floor steps between a walker's feet and its target's for a fight hand to hand. The
    /// original asks for fewer than four whole steps (UW.EXE 0x19541 (crit_offense, AI.C):
    /// abs(myzpos - tzpos) &lt; 4); heights here are not whole steps, so the line is drawn between its
    /// three and its four. Without it a tall creature's highest swing meets a player four steps up.
    /// </summary>
    private const float MeleeHeightSteps = 3.5f;

    /// <summary>
    /// Whether any of this creature's three swings (GetSwingBase()), its feet at
    /// <paramref name="feet"/>, would meet in height the body of the one it attacks, as
    /// TryDamageTarget() asks of a blow (Utils.SwingReaches()), the two being within the original's
    /// height for a fight (MeleeHeightSteps). A flyer comes to its target, so for it always, and
    /// against one; and a player in the air within that height is taken as met, so that a jump does
    /// not end a fight, while one who flies high over a slinger is still shot at.
    /// </summary>
    private bool SwingCouldMeetTarget(float feet)
    {
        bool creature = attackTarget != null && attackTarget.hp > 0;
        if (IsAirborne() || (creature && attackTarget.IsAirborne()))
        {
            return true;
        }

        GetBody(out float ownFeet, out float ownTop);
        float targetFeet;
        float targetTop;
        if (creature)
        {
            attackTarget.GetBody(out targetFeet, out targetTop);
        }
        else
        {
            PlayerObject.Player.GetBody(out targetFeet, out targetTop);
        }
        if (Mathf.Abs(targetFeet - feet) >= MeleeHeightSteps * Tile.yScale)
        {
            return false;
        }
        if (!creature && !PlayerObject.Player.wasGrounded)
        {
            return true;
        }
        for (int band = 0; band < 3; ++band)
        {
            if (Utils.SwingReaches(feet + (ownTop - ownFeet) * band / 3.0f, targetFeet, targetTop))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a path that does not reach the player stops at the edge of <see cref="range"/>: then it is
    /// the range, and not a wall, that keeps the creature from him.
    /// </summary>
    private bool PathEndsAtRangeEdge()
    {
        if (path == null || path.Count == 0)
        {
            return false;
        }

        Vector2Int end = TileOf(path[^1]);
        int dx = end.x - xhome;
        int dy = end.y - yhome;
        return dx * dx + dy * dy >= (pathRange - 1) * (pathRange - 1);
    }

    /// <summary>
    /// What a hostile creature does between the retries of a chase that cannot reach the player
    /// (<see cref="chaseBlocked"/>), when it cannot shoot him either. The original's mills about where it
    /// is (UW.EXE 0x18441, crit_head_for_loc, PATHFIND.C), a target for his missiles while he stands where
    /// it cannot come. Here, ours, the user's request of 4 October 2026 and his rules of 7 December 2026:
    /// in his sight it runs to the nearest tile he cannot see (FindCoverTile()) and waits there; with no
    /// cover, struck since the last retry, it runs from place to place (FindDodgeTile()) until the retry;
    /// otherwise it mills about, as there. The retry itself is the original's, in Update().
    /// </summary>
    private void MoveWhileBlocked()
    {
        if (!perceptionTick)
        {
            return;
        }

        if (!PlayerSeesCreature())
        {
            // Out of his sight: in cover it waits; elsewhere it mills about.
            if (!inCover)
            {
                Mill();
            }
            return;
        }

        inCover = false;
        if (!noCoverFound)
        {
            Tile cover = FindCoverTile();
            if (cover != null && RunFor(cover, ECoverRun.Hide))
            {
                return;
            }

            // None: not looked for again until the retry or a blow.
            noCoverFound = true;
        }

        if (dodgeAfterBlow)
        {
            Tile dodge = FindDodgeTile();
            if (dodge != null && RunFor(dodge, ECoverRun.Dodge))
            {
                return;
            }
        }

        Mill();
    }

    /// <summary>
    /// A creature with a missile or a spell to throw that cannot reach the player, and has no shot from
    /// where it stands, walks to the nearest place within <see cref="PlaceSearchSteps"/> steps that gives
    /// it one (FindFiringTile()) and shoots from there, rather than take cover: the user's rule of 7
    /// December 2026, after a mage 12.6 m from him, just out of its 12, hid instead of stepping closer.
    /// The Approach state shoots on the way as soon as it can. False when there is no such place.
    /// </summary>
    private bool TakeFiringPosition()
    {
        if (!HasProjectileWeapon && !CastsFromRange)
        {
            return false;
        }

        Tile spot = FindFiringTile();
        if (spot == null)
        {
            return false;
        }

        GetPath(out List<Vector3> way, transform.position, AdjustWanderPoint(spot), mayCrossLava: false);
        if (way.Count == 0)
        {
            return false;
        }

        path = way;
        SetState(EState.TurnToApproach);
        return true;
    }

    /// <summary>
    /// The nearest tile within <see cref="PlaceSearchSteps"/> steps from which this creature would have
    /// its shot at the player as HasShotLine() asks it - within 12 m, here with a metre to spare for where
    /// on the tile it stops, and a clear line from its launch point - and, for a spell, not on a tile
    /// that forbids magic; null when there is none.
    /// </summary>
    private Tile FindFiringTile()
    {
        Tile here = LevelLoader.GetTile(GetTileX(), GetTileY());
        if (here == null)
        {
            return null;
        }

        Vector3 p = transform.position;
        Vector3 launchOffset = GetProjectileLaunchPosition(true) - p;
        // A walker stands on the floor; a flyer or a swimmer keeps its height above it.
        bool onGround = movementType is EMovementType.Walking or EMovementType.Creeping or EMovementType.Crawling;
        float aboveFloor = onGround ? p.y - GetFeetY() : p.y - here.GetStandingFloorY(p.x, p.z);
        Vector3 target = GetTargetPos();
        int mask = LayerMasks.EnvironmentAndCeiling;
        foreach (Tile tile in TilesWithinSteps(1, PlaceSearchSteps))
        {
            if (CastsSpellMissile && tile.NoMagic)
            {
                continue;
            }

            Vector3 standing = tile.GetCenter();
            standing.y = tile.GetStandingFloorY(standing.x, standing.z) + aboveFloor;
            if ((target - standing).magnitude >= 11.0f)
            {
                continue;
            }

            Vector3 launch = standing + launchOffset;
            Vector3 toTarget = target - launch;
            if (!Physics.Raycast(launch, toTarget, toTarget.magnitude, mask))
            {
                return tile;
            }
        }

        return null;
    }

    /// <summary>The original's answer to a failed search: a short walk where the creature is (UW.EXE 0x18441).</summary>
    private void Mill()
    {
        GetPath(out path, transform.position, AdjustWanderPoint(FindWanderPoint()), mayCrossLava: false);
        if (path.Count > 0)
        {
            SetState(EState.TurnToWander);
        }
    }

    /// <summary>Starts a run to <paramref name="tile"/>, for cover or as a dodge; false when there is no way.</summary>
    private bool RunFor(Tile tile, ECoverRun kind)
    {
        GetPath(out List<Vector3> way, transform.position, AdjustWanderPoint(tile), mayCrossLava: false);
        if (way.Count == 0)
        {
            return false;
        }

        path = way;
        coverRun = kind;
        SetState(EState.TurnToWander);
        return true;
    }

    /// <summary>The top of the creature, where SeesPlayerFromEyes() looks from.</summary>
    private Vector3 EyePosition()
    {
        return transform.TransformPoint(cachedCharacterController.center)
               + 0.4f * cachedCharacterController.height * Vector3.up;
    }

    /// <summary>
    /// Whether the player could see the creature now, whichever way he faces: the line of
    /// SeesPlayerFromEyes() the other way, to its top and to either side of it.
    /// </summary>
    private bool PlayerSeesCreature()
    {
        return PlayerSeesTop(EyePosition());
    }

    /// <summary>
    /// Whether the player's eye has a clear line to <paramref name="top"/> or to a point a body's radius
    /// to either side of it, across the line: the level's geometry stops it, closed doors included, as
    /// SeesPlayerFromEyes()'s does.
    /// </summary>
    private bool PlayerSeesTop(Vector3 top)
    {
        Vector3 playerEye = PlayerObject.Player.mainCamera!.transform.position;
        Vector3 across = Vector3.Cross(top - playerEye, Vector3.up);
        across.y = 0.0f;
        across = across.sqrMagnitude > 0.0001f ? cachedCharacterController.radius * across.normalized : Vector3.zero;
        int mask = LayerMasks.EnvironmentAndCeiling;
        return !Physics.Linecast(playerEye, top, mask)
               || !Physics.Linecast(playerEye, top + across, mask)
               || !Physics.Linecast(playerEye, top - across, mask);
    }

    /// <summary>
    /// The tiles the creature can walk to in <paramref name="minSteps"/> to <paramref name="maxSteps"/>
    /// steps, by the rules of its paths (GetValidNeighbours(): within its range of home, no door it cannot
    /// open, no lava), nearest first.
    /// </summary>
    private List<Tile> TilesWithinSteps(int minSteps, int maxSteps)
    {
        var found = new List<Tile>();
        Tile start = LevelLoader.GetTile(GetTileX(), GetTileY());
        Tile home = LevelLoader.GetTile(xhome, yhome);
        if (start == null || home == null)
        {
            return found;
        }

        lavaCrossable = false;
        var steps = new Dictionary<Tile, int> { { start, 0 } };
        var queue = new Queue<Tile>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Tile t = queue.Dequeue();
            int d = steps[t];
            if (d >= minSteps && !IsLavaToAvoid(t))
            {
                found.Add(t);
            }

            if (d == maxSteps)
            {
                continue;
            }

            foreach (Tile n in GetValidNeighbours(t, home, pathRange, null))
            {
                if (!steps.ContainsKey(n))
                {
                    steps[n] = d + 1;
                    queue.Enqueue(n);
                }
            }
        }

        return found;
    }

    /// <summary>Whether a tile takes the creature no nearer the player than half a tile less than now.</summary>
    private bool KeepsDistanceFromPlayer(Tile t)
    {
        Vector3 player = PlayerObject.Player.transform.position;
        Vector3 now = transform.position - player;
        Vector3 there = t.GetCenter() - player;
        now.y = 0.0f;
        there.y = 0.0f;
        return there.magnitude >= now.magnitude - 0.5f * Tile.xzScale;
    }

    /// <summary>
    /// The nearest tile, within <see cref="PlaceSearchSteps"/> steps, where the player could not see the
    /// creature from where he stands now (PlayerSeesTop() at its own height above the floor), and that
    /// takes it no nearer him; null when there is none. Ours: see MoveWhileBlocked().
    /// </summary>
    private Tile FindCoverTile()
    {
        // Its eye as high above the floor there as here: a walker's above its feet, so one still falling
        // is measured as it will stand.
        Vector3 eye = EyePosition();
        Tile own = LevelLoader.GetTile(GetTileX(), GetTileY());
        bool onGround = movementType is EMovementType.Walking or EMovementType.Creeping or EMovementType.Crawling;
        float eyeAbove = onGround || own == null ? eye.y - GetFeetY() : eye.y - own.GetFloorY(eye.x, eye.z);
        eyeAbove = Mathf.Max(eyeAbove, 0.3f);
        foreach (Tile tile in TilesWithinSteps(1, PlaceSearchSteps))
        {
            if (!KeepsDistanceFromPlayer(tile))
            {
                continue;
            }

            Vector3 top = tile.GetCenter();
            top.y = tile.GetFloorY(top.x, top.z) + eyeAbove;
            if (!PlayerSeesTop(top))
            {
                return tile;
            }
        }

        return null;
    }

    /// <summary>
    /// A tile <see cref="DodgeMinSteps"/> to <see cref="DodgeMaxSteps"/> steps off, no nearer the player,
    /// picked at random among those that do not go the way of the last dodge, so the creature zigzags;
    /// null when there is none. Ours: see MoveWhileBlocked().
    /// </summary>
    private Tile FindDodgeTile()
    {
        var anyWay = new List<Tile>();
        var newWay = new List<Tile>();
        foreach (Tile tile in TilesWithinSteps(DodgeMinSteps, DodgeMaxSteps))
        {
            if (!KeepsDistanceFromPlayer(tile))
            {
                continue;
            }

            anyWay.Add(tile);
            Vector3 heading = tile.GetCenter() - transform.position;
            heading.y = 0.0f;
            if (lastDodgeHeading == Vector3.zero || Vector3.Angle(heading, lastDodgeHeading) > 60.0f)
            {
                newWay.Add(tile);
            }
        }

        List<Tile> pick = newWay.Count > 0 ? newWay : anyWay;
        if (pick.Count == 0)
        {
            return null;
        }

        Tile chosen = pick[Random.Range(0, pick.Count)];
        lastDodgeHeading = chosen.GetCenter() - transform.position;
        lastDodgeHeading.y = 0.0f;
        return chosen;
    }

    /// <summary>
    /// Whether a creature waiting to talk starts the conversation at this tick (UW.EXE 0x1a5e7): unless
    /// it has lost the player, it faces him within 2.5 tiles, and talks within 1.5. The original also
    /// wants the player to face it; the user dropped that, 10 October 2026.
    /// </summary>
    private bool WaitingTalkerStarts()
    {
        Vector3 toPlayer = PlayerObject.Player.transform.position - transform.position;
        toPlayer.y = 0.0f;
        float tiles = toPlayer.magnitude / Tile.xzScale;
        if (tiles >= 2.5f)
        {
            facingTalker = false;
            return false;
        }

        if (!perceptionTick)
        {
            return false;
        }

        facingTalker = PerceivePlayer() != Perception.EResult.Lost;
        return facingTalker && tiles < 1.5f;
    }

    private bool CheckIdleToCombat()
    {
        if (confused)
        {
            return false;
        }

        if (playerAlly && attackTarget == null)
        {
            return false;
        }

        if (attackTarget == null)
        {
            if (theftDetectedTimer > 0.0f)
            {
                awareOfPlayer = true;
                return true;
            }
            return IdleNoticesPlayer();
        }

        return true;
    }

    /// <summary>
    /// How far the target is in space, from this creature's feet to the target's chest. Not the
    /// measure of a fight hand to hand, which is IsWithinMelee()'s.
    /// </summary>
    private float GetDistanceToTarget()
    {
        return (GetTargetPos() - transform.position).magnitude;
    }

    /// <summary>
    /// Whether the target is within <paramref name="range"/> for a fight hand to hand, as the original
    /// measures it: the distance on the floor, and for a walker fewer than four floor steps between
    /// the two, for a flyer any height (UW.EXE 0x19541 (crit_offense, AI.C)). Here the height also
    /// asks that one of the creature's swings can meet the target's body (SwingCouldMeetTarget()), as
    /// the blow itself does: ours, since mod 2140, so that a creature does not stand swinging over the
    /// head of a player three steps under it. Until 28 December 2026
    /// the distance ran in space, from the feet to the target's chest: the 4 m of meleeAttackRange were
    /// 3.8 m on level floor and under 2 m with the player three floor steps up, where the original's
    /// fighter and goblin come to the foot of the ledge and land one blow in three; here they ran for
    /// cover (fix 798). And a flyer above or below its target hung out of reach (fix 26).
    /// </summary>
    private bool IsWithinMelee(float range)
    {
        return FloorDistanceToTarget() < range && SwingCouldMeetTarget(GetFeetY());
    }

    private bool IsGolemWithShieldOfValor()
    {
        // golem on level 6
        if (whoami == EWhoAmI.Golem)
        {
            foreach (UUObject obj in loot)
            {
                if (obj.type == EObjectType.ShinyShield)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private bool IsViewToTargetClear()
    {
        Vector3 targetPos = GetTargetPos();
        Vector3 center = transform.position + cachedCharacterController.center;
        Vector3 direction = targetPos - center;
        float distance = direction.magnitude;
        return !Physics.SphereCast(center, 0.3f, direction / distance, out _, distance, LayerMasks.EnvironmentAndCeiling);
    }

    /// <summary>
    /// Whether a blow can pass from this creature to the one it attacks: the view from middle to middle
    /// (IsViewToTargetClear()), or a way over an edge between them (CanBlowPassOverEdge()). The
    /// original asks no line of a melee blow, only that the two be near on the floor and overlap in
    /// height (UW.EXE 0x24876, resolve_attack, COMBAT.C); the view was asked here to keep a creature
    /// from striking through a wall or a closed door, which close both lines. The lip of a bank closes
    /// only the lower: a creature on the bank and a player in the lava two steps under it could not
    /// strike, where their bodies overlap in height and the original's would. The user saw it come up
    /// to the bank and then run for cover (28 December 2026).
    /// </summary>
    private bool IsBlowLineClear()
    {
        return IsViewToTargetClear() || CanBlowPassOverEdge();
    }

    /// <summary>
    /// Whether a blow can pass over the edge of a bank or a ledge between this creature and the one it attacks:
    /// straight from the top of the one to the top of the other, or up from the lower top to the height of the
    /// higher and level across. The straight line alone met the edge of a ledge three floor steps up whenever the
    /// player stood some way back from it, 1.5 m for a goblin, nearer for a smaller creature, which swung to no
    /// effect, ran off and came back (fix 803). In the original the edge never stops a blow: UW.EXE 0x24876
    /// (resolve_attack, COMBAT.C) asks about the walls only when the blow meets no one. A wall, a closed door or a
    /// bridge overhead still shuts both ways. How high a blow reaches is not asked here (IsWithinMelee()).
    /// </summary>
    private bool CanBlowPassOverEdge()
    {
        GetBody(out _, out float top);
        Vector3 from = new(transform.position.x, top - 0.05f, transform.position.z);
        Vector3 to;
        if (attackTarget != null && attackTarget.hp > 0)
        {
            attackTarget.GetBody(out _, out float targetTop);
            to = new Vector3(attackTarget.transform.position.x, targetTop - 0.05f, attackTarget.transform.position.z);
        }
        else
        {
            // the eye, which is always in the open: the original's 23 units of body end above the capsule
            to = PlayerObject.Player.mainCamera!.transform.position;
        }
        if (IsLineClear(from, to))
        {
            return true;
        }

        Vector3 lower = from.y < to.y ? from : to;
        Vector3 higher = from.y < to.y ? to : from;
        Vector3 over = new(lower.x, higher.y, lower.z);
        return IsLineClear(lower, over) && IsLineClear(over, higher);
    }

    /// <summary>Whether nothing of the level crosses the line between two points.</summary>
    private static bool IsLineClear(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        return distance < 0.01f || !Physics.Raycast(from, direction / distance, distance, LayerMasks.EnvironmentAndCeiling);
    }

    /// <summary>
    /// Checks if the critter should be hidden because the player is on the opposite side of a closed door.
    /// </summary>
    /// <returns>True if the critter should be hidden due to door occlusion, false otherwise</returns>
    private bool IsOccludedByDoor()
    {
        Door door = cachedCurrentTile.door;
        if (door == null)
        {
            Vector3 off = PlayerObject.Player.mainCamera.transform.position - transform.position;
            int dx = 0;
            int dy = 0;
            if (Mathf.Abs(off.x) > Mathf.Abs(off.z))
            {
                dx = (int)Mathf.Sign(off.x);
            }
            else
            {
                dy = (int)Mathf.Sign(off.z);
            }
            // check the tile next to the critter in the direction of the player
            door = LevelLoader.GetTile(cachedCurrentTile.x + dx, cachedCurrentTile.y + dy).door;
            if (door == null)
            {
                return false;
            }
        }

        // Don't occlude portcullises - they have gaps you can see through
        if (door.type is EObjectType.Portcullis or EObjectType.OpenPortcullis)
        {
            return false;
        }

        // Check if door is sufficiently closed (handle opening/closing states)
        if (door.OpenAmount > 0.01f) // Door must be mostly closed to occlude
        {
            return false;
        }

        // Convert positions to door-local space (ignoring scale)
        float critterLocalZ = Utils.InverseTransformPointNoScale(door.cachedDoorCollider.transform, transform.position).z;
        float playerLocalZ = Utils.InverseTransformPointNoScale(door.cachedDoorCollider.transform, PlayerObject.Player.mainCamera.transform.position).z;

        // Check if on opposite sides (opposite signs of z component)
        if (critterLocalZ * playerLocalZ > 0.0f)
        {
            return false; // show critter - player on same side
        }

        // occluded
        return true;
    }

    /// <summary>
    /// Checks if critter is trapped behind an open door and closes it if so.
    /// </summary>
    private void TryCloseDoorIfTrapped()
    {
        if (cachedCurrentTile == null || cachedCurrentTile.door == null)
        {
            return;
        }

        Door door = cachedCurrentTile.door;

        // Only check if door is fully open
        if (!door.isOpen || door.OpenAmount <= 0.99f || door.type is EObjectType.Portcullis)
        {
            return;
        }

        // Check if critter is close to the door
        Vector3 doorPos = door.cachedDoorCollider.transform.position;
        Vector3 critterPos = transform.position;
        Vector3 doorToCritter = critterPos - doorPos;
        doorToCritter.y = 0.0f; // Check distance in XZ plane only
        float distanceToDoor = doorToCritter.magnitude;

        if (distanceToDoor > 1.0f) // Not close enough
        {
            return;
        }

        // Check that critter is on the opening side (the side the door opens toward)
        float openDirection = door.OpenDirection;
        Vector3 critterLocalPos = Utils.InverseTransformPointNoScale(door.cachedDoorCollider.transform, critterPos);

        // Critter must be on the opening side (critterLocalPos.z * openDirection < 0)
        if (critterLocalPos.z * openDirection > 0.0f)
        {
            return; // Critter is not on the opening side
        }

        // Check that there's a wall next to the door on the opening side
        // Raycast from center of door collider outward along door local z (opening direction)
        Vector3 doorColliderCenter = door.cachedDoorCollider.transform.TransformPoint(door.cachedDoorCollider.center);
        Vector3 doorLocalZ = door.cachedDoorCollider.transform.forward; // Forward is +z in local space
        Vector3 raycastDirection = openDirection < 0.0f ? doorLocalZ : -doorLocalZ;
        Vector3 raycastOrigin = doorColliderCenter + 0.5f * Vector3.up; // Raise origin to avoid grazing floor

        int envLayerMask = LayerMasks.EnvironmentAndCeiling;
        float checkDistance = 2.0f; // Check within 2m for wall

        if (Physics.Raycast(raycastOrigin, raycastDirection, out RaycastHit hit, checkDistance, envLayerMask))
        {
            // Wall detected next to door on opening side - critter is trapped
            door.Close();
        }
    }

    public override void Update()
    {
        if (DebugThis)
        {
            DebugThis = false;
        }

        base.Update();
        if (summonerIndex != 0 && hp > 0 && state is not (EState.Die or EState.Dead) && SummonerGone())
        {
            VanishWithSummoner();
            return;
        }
        CountTravelSinceShot();
        ForgetIfPlayerLongGone();
        if (awareOfPlayer)
        {
            lastPerceivedTime = WorldTime.Now;
        }

        // Update cached current tile
        cachedCurrentTile = LevelLoader.GetTile(transform.position);
        KeepFlyerUnderLimit();

        // Check PVS visibility and update renderer visibility
        bool inPvs = LevelLoader.GetLevel().pvs.IsVisible(cachedCurrentTile) && !IsOccludedByDoor();
        // Roaming Sight's eye looks down on the level through the rock, where the table of what a tile sees has no entry:
        // every creature is drawn while it flies (fix 585)
        if (inPvs || (Magic.sMagic != null && Magic.sMagic.RoamingSightRunning))
        {
            cachedVisibilityGroup.Show();
        }
        else
        {
            cachedVisibilityGroup.Hide();
        }

        Vector3 off = transform.position - PlayerObject.Player.mainCamera!.transform.position;
        float distanceToPlayer = off.sqrMagnitude;

        // Above the early return below on purpose: being far away is the case this is about.
        UpdateEyeGlow(distanceToPlayer);

        // A body only lies there, and it may go only when the player is far, beyond the wake-up
        // range too, so it is looked after above that return.
        if (state == EState.Dead)
        {
            UpdateCorpse(distanceToPlayer, inPvs);
            return;
        }

        // and one that goes at once, after a load, wherever it is
        if (state == EState.Cleanup)
        {
            CleanUpBody();
            return;
        }

        if (distanceToPlayer > kWakeUpRange * kWakeUpRange && LevelLoader.sLevelLoader.loadedLevel != 9)
        {
            return;
        }

        distanceToPlayer = Mathf.Sqrt(distanceToPlayer);

        StepWithoutFootstepEvents();

        if (investigatingPlayer && state is not (EState.TurnToWander or EState.Wander))
        {
            investigatingPlayer = false;
        }

        // Still on its way: keep the warning music alive. These four
        // states are a creature that has the player and is closing on him without having swung
        // yet, which is exactly what that music is for; the moment it swings, InCombat takes
        // over. Refreshed every frame rather than started, so the warning ends a breath after
        // the last one gives up or is outrun, instead of running on a timer of its own.
        // Below the sqrt on purpose: above it the distance is still squared, and the same
        // threshold written twice in two units is a bug waiting for someone in a hurry.
        // Only a creature that knows he is there: one that just heard him near and turns or walks
        // to look has not noticed him yet (the user's choice of 3 December 2026).
        if (attitude == EAttitude.Hostile
            && attackTarget == null
            && awareOfPlayer
            && state is EState.TurnToApproach or EState.Approach
                or EState.CombatIdle or EState.ProjectileIdle)
        {
            // Creatures notice the player from farther than alertRange, by ear or by eye, so one that
            // noticed him out there, or behind a wall, starts the warning when it comes within it and
            // can see him, once; and any that knows of him and is coming keeps it going wherever it
            // is, and brings it back when a fight ends (Music.LeaveFight()).
            if (!hasStartedAlertMusicForCurrentDetection && distanceToPlayer <= alertRange && SeesPlayerFromEyes())
            {
                Music.Alert();
                hasStartedAlertMusicForCurrentDetection = true;
            }
            else
            {
                Music.AlertHeartbeat();
            }
        }

        // A creature sent to attack the player turns hostile on its own next tick, whatever its
        // attitude: UW.EXE 0x19541 (crit_offense, AI.C) sets it on every tick of goal 5 with the
        // player as target. A conversation's fight leaves it upset; without this it fought on
        // upset, and could still be talked to before it noticed the player.
        if (goal == EGoal.AttackTarget5 && gtarg == 1 && attitude != EAttitude.Hostile && hp > 0)
        {
            attitude = EAttitude.Hostile;
        }

        if (IsGolemWithShieldOfValor() && hp < 5)
        {
            attitude = EAttitude.Mellow;
            hp = Mathf.Max(1, hp);

            // find incoming missiles and destroy them
            int layerMask = 1 << LayerMask.NameToLayer("Ignore Raycast"); // projectiles are marked this

            int numOverlaps = Physics.OverlapSphereNonAlloc(transform.position, 12.0f, sphereOverlapCache, layerMask);
            for (int i = 0; i < numOverlaps; ++i)
            {
                Collider col = sphereOverlapCache[i];
                Projectile p = col.transform.root.GetComponent<Projectile>();
                if (p != null)
                {
                    Utils.DestroyItem(p);
                }
            }

            Magic.sMagic.StopDamageWaves();

            // restart the conversation after the fight
            TryStartConversation();
        }

        if (whoami is EWhoAmI.Rodrick or EWhoAmI.Tyball && talkedTo == 0)
        {
            if (distanceToPlayer < 6.0f && Vector3.Dot(off / distanceToPlayer, PlayerObject.Player.mainCamera.transform.forward) > Mathf.Cos(Mathf.PI / 4))
            {
                if (distanceToPlayer < 0.5f
                    || !Physics.Raycast(PlayerObject.Player.mainCamera.transform.position, off / distanceToPlayer, distanceToPlayer - 0.5f, LayerMasks.EnvironmentAndCeiling))
                {
                    // start conversation
                    TryStartConversation();
                }
            }
        }

        if (state != EState.Die && state != EState.Dead && state != EState.Cleanup)
        {
            UpdateLavaBurn();
            if (StandsOnlyInWater())
            {
                Drown();
                return;
            }
            if (hp <= 0 && !isTwilightZone && !IsGolemWithShieldOfValor())
            {
                SetState(EState.Die);
            }

            ResolveSavedTarget();
            // A target dead, gone, or no longer across the ally divide, an alliance having faded: with
            // no blow that can land between them (SidesFight()), the fight ends.
            if (attackTarget != null && (attackTarget.hp <= 0 || !attackTarget.isActiveAndEnabled || !SidesFight(attackTarget)))
            {
                attackTarget = null;
            }

            if (curseTime > 0.0f)
            {
                curseTime -= WorldTime.DeltaTime;
                if (curseTime <= 0.0f)
                {
                    curseTime = 0.0f;
                    curseMultiplier = 1.0f;
                }
            }

            if (damagedTimer > 0.0f)
            {
                damagedTimer -= WorldTime.DeltaTime;
            }

            if (theftDetectedTimer > 0.0f)
            {
                theftDetectedTimer -= WorldTime.DeltaTime;
            }

            AdvancePerceptionClock();
            RollDefensiveCastInMelee();
            HearPackAlarm();

            // A creature milling about after a failed search tries again one tick in eight, whatever
            // it is doing then (UW.EXE 0x18441): asked only while idle, the wander between almost
            // never left it the chance. A run to cover goes on to its end and the creature tries from
            // there; a dodge ends here, as the user asked on 7 December 2026.
            if (chaseBlocked && perceptionTick && Random.Range(0, 8) == 0)
            {
                chaseBlocked = false;
                noCoverFound = false;
                dodgeAfterBlow = false;
                if (state is (EState.Wander or EState.TurnToWander) && coverRun != ECoverRun.Hide)
                {
                    SetState(EState.Idle);
                }
            }
            else if (chaseBlocked && ChaseGivesUp())
            {
                // And it may lose the player meanwhile, as any chase does: the original's failed search
                // still asks on every attack tick (UW.EXE 0x19b0d, crit_offense_find_target, AI.C).
                // Asked only in the fight's states, the blocked creature never forgot him (fix 593).
                chaseBlocked = false;
                EndCover();
            }

            // Halfway home it walks the rest, and perceives the player again.
            if (returningHome && HomeDistance() <= runHomeHalfway)
            {
                returningHome = false;
                if (state == EState.Wander && !confused)
                {
                    ChangeAnimation(GaitClip(WalkSpeed));
                }
            }

            // Running home, it turns on a player who comes within two tiles and can be reached: the
            // user's choice of 11 October 2026, so the run is a way out of a fight at range, not a free
            // pass to close in on it. An afraid one runs from him instead (FleesOnNotice()); a cornered
            // one turns on him.
            if (returningHome && perceptionTick && PlayerWithinTiles(2.0f) && afraid && !cornered
                && attitude == EAttitude.Hostile && attackTarget == null)
            {
                returningHome = false;
                awareOfPlayer = true;
                RunAway();
            }
            else if (returningHome && perceptionTick && PlayerWithinTiles(2.0f)
                && GetPath(out List<Vector3> toPlayer, transform.position, GetTargetFootPos(), mayCrossLava: false))
            {
                returningHome = false;
                awareOfPlayer = true;
                path = toPlayer;
                SetState(EState.TurnToApproach);
            }

            // A flight, and a cornered creature that the player has stepped back from: it runs once he
            // is more than two tiles off, unless it can shoot him (UW.EXE 0x19f76).
            if (perceptionTick && !paralyzed)
            {
                if (state is EState.TurnToFlee or EState.Flee)
                {
                    UpdateFlight();
                }
                else if (cornered && attitude == EAttitude.Hostile && attackTarget == null
                         && state is EState.TurnToApproach or EState.Approach or EState.CombatIdle
                         && !PlayerWithinTiles(2.0f) && !CanDoProjectileAttack(0.0f))
                {
                    RunAway();
                }
            }
        }

        // a paralysed creature that dies falls at once, as a frozen one does (fix 498)
        if (paralyzed && state is not (EState.Die or EState.Dead or EState.Cleanup))
        {
            if (cachedAnimator != null)
            {
                cachedAnimator.speed = 0.0f;
            }
        }
        else if (Magic.sMagic.IsSpellActive(Magic.ESpell.FreezeTime) && state != EState.Die && state != EState.Dead)
        {
            // do nothing
            if (cachedAnimator != null)
            {
                cachedAnimator.speed = 0.0f;
            }
        }
        else
        {
            if (cachedAnimator != null)
            {
                // half under Time Warp (WorldTime)
                cachedAnimator.speed = WorldTime.CreatureScale;
            }
            switch (state)
            {
            case EState.Initialize:
                SpawnLoot();
                if (type == EObjectType.Imp && LevelLoader.sLevelLoader.loadedLevel == 7 && goal == EGoal.Stand7 && attitude == EAttitude.Mellow)
                {
                    SetState(EState.Crouch);
                }
                else
                {
                    SetState(EState.Idle);
                }
                break;
            case EState.Enable:
                if (type == EObjectType.Imp && LevelLoader.sLevelLoader.loadedLevel == 7 && goal == EGoal.Stand7 && attitude == EAttitude.Mellow)
                {
                    SetState(EState.Crouch);
                    if (cachedAnimator != null)
                    {
                        // force the animator change
                        cachedAnimator.CrossFadeInFixedTime("Crouched_Idle", 0.01f);
                    }
                }
                else
                {
                    SetState(EState.Idle);
                }
                break;
            case EState.Crouch:
                if (attitude == EAttitude.Hostile)
                {
                    SetState(EState.Idle);
                }
                break;
            case EState.Idle:
            case EState.Fidget:
                TryCloseDoorIfTrapped();
                // CheckIdleToCombat() is a perception roll on a tick, so it is asked once a frame and the
                // answer kept for the branch after: asked twice, a creature that failed to notice the
                // player rolled again, and noticed him up to twice as often (UW.EXE 0x19360).
                bool toCombat = false;
                bool setsOff = false;
                if (isTwilightZone)
                {
                    // just idle
                    AdvanceAnim(0.8f);
                }
                else if (confused)
                {
                    // Confused, whatever its goal, a guard's included: the original's Confusion gives goal 2
                    // (UW.EXE 0x34d13, sp_confusion, SPELLS.C; fix 497).
                    SetState(EState.Wander);
                }
                else if (goal == EGoal.AwaitConversation && WaitingTalkerStarts())
                {
                    // start a conversation
                    TryInteract(null, null, EAction.Use);
                }
                else if (returningHome)
                {
                    // Interrupted on the way home: on again.
                    RunHome();
                }
                else if ((attitude == EAttitude.Hostile || goal == EGoal.AttackTarget5 || attackTarget != null)
                         && (toCombat = CheckIdleToCombat()) && attackTarget == null && chaseBlocked)
                {
                    // No way to the player: out of his sight, or mill about, until the retry in Update().
                    MoveWhileBlocked();
                }
                else if (toCombat)
                {
                    // It has fled from the player: it runs again, or a cornered one holds its ground.
                    if ((afraid || cornered) && attitude == EAttitude.Hostile && attackTarget == null && FleesOnNotice())
                    {
                        break;
                    }

                    // Play alert sound if this is the first time detecting the player while hostile in this detection session
                    if (attackTarget == null && attitude == EAttitude.Hostile && !hasPlayedAlertForCurrentDetection)
                    {
                        PlayNoticeSound();

                        // And the warning music with it, if the thing that noticed is close
                        // enough to be a threat and can see him. Noticing the player is not the
                        // same as attacking him, so this is the track that says something is
                        // coming, not the one for when it has arrived. Hearing carries a long way
                        // and through walls and doors, though, and a warning for something the
                        // player cannot see, or that heard him from across the level, is one
                        // that never stops (alertRange).
                        if (distanceToPlayer <= alertRange && SeesPlayerFromEyes())
                        {
                            Music.Alert();
                            hasStartedAlertMusicForCurrentDetection = true;
                        }
                    }

                    bool reaches = GetPath(out path, transform.position, GetTargetFootPos(), mayCrossLava: WorldTime.Now >= lavaCrossingBarredUntil);
                    // A way to his tile is no way to him when he stands high above its end: a player at
                    // the edge of a ledge, his centre over the tile at its foot (mod 2140).
                    if (reaches && attackTarget == null && !CouldStrikePlayerFrom(path.Count > 0 ? path[^1] : transform.position))
                    {
                        reaches = false;
                    }
                    if (!reaches)
                    {
                        // No way closer after a missed shot: it shoots from where it can again.
                        advancingAfterMiss = false;
                    }
                    else
                    {
                        // A way at last: the cover and the dodge are over.
                        EndCover();
                    }
                    // GetTilePath() keeps every path within range tiles of home, so a leash on the path
                    // length would only reject reachable targets. A path that does not reach the player
                    // is the original's failed search: the creature gives up and mills about (UW.EXE
                    // 0x18441, 0x19b0d), unless it can shoot him from where it is.
                    if (!reaches && attackTarget == null && !CanDoProjectileAttack(0.0f))
                    {
                        if (AtRangeEdge())
                        {
                            // As far from home as any path of this creature may go, and the player still
                            // out of reach and out of a shot: the remake's own leash, and the chase ends.
                            RunHome();
                        }
                        else if (PathEndsAtRangeEdge() && path.Count > 1)
                        {
                            // The range, not a wall, stands between them: it comes as far as it may.
                            SetState(EState.TurnToApproach);
                        }
                        else if (path.Count > 0 && PathEndsWithinReach())
                        {
                            // It cannot stand where he stands, but can strike him from where its way
                            // ends: a lurker at the water's edge with the player on the shore.
                            SetState(EState.TurnToApproach);
                        }
                        else if (path.Count == 0 && IsWithinMelee(meleeAttackRange + meleeAttackHysteresis) && IsBlowLineClear())
                        {
                            SetState(EState.CombatIdle);
                        }
                        else if (!TakeFiringPosition())
                        {
                            chaseBlocked = true;
                        }
                    }
                    else if (!reaches && attackTarget != null && path.Count == 0 && !CanDoProjectileAttack(0.0f)
                             && !(IsWithinMelee(meleeAttackRange + meleeAttackHysteresis) && IsBlowLineClear()))
                    {
                        // No way to the creature it fights, and no shot: it gives up on it, rather
                        // than seek a path to it on every frame. Ours: the original drops a target only
                        // when it is dead (UW.EXE 0x1b8fa, set_up_target, AI.C), and a failed search
                        // mills about (UW.EXE 0x18441).
                        attackTarget = null;
                    }
                    else if (path.Count > 0)
                    {
                        SetState(EState.TurnToApproach);
                    }
                    else
                    {
                        SetState(EState.CombatIdle);
                    }
                }
                // Both run on every frame: the idle's clip, and the lazy tick that sets off a wander
                // (IdleSetsOff()), hence the | rather than ||.
                else if (AdvanceAnim(0.8f) | (setsOff = IdleSetsOff())) // removed check for upset (want to see fidgets)
                {
                    // A free wanderer has no home to go back to: where it rests out of its zone, after a
                    // chase or a look, becomes its home, and it wanders there.
                    if (goal == EGoal.Wander2 && OutsideHomeZone())
                    {
                        Vector2Int here = TileOf(transform.position);
                        xhome = here.x;
                        yhome = here.y;
                    }

                    if (OutOfHomeZoneAfterPlayer())
                    {
                        // Out of its zone: it waits while it still hears the player, then runs home.
                        if (WorldTime.Now - lastPerceivedTime >= strayForgetSeconds)
                        {
                            RunHome();
                        }
                    }
                    else if (HoldsPost())
                    {
                        if (returnToPost)
                        {
                            WalkBackToPost();
                        }
                    }
                    // A wander when the lazy tick sets off (IdleSetsOff()).
                    else if (setsOff)
                    {
                        // try a wander
                        Tile target = FindWanderPoint();
                        Vector3 targetCenter = AdjustWanderPoint(target);

                        // A wanderer keeps out of lava, as the original's stops at its edge.
                        GetPath(out path, transform.position, targetCenter, mayCrossLava: false);
                        if (path.Count > 0)
                        {
                            //path[path.Count - 1] += new Vector3( Random.Range( -1.0f, 1.0f ), 0.0f, Random.Range( -1.0f, 1.0f ) );
                            SetState(EState.TurnToWander);
                            idleWander = true;
                            wanderTick = 0.0f;
                            wanderFrame = 0;
                        }
                    }
                }
                else
                {
                    stateTime -= WorldTime.DeltaTime;
                    bool fidgetEnd = state == EState.Fidget && ((cachedAnimator == null && stateTime < 0.0f) || (cachedAnimator != null && (actionDone || LeftClip())));
                    bool idleEnd = state == EState.Idle && stateTime < 0.0f;
                    if (fidgetEnd)
                    {
                        SetState(EState.Idle);
                    }
                    else if (idleEnd)
                    {
                        if (cachedAnimator != null && cachedAnimator.HasState(0, Animator.StringToHash("Fidget")))
                        {
                            SetState(EState.Fidget);
                        }
                    }
                }

                // An alerted creature turning toward what it heard, or a waiting one toward the player.
                if (facingTalker)
                {
                    TurnTo(PlayerObject.Player.transform.position, wanderTurnSpeed, 5.0f);
                }
                else if (alertTurnYaw.HasValue)
                {
                    Quaternion facing = Quaternion.Euler(0.0f, alertTurnYaw.Value, 0.0f);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, wanderTurnSpeed * WorldTime.DeltaTime);
                    if (Quaternion.Angle(transform.rotation, facing) < 1.0f)
                    {
                        alertTurnYaw = null;
                    }
                }


                break;
            case EState.TurnToWander:
                AdvanceAnim(0.3f);
                if (TurnTo(GetLookahead(0.5f), coverRun != ECoverRun.None ? approachTurnSpeed : wanderTurnSpeed, 20.0f))
                {
                    SetState(EState.Wander);
                }
                break;
            case EState.Wander:
                TryCloseDoorIfTrapped();
                if (confused)
                {
                    DrunkWalk();
                    break;
                }

                // A creature given a target, an ally or one an ally struck, leaves its wander to fight
                // at any attitude (EngageTarget() does it at once; a load can leave one here).
                if (attackTarget != null)
                {
                    SetState(EState.Idle);
                    break;
                }

                // Interrupt wander if hostile and can see player (confused critters keep wandering erratically).
                // Player allies without a target yet should keep wandering instead of snapping to Idle.
                // A creature milling about because it found no way to the player keeps wandering, and
                // one running for cover runs on.
                if (attitude == EAttitude.Hostile && !chaseBlocked && !returningHome && coverRun == ECoverRun.None
                    && !(playerAlly && attackTarget == null) && IdleNoticesPlayer())
                {
                    SetState(EState.Idle);
                    break;
                }

                // Milling about out of the player's sight, it comes into it: it stops to look for cover
                // (MoveWhileBlocked()), unless it found none since the last retry.
                if (chaseBlocked && coverRun == ECoverRun.None && !noCoverFound && perceptionTick && PlayerSeesCreature())
                {
                    SetState(EState.Idle);
                    break;
                }


                // Interrupt wander if theft was detected
                if (theftDetectedTimer > 0.0f)
                {
                    SetState(EState.Idle);
                    break;
                }

                // An idle wander may stop short of its point, by the lazy value (WanderStops()).
                if (idleWander && WanderStops())
                {
                    SetState(EState.Idle);
                    break;
                }

                bool running = returningHome || coverRun != ECoverRun.None;
                AdvanceAnim(running ? 0.5f : 0.3f);
                TurnTo(GetLookahead(0.5f), running ? approachTurnSpeed : wanderTurnSpeed, 20.0f);
                if (MoveAlongPath(running ? RunSpeed : WalkSpeed,
                        0.5f * cachedCharacterController.radius)
                    || wallRubTime > 1.0f)
                {
                    // Home, or as near as the way allows: it may notice the player again.
                    returningHome = false;

                    // At the end of a run for cover or a dodge: in cover it waits, after a dodge it looks
                    // where to go next (MoveWhileBlocked()); neither stops to fidget.
                    if (coverRun != ECoverRun.None)
                    {
                        bool hid = coverRun == ECoverRun.Hide;
                        SetState(EState.Idle);
                        inCover = hid;
                        break;
                    }

                    if (cachedAnimator != null
                        && cachedAnimator.HasState(0, Animator.StringToHash("Fidget"))
                        && Random.value < 0.5f)
                    {
                        SetState(EState.Fidget);
                    }
                    else
                    {
                        SetState(EState.Idle);
                    }
                }
                break;
            case EState.Converse:
                {
                Vector3 toPlayer = PlayerObject.Player.mainCamera.transform.position - transform.position;
                toPlayer.y = 0.0f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer),
                    540.0f * WorldTime.DeltaTime);
                frameTime -= WorldTime.DeltaTime;
                if (frameTime < 0.0f)
                {
                    switch (frameIndex)
                    {
                    case 0:
                    case 2:
                        frameIndex = Random.value > 0.5f ? 1 : 3;
                        frameTime = Random.Range(3.0f, 4.0f);
                        break;
                    case 1:
                    case 3:
                        frameIndex = Random.value > 0.5f ? 0 : 2;
                        frameTime = Random.Range(0.5f, 0.8f);
                        break;
                    }
                }

                if (Conversations.runningConversation == null)
                {
                    SetState(EState.Idle);
                }
                }
                break;
            case EState.TurnToApproach:
                // A chase that gives up, on its leash or when it loses the player (UW.EXE 0x19541, 0x19b0d).
                if (ChaseGivesUp())
                {
                    break;
                }
                AdvanceAnim(0.5f);
                if (TurnTo(GetLookahead(0.5f), approachTurnSpeed, 30.0f))
                {
                    SetState(EState.Approach);
                }
                break;
            case EState.Approach:
                {
                // A chase that gives up, on its leash or when it loses the player (UW.EXE 0x19541, 0x19b0d).
                if (ChaseGivesUp())
                {
                    break;
                }
                TryCloseDoorIfTrapped();
                AdvanceAnim(0.5f);
                TurnTo(GetLookahead(0.5f), approachTurnSpeed, 30.0f);

                // One crossing lava does not stop in it to fight: its path ends out of the lava.
                bool crossingLava = AvoidsLava() && StandsInLava();
                if (MoveAlongPath(ChaseSpeed, 0.3f))
                {
                    // idle will repath
                    SetState(EState.Idle);
                }
                // see if we're close enough to the target to attack
                // A creature with a missile stops at its melee band, within which it does not shoot.
                else if (!crossingLava && IsWithinMelee(Mathf.Min(meleeAttackRange, MeleeBand)) && IsBlowLineClear())
                {
                    Music.InCombat(this);
                    SetState(EState.CombatIdle);
                }
                else if (wallRubTime > 1.0f)
                {
                    SetState(EState.CombatIdle);
                }
                else if (!crossingLava && CanDoProjectileAttack(0.0f) && IsViewToTargetClear())
                {
                    SetState(EState.ProjectileIdle);
                }
                else if (!crossingLava && TryBlankCast())
                {
                    break;
                }
                else if (!crossingLava)
                {
                    TryShotWhileAdvancing();
                }
                }
                break;
            case EState.CombatIdle:
                // A chase that gives up, on its leash or when it loses the player (UW.EXE 0x19541, 0x19b0d).
                if (ChaseGivesUp())
                {
                    break;
                }
                TryCloseDoorIfTrapped();
                UpdateFlyerCombatHeight();
                if (TryTakeUpMissile() || TryDefensiveCastInMelee())
                {
                    break;
                }
                if (UpdateCombatStep())
                {
                    stateTime -= WorldTime.DeltaTime;
                    if (stateTime < 0.0f)
                    {
                        if (BacksOnInsteadOfSwinging())
                        {
                            BackOn();
                        }
                        else if (!MustCloseIn(LungeSlack))
                        {
                            CheckTransitionToAttack();
                        }
                    }
                    break;
                }
                if (cachedAnimator == null)
                {
                    TurnTo(GetTargetFootPos(), combatTurnSpeed, 30.0f);
                }
                else
                {
                    // On the floor and signed, as the original faces its target from the horizontal offsets
                    // alone (UW.EXE 0x197af, crit_attack, AI.C): the angle in space was never negative, so the
                    // turn was always to the right, and it read 20 to 30 degrees for a flyer holding its
                    // height over a target it faced, which then turned for a second before every swing.
                    Vector3 toTarget = GetTargetFootPos() - transform.position;
                    toTarget.y = 0.0f;
                    Vector3 facing = transform.forward;
                    facing.y = 0.0f;
                    initialTurnAngle = Vector3.SignedAngle(facing, toTarget, Vector3.up);
                    if (Mathf.Abs(initialTurnAngle) > 20.0f)
                    {
                        SetState(EState.CombatTurn);
                        break;
                    }
                }

                stateTime -= WorldTime.DeltaTime;
                if (stateTime < 0.0f)
                {
                    if (MustCloseIn(LungeSlack))
                    {
                        // The swing waits for the creature to go nearer, which it decides at once.
                        combatStepDecisionTime = 0.0f;
                    }
                    else
                    {
                        CheckTransitionToAttack();
                    }
                }
                break;
            case EState.CombatTurn:
                TurnTo(GetTargetFootPos(), combatTurnTurnSpeed, 30.0f);
                if (movementType == EMovementType.Flying
                    || cachedAnimator == null
                    || !cachedAnimator.HasState(0, Animator.StringToHash("Turn_L")))
                {
                    stateTime -= WorldTime.DeltaTime;
                }
                if (stateTime < 0.0f || actionDone)
                {
                    CheckTransitionToAttack();
                }
                break;
            case EState.Attack:
                TryCloseDoorIfTrapped();
                // Lunge forward if triggered by animation event
                UpdateLunge();

                if (cachedAnimator == null)
                {
                    if (stateTime > 0.0f)
                    {
                        stateTime -= WorldTime.DeltaTime;
                        if (stateTime <= 0.0f)
                        {
                            // try to damage player
                            TryDamageTarget();
                        }
                    }
                }

                if ((cachedAnimator != null && actionDone)
                    || (cachedAnimator == null && AdvanceAnim(0.3f)))
                {
                    SetState(EState.CombatIdle);
                }

                break;

            case EState.ProjectileIdle:
                // A chase that gives up, on its leash or when it loses the player (UW.EXE 0x19541, 0x19b0d).
                if (ChaseGivesUp())
                {
                    break;
                }
                // A caster backs away while it waits to cast again.
                if (CastsFromRange && UpdateCombatStep())
                {
                    stateTime -= WorldTime.DeltaTime;
                    if (stateTime < 0.0f)
                    {
                        EndProjectileIdle();
                    }
                    break;
                }
                TurnTo(GetTargetFootPos(), projectileTurnSpeed, 30.0f);

                stateTime -= WorldTime.DeltaTime;
                if (Slings)
                {
                    AdvanceAnim(0.3f);
                    if (stateTime < 0.0f && !RollSlingShot())
                    {
                        stateTime += CombatStepPeriod;
                    }
                    else if (stateTime < 0.0f)
                    {
                        EndProjectileIdle();
                    }
                }
                else
                {
                    // The wait also lasts a loop of the sprite's idle, frames of 0.3 s each, also for a
                    // creature drawn with a model: not for one that shoots at once.
                    bool idleLooped = AdvanceAnim(0.3f);
                    if ((idleLooped || shootsAtOnce) && stateTime < 0.0f)
                    {
                        EndProjectileIdle();
                    }
                }
                break;
            case EState.ProjectileAttack:
                TurnTo(GetTargetFootPos(), projectileTurnSpeed, 30.0f);
                if (cachedAnimator == null)
                {
                    if (stateTime > 0.0f)
                    {
                        stateTime -= WorldTime.DeltaTime;
                        if (stateTime <= 0.0f)
                        {
                            ProjectileEvent();
                        }
                    }

                    if (AdvanceAnim(0.3f))
                    {
                        SetState(EState.CombatIdle);
                    }
                }
                else if (actionDone)
                {
                    SetState(EState.CombatIdle);
                }
                break;

            case EState.TurnToFlee:
                AdvanceAnim(0.3f);
                // Next to the player it does not turn away first: it backs off facing him (the Flee state).
                if ((backOffLeft < 0.0f && PlayerAdjacent()) || TurnTo(GetLookahead(0.5f), fleeTurnTurnSpeed, 20.0f))
                {
                    SetState(EState.Flee);
                }
                break;
            case EState.Flee:
                TryCloseDoorIfTrapped();
                AdvanceAnim(0.2f);
                if (path == null || path.Count == 0)
                {
                    RunAway();
                    break;
                }

                // Next to the player it backs off facing him at half its walk (UW.EXE 0x1a1b1), once a
                // flight and for 1.5 s at most, then turns and runs: the original backs off for as long as
                // he stays next to it, which left it an easy mark. The user's choice of 13 October 2026.
                if (backOffLeft < 0.0f && PlayerAdjacent())
                {
                    backOffLeft = BackOffSeconds;
                }

                bool arrived;
                if (backOffLeft > 0.0f)
                {
                    backOffLeft = Mathf.Max(0.0f, backOffLeft - WorldTime.DeltaTime);
                    TurnTo(PlayerObject.Player.transform.position, fleeTurnSpeed, 20.0f);
                    PlayWalkBackward(BackOffSpeed);
                    arrived = MoveAlongPath(BackOffSpeed, 0.3f);
                }
                else
                {
                    TurnTo(GetLookahead(0.5f), fleeTurnSpeed, 20.0f);
                    float fleeSpeed = FleeSpeed();
                    ChangeAnimation(GaitClip(fleeSpeed));
                    arrived = MoveAlongPath(fleeSpeed, 0.3f);
                }

                // There, or stuck against a wall: it runs on from where it is, or is cornered.
                if (arrived || wallRubTime > 1.0f)
                {
                    RunAway();
                }
                break;
            case EState.Flinch:
                if (!actionDone && LeftClip())
                {
                    actionDone = true;
                }
                if (hp > 0 && actionDone)
                {
                    // A blow it answered by running (Retaliate()) caught it in the flinch.
                    if (afraid && !cornered && attackTarget == null && attitude == EAttitude.Hostile)
                    {
                        RunAway();
                        if (state == EState.Flinch)
                        {
                            SetState(EState.Idle);
                        }
                    }
                    else if (attitude == EAttitude.Hostile || goal == EGoal.AttackTarget5 || attackTarget != null)
                    {
                        SetState(EState.CombatIdle);
                    }
                    else
                    {
                        // A blow that only upset it does not start a fight (TakeOffence()).
                        SetState(EState.Idle);
                    }
                }
                break;
            case EState.Die:
                stateTime += WorldTime.DeltaTime;
                if (cachedAnimator == null)
                {
                    if (AdvanceAnim(0.3f))
                    {
                        SetState(EState.Dead);
                        frameIndex = crit.frameCount[12] - 1;
                    }
                }
                else if (actionDone)
                {
                    SetState(EState.Dead);
                }
                break;
            case EState.Cleanup:
                CleanUpBody();
                return;
            }
        }

        if (cachedRenderer != null && cachedAnimator == null && type != EObjectType.Wisp)
        {
            // idle or walking
            int slotOffset = 0;
            if (slot == 32 || slot == 128)
            {
                if (state == EState.Converse)
                {
                    slotOffset = 5;
                }
                else
                {
                    // get the relative angle.
                    Vector3 cameraForward = transform.position - PlayerObject.Player.mainCamera.transform.position;
                    cameraForward.y = 0.0f;
                    Vector3 critterForward = transform.forward;
                    critterForward.y = 0.0f;
                    float dot = Vector3.Dot(cameraForward, critterForward);
                    float cross = Vector3.Cross(cameraForward, critterForward).y;
                    float relativeAngle = Mathf.Atan2(cross, dot);
                    slotOffset = Mathf.RoundToInt(8.0f + 4.0f * relativeAngle / Mathf.PI) % 8;
                }
            }

            CritterLoader.Frame frame = crit.slots[slot + slotOffset, frameIndex];
            if (frame == null && slotOffset > 0)
            {
                // find the max value, then remap the frame index
                for (int i = crit.frameCount[slot] - 1; i >= 0; --i)
                {
                    if (crit.slots[slot + slotOffset, i] != null)
                    {
                        int newFrameIndex = frameIndex * crit.frameCount[slot] / (i + 1);
                        frame = crit.slots[slot + slotOffset, newFrameIndex];
                        break;
                    }
                }
            }

            if (frame != null)
            {
                cachedRenderer.material = frame.mat;
                Texture2D tex = frame.mat.mainTexture as Texture2D;
                // make sure the pixels are square
                cachedRenderer.transform.localScale = new Vector3(kXScale * tex.width, kYScale * tex.height, 1.0f);
                // face the camera
                cachedRenderer.transform.rotation = PlayerObject.Player.mainCamera.transform.rotation;
                // reposition so the hotspot is in the correct place.
                float xOff = kXScale * (0.5f * tex.width - frame.hotspotX);
                float yOff = kYScale * (0.5f * tex.height - frame.hotspotY);

                if (state != EState.Die && state != EState.Dead && movementType == EMovementType.Flying)
                {
                    // bob
                    bobTime += WorldTime.DeltaTime;
                    if (bobTime > 2.0f * Mathf.PI)
                    {
                        bobTime -= 2.0f * Mathf.PI;
                    }
                    yOff += 0.2f * Mathf.Sin(2.0f * bobTime);
                }

                cachedRenderer.transform.localPosition = new Vector3(-xOff, -yOff, 0.0f);
            }
        }
    }


    public void OnEnable()
    {
        switch (state)
        {
        case EState.Die:
        case EState.Dead:
            // Cannot destroy immediately here: level re-enable iterates a linked list that can be locked.
            // Defer cleanup to the state's Update handler.
            SetState(EState.Cleanup);
            break;
        case EState.Initialize:
            break;
        case EState.Cleanup:
            // A body already on its way out, as a load leaves one on a level the player is not on:
            // Update() takes it away. Sent to Enable it stood up dead and died again, death clip and
            // victory fanfare and all, each time its level was entered.
            break;
        default:
            SetState(EState.Enable);
            break;
        }
    }

    private float missileCheckTime;

    /// <summary>Whether the combat stance follows a shot, whose pause TryTakeUpMissile() keeps.</summary>
    private bool stanceAfterShot;

    /// <summary>
    /// A creature with a missile that finds itself beyond the melee band in its combat stance - it
    /// has backed out (BackOn()), or the target has stepped back - takes up its missile on its next
    /// tick, as the original tries its shot on every tick there (UW.EXE 0x19541), instead of
    /// waiting out the stance; one whose last missile met a wall goes on coming closer
    /// (MissileMissed()). Not while it is still backing on, which ends beyond the band's edge
    /// (BackOnMargin). The stance after a shot is waited out as before, so the creatures fire at the remake's rate, except a slinger, whose
    /// rate is the original's roll (RollSlingShot()).
    /// </summary>
    private bool TryTakeUpMissile()
    {
        missileCheckTime -= WorldTime.DeltaTime;
        if (!HasProjectileWeapon || CastsFromRange || backOnTime > 0.0f || missileCheckTime > 0.0f
            || (stanceAfterShot && !Slings && !advancingAfterMiss))
        {
            return false;
        }
        missileCheckTime = CombatStepPeriod;

        if (IsWithinMelee(MeleeBand))
        {
            return false;
        }
        if (advancingAfterMiss)
        {
            // idle will get us closer
            SetState(EState.Idle);
            return true;
        }
        if (!CanDoProjectileAttack(0.0f))
        {
            return false;
        }
        SetState(EState.ProjectileIdle);
        return true;
    }

    /// <summary>
    /// A creature coming closer after a missed shot (MissileMissed()) shoots as it walks: once it
    /// has moved since its last shot (ShootAtOnceAfter), on the first tick with a clear line. The
    /// user's rule of 24 October 2026.
    /// </summary>
    private void TryShotWhileAdvancing()
    {
        if (!advancingAfterMiss)
        {
            return;
        }
        advanceShotTime -= WorldTime.DeltaTime;
        if (advanceShotTime > 0.0f)
        {
            return;
        }
        advanceShotTime = CombatStepPeriod;

        if (!MovedSinceLastShot()
            || IsWithinMelee(MeleeBand) || !HasShotLine(0.0f) || !IsViewToTargetClear())
        {
            return;
        }
        SetState(EState.ProjectileAttack);
    }

    /// <summary>Whether this wait before a shot is none, after a move (ShootAtOnceAfter).</summary>
    private bool shootsAtOnce;

    /// <summary>Whether the creature's missile is a sling stone, the original's physical shot.</summary>
    private bool Slings => GetProjectileType() == EObjectType.SlingStone;

    /// <summary>
    /// The longest a slinger stands before its shot: 12 ticks, 3 s. Ours, the user's choice of 24
    /// October 2026 after he saw a goblin stand 8 s: it cuts three waits in ten, and the average
    /// falls from 2.7 s to 1.8 s for a goblin of type 77, from 3.2 s to 2.0 s for one of 78.
    /// </summary>
    private const int SlingWaitMaxTicks = 12;
    private int slingWaitTicks;

    /// <summary>
    /// One tick of a slinger's wait: it shoots with a chance of (Dexterity + 1) in 192, on every
    /// tick it stands seeing and facing its target, so a goblin of type 77 waits 2.7 s on average
    /// and one of 78 3.2 s (UW.EXE 0x19eab). One that has moved since its last shot shoots at
    /// once (ShootAtOnceAfter). True when the wait is over: the roll came up, or the shot is no
    /// longer there to take, in the melee band or out of sight, which EndProjectileIdle() then
    /// sorts out. The wait has no end in the original, and one in 23 lasted over eight seconds;
    /// here it ends at SlingWaitMaxTicks.
    /// </summary>
    private bool RollSlingShot()
    {
        return MovedSinceLastShot()
            || ++slingWaitTicks >= SlingWaitMaxTicks
            || Random.Range(0, 192) <= stats.Dexterity
            || IsWithinMelee(MeleeBand)
            || !CanDoProjectileAttack(-2.0f);
    }

    /// <summary>
    /// The end of the wait before a shot. Within the melee band the creature fights hand to hand
    /// instead: the original never starts a missile there, and the shot used to leave at whatever
    /// distance the target had come to meanwhile (UW.EXE 0x19541).
    /// </summary>
    private void EndProjectileIdle()
    {
        if (IsWithinMelee(MeleeBand) && IsBlowLineClear())
        {
            CheckTransitionToAttack();
        }
        // add some hysteresis
        else if (CanDoProjectileAttack(-2.0f))
        {
            SetState(EState.ProjectileAttack);
        }
        else
        {
            // idle will get us closer
            SetState(EState.Idle);
        }
    }

    private void CheckTransitionToAttack()
    {
        if (playerAlly && attackTarget == null)
        {
            SetState(EState.Idle);
            return;
        }

        if (StopsFightingPlayer())
        {
            return;
        }

        if (attackTarget == null && !awareOfPlayer)
        {
            SetState(EState.Idle);
        }
        else
        {
            // Not through a wall or a closed door: near enough is not enough, it has to reach. With
            // creatures that hear the player through both, one behind a door swung at it.
            if (IsWithinMelee(MeleeBand) && IsBlowLineClear())
            {
                // From anywhere but the stance - the end of a stance turn, the end of the wait before a
                // shot - a creature that has to go nearer first goes through the stance, which takes it
                // there on its feet (MustCloseIn()); the stance itself asks before it calls this.
                SetState(state != EState.CombatIdle && MustCloseIn(LungeSlack) ? EState.CombatIdle : EState.Attack);
            }
            else if (CanDoProjectileAttack(0.0f))
            {
                SetState(EState.ProjectileIdle);
            }
            else
            {
                // idle will get us closer
                SetState(EState.Idle);
            }
        }
    }

    /// <summary>
    /// Whether the creature's missile has room to leave it (Projectile.HasRoomToLaunch()), which its
    /// target's own body takes away only from a missile that bursts, and only within the burst. The
    /// knife a mage throws in the melee band stands for the original's blow there, so it is not
    /// held back.
    /// </summary>
    protected bool HasRoomToLaunch(EObjectType projectileType)
    {
        if (projectileType == EObjectType.Knife)
        {
            return true;
        }

        Vector3 startPos = GetProjectileLaunchPosition(false);
        Vector3 endPos = GetTargetPos();
        Transform target = attackTarget != null && attackTarget.hp > 0 ? attackTarget.transform : PlayerObject.Player.transform;
        return Projectile.HasRoomToLaunch(projectileType, gameObject, cachedCharacterController.radius, startPos, endPos - startPos,
            Projectile.MissileRadius(projectileType), target);
    }

    /// <summary>
    /// How far an acid slug's spit can carry. In the original it falls under gravity in an arc and
    /// lands within about three tiles, so a slug that spits from farther off, as it does, wastes it
    /// (seen by the user under DOSBox on 24 October 2026). Here it falls in an arc too, as far as
    /// four tiles on level ground at its best angle: the user's choice.
    /// </summary>
    private const float AcidReach = 4.0f * Tile.xzScale;

    /// <summary>
    /// How fast a mage's knife is thrown. The knife is ours (mod 56, the user's design of 14 October
    /// 2026), and so is its arc, the user's choice of 24 October 2026: thrown faster than the acid,
    /// on a longer arc, which carries 23 m at its best angle and is almost flat at the 3.75 m of
    /// the melee band, the only place a mage throws it.
    /// </summary>
    private const float KnifeSpeed = 15.0f;

    /// <summary>
    /// The velocity that throws a missile at a given speed from one point onto another, on the
    /// flatter of the two arcs. Out of reach, it throws at 45 degrees, the farthest, and falls short.
    /// </summary>
    private Vector3 LobVelocity(Vector3 from, Vector3 to, float speed)
    {
        Vector3 flat = to - from;
        float rise = flat.y;
        flat.y = 0.0f;
        float run = flat.magnitude;
        Vector3 heading = run > 1e-3f ? flat / run : transform.forward;
        float g = -Physics.gravity.y;
        float v2 = speed * speed;
        float discriminant = v2 * v2 - g * (g * run * run + 2.0f * rise * v2);
        float angle = discriminant >= 0.0f && run > 1e-3f
            ? Mathf.Atan((v2 - Mathf.Sqrt(discriminant)) / (g * run))
            : 0.25f * Mathf.PI;
        return speed * (Mathf.Cos(angle) * heading + Mathf.Sin(angle) * Vector3.up);
    }

    protected virtual void LaunchProjectile()
    {
        // A shot is thrown, also one a caster throws by hand (Caster.ThrowKnifeEvent()): a critical
        // can make the creature flinch again (TryDamage()).
        flinchSpent = false;

        // A cast of a spell that is no missile: the defensive one of the third slot.
        if (state == EState.ProjectileAttack && castSpell >= 0 && castSpell != SpellSummonMonster && MissileOfSpell(castSpell) == 0)
        {
            CastDefensiveSpell(castSpell);
            return;
        }

        EObjectType projectileType = GetProjectileType();
        if (projectileType != 0 && !HasRoomToLaunch(projectileType))
        {
            // Refused where it would be born, against a wall, another creature or too close for its
            // burst: it has not struck the target, so the creature comes closer as after a miss.
            MissileMissed(transform.position);
        }
        else if (projectileType != 0)
        {
            UUObject proj = LevelLoader.CreateObjectOfType(projectileType);
            proj.PostLoadInitialize();
            Vector3 startPos = GetProjectileLaunchPosition(false);
            // At the target, the player or the creature it fights: the shot went to the player
            // whatever the target, and a player's ally with a sling or a spell shot him.
            Vector3 endPos = GetTargetPos();
            proj.gameObject.transform.position = startPos;
            LevelLoader.AddToWorld(proj);
            Rigidbody rb = proj.gameObject.GetComponent<Rigidbody>();
            if (rb != null)
            {
                float projectileSpeed = 14.0f;

                if (projectileType is EObjectType.Acid or EObjectType.Knife)
                {
                    rb.useGravity = true;
                    float speed = projectileType == EObjectType.Acid ? Mathf.Sqrt(-Physics.gravity.y * AcidReach) : KnifeSpeed;
                    rb.linearVelocity = LobVelocity(startPos, endPos, speed);
                }
                else if (rb.useGravity)
                {
                    // calculate velocity to hit the target
                    // about 10m/s horizontally
                    Vector3 vel = endPos - startPos;
                    vel.y = 0.0f;
                    float xzDist = vel.magnitude;
                    vel = projectileSpeed * vel / xzDist;
                    float t = xzDist / projectileSpeed;
                    float g = Physics.gravity.y;
                    float s = endPos.y - startPos.y;
                    // s = ut + 1/2 at^2;
                    vel.y = s / t - 0.5f * g * t;
                    rb.linearVelocity = vel;
                }
                else
                {
                    rb.linearVelocity = projectileSpeed * (endPos - startPos).normalized;
                    Debug.DrawLine(startPos, endPos, Color.green, 5.0f);
                }
                proj.gameObject.transform.forward = rb.linearVelocity.normalized;
            }

            // A missile leaving from the hands starts inside the creature's own body, and bounced
            // off it.
            Collider missileCollider = proj.gameObject.GetComponentInChildren<Collider>();
            if (missileCollider != null && cachedCharacterController != null)
            {
                Physics.IgnoreCollision(missileCollider, cachedCharacterController);
            }
            // nor does it meet what this creature summoned, standing in its line of fire (summonerIndex)
            if (missileCollider != null)
            {
                foreach (Critter summon in LivingSummons())
                {
                    if (summon.cachedCharacterController != null)
                    {
                        Physics.IgnoreCollision(missileCollider, summon.cachedCharacterController);
                    }
                }
            }

            Projectile projectile = proj as Projectile;
            if (projectile != null)
            {
                projectile.doDamage = true;
                projectile.projectileOwner = gameObject;
                projectile.createdByCursedEntity = curseTime > 0.0f;
            }
        }
    }

    private Tile FindWanderPoint()
    {
        // start at the home tile and wander randomly for a square or two
        // until we reach a spot a reasonable distance from the critter
        // don't go through doors, over bridges, or up or down stairs (but slopes are ok)

        const int kMinWander = 3;
        int wander = 0;
        Tile home = LevelLoader.GetTile(xhome, yhome);
        Tile cur = home;
        Tile exclude = LevelLoader.GetTile(GetTileX(), GetTileY()); // exclude the current tile
        while (wander++ < kMinWander)
        {
            List<Tile> neighbs = GetValidNeighbours(cur, home, 3, exclude);
            if (neighbs.Count > 0)
            {
                cur = neighbs[Random.Range(0, neighbs.Count)];
            }
        }

        return cur;
    }

    protected virtual Vector3 AdjustWanderPoint(Tile target)
    {
        return target.GetCenter();
    }

    /// <summary>The end of the best of three ways away from the player, the one that ends farthest from him.</summary>
    /// <remarks>
    /// A way out that passes the player - a tile within a tile and a half of him and nearer him than
    /// where the creature starts - is no way out: in a dead end with the player at its mouth the creature
    /// is cornered (RunAway()), as the original's is, which has no path and is stopped by the walls
    /// (UW.EXE 0x1a0aa). The user's rule of 13 October 2026.
    /// </remarks>
    private Tile FindFleePoint()
    {
        // try calculating a flee to 3 points and see which is furthest from the player
        float bestDist = 0.0f;
        Tile bestTile = null;

        Vector3 playerToMe = (transform.position - PlayerObject.Player.transform.position).normalized;
        playerToMe.y = 0.0f;
        Vector3 left = Vector3.Cross(playerToMe, Vector3.up);
        Tile source = LevelLoader.GetTile(GetTileX(), GetTileY());

        Tile fleeTile = LevelLoader.GetClosestTile(transform.position + 12.0f * playerToMe);
        GetTilePath(out List<Tile> fleeTiles, source, fleeTile);
        if (fleeTiles.Count > 1 && !PassesByPlayer(fleeTiles))
        {
            Tile lastTile = fleeTiles[^1];
            bestTile = lastTile;
            bestDist = (lastTile.GetCenter() - PlayerObject.Player.transform.position).magnitude;
        }

        fleeTile = LevelLoader.GetClosestTile(transform.position + 10.0f * playerToMe + 8.0f * left);
        GetTilePath(out fleeTiles, source, fleeTile);
        if (fleeTiles.Count > 1 && !PassesByPlayer(fleeTiles))
        {
            Tile lastTile = fleeTiles[^1];
            float dist = (lastTile.GetCenter() - PlayerObject.Player.transform.position).magnitude;
            if (dist > bestDist)
            {
                bestTile = lastTile;
                bestDist = (lastTile.GetCenter() - PlayerObject.Player.transform.position).magnitude;
            }
        }

        fleeTile = LevelLoader.GetClosestTile(transform.position + 10.0f * playerToMe - 8.0f * left);
        GetTilePath(out fleeTiles, source, fleeTile);
        if (fleeTiles.Count > 1 && !PassesByPlayer(fleeTiles))
        {
            Tile lastTile = fleeTiles[^1];
            float dist = (lastTile.GetCenter() - PlayerObject.Player.transform.position).magnitude;
            if (dist > bestDist)
            {
                bestTile = lastTile;
            }
        }

        return bestTile;
    }

    /// <summary>Whether a flight's tiles pass the player: see FindFleePoint().</summary>
    private static bool PassesByPlayer(List<Tile> tiles)
    {
        Vector3 player = PlayerObject.Player.transform.position;
        player.y = 0.0f;
        Vector3 start = tiles[0].GetCenter();
        start.y = 0.0f;
        float startDistance = (start - player).magnitude;
        for (int i = 1; i < tiles.Count; ++i)
        {
            Vector3 centre = tiles[i].GetCenter();
            centre.y = 0.0f;
            float distance = (centre - player).magnitude;
            if (distance < PassByTiles * Tile.xzScale && distance < startDistance)
            {
                return true;
            }
        }

        return false;
    }

    private const float PassByTiles = 1.5f;

    private static ulong sTag;

    private bool GetTilePath(out List<Tile> tilePath, Tile source, Tile target, bool mayCrossLava = true)
    {
        ++sTag;

        tilePath = new List<Tile>();
        var openSet = new HashSet<Tile>();

        Tile home = LevelLoader.GetTile(xhome, yhome);
        Tile cur = source;
        lavaCrossable = mayCrossLava;

        // A path may cross lava but not end in it: lava is never the goal, nor the nearest
        // tile that stands in for a goal out of reach.
        Tile lavaTarget = IsLavaToAvoid(target) ? target : null;

        openSet.Add(cur);
        cur.g = 0.0f;
        cur.h = cur.HeuristicTo(target);
        cur.openTag = sTag;
        cur.parent = null;

        Tile closest = IsLavaToAvoid(cur) ? null : cur;

        while (openSet.Count > 0)
        {
            // find the best in the open list
            float leastCost = Mathf.Infinity;
            cur = null;
            foreach (Tile t in openSet)
            {
                if (t.g + t.h < leastCost)
                {
                    leastCost = t.g + t.h;
                    cur = t;
                }
            }

            if (cur == target)
            {
                openSet.Clear();
            }
            else if (cur != null)
            {
                if (!IsLavaToAvoid(cur) && (closest == null || cur.h < closest.h))
                {
                    closest = cur;
                }

                openSet.Remove(cur);
                cur.closedTag = sTag;
                List<Tile> neighbs = GetValidNeighbours(cur, home, pathRange, null);
                foreach (Tile t in neighbs)
                {
                    if (t.closedTag != sTag && t != lavaTarget)
                    {
                        float newG = cur.g + cur.HeuristicTo(t);
                        if (t.openTag != sTag)
                        {
                            // Marked open here, so a tile met again keeps the cheaper of its two ways in
                            // (fix 500: the mark was in the other branch, never taken, and the last way
                            // in won).
                            t.g = newG;
                            t.h = t.HeuristicTo(target);
                            t.openTag = sTag;
                            t.parent = cur;
                            openSet.Add(t);
                        }
                        else if (newG < t.g)
                        {
                            t.g = newG;
                            t.parent = cur;
                        }
                    }
                }
            }
        }

        lavaCrossable = false;

        bool found = false;
        if (cur == target)
        {
            found = true;
        }
        else
        {
            cur = closest != null ? closest : source;
        }

        while (cur != null)
        {
            tilePath.Add(cur);
            cur = cur.parent;
        }

        tilePath.Reverse();

        return found;
    }

    /// <returns>Whether the path reaches the end's tile; when it does not, it leads to the nearest tile.</returns>
    private bool GetPath(out List<Vector3> vecPath, Vector3 start, Vector3 end, bool mayCrossLava = true)
    {
        Tile source = LevelLoader.GetTile(Tile.GetTileX(start.x), Tile.GetTileY(start.z));
        Tile target = LevelLoader.GetTile(Tile.GetTileX(end.x), Tile.GetTileY(end.z));

        vecPath = new List<Vector3>();

        List<Tile> tiles;
        bool found = false;

        if (type != EObjectType.Tyball)
        {
            found = GetTilePath(out tiles, source, target, mayCrossLava);
        }
        else
        {
            // try walking and flying, and choose flying if it gets us closer
            movementType = EMovementType.Flying;
            bool flightFound = GetTilePath(out List<Tile> flyingTiles, source, target, mayCrossLava);
            movementType = EMovementType.Walking;
            bool walkFound = GetTilePath(out tiles, source, target, mayCrossLava);

            if (flightFound && walkFound)
            {
                if ((flyingTiles[^1] == tiles[^1] && flyingTiles.Count < tiles.Count)
                    || (flyingTiles[^1].GetCenter() - end).sqrMagnitude < (tiles[^1].GetCenter() - end).sqrMagnitude)
                {
                    tiles = flyingTiles;
                    movementType = EMovementType.Flying;
                }

                // Both arrive: whichever was chosen reaches the end (fix 504: walking left it false).
                found = true;
            }
            else if (flightFound)
            {
                tiles = flyingTiles;
                movementType = EMovementType.Flying;
                found = true;
            }
            else
            {
                found = walkFound;
            }
        }

        for (int i = 1; i < tiles.Count; ++i)
        {
            Vector3 center = tiles[i].GetCenter();

            // add some randomness to try to prevent creatures getting stuck on one another
            Vector2 r = cachedCharacterController.radius * Random.insideUnitCircle;
            center.x += r.x;
            center.z += r.y;

            if (movementType == EMovementType.Flying)
            {
                // move up off the ground, or off a bridge on the way. the path will get
                // shrinkwrapped in the post process.
                center.y = GetFlightSurfaceY(tiles[i], Mathf.Max(start.y, end.y)) + 1.5f;
            }

            vecPath.Add(center);
        }

        if (found)
        {
            if (vecPath.Count > 0)
            {
                vecPath.RemoveAt(vecPath.Count - 1);
            }

            if (movementType != EMovementType.Flying)
            {
                end.y = target.floorHeight * Tile.yScale;
            }

            vecPath.Add(end);
        }

        if (found && movementType == EMovementType.Flying)
        {
            PostProcessPath(start, vecPath);
            FitFlightPath(start, vecPath);
        }

        // Debug draw the final path for 5 seconds (including current position at start)
        if (found && vecPath.Count >= 1)
        {
            Debug.DrawLine(start, vecPath[0], Color.cyan, 5.0f);
            for (int i = 0; i < vecPath.Count - 1; ++i)
            {
                Debug.DrawLine(vecPath[i], vecPath[i + 1], Color.cyan, 5.0f);
            }
        }

        return found;
    }

    /// <summary>How far above the floor a flyer's body passes over a tile's edge: a quarter of a metre, ours.</summary>
    private const float FlyerEdgeClearance = 0.25f;

    private readonly int[] edgeHeights = new int[4];

    /// <summary>
    /// The highest floor of <paramref name="t"/> for a flyer at <paramref name="flightY"/>: the
    /// highest of the tile's four corners, so a slope's high side, or the top of a bridge's deck
    /// it is not under. A corner of 16 is the solid half of a diagonal tile, not a floor: taken
    /// for one, it put a ghost's path at the ceiling wherever it passed a diagonal wall.
    /// </summary>
    private float GetFlightFloorTopY(Tile t, float flightY)
    {
        float top = t.floorHeight * Tile.yScale;
        if (t.movingPlatform != null)
        {
            top = t.movingPlatform.h * Tile.yScale;
        }
        else
        {
            LevelLoader.sLevelLoader.GetFloorHeights(edgeHeights, t.x, t.y, 0, 0, null);
            foreach (int corner in edgeHeights)
            {
                if (corner < 16)
                {
                    top = Mathf.Max(top, corner * Tile.yScale);
                }
            }
        }

        return Mathf.Max(top, GetFlightSurfaceY(t, flightY));
    }

    /// <summary>
    /// Fits a flyer's path to its body. A node over a bridge, on a path that ends on the deck or
    /// above it, goes over the deck: the line of heights PostProcessPath() lays from a flyer low over
    /// the water to a player on the bridge ran under it. Every node goes under the
    /// ceiling and under door frames (GetFlightLimit()). And a flyer that starts under a deck, for a
    /// goal higher up and not under one, first leaves the bridge sideways at its own height, to the
    /// nearest tile beside it with no bridge: rising where it was, it would meet the deck.
    /// </summary>
    private void FitFlightPath(Vector3 start, List<Vector3> vecPath)
    {
        if (vecPath.Count == 0 || cachedCharacterController == null)
        {
            return;
        }

        float endY = vecPath[vecPath.Count - 1].y;
        for (int i = 0; i < vecPath.Count; ++i)
        {
            Vector3 v = vecPath[i];
            v.y = Mathf.Max(v.y, GetBridgeDeckUnder(v, Mathf.Max(v.y, endY)) + FlyerBodyBelow + 0.25f);
            v.y = Mathf.Min(v.y, GetFlightLimit(LevelLoader.GetTile(v), v.y));
            vecPath[i] = v;
        }

        Tile here = LevelLoader.GetTile(start);
        if (here == null || !IsUnderBridge(start, start.y) || IsUnderBridge(vecPath[vecPath.Count - 1], endY) || endY < start.y + 0.5f)
        {
            return;
        }

        Vector3 exit = Vector3.zero;
        float exitDistance = float.PositiveInfinity;
        for (int dx = -1; dx <= 1; ++dx)
        {
            for (int dy = -1; dy <= 1; ++dy)
            {
                Tile t = LevelLoader.GetTile(here.x + dx, here.y + dy);
                if (t == null || t.type == 0 || t.bridge != null || t.upperBridge != null)
                {
                    continue;
                }

                Vector3 c = t.GetCenter();
                c.y = start.y;
                float d = (c - start).sqrMagnitude;
                if (d < exitDistance)
                {
                    exit = c;
                    exitDistance = d;
                }
            }
        }

        if (exitDistance < float.PositiveInfinity)
        {
            vecPath.Insert(0, exit);
        }
    }

    private void PostProcessPath(Vector3 start, List<Vector3> vecPath)
    {
        // Post-process flyer paths: smooth Y and add clearance nodes.
        // can't make this a virtual function because Tyball changes movementType on the fly
        if (cachedCharacterController != null && vecPath.Count >= 2)
        {
            // 1) Smooth Y using linear interpolation from first to last node:
            //    Y_k = Y_start + (k / (N - 1)) * (Y_end - Y_start), for k in [0, N-1]
            int count = vecPath.Count;
            float yStart = vecPath[0].y;
            float yEnd = vecPath[count - 1].y;
            if (count > 1)
            {
                for (int k = 0; k < count; ++k)
                {
                    float t = (count == 1) ? 0.0f : (float)k / (count - 1);
                    float y = Mathf.Lerp(yStart, yEnd, t);
                    Vector3 v = vecPath[k];
                    v.y = y;
                    vecPath[k] = v;
                }
            }

            // 2) Add clearance nodes when entering a new tile whose floor is high relative to current path height.
            // Prepend current position so we can add a clearance node between start and first path point.
            vecPath.Insert(0, start);

            List<Vector3> processedPath = new List<Vector3>(vecPath.Count * 2);

            for (int j = 0; j < vecPath.Count - 1; ++j)
            {
                Vector3 current = vecPath[j];
                Vector3 next = vecPath[j + 1];
                processedPath.Add(current);

                // Determine tiles for current and next points.
                Tile currentTile = LevelLoader.GetTile(Tile.GetTileX(current.x), Tile.GetTileY(current.z));
                Tile nextTile = LevelLoader.GetTile(Tile.GetTileX(next.x), Tile.GetTileY(next.z));

                if (currentTile == null || nextTile == null)
                {
                    continue;
                }

                // If the body would cross the edge lower than the higher of the two floors there, insert a
                // clearance node that carries it over: the top of that floor - a slope's high side, or a
                // bridge's deck it is not under - plus what the body hangs below its position, plus a
                // margin. It was 2 x the capsule's height over the floor's base, 1.2 m for a bat and
                // 4.4 m for a ghost, whatever the step.
                float refY = Mathf.Max(current.y, next.y);
                float crossingEdgeY = Mathf.Max(GetFlightFloorTopY(currentTile, refY), GetFlightFloorTopY(nextTile, refY))
                    + FlyerBodyBelow + FlyerEdgeClearance;
                float crossingPathY = (current.y + next.y) / 2.0f;

                if (crossingPathY < crossingEdgeY)
                {
                    // Position the clearance node on the edge between the two tiles (midpoint of centers in XZ).
                    Vector3 currentCenter = currentTile.GetCenter();
                    Vector3 nextCenter = nextTile.GetCenter();
                    Vector3 edgePos = 0.5f * (currentCenter + nextCenter);
                    edgePos.y = crossingEdgeY;

                    processedPath.Add(edgePos);
                }
            }

            // Add the final point.
            processedPath.Add(vecPath[vecPath.Count - 1]);

            // Into the caller's list: "vecPath = processedPath" reassigned the parameter, and from here to
            // the end every step, the clearance nodes included, never reached the path (fix 281).
            vecPath.Clear();
            vecPath.AddRange(processedPath);

            // 3) Raise central points: for each triplet (A, B, C), if B is lower than the midpoint of A and C, raise B.
            bool smoothed = true;
            for (int j = 0; j < 5 && smoothed; ++j)
            {
                smoothed = false;
                for (int i = 1; i < vecPath.Count - 1; ++i)
                {
                    float midpointY = (vecPath[i - 1].y + vecPath[i + 1].y) * 0.5f;
                    if (vecPath[i].y < midpointY)
                    {
                        Vector3 v = vecPath[i];
                        v.y = midpointY;
                        vecPath[i] = v;
                        smoothed = true;
                    }
                }
            }

            // Remove the current position we prepended (path should not include start).
            vecPath.RemoveAt(0);

            for (int i = 0; i < vecPath.Count; ++i)
            {
                Vector3 v = vecPath[i];
                v.y = Mathf.Min(v.y, 12.0f - minCeilingDistance);
                vecPath[i] = v;
            }
        }
    }

    /// <summary>
    /// Whether lava is a danger to this creature: one that stays on the ground, and that fire
    /// hurts. The fire-immune ones walk in it, as in the original, which takes the lava bit out
    /// of their movement masks for the step (UW.EXE 0x1b2c7).
    /// </summary>
    /// <remarks>
    /// In the original a walker moving without a computed path - wandering, or going straight at
    /// what it wants - stops at the edge of lava as at a drop, the step taken back (0x15fe6, in
    /// the walkers' contact callback 0x15ed1); one that follows a computed path is let in. Its
    /// path search lets a walker through lava for nothing and charges 2, against the creature's
    /// morale, only to a path that ends on it (0x16196). Here every creature moves along a path,
    /// so the wanderer's search keeps out of lava, any other may cross it, and none may end in
    /// it.
    /// </remarks>
    private bool AvoidsLava()
    {
        return !IsAirborne() && (resistances & Resistance.Fire) == 0;
    }

    /// <summary>
    /// Whether <paramref name="t"/> is lava that is a danger to this creature. A tile with a
    /// bridge is not: the bridge is the way across.
    /// </summary>
    private bool IsLavaToAvoid(Tile t)
    {
        return t.GetFloorTerrain() == ETerrainType.Lava && t.bridge == null && AvoidsLava();
    }

    /// <summary>
    /// Whether the path being searched may go through lava: set by GetTilePath() for its search,
    /// false otherwise, so FindWanderPoint() keeps out.
    /// </summary>
    private bool lavaCrossable;

    private bool KeepsOutOf(Tile t)
    {
        return !lavaCrossable && IsLavaToAvoid(t);
    }

    /// <summary>
    /// Whether this walker stands in water and nowhere else: on the water's floor, not on a bridge,
    /// and with no tile of dry floor under any side of its body. In the original a walker whose only
    /// terrain contact is water drowns there and then (UW.EXE 0x15f16, in the walkers' contact
    /// callback 0x15ed1); one that touches water and something else is only stopped at the edge.
    /// The path search keeps walkers out of water, so it is one that fell or was put there.
    /// </summary>
    private bool StandsOnlyInWater()
    {
        if (movementType is not (EMovementType.Walking or EMovementType.Creeping or EMovementType.Crawling)
            || cachedCharacterController == null || !cachedCharacterController.enabled)
        {
            return false;
        }

        Tile t = cachedCurrentTile;
        if (t == null || t.GetFloorTerrain() != ETerrainType.Water)
        {
            return false;
        }

        GetBody(out float feet, out _);
        Vector3 p = transform.position;
        if (feet > t.GetFloorY(p.x, p.z) + 0.25f || HasBridgeAtHeight(t, feet))
        {
            return false;
        }

        for (int i = 0; i < sideX.Length; ++i)
        {
            Tile side = GetFootprintTile(p, i);
            if (side != null && side.type != 0 && side.GetFloorTerrain() != ETerrainType.Water)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The original's drowning: a splash, then the creature goes as a dead one does, its belongings
    /// spilled where it stood, with no death played and no experience - the state the creature tick's
    /// dying branch takes at its last phase, written without the damage that gives experience
    /// (0x15f16: the splash, object 454, through 0x3aca3; state 12, phase 3).
    /// </summary>
    private void Drown()
    {
        SpawnSplash(DataLoader.sDataLoader.splash, DataLoader.sDataLoader.waterSplashParticle, 5.0f * Vector3.down);
        hp = 0;
        EnsureDeathProcessedOnce(drowned: true);
        Utils.DestroyCritter(this);
    }

    /// <summary>
    /// Whether this creature stands on a lava floor: on the ground, not on a bridge over it.
    /// </summary>
    private bool StandsInLava()
    {
        Tile t = cachedCurrentTile;
        if (t == null || IsAirborne() || t.GetFloorTerrain() != ETerrainType.Lava)
        {
            return false;
        }

        GetBody(out float feet, out _);
        Vector3 p = transform.position;
        return feet < t.GetFloorY(p.x, p.z) + 0.25f && !HasBridgeAtHeight(t, feet);
    }

    /// <summary>Whether this creature is on its way along a path, which leaves any lava it is in.</summary>
    private bool IsCrossingOnPath()
    {
        return path != null && path.Count > 0
            && state is EState.TurnToApproach or EState.Approach or EState.TurnToFlee or EState.Flee
                or EState.TurnToWander or EState.Wander;
    }

    private bool wasInLava;
    private float timeOutOfLava;
    private float timeToNextLavaDamage;
    private float nextLavaExitTime;

    /// <summary>
    /// Until when this creature's way to what it fights keeps out of lava: set when it had to
    /// step out of lava to fight, so it does not walk straight back in.
    /// </summary>
    private float lavaCrossingBarredUntil;

    /// <summary>
    /// Lava burns a creature once as it goes in, the share of its hit points it takes from the
    /// player in a second (PlayerObject.RollLavaBurn()). One that crosses it along its path is
    /// burnt only that once, which is ours; one that is not on its way does not stay - it walks
    /// out, to the side of what it is fighting if it is fighting - and burns again every second
    /// for as long as it is still in. The original takes 1 point one physics step in five from a
    /// creature as the player's condition tick does once a frame, typed fire (UW.EXE 0x2ba2f,
    /// 0x31622). Nobody did it, so the creature is not angered and nobody is blamed: the original
    /// passes no attacker (0x2ba2f).
    /// </summary>
    private void UpdateLavaBurn()
    {
        if (!AvoidsLava() || !StandsInLava())
        {
            // A moment out - a hop, the edge of a tile - is not a way out: it takes a second.
            timeOutOfLava += WorldTime.DeltaTime;
            if (timeOutOfLava > 1.0f)
            {
                wasInLava = false;
            }
            return;
        }

        timeOutOfLava = 0.0f;
        if (!wasInLava)
        {
            wasInLava = true;
            timeToNextLavaDamage = PlayerObject.LavaBurnSeconds;
            nextLavaExitTime = 0.0f;
            BurnInLava();
            return;
        }

        if (IsCrossingOnPath())
        {
            return;
        }

        if (WorldTime.Now >= nextLavaExitTime
            && hp > 0
            && state is EState.Idle or EState.Fidget or EState.CombatIdle or EState.CombatTurn or EState.ProjectileIdle)
        {
            nextLavaExitTime = WorldTime.Now + 1.0f;
            LeaveLava();
        }

        timeToNextLavaDamage -= WorldTime.DeltaTime;
        if (timeToNextLavaDamage <= 0.0f)
        {
            timeToNextLavaDamage += PlayerObject.LavaBurnSeconds;
            BurnInLava();
        }
    }

    private void BurnInLava()
    {
        hp -= PlayerObject.RollLavaBurn(originalHp);
        lastBlowByPlayer = false;
        Utils.PlayClipOccluded(DataLoader.sDataLoader.lavaBurn, transform.position);
    }

    /// <summary>
    /// Walks out of the lava by the shortest way: to the nearest point of the nearest tiles out
    /// of it, searched outward a step at a time, where nobody stands - not the tile of what it is
    /// fighting, whose body would stop it before it is out. A fighter picks one from which it can
    /// still strike, fights on from there, and for a few seconds does not come back through lava.
    /// </summary>
    private void LeaveLava()
    {
        Tile source = cachedCurrentTile;
        Tile home = LevelLoader.GetTile(xhome, yhome);
        bool fighting = attitude == EAttitude.Hostile || goal == EGoal.AttackTarget5 || attackTarget != null;
        Tile targetTile = fighting ? LevelLoader.GetTile(GetTargetFootPos()) : null;

        lavaCrossable = true;
        var seen = new HashSet<Tile> { source };
        var frontier = new List<Tile> { source };
        var exits = new List<Tile>();
        while (frontier.Count > 0 && seen.Count < 64 && exits.Count == 0)
        {
            var next = new List<Tile>();
            foreach (Tile step in frontier)
            {
                foreach (Tile t in GetValidNeighbours(step, home, pathRange, null))
                {
                    if (seen.Add(t))
                    {
                        (IsLavaToAvoid(t) ? next : exits).Add(t);
                    }
                }
            }
            frontier = next;
        }
        lavaCrossable = false;

        Tile exit = null;
        Vector3 exitPoint = Vector3.zero;
        float exitCost = Mathf.Infinity;
        foreach (Tile t in exits)
        {
            Vector3 point = GetNearestPointIn(t, transform.position);
            float cost = (point - transform.position).sqrMagnitude;
            if (t == targetTile || IsTakenByAnother(point))
            {
                cost += 10000.0f;
            }
            else if (fighting && (GetTargetPos() - point).magnitude > meleeAttackRange - 0.25f)
            {
                cost += 1000.0f;
            }

            if (cost < exitCost)
            {
                exit = t;
                exitPoint = point;
                exitCost = cost;
            }
        }

        if (exit != null)
        {
            GetPath(out path, transform.position, exitPoint);
            if (path.Count > 0)
            {
                if (fighting)
                {
                    lavaCrossingBarredUntil = WorldTime.Now + 5.0f;
                }
                SetState(fighting ? EState.TurnToApproach : EState.TurnToWander);
            }
        }
    }

    /// <summary>
    /// The point of <paramref name="t"/> nearest <paramref name="from"/>, far enough inside it for
    /// this creature to stand there wholly; the walkable centre of a diagonal tile.
    /// </summary>
    private Vector3 GetNearestPointIn(Tile t, Vector3 from)
    {
        if (t.type is >= 2 and <= 5)
        {
            return t.GetCenter();
        }

        float margin = Mathf.Min(cachedCharacterController.radius + 0.3f, 0.45f * Tile.xzScale);
        float px = Mathf.Clamp(from.x, t.x * Tile.xzScale + margin, (t.x + 1) * Tile.xzScale - margin);
        float pz = Mathf.Clamp(from.z, t.y * Tile.xzScale + margin, (t.y + 1) * Tile.xzScale - margin);
        return new Vector3(px, t.GetFloorY(px, pz), pz);
    }

    /// <summary>Whether another creature, or the player, stands where this one would stand at <paramref name="point"/>.</summary>
    private bool IsTakenByAnother(Vector3 point)
    {
        float radius = cachedCharacterController.radius;
        int count = Physics.OverlapSphereNonAlloc(point + (radius + 0.1f) * Vector3.up, radius, sphereOverlapCache,
            1 << LayerMask.NameToLayer("Characters"));
        for (int i = 0; i < count; ++i)
        {
            if (sphereOverlapCache[i] is CharacterController cc && cc != cachedCharacterController && cc.enabled)
            {
                return true;
            }
        }

        return false;
    }

    private bool CanTraverseTerrain(Tile t)
    {
        ETerrainType terrainType = t.GetFloorTerrain();
        switch (movementType)
        {
        case EMovementType.Flying:
            return true;
        case EMovementType.Swimming:
            if (terrainType != ETerrainType.Water)
            {
                return false;
            }
            if (t.bridge == null)
            {
                return true;
            }
            else
            {
                // make sure there isn't a low bridge
                int bridgeHeight = t.bridge.z / 8; // in 0-15 units 
                return bridgeHeight > t.floorHeight;
            }
        default:
            // Slasher of Veils shouldn't try shortcutting corners
            // water, unless a bridge spans it (see CanStepBetweenTiles())
            return (terrainType != ETerrainType.Water || t.bridge != null) && !KeepsOutOf(t)
                && (LevelLoader.sLevelLoader.loadedLevel != 9 || t.floorTexture != 9);
        }
    }

    /// <summary>
    /// Checks if a critter can step from one tile to another based on corner heights along the shared edge.
    /// Uses PathStep to determine if the step is climbable.
    /// </summary>
    private bool CanStepBetweenTiles(Tile from, Tile to, Tile.EDirection dir)
    {
        if (from == null || to == null)
        {
            return false;
        }

        // Get corner heights for both tiles
        // Using member arrays to avoid allocations

        // Calculate direction offsets for GetFloorHeights
        int dx = to.x - from.x;
        int dy = to.y - from.y;

        if (from.movingPlatform != null)
        {
            fromHeights[0] = fromHeights[1] = fromHeights[2] = fromHeights[3] = from.movingPlatform.h;
        }
        else
        {
            // we're "on" this tile so don't need a direction (dx,dy)
            LevelLoader.sLevelLoader.GetFloorHeights(fromHeights, from.x, from.y, 0, 0, null);
        }
        if (to.movingPlatform != null)
        {
            toHeights[0] = toHeights[1] = toHeights[2] = toHeights[3] = to.movingPlatform.h;
        }
        else
        {
            // going to this tile, we want to pass the direction to the tile
            LevelLoader.sLevelLoader.GetFloorHeights(toHeights, to.x, to.y, dx, dy, null);
        }

        // A bridge is the floor of its tile for a walker, as in the original's path search: there a
        // standable object - COMOBJ byte 3 bit 1, which the bridge has - raises the tile's height to
        // the object's top, (z + COMOBJ height) / 8, and the tile's own terrain is not tested
        // (UW.EXE 0x163c2-0x16457 and 0x16499). Without it a walker never found a path over a bridge
        // across water, whose floor is many steps below the deck.
        if (movementType is not (EMovementType.Flying or EMovementType.Swimming))
        {
            RaiseToBridgeDeck(from, fromHeights);
            RaiseToBridgeDeck(to, toHeights);
        }

        // Map direction to edge corners
        int cornerDiff1, cornerDiff2;

        // Corner mapping: h[0]=SW, h[1]=SE, h[2]=NW, h[3]=NE
        switch (dir)
        {
        case Tile.EDirection.North:
            // Moving north: check from NW,NE vs to SW,SE
            cornerDiff1 = toHeights[0] - fromHeights[2];
            cornerDiff2 = toHeights[1] - fromHeights[3];
            break;
        case Tile.EDirection.East:
            // Moving east: check from NE,SE vs to NW,SW
            cornerDiff1 = toHeights[2] - fromHeights[3];
            cornerDiff2 = toHeights[0] - fromHeights[1];
            break;
        case Tile.EDirection.South:
            // Moving south: check from SW,SE vs to NW,NE
            cornerDiff1 = toHeights[2] - fromHeights[0];
            cornerDiff2 = toHeights[3] - fromHeights[1];
            break;
        case Tile.EDirection.West:
            // Moving west: check from NW,SW vs to NE,SE
            cornerDiff1 = toHeights[3] - fromHeights[2];
            cornerDiff2 = toHeights[1] - fromHeights[0];
            break;
        case Tile.EDirection.NorthEast:
            // Diagonal NE: check from NE vs to SW
            cornerDiff1 = cornerDiff2 = toHeights[0] - fromHeights[3];
            break;
        case Tile.EDirection.SouthEast:
            // Diagonal SE: check from SE vs to NW
            cornerDiff1 = cornerDiff2 = toHeights[2] - fromHeights[1];
            break;
        case Tile.EDirection.SouthWest:
            // Diagonal SW: check from SW vs to NE
            cornerDiff1 = cornerDiff2 = toHeights[3] - fromHeights[0];
            break;
        case Tile.EDirection.NorthWest:
            // Diagonal NW: check from NW vs to SE
            cornerDiff1 = cornerDiff2 = toHeights[1] - fromHeights[2];
            break;
        default:
            return false;
        }

        // Calculate maximum step height at each end of the edge
        float maxStepUp = Tile.yScale * Mathf.Max(cornerDiff1, cornerDiff2);

        // Calculate maximum drop height at each end of the edge
        float maxDrop = Tile.yScale * Mathf.Max(-cornerDiff1, -cornerDiff2);

        // Both ends must be within PathStep for steps up, and maxDropHeight for drops down
        // Fleeing characters can drop by maxDropHeight, others only by PathStep.
        // A flight's path is sought before its state is set (RunAway()), so fleePathing counts too.
        // Confused ones could too, while their wander followed a path; their drunken walk keeps off
        // a drop (DrunkMoveAllowed()), the user's test m. of mod 2050: they fell off ledges into lava.
        float stepUp = PathStep;
        bool canDropFar = fleePathing || state is EState.TurnToFlee or EState.Flee;
        float allowedDropHeight = canDropFar ? maxDropHeight : stepUp;
        return maxStepUp <= stepUp && maxDrop <= allowedDropHeight;
    }

    /// <summary>Raises the four corner heights of <paramref name="t"/> to the top of its bridge's deck, in floor units.</summary>
    private static void RaiseToBridgeDeck(Tile t, int[] heights)
    {
        if (t.bridge == null)
        {
            return;
        }

        int deck = (t.bridge.z + DataLoader.sDataLoader.comObjProps[(int)t.bridge.type].height) >> 3;
        for (int i = 0; i < heights.Length; ++i)
        {
            heights[i] = Mathf.Max(heights[i], deck);
        }
    }

    private List<Tile> GetValidNeighbours(Tile t, Tile home, int maxRange, Tile exclude)
    {
        List<Tile> neighbs = new List<Tile>();
        int[] xo = { 0, 1, 0, -1, 1, 1, -1, -1 };
        int[] yo = { 1, 0, -1, 0, 1, -1, -1, 1 };
        for (Tile.EDirection dir = Tile.EDirection.North; dir <= Tile.EDirection.NorthWest; ++dir)
        {
            if (!t.DirectionBlocked(dir))
            {
                int d = (int)dir;
                int px = xo[d];
                int py = yo[d];
                int nx = px + t.x;
                int ny = py + t.y;
                if (nx is >= 0 and <= 63 && ny is >= 0 and <= 63)
                {
                    Tile tn = LevelLoader.GetTile(nx, ny);
                    if (tn != exclude
                        && tn.type != 0 // wall
                        && (tn.door == null || tn.door.isOpen || (canOpenDoors && !tn.door.spiked && !tn.door.Locked(out _)))
                        && !tn.OppositeDirectionBlocked(dir)
                        && (movementType == EMovementType.Flying || CanStepBetweenTiles(t, tn, dir))
                        && CanTraverseTerrain(tn))
                    {
                        int dx = tn.x - home.x;
                        int dy = tn.y - home.y;
                        if (dir >= Tile.EDirection.NorthEast)
                        {
                            // diagonal, so check the step heights for the intermediate squares
                            Tile t1 = LevelLoader.GetTile(nx, t.y);
                            Tile t2 = LevelLoader.GetTile(t.x, ny);

                            // Determine directions for intermediate tiles
                            Tile.EDirection dir1 = (nx > t.x) ? Tile.EDirection.East : Tile.EDirection.West;
                            Tile.EDirection dir2 = (ny > t.y) ? Tile.EDirection.North : Tile.EDirection.South;

                            // Nor past a corner of ground it may not stand on: a walker cutting the corner
                            // of a pool slid into the water (mod 2140, 7 December 2026). The original's
                            // search steps only north, south, east and west, so it cuts no corner at all
                            // (UW.EXE 0x16d5b (flood_path, PATHFIND.C), PathingOffset).
                            if (t1 == null || t2 == null
                                || !CanStepBetweenTiles(t, t1, dir1)
                                || !CanStepBetweenTiles(t, t2, dir2)
                                || (movementType != EMovementType.Flying && (!CanTraverseTerrain(t1) || !CanTraverseTerrain(t2))))
                            {
                                continue;
                            }
                        }

                        if (dx * dx + dy * dy <= maxRange * maxRange)
                        {
                            neighbs.Add(tn);
                        }
                    }
                }
            }
        }

        return neighbs;
    }

    public bool TryStartConversation()
    {
        bool gotResponse = false;
        bool talkToRodrick = whoami is EWhoAmI.Rodrick;
        bool talkToTyball = whoami is EWhoAmI.Tyball;
        // The original's gate, UW.EXE 0x6e490 (TalkTo, CONVERSE.C): the golem, Rodrick and Tyball
        // always answer; no other creature that is hostile or sent to attack or flee from the
        // player (goals 5, 6 and 9 with the player as target), unless it is an ally, nor one with
        // whoami 255, the creatures that never talk; a creature waiting to talk (goal 10) always
        // answers.
        bool turnedOnPlayer = (goal is EGoal.AttackTarget5 or EGoal.FleeTarget or EGoal.AttackTarget9) && gtarg == 1;
        // A creature the player summoned never talks, nor trades: the user's rule of 5 December 2026.
        bool refuses = ((attitude == EAttitude.Hostile || turnedOnPlayer) && !playerAlly) || (int)whoami == 255 || summonedByPlayer;
        if (hp > 0 && !Magic.sMagic.IsSpellActive(Magic.ESpell.FreezeTime)
            && (!refuses || goal == EGoal.AwaitConversation || whoami is EWhoAmI.Golem || talkToRodrick || talkToTyball))
        {
            if (Conversations.StartConversation(this))
            {
                gotResponse = true;
                if (!talkToRodrick && !talkToTyball)
                {
                    SetState(EState.Converse);
                    frameIndex = 1;
                    frameTime = Random.Range(3.0f, 4.0f);
                }
            }
        }
        return gotResponse;
    }

    public override void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        if (!TryStartConversation())
        {
            Messages.Add(7, 1); // you get no response
        }
    }

    private bool AdvanceAnim(float frameDuration)
    {
        bool animOver = false;
        frameTime += WorldTime.DeltaTime;
        if (frameTime > frameDuration)
        {
            frameTime = 0.0f;
            ++frameIndex;

            if (frameIndex == crit.frameCount[slot] || crit.slots[slot, frameIndex] == null)
            {
                animOver = true;
                frameIndex = 0;
            }
        }

        return animOver;
    }

    static void fixScale(Transform t)
    {
        for (int i = 0; i < t.childCount; ++i)
        {
            Transform c = t.GetChild(i);
            c.localScale = Vector3.one;
            fixScale(c);
        }
    }

    protected void LateUpdate()
    {
        // Apply deferred animator restore after all Start() callbacks have run
        if (pendingAnimatorRestore && cachedAnimator != null && savedAnimatorStateHash != 0)
        {
            cachedAnimator.Play(savedAnimatorStateHash, 0, savedAnimatorNormalizedTime);
            cachedAnimator.speed = savedAnimatorSpeed;
            pendingAnimatorRestore = false;
        }

        // giant rats - bad animations require fixing
        if (type is EObjectType.GiantRatBrown or EObjectType.GiantRatGrey)
        {
            fixScale(gameObject.transform);
        }
    }

    public override bool IsDamageable()
    {
        return hp > 0;
    }

    // The pack alarm (UW.EXE 0x1c2d2, 0x1b8fa): the last creature the player struck, the attitude that
    // left it in, its race, its tile and level, and when, by PlayerData.gameTime. A level of -1 is no
    // alarm.
    private static Critter alarmStruck;
    private static EAttitude alarmAttitude;
    private static int alarmRace;
    private static Vector2Int alarmTile;
    private static int alarmLevel = -1;
    private static double alarmTime;

    // How long the alarm is heard: 0x200 units of the clock, 2 seconds of game time (UW.EXE 0x1ba71).
    private const double packAlarmSeconds = 2.0;

    /// <summary>
    /// Forgets the pack alarm. Called on entering a level, as the original does (UW.EXE 0x71713), and
    /// before a save is loaded: kept across a load, an alarm sounded later in the game it replaced would
    /// come back once the loaded game's clock reached it, and turn creatures on a player who did nothing.
    /// </summary>
    // How often the player's allies may stop being so: 24 world ticks of 21 seconds, in game time
    // (UW.EXE 0x2acbd, duration_check, PLAYTIME.C).
    private const double AllyFadeSeconds = 24 * 21;

    /// <summary>
    /// The fading of the player's allies, called every frame of play and by the sleep: every 24 world
    /// ticks each ally on the level stops being one, three times in four (UW.EXE 0x70b2e, yearly_checkup,
    /// CRITTIME.C), so an alliance lasts about seven minutes on average and half end at the first check.
    /// Its attitude then comes back by the user's rules (EndAlliance()); the original's stays as it was. The
    /// original asks only of the creatures active around the player; here of every one on
    /// the level, which the original clears anyway when the player comes back (EndAlliances()).
    /// </summary>
    public static void UpdateAllyFade()
    {
        LevelLoader loader = LevelLoader.sLevelLoader;
        int level = loader.loadedLevel;
        if (level < 1 || level >= loader.levels.Length || loader.levels[level] == null || !loader.sentPostLoadInitialize)
        {
            return;
        }

        PlayerData data = PlayerData.sData;
        if (data.allyFadeClock <= 0.0 || data.allyFadeClock > data.gameTime)
        {
            data.allyFadeClock = data.gameTime;
            return;
        }

        while (data.gameTime - data.allyFadeClock >= AllyFadeSeconds)
        {
            data.allyFadeClock += AllyFadeSeconds;
            // the objects in the world, those made in play included: summoned and spawned creatures have
            // no slot among the level's objects
            foreach (LevelObject obj in loader.levels[level].worldObj)
            {
                if (obj is Critter { playerAlly: true } critter && Random.Range(0, 4) != 1)
                {
                    critter.EndAlliance(ranItsCourse: true);
                }
            }
        }
    }

    /// <summary>
    /// No creature of the level is the player's ally any more: after a full sleep, and when he comes
    /// back to the level (UW.EXE 0x70c05, up_crit, CRITTIME.C).
    /// </summary>
    public static void EndAlliances(int level)
    {
        LevelLoader loader = LevelLoader.sLevelLoader;
        if (level < 1 || level >= loader.levels.Length || loader.levels[level] == null)
        {
            return;
        }

        foreach (LevelObject obj in loader.levels[level].worldObj)
        {
            if (obj is Critter critter)
            {
                critter.EndAlliance(ranItsCourse: true);
            }
        }
    }

    public static void ClearPackAlarm()
    {
        alarmLevel = -1;
        alarmStruck = null;
    }

    /// <summary>
    /// The player has struck this creature, with a blow, a missile or a spell, or swung at it and missed:
    /// for two seconds those of its race around it answer (HearPackAlarm()), at the attitude the attack
    /// left it in. The original records the fight when the attacker is the player and the blow lands
    /// (UW.EXE 0x1c2d2), and his missiles and spells count as his (UW.EXE 0x27ef1 and 0x35017). Called after
    /// TryDamage().
    /// </summary>
    public void StruckByPlayer()
    {
        // A blow that landed is answered: a miss or a taunt took nothing this frame.
        if (lastDamageFrame == Time.frameCount)
        {
            // An ally he strikes is his ally no longer, its attitude back with what the alliance cost it
            // (EndAlliance()), and answers as any creature does. The original keeps the mark and turns it on
            // him (UW.EXE 0x1b8fa, critter_mv, AI.C), so that the other allies, which join against the
            // creature he struck, could not hurt it (SidesFight()). His swing reaches an ally only when there
            // is nothing else to strike (WeaponBase.FindObjectToDamage()).
            if (playerAlly)
            {
                EndAlliance(ranItsCourse: false);
            }
            // His blow ends Confusion and Paralyze (UW.EXE 0x1b8fa, critter_mv, AI.C: last_hit 1 gives goal 5).
            if ((stats.Passive & 2) == 0)
            {
                EndMindSpells();
            }
            OffendedByPlayer();
            lastBlowByPlayer = true;
            Retaliate();
        }

        if (OutOfPackAlarm)
        {
            return;
        }

        alarmStruck = this;
        alarmAttitude = attitude;
        alarmRace = race;
        alarmTile = TileOf(transform.position);
        alarmLevel = LevelLoader.sLevelLoader.loadedLevel;
        alarmTime = PlayerData.sData.gameTime;
    }

    /// <summary>
    /// The pack alarm, at a perception tick (UW.EXE 0x1b8fa): within two seconds of the player striking
    /// a creature of its race, a creature nearer that one's tile than its alarm radius, in Manhattan
    /// tiles, turns hostile and knows where he is, so it comes for him. The radius is the low nibble of
    /// critterStats byte 0x1e, the hearing: 4 for a rotworm, 9 for a goblin, 14 for a cave bat. When the
    /// attack or the taunt left the one struck short of hostile (TakeOffence(), Taunted()), those it
    /// reaches only come down to its attitude: the user's rule, 12 October 2026. A player's ally within
    /// the same radius joins the fight instead, against the creature struck, whatever its race
    /// (AllyJoinsFight()).
    /// </summary>
    private void HearPackAlarm()
    {
        // A player's ally answers a blow on a creature of any race, and a loner ally too (UW.EXE 0x1b8fa,
        // critter_mv, AI.C: its clause for an ally asks neither).
        if (!perceptionTick || alarmLevel != LevelLoader.sLevelLoader.loadedLevel
            || ReferenceEquals(alarmStruck, this) || (race != alarmRace && !playerAlly))
        {
            return;
        }

        double since = PlayerData.sData.gameTime - alarmTime;
        if (since < 0.0 || since > packAlarmSeconds)
        {
            return;
        }

        // Bit 1 of byte 0x0a of its row: no reactions at all, the wisp's. One on its way home takes no
        // notice of the player.
        if ((stats.Passive & 2) != 0 || (OutOfPackAlarm && !playerAlly) || returningHome)
        {
            return;
        }

        Vector2Int ownTile = TileOf(transform.position);
        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        if (!Perception.WithinThinkingRange(playerTile.x - ownTile.x, playerTile.y - ownTile.y))
        {
            return;
        }

        if (Mathf.Abs(ownTile.x - alarmTile.x) + Mathf.Abs(ownTile.y - alarmTile.y) >= stats.Hearing)
        {
            return;
        }

        if (playerAlly)
        {
            AllyJoinsFight(alarmStruck);
            return;
        }

        // The original's kin clause gives goal 5 whatever the goal, so it ends Confusion and Paralyze
        // (UW.EXE 0x1b8fa, critter_mv, AI.C).
        EndMindSpells();

        // Short of hostile, those it reaches come down to the struck one's attitude and never go up: a
        // mellow creature upset leaves its hostile kin hostile, a friendly one made mellow its upset kin
        // upset. The user's rule, 12 October 2026.
        if (alarmAttitude != EAttitude.Hostile)
        {
            if (attitude > alarmAttitude)
            {
                attitude = alarmAttitude;
            }
            return;
        }

        // Hostile at once with the seen bit. The original also sends it to the fight's tile with goal
        // 5, whose chase then heads for the player's own tile; here the seen bit starts that chase.
        attitude = EAttitude.Hostile;
        awareOfPlayer = true;
    }

    /// <summary>
    /// A player's ally that heard him strike a creature attacks that creature, as the original's does
    /// for 0x200 clock units after the blow, within its hearing of the struck one's tile (UW.EXE 0x1b8fa,
    /// critter_mv, AI.C, from what UW.EXE 0x1c2d2, damage_critter, records of the player's blows); the
    /// pack alarm carries the same record (HearPackAlarm()). It keeps its attitude: the original also
    /// makes it hostile and aware of the player, so that once its target is dead it attacks him.
    /// </summary>
    private void AllyJoinsFight(Critter struck)
    {
        if (struck == null || struck == this || struck.hp <= 0 || struck.playerAlly || attackTarget == struck)
        {
            return;
        }

        // A confused or paralysed ally comes to itself: the original's clause for an ally gives it goal 5
        // whatever its goal (UW.EXE 0x1b8fa, critter_mv, AI.C).
        EndMindSpells();
        SetTarget(struck);
        allyFought = true;
        EngageTarget();
    }

    /// <summary>
    /// Another creature's blow, missile or burst has hurt this one. Across the ally divide it is
    /// answered: an ally attacks whoever struck it, and a creature struck by an ally attacks the ally,
    /// even one that was fighting the player, until one of the two is dead. Two creatures on the same side
    /// take no notice. The original's decider answers the last attacker when it is the player, when the one
    /// struck is an ally, or when the attacker is (UW.EXE 0x1b8fa, critter_mv, AI.C); the player's blows are
    /// answered in StruckByPlayer().
    /// </summary>
    public void StruckByCreature(Critter attacker)
    {
        if (attacker == null || attacker == this || hp <= 0 || attacker.hp <= 0 || attacker.playerAlly == playerAlly
            || (stats.Passive & 2) != 0 || attackTarget == attacker)
        {
            return;
        }

        // A blow across the ally divide ends Confusion and Paralyze, as the original's last attacker does
        // when the ally bit is on either side (UW.EXE 0x1b8fa, critter_mv, AI.C).
        EndMindSpells();
        SetTarget(attacker);
        if (playerAlly)
        {
            allyFought = true;
        }
        EngageTarget();
    }

    /// <summary>
    /// Whether this creature's melee blow can land on the victim: never on one of its own side, the
    /// player's allies on one side and every other creature on the other (UW.EXE 0x251ac, do_attack,
    /// COMBAT.C). Missiles have no such test in the original (UW.EXE 0x258cf, missile_thwack).
    /// </summary>
    private bool SidesFight(Critter victim)
    {
        return victim == null || victim.playerAlly != playerAlly;
    }

    /// <summary>
    /// A creature given a target while resting or wandering goes to idle, which takes it to the target;
    /// one already in a fight's states turns to the new target there.
    /// </summary>
    private void EngageTarget()
    {
        if (state is EState.Idle or EState.Fidget or EState.Wander or EState.TurnToWander or EState.Crouch)
        {
            returningHome = false;
            SetState(EState.Idle);
        }
    }

    // Where the player's blow about to be spent landed, for the blood; see MarkNextBlow().
    private EBodyPart? nextBlowPart;
    private Vector3 nextBlowPoint;

    // What the next blow bleeds, when it is not the creature's own blood, and its colour; see MarkNextSplat().
    private EParticleType? nextBlowSplat;
    private Color? nextBlowTint;

    /// <summary>
    /// Says where the player's blow that TryDamage() is about to take landed, so that the blood
    /// shows there (<see cref="Utils.CreateSplats(Critter, EParticleType, int, EBodyPart?, Vector3)"/>).
    /// It is spent by that one call; anything else that hurts the creature bleeds from its middle.
    /// </summary>
    public void MarkNextBlow(EBodyPart part, Vector3 point)
    {
        nextBlowPart = part;
        nextBlowPoint = point;
    }

    /// <summary>
    /// Says what the next blow TryDamage() takes bleeds, and in what colour, whatever the creature's
    /// own blood: the Poison spell's is a sickly yellow. Spent by that one call, like <see cref="MarkNextBlow"/>.
    /// </summary>
    public void MarkNextSplat(EParticleType splat, Color tint)
    {
        nextBlowSplat = splat;
        nextBlowTint = tint;
    }

    /// <summary>
    /// A blow that nobody struck, the Rune of Warding's: the same as any other, but a creature it
    /// kills pays no experience, since no StruckByPlayer() follows it.
    /// </summary>
    /// <remarks>
    /// In the original the ward trap's damage goes through the damage gate with no attacker
    /// (UW.EXE 0x847aa -> 0x73e22 -> 0x25f0a), so the attacker's index is 0 and a kill pays no
    /// experience (0x1c376-0x1c3d8).
    /// </remarks>
    public void TryDamageWithoutAttacker(int damage, int mask)
    {
        TryDamage(damage, Skills.ESkillTestResult.Success, mask);
    }

    public override void TryDamage(int damage, Skills.ESkillTestResult result)
    {
        // Easy mode: increase damage done to enemies by 3/2. Kweepa's choice, not the original's: there
        // Easy gives +7 to the attack score and halves what the player takes (UW.EXE 0x2544d
        // DoPlayerWeapon and 0x24e4a do_damage, COMBAT.C), and nothing more; kept so that fights on
        // Easy stay short.
        if (PlayerData.sData.easy)
        {
            damage = damage * 3 / 2;
        }
        hp -= damage;
        // whoever struck it; the player's blows say so afterwards, in StruckByPlayer()
        lastBlowByPlayer = false;

        EParticleType particleType = nextBlowSplat ?? Utils.MapRemainsToParticleType(stats.Remains, blood);
        Utils.CreateSplats(this, particleType, damage, nextBlowPart, nextBlowPoint, nextBlowTint);
        nextBlowPart = null;
        nextBlowSplat = null;
        nextBlowTint = null;

        // What the blow took counts toward the answer to the next of the player's (Retaliate()),
        // whatever did the harm, as in the original (UW.EXE 0x1c2d2 adds to byte@0x11).
        pendingDamage += damage;
        lastDamageFrame = Time.frameCount;
        lastDamageTaken = damage;

        // A critical blow makes the creature flinch and lose the swing it was making. Ours: the
        // original has no flinch, and a creature hit mid-swing still strikes (UW.EXE 0x1c2d2 writes
        // no action or phase). A creature's critical on the player costs the player his charge in
        // return (PlayerObject.DamageFromBlow()).
        // Once a flinch has cost it a swing, it does not flinch again until it has thrown its next
        // blow or shot (flinchSpent): a player whose blows are nearly all critical would otherwise
        // keep it flinching and never let it strike back.
        bool flinching = false;
        if (result == Skills.ESkillTestResult.CriticalSuccess && hp > 0 && !returningHome && !flinchSpent)
        {
            if (cachedAnimator != null && cachedAnimator.HasState(0, Animator.StringToHash("Flinch")))
            {
                SetState(EState.Flinch);
                flinching = true;
                flinchSpent = true;
            }
        }

        if (result == Skills.ESkillTestResult.CriticalSuccess && hp > 0)
        {
            PlayCriticalCry(flinching);
        }

        if (!flinching && !returningHome && state is EState.Wander or EState.TurnToWander or EState.Approach or EState.TurnToApproach)
        {
            SetState(EState.Idle);
        }

        if (eyeGlowRenderer != null)
        {
            float fractionalHealthRemaining = (float)hp / originalHp;
            int index = Math.Clamp((int)(3.0f * (1.0f - fractionalHealthRemaining)), 0, 2);
            Color color = eyeColors[index];
            // set the eye emission color
            foreach (Material m in eyeGlowRenderer.materials)
            {
                m.SetColor(emissionColorPropertyId, color);
            }
        }
    }

    /// <summary>
    /// What a blow, missile or spell of the player's that landed does besides the damage, called by
    /// StruckByPlayer() right after TryDamage(): the creature takes offence (TakeOffence()), knows where he
    /// is, starts the fight's music, ends a pacifist game, and its health shows in the eyes on the HUD.
    /// Harm from anything else - a creature's blow, missile or spell, the Rune of Warding - does none of
    /// it: in the original only the player's blows turn a creature on him (UW.EXE 0x1b8fa (critter_mv,
    /// AI.C), whose answer to a blow is taken when its last attacker is the player, or when either side
    /// is a player's ally), and the health is shown only for his (UW.EXE 0x24e4a (do_damage, COMBAT.C)).
    /// Public for the orb's blow on Tyball, the player's doing with no blow to answer.
    /// </summary>
    public void OffendedByPlayer()
    {
        int damage = lastDamageTaken;
        CritterHealthDisplay.CritterDamaged(hp / (float)originalHp);

        TakeOffence(damage);

        // A blow tells where the player is (the seen bit, UW.EXE 0x1bc38). On its way home after a
        // chase at the edge of its reach it does not turn (RunHome()). Out of his reach, it looks for
        // cover again, and runs if it finds none (MoveWhileBlocked()).
        if (!returningHome)
        {
            awareOfPlayer = true;
            chaseBlocked = false;
            inCover = false;
            noCoverFound = false;
            dodgeAfterBlow = true;
        }

        if (attitude == EAttitude.Hostile || goal == EGoal.AttackTarget5)
        {
            // Not for a body, and not for the blow that kills: the death that follows is the
            // victory's to announce, and a fight started on it would be one with nobody in it.
            if (hp > 0)
            {
                Music.InCombat(this);
            }
        }

        if (whoami is not EWhoAmI.Tyball and not EWhoAmI.Golem and not EWhoAmI.Rodrick)
        {
            PlayerData.sData.pacifistStopped = true;
        }

        // Five seconds of knowing where the player is from the last blow, not five more for each one:
        // added up, a long exchange left a fleeing creature unable to lose him for half a minute.
        damagedTimer = Mathf.Max(damagedTimer, 5.0f);
    }

    /// <summary>
    /// A swing at the creature that did it no harm, a miss or a blow its armour took whole. Facing the
    /// player, it notices; and when the swing gives offence it is taken as a scratch (TakeOffence())
    /// and sounds the pack alarm at the attitude it leaves. WeaponBase.Attack() decides which misses
    /// give offence; a harmless blow has given its own in OffendedByPlayer().
    /// </summary>
    public void ReactToMissedAttack(bool offends)
    {
        // Check if facing player
        Vector3 playerPos = PlayerObject.Player.transform.position;
        Vector3 dir = (playerPos - transform.position).normalized;
        float dot = Vector3.Dot(dir, transform.forward);

        if (dot > 0.0f) // Facing player
        {
            if (offends)
            {
                TakeOffence(0);
                if (attitude == EAttitude.Hostile)
                {
                    Music.InCombat(this);
                }
                StruckByPlayer();
            }
            damagedTimer = Mathf.Max(damagedTimer, 2.0f); // Shorter than actual damage, and not added up
        }
    }

    // How near, in front of the player, a charged swing at nothing taunts a creature: two tiles, and
    // within 45 degrees of where he looks. The cache is for TauntInFront().
    private const float tauntTiles = 2.0f;
    private const float tauntHalfAngle = 45.0f;
    private static readonly Collider[] tauntOverlapCache = new Collider[16];

    // No taunt while a hostile creature that knows of the player is this near him, in tiles.
    private const float tauntFightTiles = 3.0f;

    /// <summary>
    /// A charged swing at nothing, the cursor at least red, taunts every creature in front of the
    /// player within two tiles that he can see and that faces him (Taunted()). Ours, the user's rule of
    /// 12 October 2026: the original has no such thing. Not in a fight (InFightNearPlayer()): there a
    /// swing finds nothing when its enemy steps back, and a friendly creature standing by was taunted.
    /// </summary>
    public static void TauntInFront()
    {
        PlayerObject player = PlayerObject.Player;
        if (InFightNearPlayer(player))
        {
            return;
        }

        Vector3 eye = player.mainCamera!.transform.position;
        Vector3 look = player.mainCamera.transform.forward;
        look.y = 0.0f;
        if (look.sqrMagnitude < 0.0001f)
        {
            return;
        }
        look.Normalize();

        float reach = tauntTiles * Tile.xzScale;
        float minDot = Mathf.Cos(tauntHalfAngle * Mathf.Deg2Rad);
        int count = Physics.OverlapSphereNonAlloc(player.transform.position, reach, tauntOverlapCache,
            1 << LayerMask.NameToLayer("Characters"));
        for (int i = 0; i < count; i++)
        {
            if (tauntOverlapCache[i] is not CharacterController cc)
            {
                continue;
            }

            Critter critter = cc.transform.root.GetComponent<Critter>();
            if (critter == null)
            {
                continue;
            }

            Vector3 apart = critter.transform.position - player.transform.position;
            apart.y = 0.0f;
            if (apart.magnitude > reach || apart.sqrMagnitude < 0.0001f
                || Vector3.Dot(look, apart.normalized) < minDot
                || Vector3.Dot(critter.transform.forward, -apart.normalized) <= 0.0f)
            {
                continue;
            }

            Vector3 centre = cc.transform.TransformPoint(cc.center);
            Vector3 ray = centre - eye;
            if (Physics.Raycast(eye, ray, ray.magnitude, LayerMasks.EnvironmentAndCeiling))
            {
                continue;
            }

            critter.Taunted();
        }
    }

    /// <summary>
    /// A hostile creature alive that knows of the player is within three tiles of him, across the floor:
    /// he is in a fight, and a swing at nothing is a swing at it, not a taunt. The user's rule of 13 October 2026.
    /// </summary>
    private static bool InFightNearPlayer(PlayerObject player)
    {
        float reach = tauntFightTiles * Tile.xzScale;
        int count = Physics.OverlapSphereNonAlloc(player.transform.position, reach, tauntOverlapCache,
            1 << LayerMask.NameToLayer("Characters"));
        for (int i = 0; i < count; i++)
        {
            if (tauntOverlapCache[i] is not CharacterController cc)
            {
                continue;
            }

            Critter critter = cc.transform.root.GetComponent<Critter>();
            if (critter == null || critter.hp <= 0 || critter.attitude != EAttitude.Hostile || !critter.awareOfPlayer)
            {
                continue;
            }

            Vector3 apart = critter.transform.position - player.transform.position;
            apart.y = 0.0f;
            if (apart.magnitude <= reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The creature has seen the player swing at it with nothing to hit: one step down in attitude, so
    /// that taunting it long enough makes it hostile, and the pack alarm at the attitude it is left in,
    /// so its kin around it go the same way. A hostile creature has nothing left to lose.
    /// </summary>
    private void Taunted()
    {
        if (attitude == EAttitude.Hostile || hp <= 0 || playerAlly)
        {
            return;
        }

        --attitude;
        if (attitude == EAttitude.Hostile)
        {
            PlayAlertSound();
        }
        StruckByPlayer();
    }

    /// <summary>
    /// Kweepa's two steps, so that a stray swing does not turn a whole camp: a scratch, under a fifth
    /// of the creature's full hit points, upsets it, and a second scratch on an upset creature or a
    /// real blow makes it hostile. The user's rule, 12 October 2026; the original makes it hostile at
    /// the first blow, in the retaliation of UW.EXE 0x1b8fa.
    /// </summary>
    private void TakeOffence(int damage)
    {
        if (attitude == EAttitude.Hostile)
        {
            return;
        }

        attitude = damage * 5 < originalHp && attitude > EAttitude.Upset ? EAttitude.Upset : EAttitude.Hostile;
        if (attitude == EAttitude.Hostile)
        {
            PlayAlertSound();
        }
    }

    /// <summary>The Cause Fear spell and the tremor: the creature runs, whatever its courage (UW.EXE 0x34d2f gives goal 6).</summary>
    public void CreateFear()
    {
        StartFlight();
    }

    /// <summary>
    /// The answer to a blow of the player's that landed, as the original's decider gives it when its
    /// last attacker is set (UW.EXE 0x1b8fa, 0x1bb47-0x1bd3e). From more than a tile away a creature
    /// that cannot answer at range, or stands where magic is forbidden, is provoked: it chases with no
    /// leash and never runs again while the player stays on the level. Otherwise a provoked creature
    /// fights, a cornered one fights (goal 9), and any other takes the morale roll (Morale.Flees(),
    /// 0x1c033) on the damage taken since it last answered: it runs, or it fights. Only a creature the
    /// blow left hostile rolls, the user's rule of 13 October 2026: a light blow that only upsets it
    /// (TakeOffence()) is no fight yet; but any hit from afar provokes, as the original's makes it
    /// hostile first. One with no reactions at all, bit 1 of its row's byte 0x0a,
    /// the wisp's, skips it as in the original (0x1ba02).
    /// </summary>
    private void Retaliate()
    {
        int damage = pendingDamage;
        pendingDamage = 0;
        if (hp <= 0 || returningHome || playerAlly || (stats.Passive & 2) != 0)
        {
            return;
        }

        // Provoked by any hit from afar, before the hostility and the damage are asked: the original
        // makes the creature hostile at once, so a first light hit from a distance, which here only
        // upsets it (TakeOffence()), must not leave it free to run once a later blow angers it.
        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        Vector2Int ownTile = TileOf(transform.position);
        int dx = playerTile.x - ownTile.x;
        int dy = playerTile.y - ownTile.y;
        Tile here = LevelLoader.GetTile(ownTile.x, ownTile.y);
        if (dx * dx + dy * dy > 2 && (!stats.AnswersAtRange || (here != null && here.NoMagic)))
        {
            provokedFromRange = true;
        }

        if (damage <= 0 || attitude != EAttitude.Hostile)
        {
            return;
        }

        if (provokedFromRange || cornered)
        {
            Fight();
        }
        else if (Morale.Flees(stats.AvgHit, hp, stats.Courage, damage, Random.Range(0, Morale.RollRange)))
        {
            StartFlight();
        }
        else
        {
            Fight();
        }
    }

    /// <summary>The creature stops running, if it was, and fights: the original's goal 5 or 9.</summary>
    private void Fight()
    {
        afraid = false;
        if (state is EState.TurnToFlee or EState.Flee)
        {
            SetState(EState.Idle);
        }
    }

    /// <summary>
    /// The creature runs from the player, and stays afraid of him once it calms down: whenever it
    /// notices him again it runs again, with no roll (FleesOnNotice()), the user's choice of 13 October
    /// 2026. In the original a flight is a goal, 6, that nothing but a blow, a corner or the target's
    /// death ends (UW.EXE 0x1a0aa). A creature in the middle of a flinch runs when it ends.
    /// </summary>
    private void StartFlight()
    {
        afraid = true;
        fleeLostPlayer = false;
        if (state != EState.Flinch)
        {
            RunAway();
        }
    }

    /// <summary>
    /// Picks a place away from the player and runs there: the farthest of FindFleePoint()'s three, by a
    /// path that may go anywhere on the level, not only within the creature's range of home. When there
    /// is no way to get farther from him and he is within three tiles, the creature is cornered, as the
    /// original's is when it is blocked that close (UW.EXE 0x1a0aa); farther off it waits and tries
    /// again at its next perception tick.
    /// </summary>
    private void RunAway()
    {
        Vector3 player = PlayerObject.Player.transform.position;
        Vector3 fromPlayer = transform.position - player;
        fromPlayer.y = 0.0f;

        fleePathing = true;
        Tile fleeTile = FindFleePoint();
        List<Vector3> away = null;
        if (fleeTile != null)
        {
            Vector3 toEnd = fleeTile.GetCenter() - player;
            toEnd.y = 0.0f;
            if (toEnd.magnitude > fromPlayer.magnitude)
            {
                Vector3 targetCenter = fleeTile.GetCenter();
                if (movementType == EMovementType.Flying)
                {
                    targetCenter.y += 1.5f;
                }

                GetPath(out away, transform.position, targetCenter);
            }
        }
        fleePathing = false;

        if (away != null && away.Count > 0)
        {
            path = away;
            wallRubTime = 0.0f;
            if (state is not (EState.TurnToFlee or EState.Flee))
            {
                // A new flight: it may back off once (the Flee state).
                backOffLeft = -1.0f;
            }
            if (state != EState.Flee)
            {
                SetState(EState.TurnToFlee);
            }
        }
        else if (PlayerWithinTiles(3.0f))
        {
            Corner();
        }
        else if (state is EState.TurnToFlee or EState.Flee)
        {
            SetState(EState.Idle);
        }
    }

    /// <summary>
    /// Cornered: bit 4 of byte@0x19, goal 9 (UW.EXE 0x1a0aa, 0x19f76). Until the player leaves the
    /// level the creature fights when he comes within a tile and a half, holds its ground facing him
    /// within two, and runs when he is farther (FleesOnNotice()); a blow no longer makes it roll.
    /// </summary>
    private void Corner()
    {
        cornered = true;
        if (state is EState.TurnToFlee or EState.Flee)
        {
            SetState(EState.Idle);
        }
    }

    /// <summary>
    /// What a creature that has fled does on noticing the player, in place of coming for him. A
    /// cornered one fights within a tile and a half, or when it can shoot him, holds its ground facing
    /// him within two tiles and runs when he is farther; an afraid one runs. The run starts on a
    /// perception tick, so the paths are not sought on every frame.
    /// </summary>
    /// <returns>Whether it does not come for him.</returns>
    private bool FleesOnNotice()
    {
        if (cornered)
        {
            if (PlayerWithinTiles(1.5f) || CanDoProjectileAttack(0.0f))
            {
                return false;
            }

            if (PlayerWithinTiles(2.0f))
            {
                TurnTo(PlayerObject.Player.transform.position, combatTurnSpeed, 5.0f);
                return true;
            }
        }

        if (perceptionTick)
        {
            RunAway();
        }
        return true;
    }

    /// <summary>
    /// A fleeing creature, at each perception tick. Next to the player, one with a courage of 8 or more
    /// turns to fight one tick in 256, as the original's does (UW.EXE 0x1a167). Otherwise it calms
    /// down once it could no longer perceive him were it facing him - mod 170's perception whole, his
    /// noise, Sneak, light and line of sight with it - and has run two tiles more: the user's rule of
    /// 13 October 2026, where the original's flight never ends. The two tiles show the fear, and keep a
    /// creature with poor senses from stopping at once. Calm, it walks back to its home, and a free
    /// wanderer stays where it is (CalmDown()).
    /// </summary>
    private void UpdateFlight()
    {
        if (PlayerAdjacent() && stats.Courage >= 8 && Random.Range(0, 256) == 0)
        {
            Corner();
            return;
        }

        if (PerceivePlayer(assumeFacing: true) != Perception.EResult.Lost)
        {
            fleeLostPlayer = false;
            return;
        }

        if (!fleeLostPlayer)
        {
            fleeLostPlayer = true;
            fleeLostAt = transform.position;
            return;
        }

        Vector3 run = transform.position - fleeLostAt;
        run.y = 0.0f;
        if (run.magnitude >= CalmDownTiles * Tile.xzScale)
        {
            CalmDown();
        }
    }

    // How far a fleeing creature runs on after it has lost the player: the user's rule of 13 October 2026.
    private const float CalmDownTiles = 2.0f;

    /// <summary>The flight ends: the creature walks home, or a free wanderer (goal 2) stays where it is.</summary>
    private void CalmDown()
    {
        fleeLostPlayer = false;

        // It has lost the player: beyond the ten tiles of thinking range a loss does not clear the seen
        // bit (PerceivePlayer()), and an afraid creature that still knew of him would run at once again.
        awareOfPlayer = false;
        alertedByPlayer = false;
        hasPlayedAlertForCurrentDetection = false;
        hasStartedAlertMusicForCurrentDetection = false;
        Tile home = LevelLoader.GetTile(xhome, yhome);
        if (goal != EGoal.Wander2 && home != null && TileOf(transform.position) != new Vector2Int(xhome, yhome))
        {
            GetPath(out List<Vector3> toHome, transform.position, AdjustWanderPoint(home), mayCrossLava: false);
            if (toHome.Count > 0)
            {
                path = toHome;
                SetState(EState.TurnToWander);
                return;
            }
        }

        SetState(EState.Idle);
    }

    /// <summary>
    /// Whether the player is on the creature's tile or one of the eight around it, within 1.5 m of its
    /// height: the original's test for a target in contact (UW.EXE 0x1a13d, d² <= 3 on whole tiles and
    /// a height within 16).
    /// </summary>
    private bool PlayerAdjacent()
    {
        Vector3 player = PlayerObject.Player.transform.position;
        Vector2Int playerTile = TileOf(player);
        Vector2Int ownTile = TileOf(transform.position);
        return Mathf.Abs(playerTile.x - ownTile.x) <= 1 && Mathf.Abs(playerTile.y - ownTile.y) <= 1
            && Mathf.Abs(player.y - transform.position.y) < 2.0f * Tile.yScale;
    }

    /// <summary>
    /// The speed a fleeing creature backs off at when the player is next to it, facing him: half its
    /// walk in the original's units, <c>(critterStats byte 0x0b + 1) / 2</c> (UW.EXE 0x1a237 (crit_flee,
    /// AI.C)), CreatureSpeedUnit each, as the combat step makes its own (TryStartCombatStep()): a
    /// goblin's walk of 4 backs off at 2 units, 1.1 m/s.
    /// </summary>
    private float BackOffSpeed => (stats.WalkSpeed + 1) / 2 * CreatureSpeedUnit;

    /// <summary>
    /// Whether the creature bleeds, by the splats its stats row gives it: blood or a pool of it,
    /// rather than sparks, dust or wood. The Poison spell hurts only these - our rule, not the
    /// original's, which spares only those that resist poison, the ghosts and the Slasher of Veils.
    /// It is the same set as the original's blood byte (UW.EXE 0x24f55).
    /// </summary>
    public bool Bleeds => Utils.MapRemainsToParticleType(stats.Remains, blood) is EParticleType.BloodSplat or EParticleType.PoisonSplat;

    /// <summary>
    /// Whether taking an object with this owner field can still anger anyone: not when it has no
    /// owner, nor when the owner is 13 (the whole field, not the race bits) once quest variable 32 is
    /// 3 or more (UW.EXE 0x7179b, critter_get_told, CRITTIME.C). The original does not clear those
    /// owners; it ignores the theft.
    /// </summary>
    public static bool TheftMatters(int owner)
    {
        return owner != 0
               && !(owner == 13 && PlayerData.GetQuestFlag(EQuestFlag.KnightOfCrux) >= 3);
    }

    /// <summary>
    /// The original's theft check (UW.EXE 0x7193c, its area walk 0x34d67 and the callback 0x71727):
    /// a creature of the owner's race takes the theft personally when it is within its own radius
    /// and can see the place. Run when the player takes an owned object, and by the do trap of
    /// quality 5 when a goblin door of level 1 is opened.
    /// </summary>
    /// <remarks>
    /// The original walks the 16 x 16 tiles from 7 before the point's tile to 8 after it, column by
    /// column, and stops after 20 creatures. For each creature of the race (critterStats byte 9 ==
    /// owner &amp; 31): one deaf to the pack alarm (object byte 0xa bit 7) only when the owner has bit
    /// 5, a rule that follows honourDeafToPackAlarm, off, as the pack alarm does; the knights (race
    /// 13) not once quest variable 32 is 3 or more (0x7179b); the distance in whole tiles, each axis
    /// cut toward zero, squared, at most the square of the high nibble of critterStats byte 0x1e (9
    /// tiles for a green goblin, 7 for a gray one); a line of sight from its eye to the point
    /// (0x17671), over walls and floors only, so a door does not stop it here.
    /// Then its attitude goes one step down, never below hostile (0x718eb), and the scroll says so
    /// by the new attitude, a creature already hostile included (block 1, 225-227).
    ///
    /// Ours: the creature turns to the player for half a second (theftDetectedTimer) and growls
    /// when it turns hostile, and nothing is noticed under Freeze Time.
    /// </remarks>
    /// <param name="owner">The object's owner field, six bits.</param>
    /// <param name="point">Where the theft is seen: its x and z for the distance, the whole point
    /// for the line of sight.</param>
    public static void TheftCheck(int owner, Vector3 point)
    {
        if (!TheftMatters(owner) || Magic.sMagic.IsSpellActive(Magic.ESpell.FreezeTime))
        {
            return;
        }

        int ownerRace = owner & 31;
        int tileX = Tile.GetTileX(point.x);
        int tileY = Tile.GetTileY(point.z);
        List<Critter> reached = new List<Critter>();
        foreach (Critter critter in FindObjectsByType<Critter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector2Int tile = TileOf(critter.transform.position);
            if (critter.hp <= 0
                || critter.race != ownerRace
                || tile.x < tileX - 7 || tile.x > tileX + 8
                || tile.y < tileY - 7 || tile.y > tileY + 8
                || (critter.OutOfPackAlarm && (owner & 32) == 0)
                || (owner == 32 && !critter.OutOfPackAlarm))
            {
                continue;
            }

            int dx = (int)((critter.transform.position.x - point.x) / Tile.xzScale);
            int dy = (int)((critter.transform.position.z - point.z) / Tile.xzScale);
            int radius = critter.stats.TheftDetectionRange;
            if (dx * dx + dy * dy <= radius * radius && critter.SeesPointOverWalls(point))
            {
                reached.Add(critter);
            }
        }

        // The original's order: column by column, then along each column.
        reached.Sort((a, b) =>
        {
            Vector2Int ta = TileOf(a.transform.position);
            Vector2Int tb = TileOf(b.transform.position);
            return ta.x != tb.x ? ta.x.CompareTo(tb.x) : ta.y.CompareTo(tb.y);
        });

        for (int i = 0; i < reached.Count && i < 20; ++i)
        {
            reached[i].NoticeTheft();
        }
    }

    private void NoticeTheft()
    {
        // Set timer to interrupt wander state
        theftDetectedTimer = 0.5f;

        string name = GetLookName();
        if (playerAlly)
        {
            // An ally stays one, and the step down waits for the alliance's end (EndAlliance()): the user's
            // rule of 5 December 2026. The original lowers the attitude of an ally as of anyone (UW.EXE 0x71727).
            if (allyAttitudeBefore > EAttitude.Hostile)
            {
                --allyAttitudeBefore;
            }
            string noted = $"{name}{StringLoader.GetString(1, 225 + (int)allyAttitudeBefore)}";
            Messages.Add(char.ToUpper(noted[0]) + noted.Substring(1));
            return;
        }

        bool wasHostile = attitude == EAttitude.Hostile;
        if (!wasHostile)
        {
            --attitude;
        }

        string msg = $"{name}{StringLoader.GetString(1, 225 + (int)attitude)}";
        msg = char.ToUpper(msg[0]) + msg.Substring(1);
        Messages.Add(msg);

        if (!wasHostile && attitude == EAttitude.Hostile)
        {
            PlayAlertSound();
        }
    }

    /// <summary>
    /// Whether nothing of the level's walls, floors and ceilings stands between this creature's eye
    /// and <paramref name="point"/>. Doors are looked through, as by the original's line of sight
    /// (UW.EXE 0x17671), which tests no object.
    /// </summary>
    private bool SeesPointOverWalls(Vector3 point)
    {
        if (cachedCharacterController == null)
        {
            return false;
        }

        Vector3 eye = transform.TransformPoint(cachedCharacterController.center)
                      + 0.4f * cachedCharacterController.height * Vector3.up;
        Vector3 ray = point - eye;
        int count = Physics.RaycastNonAlloc(eye, ray.normalized, theftSightHits, ray.magnitude, LayerMasks.EnvironmentAndCeiling,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; ++i)
        {
            if (theftSightHits[i].collider.GetComponentInParent<Door>() == null)
            {
                return false;
            }
        }

        return true;
    }

    private static readonly RaycastHit[] theftSightHits = new RaycastHit[16];

    /// <summary>
    /// What this blow gains for landing on the target's back, 0 to 4.
    /// </summary>
    /// <remarks>
    /// The original works it out once per blow, before the roll, and spends it on the score and
    /// on the damage (UW.EXE 0x25158). It reads the two facings out of the attacker's and the
    /// target's own records, so the same call serves a creature swinging at the player and the
    /// player swinging back.
    /// </remarks>
    int CalcFlankingBonus()
    {
        Transform targetTransform = attackTarget == null
            ? PlayerObject.Player.transform
            : attackTarget.transform;
        return Utils.CalcFlankingBonus(transform, targetTransform);
    }

    /// <summary>
    /// Where the swing starts: in one of three bands of the creature's own height, drawn out of
    /// nine as the original does (rand() % 9, then / 3, at 0x259ee and 0x248db). It sweeps
    /// <see cref="Utils.SwingSpan"/> up from there, lands only on what that overlaps
    /// (<see cref="SwingReachesTarget"/>), and is judged at the middle of it
    /// (<see cref="Utils.GetSwingMiddle"/>), which the original compares against the target's
    /// extent to pick a body part (UW.EXE 0x2441a).
    ///
    /// Drawn among the bands whose swing meets the target, when some do and some do not: ours, the
    /// user's choice of 28 December 2026. The original draws among all three whatever the heights
    /// (UW.EXE 0x24876 (resolve_attack, COMBAT.C)), so a goblin under a ledge three floor steps high
    /// throws one blow in three under the player's feet; he saw it on a ledge two and three steps
    /// up and found that a creature trying a blow that cannot land makes no sense. The same holds
    /// for a target below, missed by the high swings. With all three meeting it, or none, the draw
    /// is the original's.
    /// </summary>
    private float GetSwingBase()
    {
        CharacterController body = cachedCharacterController;
        if (body == null)
        {
            return transform.position.y;
        }

        GetBody(out float feet, out float top);
        int meeting = 0;
        if (!IsAirborne())
        {
            for (int i = 0; i < 3; ++i)
            {
                if (SwingReachesTarget(feet + (top - feet) * i / 3.0f))
                {
                    ++meeting;
                }
            }
        }

        int band = Random.Range(0, 9) / 3;
        if (meeting is 1 or 2)
        {
            // the pick-th of the bands that meet it
            int pick = Random.Range(0, meeting);
            for (band = 0; band < 3; ++band)
            {
                if (SwingReachesTarget(feet + (top - feet) * band / 3.0f) && pick-- == 0)
                {
                    break;
                }
            }
        }
        return feet + (top - feet) * band / 3.0f;
    }

    /// <summary>
    /// Where this creature's body goes up and down: its capsule, measured as
    /// PlayerObject.KeepOutOfCreatures() does.
    /// </summary>
    public void GetBody(out float feet, out float top)
    {
        CharacterController body = cachedCharacterController;
        float bodyHeight = GetBodyHeight();
        feet = body != null ? transform.TransformPoint(body.center).y - 0.5f * bodyHeight : transform.position.y;
        top = feet + bodyHeight;
    }

    /// <summary>
    /// Whether a swing starting at <paramref name="swingBase"/> meets the one this creature
    /// attacks. In the original a creature's blow, like the player's, lands only on what its span
    /// overlaps in height (UW.EXE 0x2934f, on the same chain for both, 0x259ee -> 0x251ac ->
    /// 0x24876), so a player floating over its highest swing is out of its reach, and one between
    /// its swings is reached by the higher ones only.
    /// </summary>
    private bool SwingReachesTarget(float swingBase)
    {
        float feet;
        float top;
        if (attackTarget == null)
        {
            PlayerObject.Player.GetBody(out feet, out top);
        }
        else
        {
            attackTarget.GetBody(out feet, out top);
        }

        return Utils.SwingReaches(swingBase, feet, top);
    }

    /// <summary>
    /// Whether this creature keeps itself in the air: the flyers and the ethereal ones, which
    /// float. They can come down to whatever they attack, so no height is out of their reach and
    /// no part of a body either.
    /// </summary>
    private bool IsAirborne()
    {
        return movementType == EMovementType.Flying || movementType == EMovementType.TwilightZone;
    }

    /// <summary>
    /// Gives the capsule the body of <see cref="CreatureBodies"/> where this kind has one: its height,
    /// its bottom above the origin and, for some, its radius, and grows the model of the few drawn
    /// bigger. Set whole each time, so a second call changes nothing; the skin width is added after, as
    /// for every creature.
    /// </summary>
    private void ApplyOwnBody()
    {
        if (cachedCharacterController == null || !CreatureBodies.TryGet(type, out CreatureBodies.Body body))
        {
            return;
        }

        if (body.radius > 0.0f)
        {
            cachedCharacterController.radius = body.radius;
        }
        cachedCharacterController.height = body.height;
        Vector3 centre = cachedCharacterController.center;
        centre.y = body.bottom + 0.5f * body.height;
        cachedCharacterController.center = centre;

        if (!Mathf.Approximately(body.modelScale, 1.0f) || ModelStretch != Vector3.one)
        {
            GrowModel(body.modelScale, ModelStretch);
            clipGrowth = body.modelScale * ModelStretch.z;
        }
    }

    /// <summary>
    /// How much longer than made the model is drawn along each of the creature's own axes, besides the
    /// growth of <see cref="CreatureBodies"/>: one for most. A stretch belongs to the model and not to the
    /// creature's root, whose scale would scale its CharacterController too, so that the body a blow
    /// meets (its height, read unscaled) and the one that collides (scaled) would part.
    /// </summary>
    protected virtual Vector3 ModelStretch => Vector3.one;

    /// <summary>
    /// Draws the model <paramref name="scale"/> times bigger, and stretched by <paramref name="stretch"/>
    /// along the root's axes: every child of the creature's root, the skeleton and the meshes, scaled
    /// about the root, so the feet stay on the floor. Each is set from the prefab's own child of the same
    /// name, not from what it is now, so a second call, or a creature copied from one already grown, comes
    /// out the same. The stretch is carried into a child's own axes through its rotation (exact for a
    /// child turned by quarter turns, as an imported model's are). A particle system that takes only its
    /// own scale (ParticleSystemScalingMode.Local, the fire elemental's flames on its bones) moves with
    /// its bone but is grown by itself, from the prefab's in the same place and not stretched, as it was
    /// not when the stretch was the root's (GrowParticles()).
    /// </summary>
    private void GrowModel(float scale, Vector3 stretch)
    {
        LevelLoader loader = LevelLoader.sLevelLoader;
        GameObject prefab = loader != null && loader.objectModelMap != null ? loader.objectModelMap.objects[(int)type] : null;
        if (prefab == null)
        {
            return;
        }

        foreach (Transform child in transform)
        {
            Transform asMade = prefab.transform.Find(child.name);
            if (asMade != null)
            {
                Quaternion turn = asMade.localRotation;
                Vector3 alongOwnAxes = new Vector3(Vector3.Scale(stretch, turn * Vector3.right).magnitude,
                    Vector3.Scale(stretch, turn * Vector3.up).magnitude, Vector3.Scale(stretch, turn * Vector3.forward).magnitude);
                child.localScale = scale * Vector3.Scale(alongOwnAxes, asMade.localScale);
                child.localPosition = scale * Vector3.Scale(stretch, asMade.localPosition);
            }
        }

        GrowParticles(prefab.transform, transform, scale, scale * stretch.y);
    }

    /// <summary>
    /// Grows <paramref name="scale"/> times, from its prefab's own scale, every particle system under
    /// <paramref name="made"/> below the root's children that ignores its parents' scale
    /// (ParticleSystemScalingMode.Local), matched to the prefab by its place among its siblings.
    /// The root's children are grown by GrowModel() already, and so is anything under such a system,
    /// which is not entered. Its particles' own motion, which no scale touches, grows with it, and
    /// upwards <paramref name="rise"/> times: grown in size alone, the fire elemental's flames, which
    /// shrink to nothing as they rise, went up no farther than before and looked round instead of
    /// pointed (the user, 12 December 2026); they now rise as far as the model is stretched up.
    /// </summary>
    private void GrowParticles(Transform asMade, Transform made, float scale, float rise)
    {
        for (int i = 0; i < made.childCount && i < asMade.childCount; ++i)
        {
            Transform child = made.GetChild(i);
            Transform asMadeChild = asMade.GetChild(i);
            if (made != transform && child.TryGetComponent(out ParticleSystem particles)
                && particles.main.scalingMode == ParticleSystemScalingMode.Local
                && asMadeChild.TryGetComponent(out ParticleSystem asMadeParticles))
            {
                child.localScale = scale * asMadeChild.localScale;
                ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
                ParticleSystem.VelocityOverLifetimeModule asMadeVelocity = asMadeParticles.velocityOverLifetime;
                if (asMadeVelocity.enabled)
                {
                    velocity.xMultiplier = scale * asMadeVelocity.xMultiplier;
                    velocity.yMultiplier = rise * asMadeVelocity.yMultiplier;
                    velocity.zMultiplier = scale * asMadeVelocity.zMultiplier;
                }
                continue;
            }
            GrowParticles(asMadeChild, child, scale, rise);
        }
    }

    /// <summary>
    /// The two lines between the parts of this creature's body, as shares of its height, for the
    /// player's aimed blow (<see cref="Utils.AimedBodyPart"/>): legs below the first, head above the
    /// second. Most bodies take the common ones; a few have their own (<see cref="CreatureBodies"/>).
    /// </summary>
    public void GetAimLines(out float legsBelow, out float headAbove)
    {
        if (CreatureBodies.TryGet(type, out CreatureBodies.Body body))
        {
            legsBelow = body.legsBelow;
            headAbove = body.headAbove;
            return;
        }
        legsBelow = Utils.AimLegsBelow;
        headAbove = Utils.AimHeadAbove;
    }

    /// <summary>
    /// How tall this creature stands, the way PlayerObject.KeepOutOfCreatures() measures it.
    /// </summary>
    private float GetBodyHeight()
    {
        CharacterController body = cachedCharacterController;
        return body != null ? Mathf.Max(body.height, 2.0f * body.radius) : 0.0f;
    }

    /// <summary>
    /// Whether this creature is a short one that stays on the ground: the walkers, creepers, crawlers
    /// and swimmers up to PlayerObject.ShortBodyHeight, not the flyers or the ethereal ones, which float.
    /// </summary>
    private bool IsShortOnTheGround()
    {
        return !IsAirborne() && GetBodyHeight() <= PlayerObject.ShortBodyHeight;
    }

    /// <summary>
    /// Whether this creature's blows can land on the head of the one it attacks. Not the
    /// original's rule, where a rat's swing, which starts at a third of its height and sweeps 20
    /// units up, can reach a man's head: here a short creature on the ground does not, unless
    /// what it attacks is short as well. Flying ones can come down, so they reach everything.
    /// </summary>
    private bool ReachesHeadOfTarget()
    {
        return !IsShortOnTheGround() || (attackTarget != null && attackTarget.IsShortOnTheGround());
    }

    /// <summary>
    /// The protection covering one body part. The four bytes at the head of the creature's record
    /// in OBJECTS.DAT are one value per part, and the original reads the one for the part that was
    /// hit (UW.EXE 0x24dc1). A slot holding 255 means "the torso's", and the original falls back
    /// to byte 0 for it (0x24dcc); seventeen of the sixty-four creatures are written that way -
    /// rotworm, bats, rats, slugs, imp, mongbat, bloodworm, lurkers, ghosts, gazer, wisp - so
    /// without that branch they would carry 255 everywhere but the torso, which is to say they
    /// would be untouchable by anything that struck them elsewhere.
    /// The marked creatures wear theirs at 5/3, and only they: the original skips that step when
    /// the target is the player (0x24deb, 0x24e03).
    /// What the creature wears counts with the option on (<see cref="GetWornGear"/>): the plain armour of the
    /// pieces covering the part stands in for the record's when it is larger, never added to it, the mark's bonus
    /// staying the record's, so that a better
    /// piece helps and nothing doubles; the enchantments add on top, Toughness on the part the piece covers and the
    /// shield spells on every part, where only the strongest of a worn one and Thick Skin cast counts, as the family
    /// never adds up for the player either.
    /// </summary>
    public int GetArmourByBodyPart(EBodyPart part)
    {
        WornGear gear = GetWornGear();
        int soak = gear.toughness[(int)part] + Mathf.Max(ThickSkinSoak(), gear.shield);
        int[] armour = stats.Armour;
        if (armour == null)
        {
            return gear.armour[(int)part] + soak;
        }

        int protection = armour[(int)part];
        if (protection == 255)
        {
            protection = armour[(int)EBodyPart.Torso];
        }

        // A marked creature's bonus is the record's 2/3, kept whole on top of the larger of the record and the
        // pieces: so a better piece helps it as it helps any other, and the mark adds what it always did. The
        // user's choice of 3 December 2026, against multiplying the pieces too, which swelled heavy armour.
        int markBonus = elite ? protection * 5 / 3 - protection : 0;
        return Mathf.Max(protection, gear.armour[(int)part]) + markBonus + soak;
    }

    /// <summary>
    /// What the armour and the enchanted things a creature carries give it, read as they would work worn by the player.
    /// </summary>
    /// <remarks>
    /// Ours, under an option (<see cref="PlayerInput.CreatureEquipment"/>), by the user's decisions on fix
    /// 617, 20 November and 3 December 2026. In the original a creature's inventory gives it nothing: frp_check
    /// and do_damage (UW.EXE 0x24e4a, COMBAT.C), damage_item and damage_critter never read it, and the worn
    /// enchantments are summed only over the player's own slots (FixPlayerEquips, UW.EXE 0x7e444, PLAYDATA.C).
    /// So the bandit of level 3 wore his ring of Resist Blows for nothing.
    /// Only a known list of effects counts, the same for what the level placed on a creature and for what the
    /// player gives it in a trade, which lands in the same inventory (ConversationReceive()): Accuracy and Damage
    /// on a weapon, Protection and Toughness on the part the piece covers, Resist Blows, Thick Skin and Iron Flesh
    /// on every part, and the five resistances (Missile Protection, Flameproof, Poison Resistance, the two Magic
    /// Protections), which stop their damage outright, as a creature's own resistances do (<see cref="DamageResistances"/>),
    /// but with Partial resistances on Flameproof and Poison Resistance let a third through (<see cref="CutByWornResistance"/>).
    /// Every enchanted item a creature carries in the level data is one of these (the survey of 3 December 2026,
    /// tools/creaturegear.py); its potions and scrolls are used, not worn, and give nothing. Any other worn effect -
    /// a light, Leap, Fly, Levitate, a stealth, a curse, a regeneration - is left out: a ring of Fly sold to a
    /// trader must not carry him off. Plain armour counts as the player's does, summed over the pieces covering a
    /// part (leggings and boots both on the legs, a shield on torso and arms), against the record's value of that
    /// part, the larger of the two kept (GetArmourByBodyPart()). A plain weapon adds nothing, since a creature's
    /// blow is its record's. What the creature's own loot holds counts too, from its first run (SpawnLoot()): in the
    /// level data that changes only the mountainmen, whose chain cowl may beat the head's 3 (tools/plainarmour.py).
    /// The creature wears one piece a place, as the player does: the strongest helmet or crown, body armour,
    /// gloves, leggings, boots and shield, two rings; and wields one weapon, the strongest.
    /// </remarks>
    public WornGear GetWornGear()
    {
        if (!PlayerInput.CreatureEquipment || loot == null || loot.Count == 0)
        {
            return WornGear.None;
        }

        WornGear gear = new WornGear();
        Armour[] best = new Armour[(int)EWornPlace.Count];
        Armour secondRing = null;
        WeaponBase weapon = null;
        foreach (UUObject obj in loot)
        {
            if (obj is WeaponBase w && w.type < EObjectType.Fist)
            {
                if (WeaponWorth(w) > 0 && (weapon == null || WeaponWorth(w) > WeaponWorth(weapon)))
                {
                    weapon = w;
                }
                continue;
            }

            if (obj is not Armour piece)
            {
                continue;
            }

            EWornPlace place = WornPlaceOf(piece.type);
            if (place == EWornPlace.Count || PieceWorth(piece, place) == 0)
            {
                continue;
            }

            Armour held = best[(int)place];
            if (held == null || PieceWorth(piece, place) > PieceWorth(held, place))
            {
                if (place == EWornPlace.Ring)
                {
                    secondRing = held;
                }
                best[(int)place] = piece;
            }
            else if (place == EWornPlace.Ring && (secondRing == null || PieceWorth(piece, place) > PieceWorth(secondRing, place)))
            {
                secondRing = piece;
            }
        }

        for (int i = 0; i < best.Length; ++i)
        {
            Wear(gear, best[i], (EWornPlace)i);
        }
        Wear(gear, secondRing, EWornPlace.Ring);

        // Ours, as for the player (Magic.GetResistances()): Greater Magic Protection worn with Magic Protection
        // is the greater alone, not the two bits that would stop every magic hit.
        if ((gear.resistances & Resistance.MagicGreater) != 0)
        {
            gear.resistances &= ~Resistance.MagicLesser;
        }

        if (weapon != null)
        {
            gear.accuracy = weapon.GetAccuracyEnchantment();
            gear.damage = weapon.GetDamageEnchantment();
        }

        return gear;

        static int WeaponWorth(WeaponBase w) => w.GetAccuracyEnchantment() + w.GetDamageEnchantment();
    }

    /// <summary>Where a creature wears a piece of armour, or Count for none.</summary>
    private enum EWornPlace
    {
        Head,
        Torso,
        Hands,
        Legs,
        Feet,
        Shield,
        Ring,
        Count
    }

    private static EWornPlace WornPlaceOf(EObjectType type)
    {
        return type switch
        {
            >= EObjectType.LeatherVest and <= EObjectType.Breastplate => EWornPlace.Torso,
            >= EObjectType.LeatherLeggings and <= EObjectType.PlateLeggings => EWornPlace.Legs,
            >= EObjectType.LeatherGloves and <= EObjectType.PlateGauntlets => EWornPlace.Hands,
            >= EObjectType.LeatherBoots and <= EObjectType.PlateBoots or EObjectType.DragonskinBoots => EWornPlace.Feet,
            >= EObjectType.LeatherCap and <= EObjectType.Helmet or >= EObjectType.CrownA and <= EObjectType.CrownC => EWornPlace.Head,
            EObjectType.IronRing or >= EObjectType.GoldRing and <= EObjectType.RedRing => EWornPlace.Ring,
            EObjectType.ShinyShield or >= EObjectType.TowerShield and <= EObjectType.JeweledShield => EWornPlace.Shield,
            _ => EWornPlace.Count
        };
    }

    /// <summary>What a piece is worth to a creature, to choose among two for one place: its plain armour and its enchantment.</summary>
    private static int PieceWorth(Armour piece, EWornPlace place)
    {
        return PlainArmourOf(piece, place) + piece.GetMagicProtection() + piece.GetToughness() + Magic.GetWornSoakValue(piece.enchantmentNumber)
               + (Magic.GetWornResistance(piece.enchantmentNumber) != 0 ? 1 : 0);
    }

    /// <summary>
    /// The plain armour of a piece: its own (Armour.GetDefence()), but none for a ring, which the player's armour leaves
    /// out too (Inventory.GetArmourByBodyPart() counts the five armour places and the shield).
    /// </summary>
    private static int PlainArmourOf(Armour piece, EWornPlace place)
    {
        return place == EWornPlace.Ring ? 0 : piece.GetDefence();
    }

    /// <summary>
    /// A piece's armour and enchantment on the parts it covers, as on the player (Inventory.GetArmourByBodyPart(),
    /// GetMagicProtectionByBodyPart(), GetToughnessByBodyPart()): the helmet the head, the body armour the torso, the gloves the arms, leggings and
    /// boots the legs, a shield and a ring torso and arms. The shield spells cover every part and never add up.
    /// </summary>
    private static void Wear(WornGear gear, Armour piece, EWornPlace place)
    {
        if (piece == null)
        {
            return;
        }

        foreach (EBodyPart part in PartsCovered(place))
        {
            gear.armour[(int)part] += PlainArmourOf(piece, place);
            gear.protection[(int)part] += piece.GetMagicProtection();
            gear.toughness[(int)part] += piece.GetToughness();
        }

        gear.shield = Mathf.Max(gear.shield, Magic.GetWornSoakValue(piece.enchantmentNumber));
        gear.resistances |= Magic.GetWornResistance(piece.enchantmentNumber);
    }

    private static readonly EBodyPart[] headOnly = { EBodyPart.Head };
    private static readonly EBodyPart[] torsoOnly = { EBodyPart.Torso };
    private static readonly EBodyPart[] armsOnly = { EBodyPart.Arms };
    private static readonly EBodyPart[] legsOnly = { EBodyPart.Legs };
    private static readonly EBodyPart[] torsoAndArms = { EBodyPart.Torso, EBodyPart.Arms };

    private static EBodyPart[] PartsCovered(EWornPlace place)
    {
        return place switch
        {
            EWornPlace.Head => headOnly,
            EWornPlace.Torso => torsoOnly,
            EWornPlace.Hands => armsOnly,
            EWornPlace.Legs or EWornPlace.Feet => legsOnly,
            _ => torsoAndArms
        };
    }

    /// <summary>What a creature's gear gives it (<see cref="GetWornGear"/>).</summary>
    public sealed class WornGear
    {
        /// <summary>Nothing: the option is off, or the creature carries nothing that counts.</summary>
        public static readonly WornGear None = new WornGear();

        /// <summary>Per body part, the plain armour of the pieces covering it, standing in for the record's when larger.</summary>
        public readonly int[] armour = new int[4];

        /// <summary>Per body part, off the attack score of a blow aimed there: Protection.</summary>
        public readonly int[] protection = new int[4];

        /// <summary>Per body part, off the damage of a blow that lands there: Toughness.</summary>
        public readonly int[] toughness = new int[4];

        /// <summary>Off the damage on every part: the strongest of Resist Blows, Thick Skin, Iron Flesh worn.</summary>
        public int shield;

        /// <summary>The bits of <see cref="Resistance"/> the worn resistances give.</summary>
        public int resistances;

        /// <summary>On the creature's attack score: Accuracy.</summary>
        public int accuracy;

        /// <summary>On the creature's damage, before the roll: Damage.</summary>
        public int damage;
    }

    /// <summary>
    /// Which body part a blow arriving at <paramref name="strikeHeight"/> lands on, measured
    /// against this creature's own capsule. <see cref="Utils.PickBodyPart"/> holds the rule.
    /// </summary>
    public EBodyPart PickBodyPart(float strikeHeight, bool headInReach = true)
    {
        CharacterController body = cachedCharacterController;
        if (body == null)
        {
            return EBodyPart.Torso;
        }

        float middle = transform.TransformPoint(body.center).y;
        return Utils.PickBodyPart(strikeHeight, middle - 0.5f * body.height, middle + 0.5f * body.height, headInReach);
    }

    /// <summary>
    /// Takes the protection covering the body part the blow landed on off the damage, floored at
    /// zero (UW.EXE 0x24e14). One routine does this for whoever is being hit, so a creature's own
    /// armour works exactly the way the player's does in
    /// <see cref="PlayerObject.AbsorbWithArmour"/> - it does not stop blows from landing, it stops
    /// them from hurting.
    /// Only a swing and a missile go through it. The original's damage routine has two callers,
    /// 0x2527e for a melee blow and 0x259e7 for a missile impact, and it is one of nineteen ways
    /// into the routine that spends hit points: spells, poison, falls and traps reach that one
    /// directly and armour never sees them.
    /// </summary>
    public int AbsorbWithArmour(int damage, float strikeHeight)
    {
        return AbsorbWithArmour(damage, PickBodyPart(strikeHeight));
    }

    /// <summary>
    /// The same, for a blow that has already chosen where it lands. See
    /// <see cref="PlayerObject.AbsorbWithArmour(int, EBodyPart)"/>: the original picks the part once
    /// per blow, before the roll, and the damage spends that same choice.
    /// </summary>
    public int AbsorbWithArmour(int damage, EBodyPart bodyPart)
    {
        return Mathf.Max(0, damage - GetArmourByBodyPart(bodyPart));
    }

    protected void TryDamageTarget()
    {
        // The blow is thrown, hit or miss: a critical can make the creature flinch again.
        flinchSpent = false;

        // The blow's reach is on the floor, as the fight's (IsWithinMelee()), and its height is asked
        // below; a flyer is asked no height, so its reach stays in space, or it would strike from
        // wherever it hung above its target.
        float reach = meleeAttackRange + meleeAttackHysteresis;
        if ((IsAirborne() ? GetDistanceToTarget() : FloorDistanceToTarget()) > reach)
        {
            // miss
            return;
        }

        Vector3 meleeAttackPos = GetMeleeAttackPos();
        Vector3 dir = GetTargetPos() - meleeAttackPos;
        float checkDist = dir.magnitude;
        if (Physics.Raycast(GetMeleeAttackPos(), dir / checkDist, checkDist, LayerMasks.EnvironmentAndCeiling) && !CanBlowPassOverEdge())
        {
            // miss: a wall or a door between them, not the lip of a bank (IsBlowLineClear())
            return;
        }

        // A swing that passes under or over what it attacks meets nothing, as in the original,
        // unless the creature flies and can come down to it.
        float swingBase = GetSwingBase();
        if (!IsAirborne() && !SwingReachesTarget(swingBase))
        {
            // miss
            return;
        }

        // Where the blow lands is decided before the roll, not after it. The original writes the
        // body part to DS:0x2672 while it is setting the blow up (UW.EXE 0x24a34), the to-hit roll
        // reads it back to find the protection covering that part (0x24b86), and the damage routine
        // spends the same choice on armour (0x24f6b). One draw per blow, used twice.
        float swingMiddle = Utils.GetSwingMiddle(swingBase);
        EBodyPart bodyPart = attackTarget == null
            ? PlayerObject.Player.PickBodyPart(swingMiddle, ReachesHeadOfTarget())
            : attackTarget.PickBodyPart(swingMiddle, ReachesHeadOfTarget());

        ResolveBlow(bodyPart, attackTarget);
    }

    /// <summary>
    /// The knife a staffless mage throws in the melee band has struck: it carries the mage's blow, the
    /// one the original's mage strikes there (UW.EXE 0x19541, crit_offense, to 0x197af, crit_attack,
    /// AI.C), with its roll to hit and its damage (ResolveBlow()), on the part of the body the knife met.
    /// The user's choice of 30 November 2026, fix 608: the remake's hand-written 3-5 made a mage harmless
    /// at close range to a player in armour.
    /// </summary>
    public void KnifeBlowLands(Transform struck, float height)
    {
        PlayerObject player = struck.GetComponent<PlayerObject>();
        if (player != null)
        {
            ResolveBlow(player.PickBodyPart(height), null);
            return;
        }
        Critter victim = struck.GetComponent<Critter>();
        if (victim != null && victim.IsDamageable())
        {
            ResolveBlow(victim.PickBodyPart(height), victim);
        }
    }

    /// <summary>
    /// A blow that has reached its target, the player when <paramref name="victim"/> is null: the roll to
    /// hit, then the damage (UW.EXE 0x259ee, critter_attack, then 0x251ac, do_attack, COMBAT.C).
    /// </summary>
    private void ResolveBlow(EBodyPart bodyPart, Critter victim)
    {
        if (!SidesFight(victim))
        {
            return;
        }

        // The attack score matches the original: the chosen attack's chance-to-hit byte plus half
        // the equipment-damage byte plus a roll. The original's roll is rand() % 6 + 7, which
        // reaches 12; Random.Range stops one short of its bound.
        int flankingbonus = CalcFlankingBonus();
        int attackScore = attackChanceToHit + (equipDamage / 2) + flankingbonus;
        int damageBonus = 0;
        if (elite)
        {
            // one branch in the original grants both of these, and only to the marked creatures
            // (UW.EXE 0x25a7b). Giving the attack roll to everyone made the other 84% sharper than
            // they ever were, which is what kept a lightly armoured player honest and hid the fact
            // that a heavily armoured one could not be touched at all.
            attackScore += Random.Range(7, 13);
            damageBonus = Random.Range(4, 16);
        }

        // What the creature carries: an Accuracy weapon on the score, a Damage one on the damage (GetWornGear()).
        WornGear gear = GetWornGear();
        attackScore += gear.accuracy;

        int defenceScore = victim == null ? PlayerObject.Player.GetDefence() : victim.GetDefence();

        if (victim == null)
        {
            // A "of Protection" piece defends by making the blow miss, not by soaking it: the
            // original subtracts the protection covering the part being struck from the attacker's
            // attack score, and only when the one being struck is the player, whose four bytes
            // those are (UW.EXE 0x24b7f checks the target is object 1 before 0x24b8f subtracts).
            attackScore -= Inventory.sInv.GetMagicProtectionByBodyPart()[(int)bodyPart];
        }
        else
        {
            // the same for a creature struck that wears a "of Protection" piece, ours (GetWornGear())
            attackScore -= victim.GetWornGear().protection[(int)bodyPart];
        }

        Skills.ESkillTestResult result = Skills.GetResult(attackScore, defenceScore);
        if (type == EObjectType.SlasherOfVeils && result != Skills.ESkillTestResult.CriticalSuccess)
        {
            result = Skills.ESkillTestResult.Success;
        }

        int damage = Mathf.Max(2, attackDamage + strength / 5 + damageBonus + gear.damage);
        if (result == Skills.ESkillTestResult.CriticalSuccess)
        {
            damage = Utils.GetCriticalDamage(damage);
        }

        // The table value is a maximum, rolled down and then scaled by how far the creature wound
        // up. Both steps and the divisor are the ones WeaponBase.Attack() already uses for the
        // player's swing, which goes through the same routine in the original.
        // Rounded up where the original truncates, so that a blow that lands always costs at
        // least a point: worth +1 either way, which is a third again on a rotworm and 3% on the
        // last boss.
        damage = Utils.GetDamageRoll(damage);
        damage = (damage * attackChargeScale[RollAttackCharge()] + 127) / 128;

        // The same bonus lands a second time, on the damage: the original adds the byte it wrote
        // before the roll to the scaled damage, and armour is taken off what is left (UW.EXE
        // 0x24d45, armour at 0x24e14).
        damage += flankingbonus;

        switch (result)
        {
        case Skills.ESkillTestResult.CriticalFailure:
        case Skills.ESkillTestResult.Failure:
            if (victim == null)
            {
                PlayBlowSoundOnPlayer(EBlowEnd.Evaded, bodyPart, 0);
            }
            else
            {
                victim.PlayBlowSound(EBlowEnd.Evaded, 0);
            }
            break;
        default:
            if (victim == null)
            {
                // A venomous blow that lands poisons the player, with no roll, up to the
                // creature's venom - the higher of the two, never added - unless the player
                // resists poison (UW.EXE 0x259ee at 0x25aba-0x25afc).
                bool poisoning = poison > PlayerData.sData.poison && PlayerObject.TryPoison(poison);

                // A critical hit wears a piece of the player's armour by 2d4, chosen by the part
                // struck, before the damage (UW.EXE 0x24ac9, frp_check, COMBAT.C); nothing else a
                // creature does wears it.
                if (result == Skills.ESkillTestResult.CriticalSuccess)
                {
                    Inventory.sInv.WearFromCriticalHit(bodyPart);
                }

                int beforeArmour = damage;
                damage = PlayerObject.Player.AbsorbWithArmour(damage, bodyPart);
                PlayBlowSoundOnPlayer(BlowEnd(beforeArmour, damage), bodyPart, damage);
                damage = PlayerObject.EasyCut(damage);
                PlayerObject.Player.DamageFromBlow(result, damage, poisoning ? EDamageType.Poison : EDamageType.Damage, Resistance.Blow);
            }
            else
            {
                int beforeArmour = damage;
                damage = victim.AbsorbWithArmour(damage, bodyPart);
                victim.PlayBlowSound(BlowEnd(beforeArmour, damage), damage);
                victim.TryDamage(damage, result, Resistance.Blow);
            }
            break;
        }

        // Hit or miss, the creature struck at knows who did it: the original's miss calls the damage
        // routine with nothing to take, which records the attacker (UW.EXE 0x251ac, do_attack, COMBAT.C).
        if (victim != null)
        {
            victim.StruckByCreature(this);
        }
    }

    /// <summary>
    /// What a creature leaves where it lay, as UW.EXE 0x15aa5 (build_corpse, PATHFIND.C) does. The corpse
    /// field of its record, byte 8 bits 5-7, makes object 0xd8 + k on the spot, of quality 40: a dead
    /// rotworm, rubble, wood chips, a pile of bones. Its remains field, byte 0x0a bits 2-4, makes object
    /// 0xc0 + k near it 7 times in 16: a skull, a bone, a pile of bones, whose owner is the creature's
    /// type, so that its description names it (Bones.NameEnchantment()). The corpse field's blood stains,
    /// 5 to 7, are BloodStain.TrySpawnDeathStain()'s, at the moment of death. The rotworm, which leaves
    /// no body, leaves the rest as it dies, as in the original; a body when it goes (UpdateCorpse(), or a
    /// change of level), so that bones are not found under it.
    /// </summary>
    void SpawnRemains()
    {
        if (stats.Remains is >= 1 and <= 4)
        {
            UUObject remains = LevelLoader.CreateObjectOfType((EObjectType)(0xd8 + stats.Remains));
            if (remains != null)
            {
                remains.quality = 40;
                remains.PostLoadInitialize();
                remains.WorldInitialize(transform.position);
                // snap to the same spot as the dying critter
                remains.transform.position = transform.position;
                remains.transform.eulerAngles = transform.eulerAngles;
            }
        }

        int bones = (stats.Passive >> 2) & 7;
        if (bones != 0 && Random.Range(0, 16) < 7)
        {
            UUObject bone = LevelLoader.CreateObjectOfType((EObjectType)(0xc0 + bones));
            if (bone != null)
            {
                bone.ownerIndex = typeNum - 64;
                // the original drops it within half a tile either way (drop_around_place, COLLIDE.C)
                PositionPossessedObject(bone, Random.Range(0.0f, 1.5f));
            }
        }
    }

    public List<UUObject> loot = new List<UUObject>();

    /// <summary>
    /// What the player gives the creature in a conversation joins its inventory, at the head, and gold coins a pile of
    /// them it has, as the original's npc_inv_add (UW.EXE 0x6bdea, BARTER.C): so it offers the item in a barter and drops
    /// it at its death. It used to go to UUObject.contents, which neither reads.
    /// </summary>
    public void ConversationReceive(UUObject obj)
    {
        if (obj == null || (obj.type == EObjectType.GoldCoin && Inventory.TryJoinStackIn(loot, obj)))
        {
            return;
        }

        loot.Insert(0, obj);
    }

    // The original makes the loot in UW.EXE 0x83a16, at the start of a conversation or at death,
    // whichever comes first; the remake makes it once, when the creature first runs, which no
    // player can tell apart. Nothing is made if the level data says it already was.
    private void SpawnLoot()
    {
        if (WithholdsLoot)
        {
            // the link is the template's own inventory, which this creature must not carry off
            link = 0;
            return;
        }

        List<UUObject> placed = new List<UUObject>();
        if (link != 0)
        {
            int next = link;
            while (next != 0 && placed.Count < 7)
            {
                // follow loot from here
                UUObject obj = LevelLoader.GetObj(next);
                if (obj != null)
                {
                    obj.PostLoadInitialize(restoredFromSave: false);
                    placed.Add(obj);
                    next = obj.chainIndex;
                }
                else
                {
                    break;
                }
            }
            link = 0; // prevent loot being inventory and getting double spawned when the critter dies
        }

        // A placed inventory does not stand in for the loot: the original adds the loot to it.
        List<UUObject> made = new List<UUObject>();
        if (!lootAlreadyMade)
        {
            // the original's order: treasure, food, the equipment bytes, the chance words
            SpawnTreasure(made);
            SpawnFood(made);
            SpawnSlotLoot(made);
        }

        // Each item goes to the head of the creature's inventory (0x29ea1), so the last one made
        // comes first and the placed inventory last.
        made.Reverse();
        loot.AddRange(made);
        loot.AddRange(placed);

        // Ensure containers in loot have their contents filled
        FillLootContainerContents();
    }

    private void FillLootContainerContents()
    {
        foreach (var lootObj in loot)
        {
            if (lootObj != null && lootObj.getClass == UUObject.EClass.Containers)
            {
                LevelLoader.FillContainer(lootObj);
            }
        }
    }

    private int LootLevel => Mathf.Max(1, LevelLoader.sLevelLoader.loadedLevel);

    // The quality of an item from a loot slot (UW.EXE 0x83821, 0x83942): half the time from a band
    // that rises with the depth, 4L .. 8L-1, the other half anywhere in 0..63, and six bits kept - so
    // on level 9 the band wraps. A 0 is possible, and is an item already ruined.
    private int RollSlotQuality(int level)
    {
        int quality = Random.Range(0, 2) == 0 ? 4 * level + Random.Range(0, 4 * level) : Random.Range(0, 64);
        return quality & 0x3f;
    }

    // The food slot's item. Not the original's: it leaves that piece of food at the 40 it is made with
    // (UW.EXE 0x837bb, generate_food, TREASURE.C; 0x31a9e, CreateObj, MAPADDR.C). Kept by the user's
    // choice of 29 September 2026, so that not every enemy carries food of the same quality.
    private int RollFoodQuality()
    {
        return Random.Range(20, 41);
    }

    private void SpawnSlotLoot(List<UUObject> made)
    {
        foreach (ObjectsData.LootSlot slot in stats.Loot)
        {
            // UW.EXE 0x83942: a word slot drops if rand() % 16 is under its chance
            if (!slot.equipment && Random.Range(0, 16) >= slot.chance)
            {
                continue;
            }

            if (slot.type == 0 && type is not EObjectType.MountainmanA and not EObjectType.MountainmanB)
            {
                Debug.Log("Loot type 0", this);
            }
            UUObject lootObj = LevelLoader.CreateObjectOfType(slot.type);
            // food too: the original gives every item of these slots the same roll (UW.EXE 0x83942,
            // generate_equipment, TREASURE.C), so a lizardman's meat or fish may be rotten (fix 98)
            lootObj.quality = RollSlotQuality(LootLevel);

            // UW.EXE 0x83821: ammunition in an equipment slot - a missile whose third byte is 0xC0,
            // types 16-19 - comes as 4-11. From a chance word it is a single piece in the original too.
            int slotType = (int)slot.type;
            if (slot.equipment && (slotType & 0x30) == 0x10 && slotType < 64
                && DataLoader.sDataLoader.objectsData.missileStats[slotType & 15].marker == 0xc0)
            {
                lootObj.quantity = 4 + Random.Range(0, 8);
            }

            lootObj.levelIndex = levelIndex;
            lootObj.originalLevel = levelIndex;
            lootObj.PostLoadInitialize();
            made.Add(lootObj);
        }
    }

    private void SpawnFood(List<UUObject> made)
    {
        // UW.EXE 0x837bb: rand() % 16 against the low nibble
        if (Random.Range(0, 16) < foodProb)
        {
            UUObject food = LevelLoader.CreateObjectOfType(foodItem);
            food.quality = RollFoodQuality();
            food.PostLoadInitialize();
            made.Add(food);
        }
    }

    private void SpawnTreasure(List<UUObject> made)
    {
        // UW.EXE 0x8365a
        if (Random.Range(0, 16) >= treasureProb)
        {
            return;
        }

        int treasureType = RollTreasureType(LootLevel);
        int quant = RollTreasureQuantity(DataLoader.sDataLoader.comObjProps[treasureType].monetaryValue, treasureStackProb);
        if (quant < 1)
        {
            return;
        }

        // Ours, not the original's: Goldthirst carries gold, as his piles are (Coin.IsGoldthirstsPile()). Both coins
        // are worth 3, so the count above is the same.
        if (whoami == EWhoAmI.Goldthirst && treasureType == (int)EObjectType.Coin)
        {
            treasureType = (int)EObjectType.GoldCoin;
        }

        UUObject lootObj = LevelLoader.CreateObjectOfType((EObjectType)treasureType);
        lootObj.quantity = quant;
        lootObj.PostLoadInitialize();
        made.Add(lootObj);
    }

    // Mostly coins, with the other six more likely deeper down; the level counts from 1, as
    // DS:0x7278 does. The largest index is 6 on every level. UW.EXE 0x83690.
    private int RollTreasureType(int level)
    {
        return 160 + Mathf.Max(0, Random.Range(0, 40 - 3 * level) - (33 - 3 * level));
    }

    // How many of a treasure, or 0 for none (UW.EXE 0x836c4-0x8376c). The value is scaled so that
    // the valuable things come in smaller piles, in 8 bits and SIGNED (cbtw at 0x8371a): a ruby's 25
    // becomes -124 and a sapphire's 40 -4, which sends them to the dice with no faces - that is,
    // singly.
    private int RollTreasureQuantity(int monetaryValue, int stackProb)
    {
        int value = unchecked((sbyte)monetaryValue);
        if (value == 0)
        {
            value = 1;
        }
        int scaled = value;
        if (value >= 12)
        {
            scaled = unchecked((sbyte)(8 * value + 0xbc));
        }
        else if (value >= 8)
        {
            scaled = unchecked((sbyte)(4 * value + 0xec));
        }
        else if (value >= 4)
        {
            scaled = unchecked((sbyte)(2 * value + 0xfc));
        }

        int stack = 4 * stackProb;
        if (stack >= scaled)
        {
            // 0x38eee(4, faces): four dice of that many faces, a quarter of the total; with no faces
            // it returns its count, 4, so one piece
            int faces = unchecked((sbyte)(2 * (stack / scaled)));
            return (faces > 0 ? Utils.DiceRoll(faces, 4) : 4) / 4;
        }
        return Random.Range(0, scaled) < stack ? 1 : 0;
    }

    private void SpawnCorpseContents()
    {
        foreach (var lootObj in loot)
        {
            // Loot bones keep owner 0, as the original's (generate_inventory); the bone that names its
            // creature is the one SpawnRemains() leaves.
            PositionPossessedObject(lootObj);
            // Mark keys spawned from Tyball as invulnerable to lava (using quality = 255 as marker)
            if (whoami == EWhoAmI.Tyball && lootObj is Key)
            {
                lootObj.quality = 255;
            }
        }
    }

    public void Conversation_setup_to_barter()
    {
        Inventory.sInv.ForgetTraderGoodsLore();
        // first scan through loot and pick what is possible
        // then randomly choose from the good stuff
        bool firstWeapon = false;
        List<UUObject> goodStuff = new List<UUObject>();
        foreach (UUObject lootObj in loot)
        {
            if (lootObj.getClass == EClass.Weapons && !firstWeapon)
            {
                firstWeapon = true;
                continue;
            }
            if (DataLoader.sDataLoader.comObjProps[(int)lootObj.type].monetaryValue > 0
                && (whoami != EWhoAmI.Zak || lootObj.getClass == EClass.LampsAndWands)) // make sure Zak trades the taper
            {
                goodStuff.Add(lootObj);
            }
        }

        for (int i = 0; i < 4 && goodStuff.Count > 0; ++i)
        {
            int s = Inventory.npcTradeIndices[i];
            int r = Random.Range(0, goodStuff.Count);
            // What a slot holds goes back to the NPC first, as in UW.EXE 0x6a590 (setup_to_barter, BARTER.C): a second
            // barter in one conversation used to lose it (fix 368).
            if (Inventory.sInv.tradeSlots[s] != null)
            {
                loot.Add(Inventory.sInv.tradeSlots[s]);
            }
            Inventory.sInv.tradeSlots[s] = goodStuff[r];
            loot.Remove(goodStuff[r]);
            goodStuff.RemoveAt(r);
        }

        Inventory.ShowPanel();
    }

    public int Conversation_do_decline()
    {
        EmptyBarterTray();
        return 0;
    }

    // The trading temper, drawn when a conversation starts (StartConversation): the gain in % this trader wants from a
    // trade, the bad offers it still takes (below 0 it is weary), the gain of the previous offer (0 for none), and how
    // far off its valuations may be, in %.
    private int tradeGreed;
    private int tradePatience;
    private int tradeLastOffer;
    public int TradeAssess { get; private set; }

    // these are in the order of the arguments to do_offer
    public enum ETradeResult
    {
        Undef,
        What, // nothing to trade
        Tired, // patience ran out
        Bad, // worse than the previous offer
        No, // don't like deal
        Yes // deal done
    }

    /// <summary>
    /// An offer, as UW.EXE 0x6b69f (do_offer, BARTER.C) judges it: no dice. The trader values the player's selected items
    /// with its likes and its own without, both blurred by its appraisal, and accepts a gain of at least its greed. A first
    /// offer under half of greed costs 1 patience, a later one worse than the previous costs 2, any other later one 1.
    /// </summary>
    public ETradeResult TryTrade()
    {
        if (tradePatience < 0)
        {
            return ETradeResult.Tired;
        }

        if (!Inventory.sInv.DealPossible())
        {
            return ETradeResult.What;
        }

        int playerValue = Inventory.sInv.GetValueOfPlayerTrade(true, TradeAssess);
        int npcValue = Inventory.sInv.GetValueOfNpcTrade(false, TradeAssess);
        int gain = npcValue > 0 ? (playerValue - npcValue) * 100 / npcValue : 100;

        ETradeResult result;
        if (gain >= tradeGreed)
        {
            result = ETradeResult.Yes;
        }
        else if (tradeLastOffer == 0)
        {
            // The original says nothing to a first offer of half the greed or more, which costs nothing: the line of a
            // refusal is said instead, still at no cost.
            if (gain * 2 < tradeGreed)
            {
                --tradePatience;
            }
            result = ETradeResult.No;
        }
        else if (gain < tradeLastOffer)
        {
            tradePatience -= 2;
            result = ETradeResult.Bad;
        }
        else
        {
            // true for every offer not worse than the last, but for a gap of one point; then too the refusal is said
            if ((tradeGreed - tradeLastOffer) * 3 / 2 > tradeGreed - gain)
            {
                --tradePatience;
            }
            result = ETradeResult.No;
        }

        if (result != ETradeResult.Yes)
        {
            tradeLastOffer = gain;
        }
        else
        {
            // swap the items; one the trader dislikes (or that is worthless) stays with the player, as in
            // UW.EXE 0x6b497 (probablyTradeObjects, BARTER.C)
            List<int> itemsToTake = new List<int>();
            foreach (int i in Inventory.playerTradeIndices)
            {
                if (Inventory.sInv.tradeSlotSelected[i] && Inventory.sInv.tradeSlots[i] != null
                    && Inventory.NpcLikes(Inventory.sInv.tradeSlots[i]) != -1)
                {
                    itemsToTake.Add(i);
                }
            }

            List<int> itemsToGive = new List<int>();
            foreach (int i in Inventory.npcTradeIndices)
            {
                if (Inventory.sInv.tradeSlotSelected[i])
                {
                    itemsToGive.Add(i);
                }
            }

            // take the items first so there's more room to give
            foreach (int i in itemsToTake)
            {
                loot.Add(Inventory.sInv.tradeSlots[i]);
                Inventory.sInv.tradeSlots[i] = null;
                Inventory.sInv.tradeSlotSelected[i] = false;
            }

            // now give. if space put in trade tray, otherwise put in player inventory
            foreach (int i in itemsToGive)
            {
                bool given = false;
                foreach (int d in Inventory.playerTradeIndices)
                {
                    if (Inventory.sInv.tradeSlots[d] == null)
                    {
                        Inventory.sInv.tradeSlots[d] = Inventory.sInv.tradeSlots[i];
                        given = true;
                        break;
                    }
                }

                if (!given)
                {
                    Inventory.Add(Inventory.sInv.tradeSlots[i]);
                }

                Inventory.sInv.tradeSlots[i] = null;
                Inventory.sInv.tradeSlotSelected[i] = false;
            }

            EmptyBarterTray();
        }

        return result;
    }

    public void StealBarterItems()
    {
        List<int> itemsToGive = new List<int>();
        foreach (int i in Inventory.npcTradeIndices)
        {
            if (Inventory.sInv.tradeSlotSelected[i])
            {
                itemsToGive.Add(i);
            }
        }

        // now give. if space put in trade tray, otherwise put in player inventory
        foreach (int i in itemsToGive)
        {
            bool given = false;
            foreach (int d in Inventory.playerTradeIndices)
            {
                if (Inventory.sInv.tradeSlots[d] == null)
                {
                    Inventory.sInv.tradeSlots[d] = Inventory.sInv.tradeSlots[i];
                    given = true;
                    break;
                }
            }

            if (!given)
            {
                Inventory.Add(Inventory.sInv.tradeSlots[i]);
            }

            Inventory.sInv.tradeSlots[i] = null;
            Inventory.sInv.tradeSlotSelected[i] = false;
        }
    }

    private void EmptyBarterTray()
    {
        // move anything left in the barter window back to the npc
        foreach (int i in Inventory.npcTradeIndices)
        {
            if (Inventory.sInv.tradeSlots[i] != null)
            {
                loot.Add(Inventory.sInv.tradeSlots[i]);
            }
            Inventory.sInv.tradeSlots[i] = null;
            Inventory.sInv.tradeSlotSelected[i] = false;
        }
    }

    /// <summary>
    /// The trading temper, drawn when a conversation starts as UW.EXE 0x6a735 (barter_init, BARTER.C) draws it, from the
    /// creature type's trade nibbles. The draws are seeded by the NPC's object index, so the same NPC has the same temper
    /// in every conversation; Charm lowers greed by 2 a point and adds half a point of patience. Patience and the memory
    /// of the last offer start again with every conversation.
    /// </summary>
    public void StartConversation()
    {
        uint seed = Inventory.BarterSeed(this);
        int charm = Skills.GetSkill(ESkill.Charm);
        tradeGreed = Inventory.BarterRange(ref seed, stats.TradeThreshold * 6, -25, 25) - 2 * charm;
        tradePatience = Inventory.BarterRange(ref seed, stats.TradePatience, -20, 100) + charm / 2;
        TradeAssess = Inventory.BarterRange(ref seed, (15 - stats.TradeAppraisal) * 6, -25, 50);
        tradeLastOffer = 0;
        // barter_init also clears the lists of set_likes_dislikes here, and Shak's script sets them only at the first
        // meeting, so in the original he likes coins in that conversation and never again. The lists are kept instead,
        // with the NPC and in the save: the script means them to last.
    }

    /// <summary>
    /// Whether the NPC gives in to a demand for its selected items, as UW.EXE 0x6b84a (do_demand, BARTER.C) decides: no
    /// dice. The player scores level + 1 + health + Charm / 6, the NPC its type's level + mood + health + the value
    /// demanded / 10 (valued without likes), health being 2 - 2 * damage / average hit points; the player must score
    /// more, or the NPC be an ally. <paramref name="attitude"/> is the conversation's npc_attitude.
    /// </summary>
    public bool GivesInToDemand(int attitude)
    {
        int vitality = PlayerData.sData.vitality;
        int playerHealth = vitality > 0 ? 2 - (vitality - PlayerData.sData.hp) * 2 / vitality : 1;
        // The original adds 1 while the player's weapon is drawn (bit 1 of P1[0x5f]); the remake has no such stance,
        // and counts it always.
        int playerScore = PlayerData.sData.charLevel + 1 + playerHealth + Skills.GetSkill(ESkill.Charm) / 6;

        // the type's average hit points: an NPC with more than its type's average scores above 2
        int npcHealth = stats.AvgHit > 0 ? 2 - (stats.AvgHit - hp) * 2 / stats.AvgHit : 1;
        int mood = playerAlly ? -1 : attitude < 2 ? 1 : 0;
        int npcScore = stats.TradeLevel + mood + npcHealth + Inventory.sInv.GetValueOfNpcTrade(false, TradeAssess) / 10;
        return playerScore > npcScore || playerAlly;
    }

    public void EndConversation()
    {
        talkedTo = 1;
        EmptyBarterTray();

        if (removeTalker)
        {
            LevelLoader.worldObj.Remove(this);
            gameObject.SetActive(false);
        }
    }

    private string GetGivenName()
    {
        string givenName = singularName;
        Conversations.TryGetGivenName(ref givenName, (int)whoami);

        return givenName;
    }

    /// <summary>
    /// The look's words, as the original's (UW.EXE 0x7c448 (CritterLook, LOOK.C)): the attitude and the kind, and the
    /// name from block 7 at whoami + 16 whenever it has one, after "named" when it starts upper case, in place of the
    /// kind when lower case (*a hostile spectre named Warren*). Whoami 240 to 254, the guardians of the Ethereal Void,
    /// show no attitude, and a creature whose type has no name in block 4 shows neither attitude nor kind: its name
    /// stands alone, with its own article.
    /// </summary>
    public override string GetLookName()
    {
        string kind = StringLoader.GetString(4, (int)type);
        int who = (int)whoami;
        string attitudeWord = "";
        if (kind != "" && (who < 240 || who == 255))
        {
            // An ally shows as such in place of its attitude: a word of ours, the strings having none (the user's
            // rule, 5 December 2026).
            attitudeWord = playerAlly ? "allied" : StringLoader.GetString(5, 96 + (int)attitude);
        }
        string givenName = who > 0 ? StringLoader.GetString(7, 16 + who) : "";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        if (attitudeWord != "")
        {
            sb.Append(Utils.IsVowel(attitudeWord[0]) ? "an " : "a ");
            sb.Append(attitudeWord);
            sb.Append(' ');
        }
        bool nameAfterKind = givenName != "" && char.IsUpper(givenName[0]);
        if (kind != "" && (givenName == "" || nameAfterKind))
        {
            sb.Append(FixNameString(kind, attitudeWord == ""));
        }
        if (givenName != "")
        {
            if (kind != "" && nameAfterKind)
            {
                sb.Append(" named ");
            }
            sb.Append(FixNameString(givenName, kind == ""));
        }
        return sb.ToString();
    }

    /// <summary>
    /// A name of block 4 or 7 put into shape, as the original's fix_name_string (GAMESTRN.C) does it: the singular, up
    /// to any '&amp;', and its article, written before an '_', kept or dropped.
    /// </summary>
    private static string FixNameString(string s, bool withArticle)
    {
        int amp = s.IndexOf('&');
        if (amp >= 0)
        {
            s = s.Substring(0, amp);
        }
        int under = s.IndexOf('_');
        if (under >= 0)
        {
            s = withArticle ? s.Substring(0, under) + " " + s.Substring(under + 1) : s.Substring(under + 1);
        }
        return s;
    }

    public override float GetInteractionDistance()
    {
        return 7.5f;
    }

    // Paralysed: it stands frozen until it, or one of its kind within hearing, is struck (TryParalyze()). Saved.
    private bool paralyzed;

    /// <summary>
    /// The save the original grants against Paralyze, Confusion, Cause Fear and Ally: one point
    /// of magic damage through the filter, which only a creature resisting magic stops (UW.EXE
    /// 0x34c36 and 0x34ca5, 0x25eaf with mask 3).
    /// </summary>
    public bool SavesAgainstMagic()
    {
        return Resistance.Filter(1, Resistance.Magic, DamageResistances) == 0;
    }

    /// <summary>
    /// The type's resistances, and those of what the creature wears (<see cref="GetWornGear"/>), ours: a damage
    /// and the save against magic meet both. Not how it walks: a creature wearing Flameproof still keeps out of
    /// lava (<see cref="AvoidsLava"/>), so that a trader given the ring does not wander into it.
    /// </summary>
    public override int DamageResistances => resistances | StoppingWornResistances(GetWornGear().resistances);

    // The worn resistances that stop their damage outright: all five, but Flameproof and Poison Resistance with
    // Partial resistances on, which cut it to a third instead (CutByWornResistance()).
    private static int StoppingWornResistances(int worn)
    {
        return PlayerInput.PartialResistances ? worn & ~(Resistance.Fire | Resistance.Poison) : worn;
    }

    /// <summary>
    /// A worn Flameproof or Poison Resistance lets a third of its damage through with Partial resistances on, as the
    /// player's does with fire (Resistance.CutForPlayer()), the user's choice of 3 December 2026. With no poisoning
    /// clock on a creature, the poison cut is on the damage itself: the Poison spell, acid. A creature that resists
    /// fire or poison by its own nature still stops it, in the filter before this.
    /// </summary>
    protected override int CutByWornResistance(int amount, int mask)
    {
        if (amount <= 0 || !PlayerInput.PartialResistances)
        {
            return amount;
        }

        int cutting = GetWornGear().resistances & mask & (Resistance.Fire | Resistance.Poison);
        return cutting != 0 ? Resistance.Third(amount, Random.Range(0, 3)) : amount;
    }

    /// <summary>
    /// The Paralyze spell has taken: the creature stands frozen, upset, until it or one of its kind within
    /// hearing is struck (EndMindSpells()). The original gives it goal 7 and attitude 1 with no clock
    /// (UW.EXE 0x34d4b, sp_hold, and UW.EXE 0x34c29, hit_critter_goal, SPELLS.C), and only a blow changes the
    /// goal (UW.EXE 0x1b8fa, critter_mv, AI.C); the remake held it 15 s and left the attitude (fix 720). The
    /// frozen pose is Kweepa's: the original's stands and breathes.
    /// </summary>
    public void TryParalyze()
    {
        if (hp <= 0 || state is EState.Die or EState.Dead or EState.Cleanup)
        {
            return;
        }

        paralyzed = true;
        attitude = EAttitude.Upset;
        attackTarget = null;
    }

    /// <summary>
    /// A blow ends Confusion and Paralyze: the creature's own, by the player or across the ally divide, or
    /// one of the player's on its kind within hearing (UW.EXE 0x1b8fa, critter_mv, AI.C). A confused one stops
    /// its drunken walk.
    /// </summary>
    private void EndMindSpells()
    {
        paralyzed = false;
        if (confused)
        {
            confused = false;
            if (state == EState.Wander)
            {
                SetState(EState.Idle);
            }
        }
    }

    /// <summary>
    /// The Ally spell has taken: the creature becomes the player's ally, and one that was not an ally
    /// already gives up whatever it was doing and wanders (UW.EXE 0x34c98, sp_charm, SPELLS.C). A fight it
    /// was in ends, against the player or a creature; the next blow of the player's it hears takes it into
    /// his (AllyJoinsFight()). An order to attack or flee from the player goes too, an ally's included: on
    /// goal 5 against him the creature turns hostile again on its next update. A cast on an ally changes
    /// nothing else: its alliance keeps its account and its time. Magic.CastAlly() has asked for the
    /// creature's resistance first (ResistedAlly()).
    /// </summary>
    public void TryAlly()
    {
        if (!playerAlly || ((goal is EGoal.AttackTarget5 or EGoal.FleeTarget or EGoal.AttackTarget9) && gtarg == 1))
        {
            goal = EGoal.Wander2;
            gtarg = 0;
        }

        if (!playerAlly)
        {
            BeginAlliance(attitude);
            attitude = EAttitude.Friendly;
            attackTarget = null;
            savedTargetIndex = 0;
        }
    }

    /// <summary>
    /// The creature resisted the Ally spell: one step of attitude down, and a hostile one comes for the
    /// player. Ours, the user's rule of 5 December 2026: the original's resisted cast does nothing (UW.EXE
    /// 0x34c98, sp_charm, SPELLS.C). An ally takes no offence.
    /// </summary>
    public void ResistedAlly()
    {
        if (playerAlly || hp <= 0)
        {
            return;
        }

        if (attitude > EAttitude.Hostile)
        {
            --attitude;
        }
        if (attitude == EAttitude.Hostile)
        {
            TurnOnPlayer(true);
        }
    }

    /// <summary>
    /// The creature becomes the player's ally, its attitude before kept for the end (EndAlliance()). Only the
    /// first time: a cast or a talk on an ally keeps the account it has.
    /// </summary>
    public void BeginAlliance(EAttitude before)
    {
        if (playerAlly)
        {
            return;
        }

        playerAlly = true;
        allyAttitudeBefore = before;
        allyRobbed = false;
        allyFought = false;
    }

    /// <summary>
    /// The player has had what he demanded of this ally in a trade (Conversations, do_demand): it will
    /// remember when the alliance ends (EndAlliance()).
    /// </summary>
    public void RobbedWhileAlly()
    {
        if (playerAlly)
        {
            allyRobbed = true;
        }
    }

    /// <summary>
    /// The alliance is over, and the creature's attitude from before it comes back changed by what the
    /// alliance cost it: two steps down if the player robbed it in a trade, one if it had to fight for
    /// him, both if both, and one step up if neither and the alliance ran its course
    /// (<paramref name="ranItsCourse"/>), so a hostile creature is left upset; the player's blow, which also
    /// ends it, earns no step up. A creature he summoned is left upset whatever happened. One left hostile
    /// comes for him. The user's rules of 5 December 2026: the original's ally keeps the attitude it was given,
    /// friendly, or hostile from a fight it joined (UW.EXE 0x1b8fa, critter_mv, AI.C), when the bit goes
    /// (UW.EXE 0x70b2e, yearly_checkup, and 0x70c05, up_crit, CRITTIME.C).
    /// </summary>
    public void EndAlliance(bool ranItsCourse)
    {
        if (!playerAlly)
        {
            return;
        }

        playerAlly = false;
        attackTarget = null;
        savedTargetIndex = 0;
        if (summonedByPlayer)
        {
            attitude = EAttitude.Upset;
        }
        else
        {
            int change = (allyRobbed ? -2 : 0) + (allyFought ? -1 : 0);
            if (change == 0 && ranItsCourse)
            {
                change = 1;
            }
            attitude = (EAttitude)Mathf.Clamp((int)allyAttitudeBefore + change, (int)EAttitude.Hostile, (int)EAttitude.Friendly);
        }
        allyRobbed = false;
        allyFought = false;

        if (attitude == EAttitude.Hostile && hp > 0)
        {
            TurnOnPlayer(true);
        }
    }

    /// <summary>
    /// A conversation has left an ally's attitude at 3 or below: the alliance ends with the attitude the script
    /// gave, no account kept (the original sets it and keeps the bit, UW.EXE 0x70892, update_converse_data,
    /// CONVVARS.C). A hostile one comes for the player.
    /// </summary>
    public void EndAllianceAt(EAttitude given)
    {
        if (!playerAlly)
        {
            attitude = given;
            return;
        }

        playerAlly = false;
        attackTarget = null;
        savedTargetIndex = 0;
        allyRobbed = false;
        allyFought = false;
        attitude = given;
        if (attitude == EAttitude.Hostile && hp > 0)
        {
            TurnOnPlayer(false);
        }
    }

    /// <summary>
    /// The creature has just turned hostile through no blow: it growls if it can be heard, and one active
    /// near the player knows where he is and comes for him.
    /// </summary>
    private void TurnOnPlayer(bool growl)
    {
        if (!isActiveAndEnabled || PlayerObject.Player == null)
        {
            return;
        }

        if (growl)
        {
            PlayAlertSound();
        }

        Vector2Int ownTile = TileOf(transform.position);
        Vector2Int playerTile = TileOf(PlayerObject.Player.transform.position);
        if (Perception.WithinThinkingRange(playerTile.x - ownTile.x, playerTile.y - ownTile.y))
        {
            awareOfPlayer = true;
            chaseBlocked = false;
            EngageTarget();
        }
    }

    /// <summary>
    /// The Confusion spell has taken: the creature, upset, staggers about as if drunk (DrunkWalk()) until it,
    /// or one of its kind within hearing, is struck (EndMindSpells()). The original gives it goal 2 and attitude
    /// 1 with no clock (UW.EXE 0x34d13, sp_confusion, and UW.EXE 0x34c29, hit_critter_goal, SPELLS.C), and only a
    /// blow changes the goal (UW.EXE 0x1b8fa, critter_mv, AI.C). The remake ran it 30 s and left the attitude
    /// (fix 720), and wrote the Wander state without a path, so one standing still froze while GetLookahead()
    /// threw on every frame (fix 497).
    /// </summary>
    public void TryConfuse()
    {
        if (hp <= 0 || state is EState.Die or EState.Dead or EState.Cleanup or EState.Converse)
        {
            return;
        }

        confused = true;
        attitude = EAttitude.Upset;
        attackTarget = null;
        returnToPost |= HoldsPost();
        SetState(EState.Wander);
    }

    // The lazy ticks of an idle creature and of its wander (IdleSetsOff(), WanderStops()): the time to the
    // next, the original's frame of four, and whether the wander is one the idle started.
    private float idleTick;
    private int idleFrame;
    private float wanderTick;
    private int wanderFrame;
    private bool idleWander;

    /// <summary>
    /// Whether an idle creature sets off on a wander now: the original's standing creature (UW.EXE 0x18cb1,
    /// crit_drunkwalk, AI.C, goal 2, every wanderer's walk there) thinks every 6/16 s, moves on a frame of four
    /// half the time, and on the fourth sets off with chance lazy/16, lazy the low nibble of critterStats byte
    /// 0x1f (CritterData.Lazy). On average a bat (14) stands 1.7 s, a goblin (9) 2.7 s, a golem (2) 12 s, the
    /// reaper (1) 24 s; a type whose data has no lazy value (79, 125, 126) never. It replaces the wander at the
    /// end of each idle clip, Kweepa's, which every creature took alike; the user's choice of 9 December 2026
    /// (fix 85).
    /// </summary>
    private bool IdleSetsOff()
    {
        idleTick -= WorldTime.DeltaTime;
        if (idleTick > 0.0f)
        {
            return false;
        }

        idleTick = Mathf.Max(idleTick + 6.0f / 16.0f, 0.0f);
        if (idleFrame == 3 && Random.Range(0, 16) < stats.Lazy)
        {
            return true;
        }

        if (Random.Range(0, 2) == 0)
        {
            idleFrame = (idleFrame + 1) % 4;
        }
        return false;
    }

    /// <summary>
    /// Whether a wander started from the idle stops now, short of its point: the original's walker thinks
    /// every 4/16 s, moves on a frame each time, and on the fourth stops with chance (15 - lazy)/16 (UW.EXE
    /// 0x18cb1): once a second a goblin stops six times in sixteen, a bat once. Its veer is not carried: the
    /// remake's wander walks a path to a point near home, Kweepa's, which a veer would turn into a wall.
    /// </summary>
    private bool WanderStops()
    {
        wanderTick -= WorldTime.DeltaTime;
        if (wanderTick > 0.0f)
        {
            return false;
        }

        wanderTick = Mathf.Max(wanderTick + 4.0f / 16.0f, 0.0f);
        bool stops = wanderFrame == 3 && stats.Lazy < Random.Range(0, 16);
        wanderFrame = (wanderFrame + 1) % 4;
        return stops;
    }

    // The drunken walk's state: the time to its next step, whether it stands, the original's frame of four,
    // a bump to turn from, and the heading it keeps (DrunkWalk()).
    private float drunkTick;
    private bool drunkStanding;
    private int drunkFrame;
    private bool drunkBumped;
    private float drunkYaw;

    // The sway laid over the heading of the drunken walk, ours: how far each way and how long a full sway.
    private const float drunkSwayDegrees = 20.0f;
    private const float drunkSwaySeconds = 1.6f;

    /// <summary>
    /// A confused creature staggers about: the original's drunken walk, goal 2 (UW.EXE 0x18cb1, crit_drunkwalk,
    /// AI.C), on its own tick - a quarter of a second walking, 6/16 standing - with the creature's lazy value,
    /// the low nibble of critterStats byte 0x1f. Every fourth frame a walker stops with chance (15 - lazy)/16
    /// and one standing sets off with lazy/16; a walker veers up to 45 degrees either way with chance
    /// (lazy + 8)/64 a step, one standing with lazy/128, and a walker that bumped into something turns a quarter
    /// left or right. Ours: it walks at the walk's speed and clip, with a sway laid over its heading, and keeps
    /// to the tiles its paths may reach (GetValidNeighbours(), pathRange) and to open doors. The original's walker
    /// also steers round the player (UW.EXE 0x1a4cd, crit_avoid_player, AI.C): not carried.
    /// </summary>
    private void DrunkWalk()
    {
        int lazy = stats.Lazy;
        drunkTick -= WorldTime.DeltaTime;
        if (drunkTick <= 0.0f)
        {
            bool wasStanding = drunkStanding;
            if (drunkFrame == 3)
            {
                drunkStanding = drunkStanding ? lazy <= Random.Range(0, 16) : lazy < Random.Range(0, 16);
            }

            if (!drunkStanding)
            {
                if (drunkBumped)
                {
                    drunkYaw += Random.Range(0, 2) == 0 ? 90.0f : -90.0f;
                }
                else if (Random.Range(0, 64) < lazy + 8)
                {
                    drunkYaw += DrunkVeer();
                }
                drunkFrame = (drunkFrame + 1) % 4;
            }
            else
            {
                if (Random.Range(0, 128) < lazy)
                {
                    drunkYaw += DrunkVeer();
                }
                if (Random.Range(0, 2) == 0)
                {
                    drunkFrame = (drunkFrame + 1) % 4;
                }
            }

            drunkBumped = false;
            drunkTick += drunkStanding ? 6.0f / 16.0f : 4.0f / 16.0f;
            if (drunkTick <= 0.0f)
            {
                drunkTick = 4.0f / 16.0f;
            }

            if (drunkStanding != wasStanding)
            {
                slot = drunkStanding ? 32 : 128;
                frameIndex = 0;
                frameTime = 0.0f;
                ChangeAnimation(drunkStanding ? "Idle" : GaitClip(WalkSpeed));
            }
        }

        AdvanceAnim(drunkStanding ? 0.8f : 0.3f);

        // The sway: the heading swings to and fro, and the walk follows the body.
        float sway = drunkSwayDegrees * Mathf.Sin(2.0f * Mathf.PI * (WorldTime.Now - stateStartTime) / drunkSwaySeconds);
        Quaternion facing = Quaternion.Euler(0.0f, drunkYaw + (drunkStanding ? 0.0f : sway), 0.0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, wanderTurnSpeed * WorldTime.DeltaTime);
        if (drunkStanding || WorldTime.DeltaTime <= 1e-7f)
        {
            return;
        }

        Vector3 dir = transform.forward;
        dir.y = 0.0f;
        dir.Normalize();
        if (!DrunkMoveAllowed(dir, WalkSpeed * WorldTime.DeltaTime))
        {
            drunkBumped = true;
            return;
        }

        ScaleGait(WalkSpeed);
        Vector3 motion = WalkSpeed * WorldTime.DeltaTime * dir;
        if (movementType != EMovementType.Flying)
        {
            motion -= 3.0f * WorldTime.DeltaTime * Vector3.up;
        }
        motion = ApplyOverlapAvoidance(motion, updateWallRubTime: false);
        if (movementType == EMovementType.Swimming)
        {
            swimmerDesiredMotion = motion;
            return;
        }

        Vector3 oldPos = transform.position;
        RememberPushSpeed(motion);
        cachedCharacterController.Move(motion);
        Vector3 moved = transform.position - oldPos;
        moved.y = 0.0f;
        motion.y = 0.0f;
        if (moved.magnitude < 0.5f * motion.magnitude)
        {
            drunkBumped = true;
        }
    }

    // A veer of the drunken walk: the original's rand() % 0x40 + 0xe0 of a turn of 256, -32 to +31.
    private static float DrunkVeer()
    {
        return (Random.Range(0, 64) - 32) * (360.0f / 256.0f);
    }

    /// <summary>
    /// Whether the drunken walk may take a step along dir. Its body keeps to its own tile and to the
    /// neighbours its paths could take - no drop beyond a step, no lava, no water for a walker, no wall
    /// (GetValidNeighbours()) - and to open doors, within pathRange of home or no farther from it: a probe
    /// ahead and eight points round its body a little wider than it, where it would stand, must all be
    /// on those tiles, or fewer of them off than now, so that one already at an edge can step back. Only
    /// the tile ahead was asked before: walking along an edge, the body hung over it and slid off
    /// (the user's test m. of mod 2050).
    /// </summary>
    private bool DrunkMoveAllowed(Vector3 dir, float step)
    {
        Vector2Int here = TileOf(transform.position);
        Tile hereTile = LevelLoader.GetTile(here.x, here.y);
        Tile home = LevelLoader.GetTile(xhome, yhome);
        if (hereTile == null || home == null)
        {
            return false;
        }

        List<Tile> open = GetValidNeighbours(hereTile, home, 64, null);
        open.RemoveAll(t => (t.door != null && !t.door.isOpen) || !WithinDrunkRange(t, hereTile, home));

        float radius = cachedCharacterController != null ? cachedCharacterController.radius : 0.3f;
        Vector3 next = transform.position + step * dir;
        if (!DrunkPointAllowed(next + (radius + 0.4f) * dir, here, open))
        {
            return false;
        }

        int after = DrunkPointsOff(next, radius + 0.2f, here, open);
        return after == 0 || after < DrunkPointsOff(transform.position, radius + 0.2f, here, open);
    }

    // Within the range of home, or no farther from it: one that a chase took beyond it is not penned in.
    private bool WithinDrunkRange(Tile t, Tile here, Tile home)
    {
        int nx = t.x - home.x, ny = t.y - home.y, hx = here.x - home.x, hy = here.y - home.y;
        return nx * nx + ny * ny <= pathRange * pathRange || nx * nx + ny * ny <= hx * hx + hy * hy;
    }

    // Whether a point is on the creature's own tile or on one of the open neighbours.
    private static bool DrunkPointAllowed(Vector3 p, Vector2Int here, List<Tile> open)
    {
        Vector2Int at = TileOf(p);
        return at == here || open.Exists(t => t.x == at.x && t.y == at.y);
    }

    // How many of eight points round a centre, at the given distance, are off the allowed tiles.
    private static int DrunkPointsOff(Vector3 centre, float distance, Vector2Int here, List<Tile> open)
    {
        int off = 0;
        for (int k = 0; k < 8; ++k)
        {
            float a = k * 0.25f * Mathf.PI;
            if (!DrunkPointAllowed(centre + distance * new Vector3(Mathf.Cos(a), 0.0f, Mathf.Sin(a)), here, open))
            {
                ++off;
            }
        }

        return off;
    }

    /// <summary>A goal that keeps the creature where it was placed: the four stand goals and the wait to talk.</summary>
    private bool HoldsPost()
    {
        return goal is EGoal.Stand0 or EGoal.Stand7 or EGoal.Stand11 or EGoal.Stand12 or EGoal.AwaitConversation;
    }

    /// <summary>
    /// A creature that holds a post, its confusion over: it walks back to its home tile, where every such
    /// creature of the nine levels is placed, and turns the way it was placed. Ours: the original's Confusion
    /// gives it goal 2 for good (UW.EXE 0x34d13, sp_confusion, SPELLS.C), so it wanders until struck and its
    /// post is lost; the user's choice of 5 December 2026. With no way back it stays where it is.
    /// </summary>
    private void WalkBackToPost()
    {
        Tile home = LevelLoader.GetTile(xhome, yhome);
        if (home != null && TileOf(transform.position) != new Vector2Int(xhome, yhome))
        {
            GetPath(out List<Vector3> toPost, transform.position, AdjustWanderPoint(home), mayCrossLava: false);
            if (toPost.Count > 0)
            {
                path = toPost;
                SetState(EState.TurnToWander);
                return;
            }
        }
        else if (home != null)
        {
            // At its post: the idle turns it the way it was placed (UUObject.angle), as it turns an alerted one.
            alertTurnYaw = 45.0f * angle;
        }

        returnToPost = false;
    }

    /// <summary>
    /// Halves the creature's strength, weapon damage and defence, and its missiles' damage, for <paramref name="_curseTime"/>
    /// seconds: the remake's own, for the orb of level 7 (OrbRock). The Curse spell cast it on the creatures ahead for 30 s
    /// until 18 December 2026; it now wards the caster, as the original's (Magic.CurseWard(), fix 171).
    /// </summary>
    public void TryCurse(float _curseTime)
    {
        curseTime = _curseTime;
        curseMultiplier = 0.5f;
    }

    private static readonly int emissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

    protected void Footstep(string boneName)
    {
        PlayFootstep(boneName);
    }

    /// <summary>One footstep at the bone, or above the feet without one; the clip's length, 0 for none.</summary>
    private float PlayFootstep(string boneName)
    {
        Vector3 at = SoundOrigin;
        if (boneName.Length > 0)
        {
            Transform bone = Utils.FindDeepChild(transform, boneName);
            if (bone != null)
            {
                at = bone.position;
            }
        }

        CritterSoundCategory[] sounds = GetSounds();
        if (sounds == null)
        {
            return 0.0f;
        }

        foreach (var category in sounds)
        {
            if (category.soundType == CritterSoundType.Footstep)
            {
                AudioClip clip = category.GetRandomClip();
                if (clip != null)
                {
                    Utils.PlayClipOccluded(clip, at, 10.0f, AudioRolloffMode.Linear, category.volume);
                    return clip.length;
                }
                break;
            }
        }

        return 0.0f;
    }

    private bool footstepEventsChecked;
    private bool footstepEvents;
    private int stepHalfCycle = -1;
    private float stepBusyUntil;

    /// <summary>Whether a clip of this creature's animator plays a footstep, as a walk clip does.</summary>
    private bool HasFootstepEvents()
    {
        if (!footstepEventsChecked)
        {
            footstepEventsChecked = true;
            RuntimeAnimatorController controller = cachedAnimator != null ? cachedAnimator.runtimeAnimatorController : null;
            if (controller != null)
            {
                foreach (AnimationClip clip in controller.animationClips)
                {
                    foreach (AnimationEvent clipEvent in clip.events)
                    {
                        // Most walkers step through PlaySound("Footstep"), a few through Footstep()
                        footstepEvents |= clipEvent.functionName == nameof(Footstep)
                            || (clipEvent.functionName == nameof(PlaySound) && clipEvent.stringParameter == nameof(CritterSoundType.Footstep));
                    }
                }
            }
        }

        return footstepEvents;
    }

    /// <summary>
    /// Footsteps for a creature whose sound data has them and whose clips never play one: the two
    /// lurkers, whose swim has a clip of its own, and the Slasher of Veils. The original plays a moving
    /// creature's sound on the odd frames of its four-frame walk sequence (UW.EXE 0x1b8fa (critter_mv,
    /// AI.C)): the lurkers' is a splash, sound 5, the Slasher's the two steps, 1 and 2. Here a step comes at
    /// each half of the Walk or Run clip, and not before the last one is three quarters through, so the
    /// lurkers' long swim clip does not pile up on itself.
    /// </summary>
    private void StepWithoutFootstepEvents()
    {
        if (cachedAnimator == null || cachedAnimator.speed <= 0.0f || !HasSound(CritterSoundType.Footstep) || HasFootstepEvents())
        {
            return;
        }

        AnimatorStateInfo clipState = cachedAnimator.GetCurrentAnimatorStateInfo(0);
        if (!clipState.IsName("Walk") && !clipState.IsName("Run"))
        {
            stepHalfCycle = -1;
            return;
        }

        int halfCycle = Mathf.FloorToInt(clipState.normalizedTime * 2.0f);
        if (halfCycle == stepHalfCycle)
        {
            return;
        }

        bool first = stepHalfCycle < 0;
        stepHalfCycle = halfCycle;
        if (!first && WorldTime.Now >= stepBusyUntil)
        {
            stepBusyUntil = WorldTime.Now + 0.75f * PlayFootstep("");
        }
    }

    protected void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.CritterDebug;
#if UNITY_EDITOR && false
        if (PlayerObject.Player.controlsDisabled == 0)
        {
            if ((PlayerObject.Player.mainCamera.transform.position - transform.position).sqrMagnitude < 150.0f)
            {
                DebugGUI.DrawTextOnGUI(transform.position, $"{state.ToString()}; {attitude.ToString()}; {currentAnimation}",
                    debugFont);

                if (path != null && path.Count > 0)
                {
                    DebugGUI.DrawTextOnGUI(GetLookahead(0.5f), "e", debugFont);
                    DebugGUI.DrawTextOnGUI(path[0], "o", debugFont);
                }
            }
        }
#endif
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);

        if (data is CritterSaveData critterData)
        {
            critterData.hp = hp;
            critterData.originalHp = originalHp;
            critterData.goal = (int)goal;
            critterData.gtarg = gtarg;
            critterData.critterLevel = critterLevel;
            critterData.talkedTo = talkedTo;
            critterData.attitude = (int)attitude;
            critterData.yhome = yhome;
            critterData.xhome = xhome;
            critterData.heading = heading;
            critterData.hunger = hunger;
            critterData.whoami = (int)whoami;
            critterData.elite = elite;
            critterData.lootAlreadyMade = lootAlreadyMade;
            critterData.repeatTrapCopy = repeatTrapCopy;
            critterData.repopulationMark = repopulationMark;
            critterData.repopulationTrap = repopulationTrap;
            critterData.repopulationCopy = repopulationCopy;
            critterData.lastBlowByPlayer = lastBlowByPlayer;
            critterData.movementType = (int)movementType;
            critterData.state = (int)state;
            critterData.stateTime = stateTime;
            critterData.playerAlly = playerAlly;
            critterData.summonerIndex = summonerIndex;
            critterData.attackTargetHandle = attackTarget != null && attackTarget.hp > 0 ? attackTarget.conversationHandle : 0;
            critterData.allyAttitudeBefore = (int)allyAttitudeBefore + 1;
            critterData.allyRobbed = allyRobbed;
            critterData.allyFought = allyFought;
            critterData.summonedByPlayer = summonedByPlayer;
            critterData.barterLikes = likes.ConvertAll(e => (int)e);
            critterData.barterDislikes = dislikes.ConvertAll(e => (int)e);
            critterData.path = path != null ? new List<Vector3>(path) : null;
            critterData.awareOfPlayer = awareOfPlayer;
            critterData.alertedByPlayer = alertedByPlayer;
            critterData.provokedFromRange = provokedFromRange;
            critterData.afraid = afraid;
            critterData.cornered = cornered;
            critterData.playerAway = playerAway;
            critterData.playerLeftAt = playerLeftAt;

            // Save animator state - when in transition save target state so we don't persist the source (e.g. Idle during Idle->Walk)
            if (cachedAnimator != null)
            {
                AnimatorStateInfo stateInfo = cachedAnimator.IsInTransition(0)
                    ? cachedAnimator.GetNextAnimatorStateInfo(0)
                    : cachedAnimator.GetCurrentAnimatorStateInfo(0);
                critterData.animatorStateHash = stateInfo.fullPathHash;
                critterData.animatorNormalizedTime = stateInfo.normalizedTime % 1.0f; // Keep within 0-1
                critterData.animatorSpeed = cachedAnimator.speed;
                critterData.currentAnimation = currentAnimation; // Save currentAnimation verbatim
            }
            else
            {
                critterData.animatorStateHash = 0;
                critterData.animatorNormalizedTime = 0f;
                critterData.animatorSpeed = 1f;
                critterData.currentAnimation = currentAnimation ?? "Idle";
            }

            // Save status effect timers
            critterData.paralyzed = paralyzed;
            critterData.confused = confused;
            critterData.returnToPost = returnToPost;
            critterData.curseTime = curseTime;
            critterData.damagedTimer = damagedTimer;

            // Save state machine variables
            critterData.actionDone = actionDone;
            critterData.deathProcessed = deathProcessed;
            critterData.remainsSpawned = remainsSpawned;
            critterData.wallRubTime = wallRubTime;
            critterData.initialTurnAngle = initialTurnAngle;

            // Save attack lunge state
            critterData.mLungeTime = mLungeTime;
            critterData.mLungeDirection = mLungeDirection;
            critterData.mLungeDestination = mLungeDestination;

            // Save sprite animation state
            critterData.frameTime = frameTime;
            critterData.frameIndex = frameIndex;

            // Save loot
            if (loot != null && loot.Count > 0)
            {
                critterData.loot = new List<ObjectSaveData>();
                foreach (UUObject lootObj in loot)
                {
                    if (lootObj != null)
                    {
                        critterData.loot.Add(lootObj.SaveToData());
                    }
                }
            }

            // Save conversation state
            critterData.charGlobals = charGlobals != null ? (short[])charGlobals.Clone() : null;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);

        if (data is CritterSaveData critterData)
        {
            hp = critterData.hp;
            originalHp = critterData.originalHp;
            goal = (EGoal)critterData.goal;
            gtarg = critterData.gtarg;
            critterLevel = critterData.critterLevel;
            talkedTo = critterData.talkedTo;
            attitude = (EAttitude)critterData.attitude;
            yhome = critterData.yhome;
            xhome = critterData.xhome;
            heading = critterData.heading;
            hunger = critterData.hunger;
            whoami = (EWhoAmI)critterData.whoami;
            elite = critterData.elite;
            lootAlreadyMade = critterData.lootAlreadyMade;
            repeatTrapCopy = critterData.repeatTrapCopy;
            repopulationMark = critterData.repopulationMark;
            repopulationTrap = critterData.repopulationTrap;
            repopulationCopy = critterData.repopulationCopy;
            lastBlowByPlayer = critterData.lastBlowByPlayer;
            RefreshMarkersFromLevel();
            movementType = (EMovementType)critterData.movementType;
            if (movementType == EMovementType.TwilightZone)
            {
                // a save from before the ghosts flew
                movementType = GetMovementTypeFromData();
            }
            state = (EState)critterData.state;
            // The animator is put back on its saved clip at its next update: LeftClip() waits for it.
            stateStartTime = WorldTime.Now;
            stateTime = critterData.stateTime;
            playerAlly = critterData.playerAlly;
            summonerIndex = critterData.summonerIndex;
            attackTarget = null;
            savedTargetIndex = critterData.attackTargetHandle;
            allyAttitudeBefore = critterData.allyAttitudeBefore > 0 ? (EAttitude)(critterData.allyAttitudeBefore - 1) : EAttitude.Mellow;
            allyRobbed = critterData.allyRobbed;
            allyFought = critterData.allyFought;
            summonedByPlayer = critterData.summonedByPlayer;
            if (playerAlly && critterData.allyAttitudeBefore == 0)
            {
                // An ally from before the alliance kept an account was the player's summon: Summon Monster
                // was the one thing that made an ally then. It is one again, upset beneath (the user's choice).
                summonedByPlayer = true;
                attitude = EAttitude.Upset;
                allyAttitudeBefore = EAttitude.Upset;
            }
            if (critterData.barterLikes != null)
            {
                likes = critterData.barterLikes.ConvertAll(e => (EObjectType)e);
            }
            if (critterData.barterDislikes != null)
            {
                dislikes = critterData.barterDislikes.ConvertAll(e => (EObjectType)e);
            }
            path = critterData.path != null ? new List<Vector3>(critterData.path) : null;
            awareOfPlayer = critterData.awareOfPlayer;
            alertedByPlayer = critterData.alertedByPlayer;
            provokedFromRange = critterData.provokedFromRange;
            afraid = critterData.afraid;
            cornered = critterData.cornered;
            playerAway = critterData.playerAway;
            playerLeftAt = critterData.playerLeftAt;

            // Store animator state for restoration in PostLoadInitialize
            savedAnimatorStateHash = critterData.animatorStateHash;
            savedAnimatorNormalizedTime = critterData.animatorNormalizedTime;
            savedAnimatorSpeed = critterData.animatorSpeed;
            currentAnimation = critterData.currentAnimation ?? "Idle"; // Restore currentAnimation verbatim

            // Restore status effect timers
            // An older save kept the two spells as clocks: one still running is the spell held.
            paralyzed = critterData.paralyzed || critterData.paralyzeTime > 0.0f;
            confused = critterData.confused || critterData.confusionTime > 0.0f;
            returnToPost = critterData.returnToPost;
            curseTime = critterData.curseTime;
            curseMultiplier = curseTime > 0.0f ? 0.5f : 1.0f;
            damagedTimer = critterData.damagedTimer;

            // Restore state machine variables
            actionDone = critterData.actionDone;
            deathProcessed = critterData.deathProcessed;
            remainsSpawned = critterData.remainsSpawned;
            wallRubTime = critterData.wallRubTime;
            initialTurnAngle = critterData.initialTurnAngle;

            // Restore attack lunge state
            mLungeTime = critterData.mLungeTime;
            mLungeDirection = critterData.mLungeDirection;
            mLungeDestination = critterData.mLungeDestination;

            // Restore sprite animation state
            frameTime = critterData.frameTime;
            frameIndex = critterData.frameIndex;

            // Restore loot
            if (critterData.loot != null && critterData.loot.Count > 0)
            {
                loot = new List<UUObject>();
                foreach (ObjectSaveData lootData in critterData.loot)
                {
                    if (lootData.objectType == 0 && type is not EObjectType.MountainmanA and not EObjectType.MountainmanB)
                    {
                        Debug.Log($"Hand axe in loot for {name} {objectIndex}");
                    }
                    LevelObject lootObj = SaveGameManager.sInstance.CreateObjectFromSaveData(lootData);
                    if (lootObj is UUObject uuLootObj)
                    {
                        loot.Add(uuLootObj);
                        // Initialize the loot item but keep it inactive (not positioned)
                        // Loot will be positioned when critter dies via SpawnCorpseContents()
                        uuLootObj.PostLoadInitialize(restoredFromSave: true);
                        uuLootObj.gameObject.SetActive(false);
                    }
                }

                // Ensure containers in restored loot have their contents filled
                FillLootContainerContents();
            }

            // What a conversation gave this creature used to be kept in contents, read by no barter
            // and no death: it joins the inventory, as ConversationReceive() puts it there now.
            if (contents != null && contents.Count > 0)
            {
                foreach (UUObject given in contents)
                {
                    if (given != null)
                    {
                        given.gameObject.SetActive(false);
                        loot.Add(given);
                    }
                }
                contents.Clear();
            }

            // Restore conversation state
            charGlobals = critterData.charGlobals != null ? (short[])critterData.charGlobals.Clone() : null;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        CritterSaveData data = new CritterSaveData();
        PopulateSaveData(data);

        return new ObjectSaveData
        {
            objectTypeName = GetType().Name,
            objectType = (int)type,
            objectIndex = objectIndex,
            level = levelIndex,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
            return;

        CritterSaveData data = JsonUtility.FromJson<CritterSaveData>(objData.jsonData);
        RestoreFromSaveData(data);
    }
}
