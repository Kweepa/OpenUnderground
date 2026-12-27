using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using System.Runtime.CompilerServices;
using Game.Scripts.CritterVariants;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

public class PlayerObject : MonoBehaviour
{
    public MonoBehaviour[] itemsToSpawn;

    public float groundSpeed = 6.0f;
    public float encumberedSpeed = 1.0f;
    public float combatSpeed = 3.0f;
    [Tooltip("Stamina: 0 = empty, 1 = full. Drains over 10s when sprinting, recovers over 20s when not.")]
    [Range(0f, 1f)]
    public float stamina = 1.0f;
    private const float staminaDrainTime = 10f;
    private const float staminaRecoverTime = 20f;
    private const float staminaDepletedRecoverDelay = 2f;
    /// <summary>Seconds remaining before stamina can recover after depleting to 0. Zero or less means not in delay. Saved so delay survives save/load.</summary>
    public float staminaRecoverDelayRemaining;
    public AudioClip pickupClip;

    public AudioClip[] footsteps;
    public AudioClip[] splashes;
    public AudioClip[] waterWalkSteps;
    public AudioClip[] lavaWalkSteps;
    public AudioClip[] landingSounds;
    public AudioClip[] jumpSounds;
    public AudioClip[] grunts;
    public AudioClip[] maleGrunts;

    public Font font;

    public EndGame endGame;

    public CharacterController cachedCharacterController;

    public Camera mainCamera;

    private Transform weaponView;

    /// <summary>
    /// The held weapon's parent: a child of the camera, squashed along the view by tan(30) / tan(field / 2).
    /// The weapons' poses were made for the camera's 60 degrees vertical; with every point's depth multiplied
    /// by that factor, x / (k z tan(field / 2)) is x / (z tan 30), so each weapon, and the sling's whirl,
    /// draws exactly as it does at 60 degrees whatever the Field of view row and the screen's shape.
    /// </summary>
    public Transform WeaponView
    {
        get
        {
            if (weaponView == null)
            {
                weaponView = new GameObject("WeaponView").transform;
                weaponView.SetParent(mainCamera.transform, false);
                UpdateWeaponView();
            }
            return weaponView;
        }
    }

    private void UpdateWeaponView()
    {
        if (weaponView != null)
        {
            float depth = Mathf.Tan(30f * Mathf.Deg2Rad) / Mathf.Tan(0.5f * mainCamera.fieldOfView * Mathf.Deg2Rad);
            weaponView.localScale = new Vector3(1f, 1f, depth);
        }
    }
    
    private readonly Collider[] cachedColliders = new Collider[16];

    // bitfield
    public EControlMask controlsDisabled;

    public bool controlsActive => controlsDisabled == 0;

    public float flightBobSpeed = 2.0f;
    public float flightBobScale = 0.001f;

    public float cameraOffset = 0.85f;
    [Tooltip("Walk camera bob amplitude (world units). Lowest point aligns with footstep.")]
    public float cameraBobAmplitude = 0.05f;
    [Tooltip("How fast the camera bob returns to rest when stopping (units/sec).")]
    public float cameraBobReturnSpeed = 0.4f;

    [Tooltip("Mouse look smoothing time (seconds). 0 = raw input. Gamepad is unaffected.")]
    [SerializeField] private float mouseLookSmoothingTime = 0.1f;

    public float footstepMultiplier = 0.028f;
    public float swimstepMultiplier = 0.05f;

    private Vector3 flightVelocity;
    private float flightBobTime;

    // The speed of the last frame on the ground, held in the air (fix 290).
    private float airMoveSpeed;

    // What is left of that speed after Slow Fall has caught the fall or a wall has been struck in
    // the air: 1 on the ground (fixes 734 and 735).
    private float airSpeedScale = 1.0f;

    // How long the player has been off the ground, for Slow Fall's hold (fix 735).
    private float airTime;

    // The downward speed the player left the ground with: the push that keeps him on a slope when he walks
    // off an edge, none from a jump. A fall is measured without it, as in the original, which starts a fall
    // from rest (fix 54).
    private float fallStartDownSpeed;

    // The horizontal velocity the last move made, and its frame: what the player brings to a wall (fix 734).
    private Vector3 lastHorizontalVelocity;
    private int lastHorizontalVelocityFrame = -1;

    // The flattened normal of the wall the move ran into, the most head-on of its contacts, or zero (fix 734).
    private Vector3 wallHitNormal;

    // A wall already struck since the player left the ground: the original bounces him off it, here he stays
    // against it, and one impact a jump is the original's (fix 734).
    private bool wallStruckInAir;

    public static PlayerObject Player { get; private set; }

    public class ClassData
    {
        public byte minStrength;
        public byte minIntellect;
        public byte minDexterity;
        public byte pointsRemaining;
        public List<byte[]> skills = new ();
    }

    public static ClassData[] classData = new ClassData[Enum.GetNames(typeof(EPlayerClass)).Length];

    // might not be the first place you would normally reach these levels at
    private static readonly Vector3[] levelStarts =
    {
        Vector3.zero,
        new(98, 10, 7),
        new(23, 10, 115), // level 2
        //new(184, 4, 14), // level 2 shak
        new(127, 10, 184), // level 3
        //new(76, 10, 66), // level 3 prisoner
        new(125, 7, 7),
        new(120, 3, 80),
        new(130, 10, 83),
        new(58, 10, 40),
        new(180, 10, 7),
        new(81, 5, 72)
    };

    public void DebugJumpToLevelStart()
    {
        transform.position = levelStarts[LevelLoader.sLevelLoader.loadedLevel];
        if (LevelLoader.sLevelLoader.loadedLevel == 9)
        {
            transform.rotation = Quaternion.AngleAxis(90.0f, Vector3.up);
        }
    }

    /// <summary>
    /// What a monster's attack roll is made against. Armour is deliberately not part of it: the
    /// original keeps this number as the Defense skill plus half the skill of the weapon in hand
    /// (UW.EXE 0x7e535 and 0x7e5f8) and spends armour on the damage instead, in
    /// <see cref="AbsorbWithArmour"/>. Adding armour here made a plate-armoured player untouchable
    /// rather than merely hard to hurt. A shield spell is out for the same reason and now sits in
    /// <see cref="Inventory.GetArmourByBodyPart"/>: it soaks damage on every body part.
    /// </summary>
    public int GetDefence()
    {
        return GetDefence(false);
    }

    /// <summary>
    /// The same figure as the player knows it, for the panel: magic coming from an item he has not
    /// identified is left out, the way a worn piece leaves its enchantment out of
    /// <see cref="UUObject.GetKnownDefence"/>. It is still defending him - the roll calls
    /// <see cref="GetDefence()"/> - the number just does not do the Lore roll's job.
    /// </summary>
    public int GetKnownDefence()
    {
        return GetDefence(true);
    }

    private int GetDefence(bool asKnown)
    {
        // a tired player defends worse (Needs, ours)
        int defenceScore = Skills.GetSkill(ESkill.Defense) - Needs.FatigueMalus;
        Weapon weapon = Inventory.sInv.invSlotContents[(int)(PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand)] as Weapon;
        defenceScore += Skills.GetSkill(weapon != null ? weapon.skill : ESkill.Unarmed) / 2;

        if (asKnown)
        {
            // Magic protection is per body part, so it cannot be added whole to a single figure.
            // The panel shows the flat terms above plus the average of the four parts; the roll
            // does not come through here, it takes the exact part being struck off the attacker's
            // score in Critter.TryDamageTarget(). Adding it to the real score as well would count
            // it twice.
            defenceScore += Inventory.AverageOverBodyParts(
                Inventory.sInv.GetMagicProtectionByBodyPart(asKnown: true));
        }

        return defenceScore;
    }

    /// <summary>
    /// Takes the protection covering the body part a blow arriving at <paramref name="strikeHeight"/>
    /// lands on off the damage, floored at zero (UW.EXE 0x24e14). This is what armour does in the
    /// original: it does not stop blows from landing, it stops them from hurting. Every blow that
    /// reaches the damage routine goes through it, a swing and an arrow alike, because melee and
    /// missiles share that routine (UW.EXE 0x2527e and 0x259e7).
    /// </summary>
    public int AbsorbWithArmour(int damage, float strikeHeight)
    {
        return AbsorbWithArmour(damage, PickBodyPart(strikeHeight));
    }

    /// <summary>
    /// The same, for a blow that has already chosen where it lands. A melee blow picks the part
    /// before it rolls to hit, because the magic protection covering that part is part of the roll
    /// (<see cref="Inventory.GetMagicProtectionByBodyPart"/>), and then the damage has to be spent
    /// on the part that was rolled against rather than on a fresh draw. The original keeps the one
    /// choice in DS:0x2672, written before the roll reads it (UW.EXE 0x24a34 and 0x24b86).
    /// </summary>
    public int AbsorbWithArmour(int damage, EBodyPart bodyPart)
    {
        return Math.Max(0, damage - Inventory.sInv.GetArmourByBodyPart()[(int)bodyPart]);
    }

    /// <summary>
    /// Which body part a blow arriving at <paramref name="strikeHeight"/> lands on, measured
    /// against the player's own body. <see cref="Utils.PickBodyPart"/> holds the rule, which
    /// the original applies to whoever is being hit.
    /// The body is the original's, <see cref="heightInTheOriginal"/> from the feet of the capsule
    /// up, and not the capsule itself, which is shorter.
    /// </summary>
    public EBodyPart PickBodyPart(float strikeHeight, bool headInReach = true)
    {
        if (cachedCharacterController == null)
        {
            return EBodyPart.Torso;
        }

        GetBody(out float feet, out float top);
        return Utils.PickBodyPart(strikeHeight, feet, top, headInReach);
    }

    /// <summary>
    /// Where the player's body goes up and down, for the blows that come at him: from the feet of
    /// his capsule, <see cref="heightInTheOriginal"/> tall.
    /// </summary>
    public void GetBody(out float feet, out float top)
    {
        CharacterController body = cachedCharacterController;
        feet = body != null ? transform.TransformPoint(body.center).y - 0.5f * body.height : transform.position.y;
        top = feet + heightInTheOriginal;
    }

    /// <summary>
    /// How tall the player is in the original: 23 units, the height COMOBJ.DAT gives the avatar,
    /// which is 2.16 m. The capsule here is 1.79 m, while the eye is about where the original
    /// puts it. A creature's blows are worked out on the original's body: on the capsule, whose
    /// middle sits under the lowest of a creature's three swings, none could ever strike the
    /// player's legs.
    /// </summary>
    private const float heightInTheOriginal = 23 * UUObject.yScale;

    /// <summary>
    /// The tallest body that counts as a short creature (Critter.IsShortOnTheGround()): one whose blows do not
    /// reach a man's head. It was what the plain jump cleared while that jump rose 1.27 m (5 m/s against 9.81,
    /// less a clearance of 0.1 m); the jump is now the original's and clears more, and this line stays where
    /// it was, so no creature's blows changed with the jump.
    /// </summary>
    public const float ShortBodyHeight = 5.0f * 5.0f / (2.0f * 9.81f) - 0.1f;

    public static void LoadSkills()
    {
        Stream stream = new Stream("../Data/skills.dat");

        for (int i = 0; i < classData.Length; ++i)
        {
            classData[i] = new ClassData();
            classData[i].minStrength = stream.GetByte();
            classData[i].minDexterity = stream.GetByte();
            classData[i].minIntellect = stream.GetByte();
            classData[i].pointsRemaining = stream.GetByte();
        }

        for (int i = 0; i < classData.Length; ++i)
        {
            for (int j = 0; j < 5; ++j)
            {
                byte l = stream.GetByte();
                classData[i].skills.Add(stream.GetByteArray(l));
            }
        }
    }

    protected void Start()
    {
        // Singleton pattern - destroy duplicate Player instances
        if (Player != null && Player != this)
        {
            Debug.LogWarning("Duplicate PlayerObject detected and destroyed");
            Destroy(gameObject);
            return;
        }
        
        Player = this;

        // The open panel is static and outlives the scene: after a death that reloads it, the next
        // game would start with the pack or the runes open.
        PlayerPanelState.SetPanel(EPlayerPanel.None, false);

        if (GetComponent<PlayerPanelInput>() == null)
            gameObject.AddComponent<PlayerPanelInput>();

        // V-Sync is set once for the whole run, before the first scene: VSync.Apply()

        // If loadedLevel is 0 (not yet set), default to level 1 starting position
        int levelIndex = LevelLoader.sLevelLoader.loadedLevel;
        if (levelIndex == 0)
        {
            levelIndex = 1;
        }
        transform.position = levelStarts[levelIndex];
        if (levelIndex == 9)
        {
            transform.rotation = Quaternion.AngleAxis(90.0f, Vector3.up);
        }

        cameraYPos = transform.position.y + cameraOffset;

        foreach (MonoBehaviour mb in itemsToSpawn)
        {
            Instantiate(mb);
        }

        Camera cam = GetComponentInChildren<Camera>();
        if (cam != null)
        {
            cam.depthTextureMode = DepthTextureMode.Depth;
        }

        cachedCharacterController = gameObject.GetComponent<CharacterController>();
        
        // Initialize wasGrounded to current state
        wasGrounded = cachedCharacterController.isGrounded;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private float cameraLookUp;

    /// <summary>
    /// Whether the view ignores the look controls: from a load or a new game until its fade-in has
    /// ended (StartAfterLoad()). The load is one long frame, whose mouse movement arrives whole in the
    /// next frame's delta, and the fade keeps the screen black for a second after it: the view would
    /// turn where the player cannot see it.
    /// </summary>
    private bool lookHeldAfterLoad;

    private float smoothedMousePitchDelta;
    private float smoothedMouseYawDelta;
    private float yVelocity;
    private float previousYVelocity;
    private Vector3 cachedMoveDirection;
    private int lastFootstep = -1;
    private int lastGrunt = -1;
    
    private float timeBetweenSteps;
    public bool wasGrounded;
    public bool isInWater;
    private float cameraYPos;
    private float cameraBobOffset;
    private float cameraBobBlend;
    private const float footstepStride = 3.0f;
    private bool touchingWater;
    private bool touchingLava;

    /// <summary>Whether the player stands in lava, whatever protects him from it (Utils.CanSleepHere()).</summary>
    public bool TouchingLava => touchingLava;

    /// <summary>
    /// How loud the player is, 0 to 15, as creatures hear him (Perception, Critter.PerceivePlayer()).
    /// </summary>
    /// <remarks>
    /// The original keeps it in the low nibble of byte 0x1d of the player's critterStats row and sets
    /// it every frame from how fast he moves, not from his footsteps (UW.EXE 0x31458): the base is
    /// 13 - Sneak/3, the Sneak being 30 under Stealth here (SneakForNoise()); standing still
    /// makes 0, moving makes the base plus 10 * speed / top speed - 5; and anything but plain ground -
    /// water, lava, levitating or flying - adds 4, as do a blow just taken and drink. It rises at once and falls a step at a time. A melee
    /// swing makes 15 (0x255ca) and the anvil 15 (0x748c4): see MakeNoise(). The original's melee charge
    /// makes 10 and its launchers nothing; here the charge is silent and a whirling sling makes 10 and
    /// every shot 15, ours.
    /// The top speed here is the walking speed, the user's choice, and the ordinary walk counts as the
    /// original's run on the keyboard, 28/32 of the top (0x30d9a): +3, and a sprint more.
    /// </remarks>
    public int NoiseLevel { get; private set; }

    /// <summary>
    /// How visible the player is, 0 to 15: 15 - Sneak/5, less 5 under Conceal and 0 under
    /// Invisibility (UW.EXE 0x7dea4, 0x7e31d). The original gives light no part in it; here the light the
    /// player carries or casts moves it, a torch leaving it as the original has it (PlayerLightLevel()):
    /// the user's choice, 11 October 2026.
    /// </summary>
    public int Visibility { get; private set; }

    /// <summary>
    /// How long one step of the noise's fall lasts. The original takes eight frames for it (UW.EXE
    /// 0x31458), and the original floppy game, captured at the speed of its day, draws 20 to 21 frames
    /// a second, so 0.38 to 0.40 s; DOSBox at full speed draws 70, 0.11 s.
    /// </summary>
    private const float noiseFallStep = 0.4f;

    private float noiseFallTime;

    // The speed the movement asked for this frame, as a share of the walking speed, for the noise.
    private float noiseSpeedFraction;

    // How long the noise of a blow just taken lasts: the original keeps 5 frames per hit point
    // (0x3172a(0x20, 5 * damage), from 0x24eca), here at the same 20 frames a second as noiseFallStep.
    private float blowNoiseTime;

    /// <summary>
    /// Makes the player at least this loud now: the original's swing (15) and repair at the anvil (15),
    /// and our sling whirl (10) and shot (15). The noise then falls from there as it
    /// does from moving.
    /// </summary>
    public void MakeNoise(int level)
    {
        if (level > NoiseLevel)
        {
            NoiseLevel = Mathf.Min(level, 15);
            noiseFallTime = noiseFallStep;
        }
    }

    /// <summary>
    /// The noise and the visibility for this frame (UW.EXE 0x31458), after the movement has set
    /// <see cref="noiseSpeedFraction"/>.
    /// </summary>
    private void UpdateNoise(bool flying)
    {
        int sneak = Skills.GetSkill(ESkill.Sneak);
        int noiseBase = 13 - SneakForNoise() / 3;
        int n = 0;
        if (noiseSpeedFraction > 0.01f)
        {
            n = noiseBase + Mathf.FloorToInt(10.0f * noiseSpeedFraction * 28.0f / 32.0f) - 5;
        }

        if (blowNoiseTime > 0.0f)
        {
            blowNoiseTime -= Time.deltaTime;
        }

        if (isInWater || touchingLava || flying || blowNoiseTime > 0.0f || PlayerData.sData.drunkenness > 0)
        {
            n += 4;
        }

        n = Mathf.Clamp(n, 0, 15);
        if (n >= NoiseLevel)
        {
            NoiseLevel = n;
            noiseFallTime = noiseFallStep;
        }
        else
        {
            noiseFallTime -= Time.deltaTime;
            if (noiseFallTime <= 0.0f)
            {
                --NoiseLevel;
                noiseFallTime += noiseFallStep;
            }
        }

        int visibility = Mathf.Clamp(15 - sneak / 5 + lightVisibility[PlayerLightLevel()], 0, 15);
        if (Magic.sMagic.IsSpellActive(Magic.ESpell.Invisibility))
        {
            visibility = 0;
        }
        else if (Magic.sMagic.IsSpellActive(Magic.ESpell.Conceal))
        {
            visibility = Mathf.Max(0, visibility - 5);
        }
        Visibility = visibility;
    }

    // The change to the visibility by the player's light level: none -6, candle -3, torch 0, taper and
    // the Light spell +1, lantern +2, Daylight +3. Ours.
    private static readonly int[] lightVisibility = { -6, -3, 0, 1, 2, 2, 3, 3 };

    /// <summary>
    /// The brightest light the player gives off, 0 to 6, on the original's scale: a lit light source he
    /// holds, 1 to 4, the Light spell 3 and Daylight 6. Night Vision lights his eyes, not him, and does
    /// not count.
    /// </summary>
    public static int PlayerLightLevel()
    {
        int level = 0;
        if (Inventory.sInv == null || Magic.sMagic == null)
        {
            return 2;
        }

        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            if (Inventory.sInv.invSlotContents[(int)slot] is LightSource worn && worn.IsLit())
            {
                level = Mathf.Max(level, worn.Brightness);
            }
        }

        if (Magic.sMagic.IsSpellActive(Magic.ESpell.Daylight))
        {
            level = Mathf.Max(level, 6);
        }
        else if (Magic.sMagic.IsSpellActive(Magic.ESpell.Light))
        {
            level = Mathf.Max(level, 3);
        }

        return Mathf.Clamp(level, 0, lightVisibility.Length - 1);
    }

    /// <summary>
    /// The light the view is drawn with, on the original's scale 0 to 7: the player's light, and Night
    /// Vision at 5, which lights his eyes (UW.EXE 0x7e444, 0x7e007). It sets how far he sees (FlickerLight),
    /// how far the automap reaches and how much of it is drawn (AutomapView).
    /// </summary>
    public static int ViewLightLevel()
    {
        int level = PlayerLightLevel();
        if (Magic.sMagic != null && Magic.sMagic.IsSpellActive(Magic.ESpell.NightVision))
        {
            level = Mathf.Max(level, 5);
        }
        return level;
    }

    /// <summary>
    /// The Sneak the noise, Critter.SneaksPastNearHearing() and the surprise blow go by: the skill, or 30
    /// under Stealth. The original's Stealth takes the noise base to 0 (UW.EXE 0x7e31d), quieter than any
    /// Sneak reaches; here it is a Sneak of 30, so it gives the roll and not silence: the user's choice,
    /// 11 October 2026.
    /// </summary>
    public static int SneakForNoise()
    {
        int sneak = Skills.GetSkill(ESkill.Sneak);
        return Magic.sMagic != null && Magic.sMagic.IsSpellActive(Magic.ESpell.Stealth) ? Mathf.Max(sneak, stealthSneak) : sneak;
    }

    private const int stealthSneak = 30;

    /// <summary>
    /// The slow walk, with Ctrl held on the keyboard: the original's S key, 12/32 of the top speed against
    /// the 28/32 of its W (UW.EXE 0x30d9a), so 12/28 of the speed in every direction, on foot and in flight
    /// (fix 327; Ctrl is the user's choice, 11 October 2026; every direction and flight, the user's table of
    /// 28 November 2026).
    /// </summary>
    private void SlowWalk()
    {
        cachedMoveDirection *= slowWalkFraction;
    }

    /// <summary>The Walk quietly modifier held outside a fight: in one it chooses a blow's stroke instead (<see cref="InBattle"/>).</summary>
    private bool WalkQuietlyModifierSlows()
    {
        return GameActions.KeysWorld.WalkQuietly.IsPressed() && !InBattle;
    }

    // floor(10 * f * 28 / 32) - 5 is -2 at f = 12/28 (UpdateNoise()).
    private const float slowWalkFraction = 12.0f / 28.0f;

    /// <summary>
    /// The ways of moving. The original (newFPS, PHYSICS.C, UW.EXE 0x1d3dc) scales its top 940, aside 235 and back
    /// 188 by tenths, 10 on foot, 3 in water, 5 on lava, 1 levitating, 7 flying, and its forward with W or the mouse
    /// is 28/32 of the top (do_player_input, PHYSICS.C, UW.EXE 0x1d1bc); a speed v is v / 256 tiles a second
    /// (space_to_motion, MOTION.C, UW.EXE 0x2c9a0). The speeds here are the user's table of 28 November 2026
    /// (fixes 80, 135, 418 and 444): forward the remake's own walk on the ground and half of it on lava, the
    /// original's swim, Fly and Levitate; the sprint at the original's walk; aside and back the same share of
    /// forward everywhere.
    /// </summary>
    private enum EMoveMode
    {
        Ground,
        Water,
        Lava,
        Fly,
        Levitate,
    }

    // The original's walk with W, 940 * 28 / 32, and its speed units in a tile.
    private const float OriginalWalk = 822.0f;
    private const float OriginalUnitsPerTile = 256.0f;

    /// <summary>Aside and back against forward, twice the original's 235 and 188 of 822 (the user's table).</summary>
    private const float AsideRate = 2.0f * 235.0f / OriginalWalk;
    private const float BackRate = 2.0f * 188.0f / OriginalWalk;

    /// <summary>The original's own aside and back against forward, which the noise keeps (UpdateNoise()).</summary>
    private const float OriginalAsideRate = 235.0f / OriginalWalk;
    private const float OriginalBackRate = 188.0f / OriginalWalk;

    /// <summary>
    /// Fly up and Fly down, the original's E and Q: 141 for Levitate and Fly alike (UW.EXE 0x1d1bc), a height moving
    /// by vz * dt / 2048 z units with dt in 1/256 s (full_move, MOTION.C, UW.EXE 0x2d56f), at 3/32 m a z unit:
    /// 1.65 m a second. The top of the climb along the look too (Flight()).
    /// </summary>
    private const float FlyVerticalSpeed = 141.0f * 256.0f / 2048.0f * 3.0f / 32.0f;

    /// <summary>Forward with W, in units a second.</summary>
    private float ModeForwardSpeed(EMoveMode mode)
    {
        switch (mode)
        {
            case EMoveMode.Water: return 246.0f / OriginalUnitsPerTile * Tile.xzScale;
            case EMoveMode.Lava: return 411.0f / OriginalWalk * groundSpeed;
            case EMoveMode.Fly: return 575.0f / OriginalUnitsPerTile * Tile.xzScale;
            case EMoveMode.Levitate: return 82.0f / OriginalUnitsPerTile * Tile.xzScale;
            default: return groundSpeed;
        }
    }

    /// <summary>
    /// The sprint against the walk: its top is the original's walk, 3.21 tiles a second on the ground and its half on
    /// lava (the user's table of 28 November 2026).
    /// </summary>
    private float SprintMultiplier()
    {
        return OriginalWalk / OriginalUnitsPerTile * Tile.xzScale / groundSpeed;
    }

    /// <summary>The way of moving on foot: water unless Water Walk, then lava whatever protects from it.</summary>
    private EMoveMode FootMode()
    {
        return isInWater ? EMoveMode.Water : touchingLava ? EMoveMode.Lava : EMoveMode.Ground;
    }

    /// <summary>The walk forward of the ground, the water or the lava, in units a second.</summary>
    private float ModeWalkSpeed()
    {
        return ModeForwardSpeed(FootMode());
    }

    /// <summary>
    /// The direction asked by the stick or the keys, as a share of the forward speed: aside at
    /// <paramref name="aside"/>, back at <paramref name="back"/>; a diagonal goes at the speed of its forward or back
    /// part (W and D at the forward speed, S and D at the back one: the original takes one key at a time, and has no
    /// diagonal), with the share running from aside to that between the side and the diagonal, so a stick turns
    /// smoothly.
    /// </summary>
    private static Vector3 RatedDirection(float aside, float back, Vector2 control, Vector3 right, Vector3 forward)
    {
        float x = Utils.DeadZone(control.x);
        float y = Utils.DeadZone(control.y);
        float ax = Mathf.Abs(x);
        float ay = Mathf.Abs(y);
        if (ax + ay <= 0.0f)
        {
            return Vector3.zero;
        }

        float axis = y > 0.0f ? 1.0f : back;
        float rate = Mathf.Lerp(aside, axis, Mathf.Min(1.0f, 2.0f * ay / (ax + ay)));
        float deflection = Mathf.Min(1.0f, new Vector2(x, y).magnitude);
        return (aside * x * right + axis * y * forward).normalized * (rate * deflection);
    }

    /// <summary>
    /// How much quieter or louder the direction asked is than the same at the original's own aside and back rates:
    /// the noise keeps the original's share for each direction (set_sound, PLAYMOVE.C), whatever speed the remake
    /// gives it.
    /// </summary>
    private static float DirectionNoiseScale(Vector2 control)
    {
        Vector3 ours = RatedDirection(AsideRate, BackRate, control, Vector3.right, Vector3.forward);
        Vector3 original = RatedDirection(OriginalAsideRate, OriginalBackRate, control, Vector3.right, Vector3.forward);
        return ours.sqrMagnitude > 0.0f ? original.magnitude / ours.magnitude : 1.0f;
    }

    // The direction's noise scale of the last frame on the ground, held in the air with the speed.
    private float directionNoiseScale = 1.0f;

    /// <summary>
    /// The standing long jump's speed against the original's walk: half the top, 16/32, against W's 28/32
    /// (UW.EXE 0x1d1bc, do_player_input, PHYSICS.C, entry 6). The original's walk is our sprint, so against our
    /// own walk it is that share of SprintMultiplier(): 1.84 tiles a second, a little over two tiles of jump.
    /// </summary>
    private const float longJumpFraction = 16.0f / 28.0f;

    /// <summary>The standing long jump's direction and speed, as a share of the walk (cachedMoveDirection).</summary>
    private Vector3 LongJumpDirection()
    {
        return longJumpFraction * SprintMultiplier() * transform.forward;
    }

    /// <summary>The keys' turn, the original's A and D: 116 degrees a second, from the first frame (UW.EXE 0x1d1bc, §284).</summary>
    private const float keyTurnDegreesPerSecond = 116.0f;

    /// <summary>A step of the look keys, 0x400 of the original's 0x10000 to a turn, and the four steps it stops at (UW.EXE, §284).</summary>
    private const float lookKeyStep = 5.625f;
    private const float lookKeyLimit = 4 * lookKeyStep;

    /// <summary>The look keys repeat while held as the original's own key repeat does: every 30/256 of a second.</summary>
    private const float lookKeyRepeat = 30.0f / 256.0f;

    private float lookKeyTimer;

    /// <summary>A standing long jump was pressed and the player has not left the ground yet (NormalMovement()).</summary>
    private bool longJumpStarting;

    /// <summary>
    /// The turn keys and the look keys of mod 1080, the original's A, D and 1, 2, 3: no key unless the player gives
    /// them one or picks the Classic keys. A look key steps the view and stops at the original's 22.5 degrees, but
    /// leaves alone a view the mouse took further.
    /// </summary>
    private float ReadLookKeys(float yaw)
    {
        GameActions.KeysWorldActions k = GameActions.KeysWorld;
        float turn = (k.TurnRight.IsPressed() ? 1f : 0f) - (k.TurnLeft.IsPressed() ? 1f : 0f);
        yaw += turn * keyTurnDegreesPerSecond * Time.deltaTime;

        if (k.LookAhead.WasPressedThisFrame())
        {
            cameraLookUp = 0f;
        }
        // the camera's pitch grows downwards
        int dir = (k.LookDown.IsPressed() ? 1 : 0) - (k.LookUp.IsPressed() ? 1 : 0);
        if (dir == 0)
        {
            lookKeyTimer = 0f;
            return yaw;
        }
        if (k.LookDown.WasPressedThisFrame() || k.LookUp.WasPressedThisFrame())
        {
            lookKeyTimer = lookKeyRepeat;
            StepLook(dir);
            return yaw;
        }
        lookKeyTimer -= Time.deltaTime;
        while (lookKeyTimer <= 0f)
        {
            lookKeyTimer += lookKeyRepeat;
            StepLook(dir);
        }
        return yaw;
    }

    private void StepLook(int dir)
    {
        float next = cameraLookUp + dir * lookKeyStep;
        cameraLookUp = dir > 0
            ? Mathf.Max(cameraLookUp, Mathf.Min(next, lookKeyLimit))
            : Mathf.Min(cameraLookUp, Mathf.Max(next, -lookKeyLimit));
    }

    private void PlayFootstep(float volume)
    {
        AudioClip[] steps;
        
        // Priority: lava walk > water walk > swimming > normal footsteps
        bool walkingOnLava = touchingLava;
        bool walkingOnWater = touchingWater && Magic.sMagic.IsSpellActive(Magic.ESpell.WaterWalk);
        
        if (walkingOnLava && lavaWalkSteps != null && lavaWalkSteps.Length > 0)
        {
            steps = lavaWalkSteps;
            volume *= footstepMultiplier;
        }
        else if (walkingOnWater && waterWalkSteps != null && waterWalkSteps.Length > 0)
        {
            steps = waterWalkSteps;
            volume *= footstepMultiplier;
        }
        else if (isInWater)
        {
            steps = splashes;
            volume *= swimstepMultiplier; // tone down splashes
        }
        else
        {
            steps = footsteps;
            volume *= footstepMultiplier; // tone down footsteps
        }
        
        if (steps != null && steps.Length > 0)
        {
            int i = Random.Range(0, steps.Length);
            if (i == lastFootstep)
            {
                i = (i + 1) % steps.Length;
            }

            lastFootstep = i;

            bool isStealthy = Magic.sMagic.IsSpellActive(Magic.ESpell.Stealth) || Magic.sMagic.IsSpellActive(Magic.ESpell.Invisibility);

            // The step only sounds: what creatures hear is NoiseLevel, made from the speed.
            Utils.PlayClip(steps[i], transform.position - Vector3.up, isStealthy ? 0.5f * volume : volume);
        }

        if (touchingWater && Magic.sMagic.IsSpellActive(Magic.ESpell.WaterWalk))
        {
            ++PlayerData.sData.waterWalkSteps;
        }
        else if (touchingLava && (Magic.sMagic.IsSpellActive(Magic.ESpell.Flameproof) || Inventory.sInv.Wearing(EObjectType.DragonskinBoots)))
        {
            ++PlayerData.sData.lavaWalkSteps;
        }
    }

    /// <summary>
    /// A landing on water, swimming or held up by Water Walk: the splash, as the original's landing on water.
    /// It is the sound of sinking lower in the water (sinkingSound): from 3 m as loud as sinking, and twice as
    /// loud for every 3 m more, half for every 3 m less (the user's choice, 7 December 2026), up to
    /// <see cref="SplashMaxGain"/>.
    /// </summary>
    private void PlaySplash(float fallHeight)
    {
        if (sinkingSound == null)
        {
            PlayFootstep(1.0f);
            return;
        }

        float gain = Mathf.Min(SplashMaxGain, Mathf.Pow(2.0f, (fallHeight - SplashDoublingMetres) / SplashDoublingMetres));
        Utils.PlayClip2dWithGain(sinkingSound, gain);
    }

    /// <summary>The fall that doubles the splash's volume, and the one at which it is as loud as sinking.</summary>
    private const float SplashDoublingMetres = 3.0f;

    /// <summary>Ours: four times the sinking sound, a fall of 12 m, the height of a level.</summary>
    private const float SplashMaxGain = 4.0f;

    private void PlayLandingSound(float impactVelocity, float gain = 1.0f)
    {
        // Fall back to footstep if landing sounds aren't available
        if (landingSounds == null || landingSounds.Length == 0)
        {
            PlayFootstep(1.0f);
            return;
        }

        // Convert impact velocity to positive value (yVelocity is negative when falling)
        float velocity = Mathf.Abs(impactVelocity);
        
        // Fuzzy selection: determine which sound to use based on velocity
        // Thresholds: low (6-9), medium (9-12), high (>12)
        int soundIndex;
        float random = Random.value;
        
        if (velocity < 9.0f)
        {
            // Low velocity: mostly sound[0], sometimes sound[1]
            soundIndex = random < 0.8f ? 0 : 1;
        }
        else if (velocity < 12.0f)
        {
            // Medium velocity: mostly sound[1], sometimes sound[0] or sound[2]
            if (random < 0.2f)
                soundIndex = 0;
            else if (random < 0.8f)
                soundIndex = 1;
            else
                soundIndex = Mathf.Min(2, landingSounds.Length - 1);
        }
        else
        {
            // High velocity: mostly sound[2], sometimes sound[1]
            soundIndex = random < 0.2f ? 1 : Mathf.Min(2, landingSounds.Length - 1);
        }
        
        // Clamp to valid array index
        soundIndex = Mathf.Clamp(soundIndex, 0, landingSounds.Length - 1);
        
        AudioClip clip = landingSounds[soundIndex];
        if (clip == null)
        {
            PlayFootstep(1.0f);
            return;
        }
        
        // Calculate volume based on velocity (0.3 to 1.0 range)
        float volume = gain * Mathf.Clamp(0.3f + (velocity / 20.0f) * 0.7f, 0.3f, 1.0f);
        
        // Calculate pitch based on velocity (0.8 to 1.2 range, higher pitch for higher velocity)
        float pitch = Mathf.Clamp(0.8f + (velocity / 20.0f) * 0.4f, 0.8f, 1.2f);
        
        // Use Utils.PlayClip with volume and pitch
        Vector3 pos = transform.position - Vector3.up;
        Utils.PlayClip(clip, pos, volume, pitch);
    }

    private void PlayJumpSound()
    {
        if (Random.value < 0.5f)
        {
            int i = PlayerData.sData.female ? 0 : 1;
            if (jumpSounds != null && jumpSounds.Length > i)
            {
                AudioClip clip = jumpSounds[i];
                if (clip != null)
                {
                    Vector3 pos = transform.position;
                    Utils.PlayClip(clip, pos, 0.25f, Random.Range(0.9f, 1.1f));
                }
            }
        }
    }

    /// <summary>
    /// A grunt for a blow taken. With <paramref name="flinch"/> it is pitched down (FlinchGruntPitch)
    /// at full volume: any blow of 2 points or more already grunts at full volume, so only the pitch
    /// tells a critical apart.
    /// </summary>
    private void PlayDamageGrunt(float volume, bool flinch = false)
    {
        AudioClip[] g = PlayerData.sData.female ? grunts : maleGrunts;
        if (g.Length > 0)
        {
            int i = Random.Range(0, g.Length);
            if (i == lastGrunt)
            {
                i = (i + 1) % g.Length;
            }

            lastGrunt = i;

            if (flinch)
            {
                Utils.PlayClip2dAtPitch(g[i], FlinchGruntPitch, 1.0f);
            }
            else
            {
                Utils.PlayClip2d(g[i], volume);
            }
        }
    }

    /// <summary>The pitch of the grunt when the player flinches (DamageFromBlow()), against 0.9-1.1 for any blow.</summary>
    private const float FlinchGruntPitch = 0.7f;

    private float lastGoodFloorCheckTime;
    private bool lastFloorCheckHit;

    public static void Rumble(float low, float high, float time)
    {
        RumbleManager rumble = Player.GetComponent<RumbleManager>();
        if (rumble != null)
        {
            rumble.Rumble(low, high, time);
        }
    }

    private static void RumbleStop()
    {
        RumbleManager rumble = Player.GetComponent<RumbleManager>();
        if (rumble != null)
        {
            rumble.Stop();
        }
    }

    private void UpdateJumpIndicator(Vector2 moveControl, float moveSpeed)
    {
        // jump indicator
        if (cachedCharacterController.isGrounded && moveControl.y > 0.7f && Mathf.Abs(moveControl.x) < 0.4f)
        {
            // look ahead 300ms
            // (reaction time about 200ms for a predicted event + motor spin up time + drop off time)
            float lookAheadTime = 0.3f;
            Vector3 center = transform.position;
            Vector3 forward = center + lookAheadTime * moveSpeed * cachedMoveDirection;
            int mask = LayerMasks.EnvironmentAndCeiling;
            if (!Physics.Raycast(center, cachedMoveDirection, lookAheadTime * moveSpeed, LayerMasks.EnvironmentOnly))
            {
                if (Physics.Raycast(forward, Vector3.down, 2.0f, LayerMasks.EnvironmentOnly))
                {
                    lastGoodFloorCheckTime = Time.time;
                    lastFloorCheckHit = true;
                }
                else
                {
                    if (lastGoodFloorCheckTime > Time.time - 0.1f && lastFloorCheckHit && PlayerInput.LedgeRumble)
                    {
                        // rumble
                        Rumble(0.0f, 1.0f, 0.1f);
                    }
                    lastFloorCheckHit = false;
                }
            }
            else
            {
                lastFloorCheckHit = false;
            }
        }
    }

    /// <summary>
    /// With auto jump on, running straight at the edge of a gap jumps by itself.
    /// </summary>
    /// <remarks>
    /// This used to need the jump key held as well, because the manual jump went off on the
    /// release: holding the key was how a player said "jump when we get there". The manual jump
    /// now goes off on the press, so a held key is no longer a state anyone is in - a player who
    /// presses gets a jump on the spot, and the edge that arrives a moment later found nothing
    /// holding. Auto jump asks for the run and the edge, which is what the option promises, and
    /// it stays off until it is turned on.
    /// </remarks>
    private bool ShouldAutoJump(Vector2 moveControl, float moveSpeed)
    {
        if (cachedCharacterController.isGrounded
            && moveControl.y > 0.7f
            && Mathf.Abs(moveControl.x) < 0.4f)
        {
            float lookAheadTime = 0.05f;
            Vector3 center = transform.position;
            Vector3 forward = center + lookAheadTime * moveSpeed * cachedMoveDirection;
            int mask = LayerMasks.EnvironmentAndCeiling;
            if (!Physics.Raycast(center, cachedMoveDirection, lookAheadTime * moveSpeed, LayerMasks.EnvironmentOnly))
            {
                if (!Physics.Raycast(forward, Vector3.down, 2.0f, LayerMasks.EnvironmentOnly))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private bool TouchingTerrain(ETerrainType terrainType, Tile t)
    {
        // need to be close so not standing on a bridge
        // falling
        // touching a mostly upward facing floor
        // and the actual ray cast floor is close (so that must be what we're touching)
        bool touchingTerrain = false;
        // falling, and touching something
        if (t.GetFloorTerrain() == terrainType && yVelocity < 0.0f && hasGoodContact)
        {
            if (transform.position.y < t.floorHeight + 3.0f)
            {
                // close to the floor
                touchingTerrain = true;
            }
            else if (t.movingPlatform != null && transform.position.y - 1.2f < t.movingPlatform.transform.position.y)
            {
                // or close to the top of a moving platform (which would have the same texture)
                touchingTerrain = true;
            }
        }
        if (touchingTerrain)
        {
            // check there's not a bridge between us and the terrain
            touchingTerrain = Physics.Raycast(transform.position, Vector3.down, out RaycastHit bridgeCheck, 1.2f,
                LayerMasks.EnvironmentOnly);
            if (touchingTerrain && bridgeCheck.transform.root.gameObject.GetComponent<Bridge>() != null)
            {
                touchingTerrain = false;
            }
        }
        return touchingTerrain;
    }

    /// <summary>
    /// In a fight: the fight music playing, or the weapon swung in the last two seconds. The sprint is barred then and the
    /// Walk quietly modifier does not slow the walk: on the default keys theirs are the attack modifiers', which choose a
    /// blow's stroke (WeaponBase.ChooseStroke()).
    /// </summary>
    public bool InBattle => Music.IsInCombat() || IsWeaponBlockingSprint();

    /// <summary>Whether the player walks this frame, any way: what WeaponBase.ChooseStroke() asks of a held modifier.</summary>
    public bool IsMoving => cachedMoveDirection.sqrMagnitude > 0.0001f;

    private bool IsWeaponBlockingSprint()
    {
        WeaponBase weapon = GetHeldWeapon();
        return weapon != null && weapon.IsSprintBlocked();
    }

    /// <summary>The weapon in the weapon hand, or the fist when it holds none.</summary>
    private static WeaponBase GetHeldWeapon()
    {
        EInvSlot slot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
        WeaponBase weapon = Inventory.sInv.invSlotContents[(int)slot] as WeaponBase;
        if (weapon == null) weapon = Inventory.sInv.fist;
        return weapon;
    }

    /// <summary>
    /// Seconds of continuous sprinting the stamina bar is worth, scaled by Acrobat.
    /// </summary>
    /// <remarks>
    /// Sprinting is an addition to the remake rather than something UW1 had, so there is no
    /// original model to respect - but 10 seconds of sprint and 20 to recharge, identical for
    /// every character regardless of attributes, left three hard coded constants with nothing
    /// behind them. Because stamina is normalised from 0 to 1, the divisor is literally the
    /// number of seconds, so tying it to the skill is a one line change.
    ///     Acrobat   sprint   recharge   run : rest
    ///        0        8 s      20 s       1 : 2.5
    ///       10       18.7 s    16.7 s   1.1 : 1
    ///       20       29.3 s    13.3 s   2.2 : 1
    ///       30       40 s      10 s       4 : 1
    /// The scale runs from four fifths of the old fixed figure to four times it, so an untrained
    /// character is a little worse off than before, a trained one runs four times the old fixed
    /// figure, and the two ends are five times apart. That is the point: a skill nothing reads is
    /// not a choice, and Acrobat had only the fall damage roll to its name. The top matters as
    /// much as the bottom - at a gentler slope the last ten points bought so little that stopping
    /// at 20 was the sensible play, which is the same problem one step along. Acrobat is governed
    /// by dexterity, so the real cap is min(30, 2 * dexterity). The 2 second stall after emptying the bar is left alone: that is
    /// the punishment for running it dry, not a measure of fitness. Combat is unaffected -
    /// sprinting is already barred there by !IsInCombat().
    /// </remarks>
    private float SprintDrainTime()
    {
        return SprintDrainTime(Skills.GetSkill(ESkill.Acrobat));
    }

    private static float SprintDrainTime(int acrobat)
    {
        return staminaDrainTime * (0.8f + 3.2f * acrobat / 30.0f);
    }

    /// <summary>Seconds of sprint a full stamina bar holds, for the gauge: it grows with Acrobat.</summary>
    public float SprintSecondsFull => SprintDrainTime();

    /// <summary>Seconds of sprint left in the stamina bar, for the gauge.</summary>
    public float SprintSecondsLeft => stamina * SprintDrainTime();

    /// <summary>Seconds of sprint a full bar holds at Acrobat 30, the longest the gauge gets.</summary>
    public static float MaxSprintSeconds => SprintDrainTime(30);

    /// <inheritdoc cref="SprintDrainTime()"/>
    private float SprintRecoverTime()
    {
        // Cannot reach zero: that would need Acrobat 60 and the cap is 30. Floored anyway.
        return Mathf.Max(staminaRecoverTime - 0.5f * staminaRecoverTime * Skills.GetSkill(ESkill.Acrobat) / 30.0f, 5.0f);
    }

    /// <summary>A frame of the sprint's drain on the stamina; empty, it waits staminaDepletedRecoverDelay before refilling.</summary>
    private void DrainStamina()
    {
        stamina -= Time.deltaTime / SprintDrainTime();
        if (stamina <= 0f)
        {
            stamina = 0f;
            staminaRecoverDelayRemaining = staminaDepletedRecoverDelay;
        }
    }

    /// <summary>A frame of the stamina's refill, after the delay that follows emptying it.</summary>
    private void RecoverStamina()
    {
        if (staminaRecoverDelayRemaining > 0f)
            staminaRecoverDelayRemaining -= Time.deltaTime;
        if (staminaRecoverDelayRemaining <= 0f)
        {
            // a tired player fills only a part of it (Needs.StaminaCap)
            float cap = Needs.StaminaCap;
            stamina += Time.deltaTime / SprintRecoverTime();
            stamina = Mathf.Min(stamina, cap);
            if (stamina >= cap)
                staminaRecoverDelayRemaining = 0f;
        }
    }

    /// <summary>
    /// Overloaded (ours, mod 160): the walk keeps its pace while the sprint's stamina lasts, draining it at the
    /// sprint's rate, and drops to encumberedSpeed when it is empty; it refills only while the player stands still on
    /// a footing, not treading water, where it holds, and any stamina gives the walk back at once, so a long bar, from a
    /// high Acrobat, is never a longer wait. The
    /// original slows only the start and the stop under a load (newFPS, UW.EXE 0x1d3dc, PHYSICS.C), and never lets
    /// the load pass the capacity (EncumCheck, UW.EXE 0x79ee4); the remake lets it pass, up to CarryCeilingHundredths,
    /// and slows the walk instead.
    /// </summary>
    private void UpdateOverloadStamina(bool moving)
    {
        if (!moving)
        {
            if (!isInWater)
            {
                RecoverStamina();
            }
        }
        else if (stamina > 0f)
        {
            DrainStamina();
        }
    }

    private const float gravity = 9.81f;

    /// <summary>
    /// The original's gravity in m/s2: 4 units of vertical speed every 1/256 s, a unit being 3/256 m/s
    /// (UW.EXE 0x1d290, do_player_input, PHYSICS.C; the jump's 611 is 76.4 z units of 3/32 m a second).
    /// </summary>
    private const float OriginalGravity = 12.0f;

    /// <summary>
    /// The jump, the original's: a vertical speed of 611 units, 7.16 m/s, against its own gravity, which rises
    /// 2.14 m in 1.19 s (UW.EXE 0x1d1bc, do_player_input, PHYSICS.C). A choice, the user's of 27 December 2026:
    /// a jump flies under the original's 12 m/s2 and not under the 9.81 of a fall, because only so are its
    /// height, the speed it keeps and the distance it covers all the original's (3.8 tiles from the sprint, which
    /// is the original's walk; 2.4 from our slower walk). Seen in the original under DOSBox at full speed the
    /// same day: a jump with a run gets onto a ledge three floor steps high and not onto one of three and a
    /// half (what it gets onto changes with the frame rate: <see cref="LeapExtraRise"/>).
    /// </summary>
    private const float JumpSpeed = 611.0f * 3.0f / 256.0f;
    private const float JumpGravity = OriginalGravity;

    /// <summary>
    /// What our jump rises above the original's 2.14 m, in metres, so that with <see cref="AirStep"/> it gets
    /// onto a ledge three floor steps and a half up, 2.63 m, as the original's does on the machines of its
    /// time and not on a fast one (<see cref="LeapExtraRise"/> tells why; seen under DOSBox by the user on
    /// 27 December 2026, with the speed held down). His choice of the same day, as for Leap: a higher jump,
    /// not a longer lift at the ledge.
    /// </summary>
    private const float JumpExtraRise = 0.25f;

    /// <summary>
    /// The take-off speed and the gravity of a jump are both multiplied by this, which adds
    /// <see cref="JumpExtraRise"/> to its height and leaves its time in the air, and so its length, as they are.
    /// </summary>
    private const float JumpRiseShare = 1.0f + JumpExtraRise * 2.0f * OriginalGravity / (JumpSpeed * JumpSpeed);

    /// <summary>
    /// Leap halves the gravity of a jump and changes nothing else (UW.EXE 0x1d2c2, do_player_input, PHYSICS.C):
    /// twice the height, the time and the distance.
    /// </summary>
    private const float OriginalLeapGravity = OriginalGravity / 2.0f;

    /// <summary>
    /// What a Leap rises above twice the jump, in metres, so that it gets onto a ledge six floor steps up,
    /// 4.5 m: 4.57 m in all. The original's Leap does on the machines of its time and not on a fast one: it
    /// keeps the player's height in eighths of a unit and drops the rest at every frame (UW.EXE 0x2cd8e,
    /// back_to_space, MOTION.C), so the faster the frames the lower the jump, and it lifts a rising player
    /// onto a floor up to 8 units above his feet (UW.EXE 0x2c69c, set_targz, and 0x2d7e9, get_pcoll,
    /// MOTION.C). Worked out frame by frame, a Leap gets onto 48 to 50 units, six steps, from 8 to 60 frames
    /// a second, and onto 42 to 45 at 100 to 145. Seen under DOSBox by the user on 27 December 2026: six
    /// steps with the speed held down, five and a half at full speed. So a Leap that misses a ledge six steps
    /// up is not the original's rule: it is what DOSBox with cycles=max does to it, running the game faster
    /// than its arithmetic was made for; with the cycles fixed low the original reaches it. A choice, the
    /// user's of the same day: the levels have ledges six steps up meant for the ring, so ours reaches them,
    /// and by a higher Leap, not by a lift at the ledge.
    /// </summary>
    private const float LeapExtraRise = 0.3f;

    /// <summary>
    /// The take-off speed and the gravity of a Leap are both multiplied by this, which adds
    /// <see cref="LeapExtraRise"/> to its height and leaves its time in the air, and so its length, as they were.
    /// </summary>
    private const float LeapRiseShare = 1.0f + LeapExtraRise * 2.0f * OriginalLeapGravity / (JumpSpeed * JumpSpeed);

    /// <summary>
    /// A choice, the user's of 27 December 2026, after trying the original's Leap here: it was very slow and
    /// came down too far, 7.7 tiles from a sprint. Ours rises to the same height in less time: the speed
    /// of the take-off times this and the gravity times its square, which leaves the height where it was and
    /// divides the time and the distance by it, 2.08 s and 6.7 tiles from a sprint.
    /// </summary>
    private const float LeapPace = 1.15f;
    private const float LeapGravity = OriginalLeapGravity * LeapPace * LeapPace;

    /// <summary>
    /// A change of floor up to this high is walked up without a jump: the original's 8 units, one floor step
    /// (UW.EXE 0x1cca1, player_setup, PHYSICS.C: b24; get_pcoll, MOTION.C).
    /// </summary>
    private const float GroundStep = 8 * UUObject.yScale;

    /// <summary>
    /// How far below a ledge's top the feet of a jumping player may still be for him to get onto it. Ours:
    /// with the jump's 2.39 m (<see cref="JumpExtraRise"/>) it takes three steps and a half, 2.63 m, and not
    /// four, 3 m. A Leap has none: its 4.57 m alone is over the six steps it reaches
    /// (<see cref="LeapExtraRise"/>).
    /// </summary>
    private const float AirStep = 0.3f;

    // The gravity in force until the next landing: a fall's, or the jump's from the take-off on.
    private float airGravity = gravity;

    // The jump under way was made under Leap.
    private bool leapFlight;

    // The head has met a ceiling since the player left the ground (StrikeCeiling()).
    private bool ceilingStruck;

    // The most a jump under way may hold of its take-off speed, in units a second (NormalMovement()).
    private float airSpeedCap = float.MaxValue;

    /// <summary>
    /// The share of the jump's speed a high floor leaves: 5/6 from floor 11, 5/9 from floor 12, which keeps
    /// the head under the ceiling (UW.EXE 0x1d1bc, do_player_input, PHYSICS.C: above z 80 and above z 88). The
    /// lines here are half a step higher, so that the feet of a player standing on a floor are clearly on
    /// one side of them.
    /// </summary>
    private float HighFloorJumpShare()
    {
        CharacterController body = cachedCharacterController;
        float feet = transform.TransformPoint(body.center).y - 0.5f * body.height;
        if (feet > 92 * UUObject.yScale)
        {
            return 5.0f / 9.0f;
        }
        return feet > 84 * UUObject.yScale ? 5.0f / 6.0f : 1.0f;
    }

    /// <summary>
    /// A vertical speed of ours in the original's units: the speed the same height gives under the gravity the
    /// original has there, its own in a fall or a jump, half of it in a Leap. A jump flies under the original's
    /// gravity and its speeds are the original's; a fall, under our 9.81, and a Leap, under LeapGravity, are
    /// converted.
    /// </summary>
    private float OriginalVz(float speed)
    {
        float original = leapFlight ? OriginalLeapGravity : OriginalGravity;
        return speed * Mathf.Sqrt(original / airGravity) * 256.0f / 3.0f;
    }

    /// <summary>The player's bounce, 0 dead to 15 elastic (UW.EXE 0x1cbb3, set_player_phys_params, PHYSICS.C).</summary>
    private const int PlayerBounce = 5;

    /// <summary>The original's walk with the key, 28/32 of the top speed 940, in its units: ours is groundSpeed.</summary>
    private const int OriginalWalkSpeed = 822;

    /// <summary>
    /// The original's top speed on foot: the player's speed is clamped to it (UW.EXE 0x1cbb3, set_player_phys_params,
    /// PHYSICS.C).
    /// </summary>
    private const int OriginalTopSpeed = 940;

    /// <summary>
    /// Under Slow Fall the fall is held at a speed it never passes, as in the original (UW.EXE 0x1c60d,
    /// parse_player_terr, PHYSICS.C, run after every move of the player). The original's is 94 units, 1.1 m/s, eleven
    /// seconds down the height of a level; ours is 3 m/s (the user's choice, 7 December 2026), still far below a fall
    /// that hurts (about 8 m/s).
    /// </summary>
    private const float SlowFallSpeed = 3.0f;

    /// <summary>
    /// Ours: how long the player is off the ground before Slow Fall holds the fall. The controller loses the
    /// ground for a frame or two walking down a slope, and the hold would stop the walk there.
    /// </summary>
    private const float SlowFallGrace = 0.1f;

    /// <summary>
    /// While Slow Fall holds the fall, the original halves the speed every time it runs, once a frame, and stops it
    /// below 21 (UW.EXE 0x1c60d, parse_player_terr, PHYSICS.C): here twenty times a second, so a run dies away within a
    /// quarter second.
    /// </summary>
    private const float SlowFallHalvingsPerSecond = 20.0f;

    /// <summary>
    /// On the ground, a wall within 22.5 degrees of square to the motion is run into head-on (UW.EXE 0x2cfd7, rehead,
    /// MOTION.C).
    /// </summary>
    private static readonly float HeadOnCos = Mathf.Cos(22.5f * Mathf.Deg2Rad);

    /// <summary>
    /// The impact of a landing at the vertical speed <paramref name="vz"/>, in the original's units: the floor sends
    /// back a fifteenth of it, and the player, bounce 5, keeps a third of that and loses the rest, so the impact is
    /// 10/15 of it; <c>impact &gt;&gt; 8</c> is doubled when the landing still leaves a vertical speed, which the
    /// original zeroes below 141 (UW.EXE 0x1cedd, phys_affect_player, PHYSICS.C; UW.EXE 0x2d223, do_zbounce, MOTION.C).
    /// Nothing below 390; 2 from 435, a thud; 4 from 780, a fall of 3.5 m; 6 from 1155, 7.6 m, the most a fall inside a
    /// level reaches in the original.
    /// </summary>
    public static int LandingImpact(int vz)
    {
        int rebound = vz / 15;
        int impact = (rebound * (15 - PlayerBounce)) >> 8;
        return rebound * PlayerBounce >= 141 ? impact << 1 : impact;
    }

    /// <summary>
    /// The impact of running into a wall at <paramref name="speed"/>, in the original's units (UW.EXE 0x2cfd7, rehead,
    /// MOTION.C, then phys_affect_player). On the ground the player is stopped and the whole speed is the impact: the
    /// run is 3, a thud and no harm. In the air he bounces off, his speed cut to a third, and two thirds of it are the
    /// impact, doubled since he is falling or rising: a running jump into a wall is 4.
    /// </summary>
    public static int WallImpact(int speed, bool onGround)
    {
        speed = Mathf.Clamp(speed, 0, OriginalTopSpeed);
        return onGround ? speed >> 8 : (speed * (15 - PlayerBounce) / 15 >> 8) << 1;
    }

    /// <summary>
    /// The hit points an impact of <paramref name="impact"/> takes from a player of
    /// <paramref name="maxHitPoints"/>. The original takes the impact itself in hit points, the same 4 or 6
    /// from a new character as from one with 120 (UW.EXE 0x25f0a, damage_item, DAMAGE.C, with type 0: no armour, no
    /// halving on Easy). Ours, as lava's burn (RollLavaBurn()): the impact counted out of the 30 every character's hit
    /// points start from, so a fall costs a new character about what the original takes, and anyone else the same
    /// share: 13% for 4, 20% for 6.
    /// </summary>
    public static int ImpactDamage(int impact, int maxHitPoints)
    {
        return Mathf.Max(1, Mathf.RoundToInt(maxHitPoints * impact / 30.0f));
    }

    /// <summary>
    /// A landing's or a wall's impact on the player, as phys_affect_player takes it: an Acrobat roll against
    /// twice the impact, and on a success the impact cut to (30 - Acrobat) / 30 of itself, not to nothing; it
    /// hurts only above 3, so a success spares anyone above Acrobat 7 a 4 and above Acrobat 14 a 6.
    /// </summary>
    /// <returns>What is left of the impact after the roll, which says whether it thuds.</returns>
    private int TakeImpact(int impact)
    {
        if (impact <= 0)
        {
            return 0;
        }

        int acrobat = Skills.GetSkill(ESkill.Acrobat);
        Skills.ESkillTestResult result = Skills.GetResult(acrobat, impact << 1);
        if (result >= Skills.ESkillTestResult.Success)
        {
            impact = impact * (30 - acrobat) / 30;
        }

        if (impact > 3)
        {
            // the flash a little brighter on a critical failure, as before
            Damage(result == Skills.ESkillTestResult.CriticalFailure ? Skills.ESkillTestResult.CriticalSuccess : Skills.ESkillTestResult.Success,
                ImpactDamage(impact, PlayerData.sData.vitality), EDamageType.Direct);
        }

        return impact;
    }

    /// <summary>
    /// The player's head has met a ceiling on the way up: the rise ends there and he comes down at once, at a
    /// third of the speed he had, with the thud of a landing (UW.EXE 0x2d223, do_zbounce, MOTION.C: the speed
    /// turned back, a fifteenth of it kept bounce times, the rest an impact). It used to keep its speed, and the
    /// player hung under the ceiling until gravity had used it up.
    /// </summary>
    /// <remarks>
    /// The speed counted is at most the jump's, the fastest a player rises: a head hit thuds and never hurts.
    /// </remarks>
    private void StrikeCeiling()
    {
        int rebound = Mathf.Min(Mathf.RoundToInt(OriginalVz(yVelocity)), 611) / 15;
        int impact = (rebound * (15 - PlayerBounce)) >> 8;
        if (rebound * PlayerBounce != 0)
        {
            impact <<= 1;
        }

        yVelocity = -yVelocity * PlayerBounce / 15.0f;
        // The original thuds at every such bounce, louder with the speed (do_zbounce's play_effect). Ours: at
        // half the volume of a landing, and the landing that follows thuds too, however slow (the user, 27
        // December 2026: the two are heard one after the other). The impact is 2 at most, under what hurts,
        // so it is only heard.
        PlayLandingSound(4.0f + 2.0f * impact, 0.5f);
        ceilingStruck = true;
    }

    /// <summary>
    /// The player has run into a wall (fix 734): the original turns it into an impact as it does a landing.
    /// On the ground only a wall struck head-on counts, and only with the speed the player brought to it, so
    /// walking on against it is nothing; in the air any wall the player was moving into, once until he lands,
    /// and his speed drops to a third. It thuds when the impact left is above 1, and in the air on any impact.
    /// </summary>
    /// <remarks>
    /// Ours: the impact is the speed into the wall, not the whole speed. The original's player in the air bounces
    /// off any wall with the whole of it, so a wall brushed sideways hurt as much as one met head-on (the
    /// user, 7 December 2026: a wall alongside should hurt less than one ahead). Head-on it is the same.
    /// </remarks>
    private void StrikeWall(Vector3 arrivingVelocity, bool onGround)
    {
        float speed = arrivingVelocity.magnitude;
        if (speed < 0.01f || (!onGround && wallStruckInAir))
        {
            return;
        }

        float into = Vector3.Dot(arrivingVelocity / speed, -wallHitNormal);
        if (onGround ? into < HeadOnCos : into <= 0.1f)
        {
            return;
        }

        int impact = WallImpact(Mathf.RoundToInt(speed * into / groundSpeed * OriginalWalkSpeed), onGround);
        if (!onGround)
        {
            airSpeedScale *= PlayerBounce / 15.0f;
            wallStruckInAir = true;
        }

        int left = TakeImpact(impact);
        if (left > 1 || (!onGround && impact > 0))
        {
            // The original's thud is louder with the impact: one of the landing sounds, picked the same way
            PlayLandingSound(4.0f + 2.0f * left);
        }
    }

    private void NormalMovement()
    {
        yVelocity -= airGravity * Time.deltaTime;
        // The height moves by the mean of the speed before and after, so a jump rises the same at every
        // frame rate: three steps are 11 cm under its top.
        float meanYVelocity = yVelocity + 0.5f * airGravity * Time.deltaTime;

        // Slow Fall does not lower the gravity: it holds the fall at a speed it never passes, and the run dies
        // away, as in the original (fix 735). Cast in the middle of a fall, it stops the fall at once.
        airTime = cachedCharacterController.isGrounded ? 0.0f : airTime + Time.deltaTime;
        if (Magic.sMagic.IsSpellActive(Magic.ESpell.SlowFall) && airTime >= SlowFallGrace && yVelocity <= -SlowFallSpeed)
        {
            yVelocity = -SlowFallSpeed;
            meanYVelocity = yVelocity;
            airSpeedScale *= Mathf.Pow(0.5f, SlowFallHalvingsPerSecond * Time.deltaTime);
            if (airSpeedScale * OriginalWalkSpeed < 21.0f)
            {
                airSpeedScale = 0.0f;
            }
        }

        // Track velocity before checking for landing
        previousYVelocity = yVelocity;

        // Overloaded, the crawl once the stamina is spent (UpdateOverloadStamina())
        float moveSpeed = overloaded && stamina <= 0f
            ? encumberedSpeed
            : IsWeaponBlockingSprint() ? combatSpeed : groundSpeed;

        // In water the original's swim, on lava half the walk (fixes 80 and 135).
        moveSpeed *= ModeWalkSpeed() / groundSpeed;

        // Time Warp, the original's Speed, leaves the player's pace alone and slows the rest (WorldTime); it doubled
        // his walk and leap until 18 December 2026 (fix 561)

        // With a panel up the keyboard still walks, the arrows too, and so does the pad's left stick.
        bool allowMove = controlsActive || (controlsDisabled & ~(EControlMask.Magic | EControlMask.Inventory)) == 0;
        bool usingKeyboardMove = false;
        Vector2 moveControl = allowMove ? ReadMoveVectorConsideringPanels(out usingKeyboardMove) : Vector2.zero;
        
        // Sprint: left stick click + moving forward only, when not in combat/weapon busy and have stamina
        const float sprintForwardThreshold = 0.5f;
        bool sprintModifierHeld = usingKeyboardMove
            ? GameActions.KeysWorld.Sprint.IsPressed()
            : GameActions.PadWorld.Sprint.IsPressed();
        // Move forward quietly, the original's S, walks at the same slow pace (mod 1080). In a fight the Walk quietly
        // modifier slows nothing: its key is Attack modifier 1's (the user's choice, 17 December 2026).
        bool slowWalk = usingKeyboardMove && (WalkQuietlyModifierSlows() || PlayerInput.WalkSlowlyHeld());

        bool wantsSprint = PlayerInput.Sprint
                          && !overloaded
                          && sprintModifierHeld
                          && !slowWalk
                          && moveControl.y > sprintForwardThreshold
                          && stamina > 0f
                          && cachedCharacterController.isGrounded
                          && !isInWater
                          && !Music.IsInCombat()
                          && !IsWeaponBlockingSprint();
        if (overloaded)
        {
            UpdateOverloadStamina(moveControl.sqrMagnitude > 0.0001f);
        }
        else if (wantsSprint)
        {
            moveSpeed *= SprintMultiplier();
            DrainStamina();
        }
        else if (!sprintModifierHeld)
        {
            // Recover only when left stick is released, and after delay countdown if stamina had just hit 0
            RecoverStamina();
        }
        
        if (cachedCharacterController.isGrounded)
        {
            // In the air the speed of the take-off holds to the landing: the original reads no input then
            // (set_player_phys_params, PHYSICS.C, UW.EXE 0x1cbb3), so a swing does not shorten a jump (fix 290).
            // The sprint's too: the sprint is the original's walk, and a jump from it lands where the
            // original's does; a jump from our slower walk lands shorter (the user, 27 December 2026).
            airMoveSpeed = moveSpeed;
            airSpeedScale = 1.0f;
            wallStruckInAir = false;

            // aside and back as a share of forward (fix 418)
            cachedMoveDirection = RatedDirection(AsideRate, BackRate, moveControl, transform.right, transform.forward);
            directionNoiseScale = DirectionNoiseScale(moveControl);

            if (slowWalk)
            {
                SlowWalk();
            }

            if (longJumpStarting)
            {
                // the frame the standing long jump leaves the ground: the jump's speed comes into force a frame after
                // the key, and with no key held the line above would leave it straight up
                cachedMoveDirection = LongJumpDirection();
            }
            
            UpdateJumpIndicator(moveControl, moveSpeed);
        }
        else
        {
            longJumpStarting = false;
            moveSpeed = airMoveSpeed * airSpeedScale;
            float held = cachedMoveDirection.magnitude * moveSpeed;
            if (held > airSpeedCap)
            {
                moveSpeed *= airSpeedCap / held;
            }
        }

        // The speed asked for, against the walking speed of the ground, the water or the lava: what the noise
        // is made from, like the original's DS:0x2794 against DS:0x2496, aside and back at the original's share.
        Vector3 horizontal = new Vector3(cachedMoveDirection.x, 0.0f, cachedMoveDirection.z);
        noiseSpeedFraction = horizontal.magnitude * moveSpeed / ModeWalkSpeed() * directionNoiseScale;

        float stepOffset = cachedCharacterController.stepOffset;
        // One floor step on the ground; in a jump or a fall only AirStep, or the step would add to the rise.
        float step = airTime > SlowFallGrace ? (leapFlight ? 0.0f : AirStep) : GroundStep;
        Vector3 walk = KeepOutOfCreatures(cachedMoveDirection * (moveSpeed * Time.deltaTime), out float stepLimit);
        Vector3 ledgeFaceNormal = Vector3.zero;
        if (airTime > SlowFallGrace)
        {
            walk = KeepOffHighLedges(walk, step, out ledgeFaceNormal);
        }
        cachedCharacterController.stepOffset = Mathf.Min(step, stepLimit);
        walkSpeedForPush = new Vector3(walk.x, 0.0f, walk.z).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        bool groundedBeforeMove = cachedCharacterController.isGrounded;
        Vector3 arrivingVelocity = lastHorizontalVelocityFrame == Time.frameCount - 1 ? lastHorizontalVelocity : Vector3.zero;
        wallHitNormal = Vector3.zero;
        cachedCharacterController.Move(walk + (Time.deltaTime * meanYVelocity) * Vector3.up);
        cachedCharacterController.stepOffset = stepOffset;
        if (yVelocity > 0.0f && (cachedCharacterController.collisionFlags & CollisionFlags.Above) != 0)
        {
            StrikeCeiling();
        }
        if (wallHitNormal == Vector3.zero)
        {
            // a ledge's face the player was kept off is a wall he has met
            wallHitNormal = ledgeFaceNormal;
        }
        if (Time.deltaTime > 0.0f)
        {
            Vector3 moved = cachedCharacterController.velocity;
            lastHorizontalVelocity = new Vector3(moved.x, 0.0f, moved.z);
            lastHorizontalVelocityFrame = Time.frameCount;
            if (wallHitNormal != Vector3.zero)
            {
                StrikeWall(arrivingVelocity, groundedBeforeMove);
            }
        }

        Tile t = LevelLoader.GetTile((int)(transform.position.x / Tile.xzScale),
            (int)(transform.position.z / Tile.xzScale));
        
        // Paused (the map, the game menu, a conversation), the controller touches nothing and the water would seem
        // gone for as long: the drowning counter would start over and the view come back up. The water stays as it was.
        if (Time.deltaTime > 0.0f)
        {
            touchingWater = TouchingTerrain(ETerrainType.Water, t);
            isInWater = !Magic.sMagic.IsSpellActive(Magic.ESpell.WaterWalk) && touchingWater;
            if (isInWater)
            {
                TryClimbOut(t);
            }
        }

        // The dragon skin boots keep lava off whatever else is worn (DS:0x1b01 in the original), and
        // so does Flameproof in the original. Ours, with PlayerInput.PartialResistances: Flameproof
        // lets a third of the burn through, which Damage() takes off as it does any fire.
        touchingLava = TouchingTerrain(ETerrainType.Lava, t);
        bool lavaWard = Inventory.sInv.Wearing(EObjectType.DragonskinBoots)
            || (!PlayerInput.PartialResistances && Magic.sMagic.IsSpellActive(Magic.ESpell.Flameproof));
        bool shouldBeBurned = !lavaWard && touchingLava;

        // The burn comes at once on the way in and then once a second; a step out and back in
        // within the second does not start it over.
        timeToNextLavaDamage = Mathf.Max(0.0f, timeToNextLavaDamage - Time.deltaTime);
        if (shouldBeBurned && timeToNextLavaDamage <= 0.0f)
        {
            timeToNextLavaDamage = LavaBurnSeconds;
            Damage(Skills.ESkillTestResult.Success, RollLavaBurn(PlayerData.sData.vitality), EDamageType.Lava, Resistance.Fire);
        }

        // damage if off the main path
        if (LevelLoader.sLevelLoader.loadedLevel == 9 && t.floorTexture == 9)
        {
            timeToNextVoidDamage -= Time.deltaTime;
            if (timeToNextVoidDamage <= 0.0f)
            {
                timeToNextVoidDamage += Random.Range(0.2f, 0.4f);
                Damage(Skills.ESkillTestResult.CriticalSuccess, Random.Range(1, 3), EDamageType.Damage);
            }
        }

        hasGoodContact = false;
        
        // Only check for landing when time is running to prevent false landing sounds after pause
        bool currentGrounded = cachedCharacterController.isGrounded;
        if (Time.timeScale > 0.0f && !currentGrounded && wasGrounded)
        {
            // off the ground this frame: what it carried before this frame's gravity
            fallStartDownSpeed = Mathf.Max(0.0f, -(yVelocity + airGravity * Time.deltaTime));
        }
        if (Time.timeScale > 0.0f && currentGrounded)
        {
            if (!wasGrounded)
            {
                // land
                
                // Capture impact velocity before it gets reset (yVelocity is negative when falling)
                float impactVelocity = yVelocity;
                float impactSpeed = Mathf.Abs(impactVelocity);
                
                // The fall, measured without the push that keeps the player on a slope (fallStartDownSpeed)
                float fallSpeed = Mathf.Sqrt(Mathf.Max(0.0f, yVelocity * yVelocity - fallStartDownSpeed * fallStartDownSpeed));

                // don't play landed sound when starting the game
                if (PlayerData.sData.playTime > 1.0)
                {
                    // Only play landing sound if not in water: on it, under Water Walk, the splash
                    if (touchingWater && !isInWater)
                    {
                        PlaySplash(fallSpeed * fallSpeed / (2.0f * airGravity));
                    }
                    else if (!isInWater)
                    {
                        // Below threshold speed, use normal footstep instead of landing sound
                        const float landingSoundThreshold = 6.0f;
                        if (impactSpeed >= landingSoundThreshold || ceilingStruck)
                        {
                            PlayLandingSound(impactVelocity);
                        }
                        else
                        {
                            PlayFootstep(1.0f);
                        }
                    }
                    else
                    {
                        // In water, the splash, louder with the fall
                        PlaySplash(fallSpeed * fallSpeed / (2.0f * airGravity));
                    }
                }
                timeBetweenSteps = 0.0f;

                // The fall's damage, as the original works it out (fix 54). Water stops a fall before any
                // impact, with the splash, whether Water Walk holds the player up or not (fix 676); lava does
                // not, and burns on its own clock above.
                if (!touchingWater && yVelocity < 0.0f)
                {
                    TakeImpact(LandingImpact(Mathf.RoundToInt(OriginalVz(fallSpeed))));
                }
            }
            // push into ground to keep isGrounded accurate when walking down a slope
            yVelocity = -3.0f;
            airGravity = gravity;
            leapFlight = false;
            ceilingStruck = false;
            airSpeedCap = float.MaxValue;
            bool jumped = false;
            // still on the ground a frame after a standing long jump (a ceiling): it is over
            longJumpStarting = false;
            // Overloaded, no jump of any kind, the standing long jump and the automatic one included (mod 160)
            if (allowMove && !isInWater && !overloaded)
            {
                // The jump goes off when the key goes down, whatever the auto jump setting says.
                // Waiting for the release was how a held key could still mean "jump at the edge
                // ahead", but it put a delay on the ordinary jump, which is the one a player
                // makes all day. Auto jump keeps its own trigger, and no longer needs the key:
                // running at the edge of a gap fires the jump by itself.
                bool longJump = GameActions.KeysWorld.LongJump.WasPressedThisFrame();
                if (IsJumpPressedSeparated()
                    || longJump
                    || (PlayerInput.AutoJump && !slowWalk && ShouldAutoJump(moveControl, moveSpeed)))
                {
                    jumped = true;
                }
                if (longJump && cachedMoveDirection.sqrMagnitude < 0.0001f)
                {
                    // The standing long jump, the original's Shift-J (command 6, UW.EXE 0x1d256): from standing, forward
                    // at half the top speed at once, the jump itself the same. On the move it is the ordinary jump,
                    // where the original does not jump at all: with Sprint on Shift, a sprint and a jump would fire it
                    // (the user's choice, 4 November 2026).
                    cachedMoveDirection = LongJumpDirection();
                    longJumpStarting = true;
                }
            }
            if (jumped)
            {
                yVelocity = HighFloorJumpShare() * JumpSpeed;
                airGravity = JumpGravity;
                // A choice, the user's of 27 December 2026: a jump from the walk flies no faster than the
                // standing long jump, 2.2 tiles, the length made for going from one narrow platform to the
                // next; at the walk's own speed it went 2.4 and overshot them, on the pad above all, which
                // has no standing long jump. A jump from the sprint keeps the sprint.
                airSpeedCap = wantsSprint ? float.MaxValue : longJumpFraction * SprintMultiplier() * groundSpeed;
                if (Magic.sMagic.IsSpellActive(Magic.ESpell.Leap) && !overloaded)
                {
                    leapFlight = true;
                    yVelocity *= LeapPace * LeapRiseShare;
                    airGravity = LeapGravity * LeapRiseShare;
                    // Nothing more: the remake used to aim a Leap at a ledge ahead and come down on it. Taken
                    // out with the user on 27 December 2026: it read a moving platform at its resting height,
                    // turned a Leap at a low platform into a hop, and is not needed to get onto a ledge, which
                    // a jump now takes from any distance.
                }
                else
                {
                    yVelocity *= JumpRiseShare;
                    airGravity *= JumpRiseShare;
                }
                PlayJumpSound();
                PlayFootstep(1.0f);
            }
            else
            {
                float moveMagnitude = cachedMoveDirection.magnitude;
                timeBetweenSteps += Time.deltaTime * moveMagnitude * moveSpeed;
                if (timeBetweenSteps > footstepStride)
                {
                    float stepVolume = (wantsSprint ? 0.65f : 0.5f) * moveMagnitude;
                    PlayFootstep(stepVolume);
                    timeBetweenSteps = 0.0f;
                }
            }
        }
        
        // Update wasGrounded at the end of the frame when time is running
        // This ensures it persists correctly across pause/resume cycles
        if (Time.timeScale > 0.0f)
        {
            wasGrounded = currentGrounded;
        }
        
        flightVelocity = Vector3.zero;
        flightBobTime = 0.0f;
    }

    /// <summary>
    /// How far above a creature's head the player's feet have to be before he passes over it. Set so that
    /// the jump clears what the original's clears: there the plain jump passes over a mountainman and not
    /// over a goblin, and Leap over everything up to an earth golem (the user under DOSBox, 27 December 2026).
    /// With the bodies of CreatureBodies, under 1.59 m: worms, slugs, rats, spiders, lurkers, mountainmen.
    /// It grows with <see cref="JumpExtraRise"/>, so that the higher jump clears the same creatures.
    /// </summary>
    private const float creatureClearance = 0.55f + JumpExtraRise;

    /// <summary>How close to a creature, beyond touching, the player counts as up against it.</summary>
    private const float touchMargin = 0.05f;

    /// <summary>Half the height of the slab KeepOffHighLedges() probes with.</summary>
    private const float LedgeProbeHalfHeight = 0.02f;

    /// <summary>
    /// In the air, trims a step of horizontal movement so that it does not carry the player onto a floor
    /// whose top is more than <paramref name="margin"/> above his feet, and gives the face he was kept off.
    /// </summary>
    /// <remarks>
    /// The capsule alone decides this badly: its round bottom rides up over an edge up to its radius above
    /// the feet, so a jump got onto a ledge higher than it rises (the user, 27 December 2026). So what a jump
    /// gets onto is decided here: a thin slab as wide as the body, margin above the feet, is cast along the
    /// step, and an upright face it meets is a wall. Once the feet are within the margin of the top the slab
    /// passes over it and the controller takes the rest.
    /// </remarks>
    private Vector3 KeepOffHighLedges(Vector3 step, float margin, out Vector3 faceNormal)
    {
        faceNormal = Vector3.zero;
        Vector3 flat = new Vector3(step.x, 0.0f, step.z);
        float length = flat.magnitude;
        if (length < 0.0001f)
        {
            return step;
        }

        CharacterController body = cachedCharacterController;
        Vector3 middle = transform.TransformPoint(body.center);
        float feet = middle.y - 0.5f * body.height;
        Vector3 slab = new Vector3(middle.x, feet + margin + LedgeProbeHalfHeight, middle.z);
        Vector3 half = new Vector3(body.radius, LedgeProbeHalfHeight, body.radius);
        if (Physics.BoxCast(slab, half, flat / length, out RaycastHit hit, Quaternion.identity,
                length + body.skinWidth + touchMargin, LayerMasks.EnvironmentOnly, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) < 0.3f)
        {
            Vector3 normal = new Vector3(hit.normal.x, 0.0f, hit.normal.z).normalized;
            float into = -Vector3.Dot(flat, normal);
            if (into > 0.0f)
            {
                flat += into * normal;
                faceNormal = normal;
            }
        }

        return new Vector3(flat.x, step.y, flat.z);
    }

    /// <summary>
    /// Trims a step of horizontal movement so that it does not carry the player into a creature,
    /// and says how far the controller may step up while it is next to one.
    /// </summary>
    /// <remarks>
    /// In the original a creature cannot be walked onto, but it can be jumped over by a player who
    /// gets his feet above it. Here the capsules alone let him walk up onto the low ones, and in a
    /// fight that is a way out of any corner. So the step is cut while the player's feet are below
    /// the top of a creature, plus creatureClearance, and let through once they are above it. How
    /// high a jump goes then decides what can be cleared: the plain jump lifts the feet about
    /// 2.39 m, which clears a rat, a spider, a worm or a mountainman but not a goblin, and Leap lifts
    /// them about 4.57 m, which clears the rest. A player who lands on top of one can walk off it.
    ///
    /// The one exception is the Slasher of Veils. At 2.9 m Leap would still get over it, and the
    /// last fight of the game should not be won by jumping over the boss, so no jump clears it.
    ///
    /// Each creature is treated as an upright cylinder, radius plus the player's radius and skin.
    /// Only the part of the step that heads into it is taken away, so the player slides along it,
    /// and he can always move away from it.
    ///
    /// Cutting the step is not enough on its own, because sliding along a creature is touching it,
    /// and the controller steps up onto whatever it touches that is less than its step
    /// above its feet: the jump plus the step is above a man's head. So stepLimit
    /// is how high the controller may step while next to a creature: short of the top of the
    /// lowest one it is touching, and never more than it already had, so a stair beside a
    /// creature still climbs as long as the step is lower than the creature.
    /// </remarks>
    private Vector3 KeepOutOfCreatures(Vector3 step, out float stepLimit)
    {
        CharacterController body = cachedCharacterController;
        Vector3 bodyMiddle = transform.TransformPoint(body.center);
        float feet = bodyMiddle.y - 0.5f * body.height;
        float head = bodyMiddle.y + 0.5f * body.height;
        stepLimit = float.MaxValue;

        Vector3 flat = new Vector3(step.x, 0.0f, step.z);
        // A little beyond the step, so that a creature the player is sliding along is still found.
        float reach = body.radius + body.skinWidth + flat.magnitude + touchMargin;
        Vector3 axis = (0.5f * body.height - body.radius) * Vector3.up;
        // Down to creatureClearance under the feet: a creature the player is above, but not by enough, is
        // still in his way, and a search around the body alone lost it once the feet were 0.2 m over its head.
        int count = Physics.OverlapCapsuleNonAlloc(bodyMiddle - axis - creatureClearance * Vector3.up, bodyMiddle + axis,
            reach, cachedColliders, 1 << LayerMask.NameToLayer("Characters"));

        for (int i = 0; i < count; i++)
        {
            CharacterController cc = cachedColliders[i] as CharacterController;
            Critter critter = cc != null ? cc.GetComponentInParent<Critter>() : null;
            if (critter == null || cc == body || !cc.enabled)
            {
                continue;
            }

            Vector3 middle = cc.transform.TransformPoint(cc.center);
            float halfHeight = 0.5f * Mathf.Max(cc.height, 2.0f * cc.radius);
            float top = middle.y + halfHeight;
            bool jumpable = critter.type != EObjectType.SlasherOfVeils;
            if (head <= middle.y - halfHeight || (jumpable && feet >= top + creatureClearance))
            {
                // under it, or over it
                continue;
            }

            Vector3 away = bodyMiddle - middle;
            away.y = 0.0f;
            float distance = away.magnitude;
            if (distance < 0.001f)
            {
                continue;
            }
            away /= distance;

            float closest = body.radius + cc.radius + body.skinWidth;
            if (distance < closest + touchMargin)
            {
                stepLimit = Mathf.Min(stepLimit, Mathf.Max(top - feet - touchMargin, 0.0f));
            }

            float room = Mathf.Max(distance - closest, 0.0f);
            float approach = -Vector3.Dot(flat, away);
            if (approach > room)
            {
                flat += (approach - room) * away;
            }
        }

        return new Vector3(flat.x, step.y, flat.z);
    }

    private void Flight()
    {
        bool allowMove = controlsActive || (controlsDisabled & ~(EControlMask.Magic | EControlMask.Inventory)) == 0;
        bool usingKeyboardMove = false;
        Vector2 moveControl = allowMove ? ReadMoveVectorConsideringPanels(out usingKeyboardMove) : Vector2.zero;
        // Along the camera, as the remake flies (the user's, 4 November 2026): across at the original's Fly and
        // Levitate forward, aside and back as on foot (fix 444). The original has no climb by the look, only its two
        // keys: UW.EXE 0x1d1bc (do_player_input, PHYSICS.C). The climb along the look is ours, and its top is the
        // user's choice (27 December 2026): the keys', FlyVerticalSpeed, for both spells, so that going forward
        // looking straight up or down is the same as holding Fly up or Fly down. At the forward speed it was four
        // times the keys' under Fly and little more than half under Levitate. Speeds as shares of groundSpeed, the
        // unit the move below multiplies by.
        float forward = ModeForwardSpeed(Magic.sMagic.IsSpellActive(Magic.ESpell.Fly) ? EMoveMode.Fly : EMoveMode.Levitate)
            / groundSpeed;
        Vector3 lookDirection
            = RatedDirection(AsideRate, BackRate, moveControl, mainCamera.transform.right, mainCamera.transform.forward);
        Vector3 desiredFlightVelocity = new Vector3(forward * lookDirection.x,
            FlyVerticalSpeed / groundSpeed * lookDirection.y, forward * lookDirection.z);
        // The slow walk flies slowly too, as the original's S does (the user's table of 28 November 2026).
        if (usingKeyboardMove && (WalkQuietlyModifierSlows() || PlayerInput.WalkSlowlyHeld()))
        {
            desiredFlightVelocity *= slowWalkFraction;
        }
        // Fly up and Fly down, the original's E and Q (mod 1080, fix 441): held, the climb or the descent at
        // FlyVerticalSpeed, whatever the look; both held, none.
        if (allowMove)
        {
            bool up = FlyUpHeld();
            bool down = FlyDownHeld();
            if (up || down)
            {
                desiredFlightVelocity.y = FlyVerticalSpeed / groundSpeed * ((up ? 1.0f : 0.0f) - (down ? 1.0f : 0.0f));
            }
        }
        flightVelocity = Utils.DampedApproach(flightVelocity, desiredFlightVelocity, 1.0f);

        flightBobTime += flightBobSpeed * Time.deltaTime;
        flightVelocity += flightBobScale * Mathf.Sign(Mathf.Sin(flightBobTime)) * Vector3.up;

        walkSpeedForPush = new Vector3(flightVelocity.x, 0.0f, flightVelocity.z).magnitude * groundSpeed;
        cachedCharacterController.Move(flightVelocity * (groundSpeed * Time.deltaTime));

        cachedMoveDirection = flightVelocity;

        // Against the forward flight of the spell in force, aside and back at the original's share.
        Vector3 horizontal = new Vector3(flightVelocity.x, 0.0f, flightVelocity.z);
        noiseSpeedFraction = horizontal.magnitude / forward * DirectionNoiseScale(moveControl);
    }
    
    /// <summary>
    /// Fly up held: its own key, or Jump, key or button, which has nothing to do in the air. Jump and Sprint are the
    /// user's choice (27 December 2026): keys already under the fingers, and the pad had only the look to change
    /// height. Jump's button is the panels' while they take the pad, as on foot.
    /// </summary>
    private static bool FlyUpHeld()
    {
        return GameActions.KeysWorld.FlyUp.IsPressed()
            || GameActions.KeysWorld.Jump.IsPressed()
            || (!PlayerPanelsTakeThePad() && GameActions.PadWorld.Jump.IsPressed());
    }

    /// <summary>
    /// Fly down held: its own key, or Sprint, key or button, as Jump flies up (<see cref="FlyUpHeld"/>). The Sprint
    /// key does not while it has another job: in a fight, where its key chooses a blow's stroke
    /// (<see cref="InBattle"/>), and while it gives the mouse to the view over a panel or a readied spell.
    /// </summary>
    private bool FlyDownHeld()
    {
        return GameActions.KeysWorld.FlyDown.IsPressed()
            || (GameActions.KeysWorld.Sprint.IsPressed() && !InBattle && !GameplayCursorPolicy.PanelMouseLook)
            || GameActions.PadWorld.Sprint.IsPressed();
    }

    /// <summary>
    /// The Track skill, made for you every few seconds: on a success, the creatures nearby and
    /// their direction.
    /// </summary>
    /// <remarks>
    /// The manual says Track "tells you when creatures are near". In the original the skill is
    /// used on demand, on F9 (see UseTrack); this check is an addition with the same numbers. The
    /// timer is ours, and so are the silence when nothing is found, the two minutes before the same
    /// creature is reported again, and the line itself (see Magic.ReportNearbyCreatures). With no
    /// points in Track there is no roll.
    /// </remarks>
    private void CheckTrack()
    {
        int track = Skills.GetSkill(ESkill.Track);
        if (track <= 0 || Magic.sMagic == null)
        {
            return;
        }

        Magic.sMagic.ReportNearbyCreatures(trackRadius, track, track, onDemand: false);
    }

    /// <summary>
    /// The Track skill used on demand, the original's F9: the creatures within 8 tiles, one roll
    /// each with the player's Track, and "You detect no monster activity" when none is sensed.
    /// </summary>
    /// <remarks>
    /// UW.EXE 0x7e902 registers F9 at 0x7ebb6 with argument 2; 0x812e0(2) passes Track to 0x81270,
    /// which calls Detect Monster's 0x356ee(8, Track) at 0x812a7. There is no wait between two uses
    /// and the roll is made even with no points in Track, as there: a creature is then sensed
    /// with a chance of its detection nibble in 31, a goblin's 10, a ghost's 1.
    ///
    /// The timed report starts its interval again, and leaves out what the key showed for two
    /// minutes, as it does after the spell; the key itself counts every creature each time.
    /// </remarks>
    public void UseTrack()
    {
        if (Magic.sMagic == null)
        {
            return;
        }

        timeToNextTrackCheck = trackCheckInterval;
        int track = Skills.GetSkill(ESkill.Track);
        Magic.sMagic.ReportNearbyCreatures(trackRadius, track, track, onDemand: true);
    }

    protected void Update()
    {
        // Guard against no level loaded yet
        if (LevelLoader.sLevelLoader.loadedLevel == 0 
            || LevelLoader.GetLevel() == null)
        {
            return;
        }
        
        // Establish which device is currently driving controls (used to keep gamepad vs kb/m siloed).
        GameInput.RefreshLastActiveDevice();

        if (PlayerData.sData.dead)
        {
            return;
        }

        // Both this and the roll behind it run on deltaTime, so they stop by themselves during
        // conversations, cutscenes, the map and the save screen - all of which set timeScale to
        // zero - rather than banking up rolls to fire the moment play resumes. During a fight the
        // timers are held full, so the first roll after one waits a whole interval.
        // Turned off in the options, the three automatic rolls wait as they do in a fight.
        bool automatic = PlayerInput.AutomaticSearch;
        timeToNextSecretDoorCheck -= Time.deltaTime;
        if (Music.IsInCombat() || !automatic)
        {
            timeToNextSecretDoorCheck = SecretDoorSearch.checkInterval;
        }
        else if (timeToNextSecretDoorCheck <= 0.0f)
        {
            timeToNextSecretDoorCheck = SecretDoorSearch.checkInterval;
            SecretDoorSearch.Poll();
        }

        timeToNextTrapCheck -= Time.deltaTime;
        if (Music.IsInCombat() || !automatic)
        {
            timeToNextTrapCheck = TrapSearch.checkInterval;
        }
        else if (timeToNextTrapCheck <= 0.0f)
        {
            timeToNextTrapCheck = TrapSearch.checkInterval;
            TrapSearch.Poll();
        }

        // No Track roll while fighting, and the first one after a fight waits a whole interval.
        timeToNextTrackCheck -= Time.deltaTime;
        if (Music.IsInCombat() || !automatic)
        {
            timeToNextTrackCheck = trackCheckInterval;
        }
        else if (timeToNextTrackCheck <= 0.0f)
        {
            timeToNextTrackCheck = trackCheckInterval;
            CheckTrack();
        }

        // The step is capped, so the long frame that loads a game or a level does not use up the
        // fade by itself: the view, and the panels drawn under the fade, come in over a second
        // of frames that are seen.
        if (fadeIn)
        {
            fade = Mathf.Max(0.0f, fade - Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep));
            if (fade == 0.0f)
            {
                fadeIn = false;
                lookHeldAfterLoad = false;
            }
        }

        timeToNextLightSourceDecay -= Time.deltaTime;
        if (timeToNextLightSourceDecay < 0.0f)
        {
            timeToNextLightSourceDecay += WorldTickSeconds;
            LightSource.DecayLights();
        }
        
        if (PlayerData.sData != null)
        {
            int carried = Inventory.sInv.GetCarriedWeightHundredths();
            int left = CarryCapacityHundredths - carried;
            // Past the capacity the player is overloaded; at it exactly he is not. What is left is rounded up to whole
            // stones, so the panel shows 0 only at the capacity or past it, where the original rounds it down (displayEnc,
            // UW.EXE 0x7b7c7, INVPANEL.C) and shows 0 with a tenth still free.
            overloaded = left < 0;
            remainingCarryWeight = left > 0 ? (left + 99) / 100 : left / 100;

            // The poison: see PoisonClock.
            if (PlayerData.sData.poison > 0)
            {
                bool spread = PlayerInput.PartialResistances;
                int points = poisonClock.Step(Time.deltaTime, PlayerData.sData.poison, spread, Resistance.PoisonResistanceCuts,
                    out bool minuteOver);
                if (spread)
                {
                    // Ours: every point flashes and grunts, and a random one in five rumbles and
                    // shakes the screen.
                    for (int i = 0; i < points; ++i)
                    {
                        Damage(Skills.ESkillTestResult.Success, 1, EDamageType.Poison, Resistance.Poison,
                            true, Random.Range(0, 5) == 0);
                    }
                }
                else if (points > 0)
                {
                    Damage(Skills.ESkillTestResult.Success, points, EDamageType.Poison, Resistance.Poison);
                }

                if (minuteOver)
                {
                    --PlayerData.sData.poison;
                }
            }
            else
            {
                poisonClock.Reset();
            }

            if (PlayerData.sData.drunkenness > 0)
            {
                // Drunkenness wears off over time
                timeToDecrementDrunkenness -= Time.deltaTime;
                if (timeToDecrementDrunkenness <= 0.0f)
                {
                    --PlayerData.sData.drunkenness;
                    // Reset the timer for the next point to wear off
                    timeToDecrementDrunkenness += Random.Range(2.0f, 5.0f);
                }
            }

            AdvanceNeeds(Time.deltaTime);
            UpdateNeeds();

            // What the next meal heals grows by one every 24 world ticks awake, eight minutes, up to 255
            // (UW.EXE 0x2acbd, duration_check, PLAYTIME.C); a sleep skips the hours without it.
            timeToNextFoodHeal -= Time.deltaTime;
            if (timeToNextFoodHeal < 0.0f)
            {
                timeToNextFoodHeal += FoodHealSeconds;
                PlayerData.sData.foodHeal = Mathf.Min(PlayerData.sData.foodHeal + 1, 255);
            }

            // Drowning runs from the world tick, whose pace does not depend on when the player went in.
            timeToNextSwimCheck -= Time.deltaTime;
            if (timeToNextSwimCheck <= 0.0f)
            {
                timeToNextSwimCheck = Mathf.Max(timeToNextSwimCheck + SwimCheckSeconds(), 0.0f);
                if (swimCount > SwimCountSinking)
                {
                    Sink();
                }
            }

            PlayerData.sData.gameTime += Time.deltaTime;
            PlayerData.sData.playTime += Time.deltaTime;
            Repopulation.Update();
            Critter.UpdateAllyFade();
        }

        if (cachedCharacterController != null)
        {
            bool flying = Magic.sMagic.IsSpellActive(Magic.ESpell.Fly) || Magic.sMagic.IsSpellActive(Magic.ESpell.Levitate);
            if (flying && !overloaded)
            {
                // NormalMovement() doesn't run, so water flags stay stale; force dry camera while airborne.
                isInWater = false;
                // a fall the spell has broken is not paid when it ends
                ForgetFall();
                Flight();
            }
            else
            {
                NormalMovement();
            }

            UpdateSwimCount();
            SinkWhenSpent();
            UpdateNoise(flying && !overloaded);

            GameObject cam = gameObject.transform.GetChild(0).gameObject;

            if (lookHeldAfterLoad)
            {
                ResetMouseLookSmoothing();
            }
            else if (controlsActive || (controlsDisabled & ~(EControlMask.Inventory | EControlMask.Magic)) == 0)
            {
                float pitch = 0f;
                float yaw = 0f;
                if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
                {
                    ReadLookMouseKeyboard(out pitch, out yaw);
                    ApplyMouseLookSmoothing(ref pitch, ref yaw);
                }
                else
                {
                    ResetMouseLookSmoothing();
                    ReadLookGamepad(out pitch, out yaw);
                }

                yaw = ReadLookKeys(yaw);

                float invertMultiplier = PlayerPrefs.GetInt("Options_InvertLook", 0) == 1 ? -1.0f : 1.0f;
                cameraLookUp -= pitch * invertMultiplier;
                cameraLookUp = Mathf.Clamp(cameraLookUp, -89.0f, 89.0f);
                cam.transform.localEulerAngles = Vector3.right * cameraLookUp;

                transform.Rotate(Vector3.up * yaw);
            }
            else
            {
                ResetMouseLookSmoothing();
            }

            float cameraYTarget = transform.position.y;
            if (isInWater && swimCount > SwimCountSinking)
            {
                Vector3 tilt = SwimSway(out float bob);
                cameraYTarget = SwimEyeY(bob);
                cam.transform.localEulerAngles = new Vector3(cameraLookUp + tilt.x, tilt.y, tilt.z);
                swimSwayShown = true;
            }
            else
            {
                cameraYTarget += cameraOffset;
                if (swimSwayShown)
                {
                    cam.transform.localEulerAngles = Vector3.right * cameraLookUp;
                    swimSwayShown = false;
                }
            }

            // Walk bob: Abs(Cos) troughs at footstep. Blend weight eases in/out so start/stop don't snap.
            bool bobbing = !isInWater
                && !flying
                && cachedCharacterController.isGrounded
                && cachedMoveDirection.sqrMagnitude > 0.0001f;
            float bobBlendTarget = bobbing ? 1.0f : 0.0f;
            // the ease in and out keeps the time it takes at the prefab's amplitude, whatever the Camera bob row sets
            float bobBlendSpeed = cameraBobReturnSpeed / Mathf.Max(cameraBobAmplitude, 0.0001f);
            cameraBobBlend = Mathf.MoveTowards(cameraBobBlend, bobBlendTarget, bobBlendSpeed * Time.deltaTime);
            if (cameraBobBlend > 0.0f)
            {
                float phase = timeBetweenSteps / footstepStride;
                float bobAmplitude = cameraBobAmplitude * PlayerInput.CameraBob;
                cameraBobOffset = cameraBobBlend * -bobAmplitude * Mathf.Abs(Mathf.Cos(phase * Mathf.PI));
            }
            else
            {
                cameraBobOffset = 0.0f;
            }

            cameraYPos = Utils.DampedApproach(cameraYPos, cameraYTarget, 0.3f);
            cam.transform.localPosition = new Vector3(0.0f, cameraYPos - transform.position.y + cameraBobOffset, 0.0f);
        }

        // the Field of view row, followed every frame so a change shows as soon as the menu closes
        mainCamera.fieldOfView = PlayerInput.VerticalFieldOfView(mainCamera.aspect);
        UpdateWeaponView();

        Vector3 cameraPos = Camera.main.transform.position;
        LevelLoader.GetLevel().pvs.CacheVisibilityFrom(new Vector2Int(Tile.GetTileX(cameraPos.x), Tile.GetTileY(cameraPos.z)));
    }

    /// <summary>What the player can still carry, in whole stones rounded up; 0 at the capacity, less past it, which the panel shows as a red 0.</summary>
    public int remainingCarryWeight;

    /// <summary>More than the capacity carried, the object in hand included: the crawl, no jump, no flight.</summary>
    public bool overloaded;

    /// <summary>
    /// What the player carries before he is overloaded, in hundredths of a stone: twice his strength in stones, the
    /// original's max_weight (STR * 20 tenths, player_compute, SKILLS.C).
    /// </summary>
    public static int CarryCapacityHundredths => 200 * PlayerData.sData.strength;

    /// <summary>
    /// The most the player can pick up to, in hundredths of a stone: one and a half times the capacity. Between the
    /// two he is overloaded; past this a pick-up is refused, as the original refuses one past the capacity itself
    /// (EncumCheck, UW.EXE 0x79ee4, INVDATA.C, from player_3dget, INTERACT.C; ours, mod 160).
    /// </summary>
    public static int CarryCeilingHundredths => 300 * PlayerData.sData.strength;

    /// <summary>
    /// True, with block 1 #95 "That is too heavy for you to pick up." in the scroll, when taking a load of that many
    /// hundredths of a stone would pass CarryCeilingHundredths. Never for a character made before mod 160
    /// (PlayerData.carryCeiling), whose bags may already weigh more than the ceiling.
    /// </summary>
    public static bool RefuseTooHeavy(int hundredths)
    {
        if (!PlayerData.sData.carryCeiling
            || Inventory.sInv.GetCarriedWeightHundredths() + hundredths <= CarryCeilingHundredths)
        {
            return false;
        }

        Messages.Add(1, 95);
        return true;
    }

    private readonly PoisonClock poisonClock = new PoisonClock();
    private float timeToDecrementDrunkenness;

    private float timeToNextLavaDamage;
    private float timeToNextVoidDamage;

    /// <summary>How often lava burns whoever stands in it, the player or a creature.</summary>
    public const float LavaBurnSeconds = 1.0f;

    /// <summary>
    /// What lava takes every <see cref="LavaBurnSeconds"/> from one whose hit points are at most
    /// <paramref name="maxHitPoints"/>: 16 to 24 percent of them, at least 1. The original takes 1
    /// point when rand() % 5 == 0, once a frame (UW.EXE 0x31622 in the condition tick 0x314fd,
    /// from the per-frame 0x30fc6), so its pace is the frame rate's: under DOSBox today a
    /// character with 255 hit points dies in it in about 5.5 seconds. Ours: a share of the hit
    /// points burns as hard whatever the level, and kills in about five seconds.
    /// </summary>
    public static int RollLavaBurn(int maxHitPoints)
    {
        return Mathf.Max(1, Mathf.RoundToInt(maxHitPoints * Random.Range(0.16f, 0.24f)));
    }

    private float timeToNextHunger = Needs.HungerSeconds;
    private float timeToNextFatigue = Needs.FatigueSeconds;
    private float timeToNextHungerDamage;
    // The stage of hunger the damage clock runs for, -1 for none; a point's line comes with the stage's first point
    // and then once a minute.
    private int hungerDamageLevel = -1;
    private int pointsToHungerLine;
    private bool keepHungerDamageClock;
    // The levels of the last frame, -1 before the first: a step down is told, and the first frame after a load or
    // a sleep only takes note.
    private int lastHungerLevel = -1;
    private int lastFatigueLevel = -1;

    /// <summary>
    /// Hunger and fatigue grow by the time passed: awake, frame by frame, and at the anvil by the whole job at once,
    /// so that an hour of hammering costs what an hour of walking does (see Needs for the pace). Ours at the anvil:
    /// the original moves the clock alone, its hunger and fatigue counting world ticks, which a jump of the clock
    /// does not run. The job's time takes no hunger damage: a long one would kill at once.
    /// </summary>
    public void AdvanceNeeds(float seconds)
    {
        timeToNextHunger -= seconds;
        while (timeToNextHunger < 0.0f)
        {
            timeToNextHunger += Needs.HungerSeconds;
            PlayerData.sData.hunger = Mathf.Min(PlayerData.sData.hunger + Needs.RollHunger(), 255);
        }

        timeToNextFatigue -= seconds;
        while (timeToNextFatigue < 0.0f)
        {
            timeToNextFatigue += Needs.FatigueSeconds;
            PlayerData.sData.fatigue = Mathf.Min(PlayerData.sData.fatigue + 1, 30);
        }
    }

    /// <summary>Whether Fly or Levitate holds the player off the ground.</summary>
    public bool HeldInTheAir => cachedCharacterController != null && !cachedCharacterController.isGrounded
        && (Magic.sMagic.IsSpellActive(Magic.ESpell.Fly) || Magic.sMagic.IsSpellActive(Magic.ESpell.Levitate));

    /// <summary>The next frame tells no step down of hunger or fatigue, and only takes note of the levels.</summary>
    private void ForgetNeedLevels()
    {
        lastHungerLevel = -1;
        lastFatigueLevel = -1;
    }

    /// <summary>
    /// What hunger and fatigue cost a player awake, with the option Hunger and fatigue (Needs): a line at each step
    /// down, from peckish and from awake; a point of damage a minute famished and one every 20 seconds starving, the
    /// poison's pace, with its line at the first point and then once a minute, so the player knows what hurts him;
    /// and the tired player's shorter sprint gauge. A new stage's first point is a whole interval away.
    /// </summary>
    private void UpdateNeeds()
    {
        stamina = Mathf.Min(stamina, Needs.StaminaCap);

        if (!Needs.Enabled || PlayerData.sData.dead)
        {
            ForgetNeedLevels();
            hungerDamageLevel = -1;
            return;
        }

        // Asleep nothing is told and nothing hurts: the sleep has its own price for an empty stomach, and its
        // waking line tells the state the night left.
        if ((controlsDisabled & EControlMask.Resting) != 0)
        {
            ForgetNeedLevels();
            return;
        }

        int hungerLevel = Needs.HungerLevel;
        if (lastHungerLevel >= 0 && hungerLevel < lastHungerLevel && hungerLevel <= Needs.Peckish)
        {
            Messages.Add(Needs.HungerLine(hungerLevel));
        }
        lastHungerLevel = hungerLevel;

        int fatigueLevel = Needs.FatigueLevel;
        if (lastFatigueLevel >= 0 && fatigueLevel < lastFatigueLevel && fatigueLevel <= Needs.Awake)
        {
            Messages.Add(Needs.FatigueLine(fatigueLevel));
        }
        lastFatigueLevel = fatigueLevel;

        if (hungerLevel > Needs.Famished)
        {
            hungerDamageLevel = -1;
            keepHungerDamageClock = false;
            return;
        }

        float interval = Needs.HungerDamageSeconds(hungerLevel);
        if (hungerDamageLevel != hungerLevel)
        {
            // a clock that came from a save goes on from where it was
            timeToNextHungerDamage = hungerDamageLevel < 0 && !keepHungerDamageClock
                ? interval
                : Mathf.Min(timeToNextHungerDamage, interval);
            hungerDamageLevel = hungerLevel;
            pointsToHungerLine = 0;
            keepHungerDamageClock = false;
        }

        timeToNextHungerDamage -= Time.deltaTime;
        if (timeToNextHungerDamage < 0.0f)
        {
            timeToNextHungerDamage += interval;
            if (--pointsToHungerLine < 0)
            {
                Messages.Add(Needs.HungerLine(hungerLevel));
                pointsToHungerLine = Mathf.RoundToInt(60.0f / interval) - 1;
            }

            // the red flash alone: no grunt and no shake for a point of hunger (the user, 24 December 2026)
            Damage(Skills.ESkillTestResult.Success, 1, EDamageType.Direct, 0, false, false);
        }
    }

    private const float FoodHealSeconds = 24 * WorldTickSeconds;
    private float timeToNextFoodHeal = FoodHealSeconds;

    /// <summary>The clocks of hunger, fatigue, their damage and the poison, into a save (fixes 507, 525).</summary>
    public void SaveClocks(PlayerSaveData data)
    {
        data.clocksSaved = true;
        data.timeToNextHunger = timeToNextHunger;
        data.timeToNextFatigue = timeToNextFatigue;
        data.timeToNextHungerDamage = timeToNextHungerDamage;
        // no clock since the fatigue stopped hurting: written for the builds that read it
        data.timeToNextFatigueDamage = 0.0f;
        data.timeToNextFoodHeal = timeToNextFoodHeal;
        data.poisonClock = poisonClock.Save();
        data.swimCount = swimCount;
        data.timeToNextSwimCheck = timeToNextSwimCheck;
        data.breathLost = breathLost;
    }

    /// <summary>
    /// The clocks as they were saved, so a load neither starts the poison's minute and the fatigue's five minutes over
    /// nor hurts a starving character in its first frame. A save without them (an earlier build) starts
    /// every clock full: no damage due at once.
    /// </summary>
    public void LoadClocks(PlayerSaveData data)
    {
        if (data.clocksSaved)
        {
            timeToNextHunger = Mathf.Clamp(data.timeToNextHunger, 0.0f, Needs.HungerSeconds);
            timeToNextFatigue = Mathf.Clamp(data.timeToNextFatigue, 0.0f, Needs.FatigueSeconds);
            timeToNextHungerDamage = Mathf.Clamp(data.timeToNextHungerDamage, 0.0f, Needs.FamishedDamageSeconds);
            keepHungerDamageClock = true;
            // 0 in a save of a build without it: one point is due at once, which is nothing to speak of
            timeToNextFoodHeal = Mathf.Clamp(data.timeToNextFoodHeal, 0.0f, FoodHealSeconds);
            if (data.poisonClock != null)
            {
                poisonClock.Load(data.poisonClock);
            }

            // A save of a build without the drowning counter has 0 and 0: the counter starts over and the tick is due.
            swimCount = Mathf.Clamp(data.swimCount, 0, 255);
            timeToNextSwimCheck = Mathf.Clamp(data.timeToNextSwimCheck, 0.0f, WorldTickSeconds);
            breathLost = Mathf.Clamp(data.breathLost, 0.0f, 255.0f);
        }
        else
        {
            timeToNextHunger = Needs.HungerSeconds;
            timeToNextFatigue = Needs.FatigueSeconds;
            keepHungerDamageClock = false;
            timeToNextFoodHeal = FoodHealSeconds;
            poisonClock.Reset();
            swimCount = 0;
            timeToNextSwimCheck = WorldTickSeconds;
            breathLost = 0.0f;
        }
    }

    /// <summary>
    /// The drowning counter, the original's swim_count (P1[0xb9]): 96 on the way into water and 0 out of it. While it is
    /// above 80 every world tick rolls Swimming against the load; a failure sinks the player by 3d4, 4d4 on a critical
    /// failure, up to 140, and above 120 a second roll hurts. It is also how far the eye goes down, in the original's
    /// units of an eye height of 164, so the player sees himself sink before the first damage (UW.EXE 0x2b02e
    /// (sink_sink_sink, PLAYTIME.C), 0x1c5db (water_set, PHYSICS.C), 0x314fd (parse_effect, PLAYMOVE.C)).
    /// </summary>
    private int swimCount;
    private float timeToNextSwimCheck = WorldTickSeconds;
    private const int SwimCountEntry = 0x60;
    private const int SwimCountSinking = 0x50;
    private const int SwimCountHurt = 0x78;
    private const int SwimCountCap = 0x8C;
    private const float OriginalEyeHeight = 164.0f;

    /// <summary>The world tick: the original counts its seconds and runs the tick when the count passes 20 (display_scr, INTERACT.C).</summary>
    public const float WorldTickSeconds = 21.0f;

    [Tooltip("What the player hears when the water hurts: one of these, never the same twice in a row.")]
    public AudioClip[] drowningSounds;

    [Tooltip("What the player hears when a failed Swimming roll sinks the player lower in the water.")]
    public AudioClip sinkingSound;

    /// <summary>Ours: how far above the water the eye is at the deepest.</summary>
    private const float LowestEyeAboveWater = 0.08f;
    private int lastDrowningSound = -1;

    /// <summary>
    /// The drowning counter follows the water: 96 on the way in, kept while in it, 0 out of it. Ours: the original gives
    /// all the breath back at once on any footing out of water, and by a bank while still swimming (set_resterr, MOTION.C); here
    /// what was lost, the counter above 96, comes back over BreathRecoverySeconds out of the water, and going back in
    /// starts from what is still missing. Nor does the original's reset at every change of the equipment
    /// (FixPlayerEquips() ends with a forced fizix_update(), UW.EXE 0x1d355, PHYSICS.C) happen here.
    /// </summary>
    private void UpdateSwimCount()
    {
        if (isInWater)
        {
            if (swimCount == 0)
            {
                swimCount = SwimCountEntry + Mathf.CeilToInt(breathLost);
                breathLost = 0.0f;
            }
            return;
        }

        if (swimCount > 0)
        {
            breathLost = Mathf.Max(0, swimCount - SwimCountEntry);
            swimCount = 0;
        }

        breathLost = Mathf.Max(0.0f, breathLost - Time.deltaTime * (SwimCountCap - SwimCountEntry) / BreathRecoverySeconds);
    }

    /// <summary>
    /// Overloaded in the water with the stamina spent (ours, mod 160): the player goes down at once to the counter's cap,
    /// the deepest, and the first drowning roll comes then, the next five seconds later (SwimCheckSeconds()). The
    /// breath comes back only out of the water, as it always does.
    /// </summary>
    private void SinkWhenSpent()
    {
        if (isInWater && overloaded && stamina <= 0f && swimCount > 0 && swimCount < SwimCountCap && !PlayerData.sData.dead)
        {
            swimCount = SwimCountCap;
            if (sinkingSound != null)
            {
                Utils.PlayClip2d(sinkingSound);
            }

            Sink();
            timeToNextSwimCheck = SwimCheckSeconds();
        }
    }

    /// <summary>
    /// The time to the next drowning roll: the world tick, or OverloadedSwimCheckSeconds overloaded in the water with the
    /// stamina spent, so such a player drowns about four times as fast (ours, mod 160).
    /// </summary>
    private float SwimCheckSeconds()
    {
        return isInWater && overloaded && stamina <= 0f ? OverloadedSwimCheckSeconds : WorldTickSeconds;
    }

    /// <summary>Ours: the drowning rolls' interval overloaded in the water with the stamina spent (SwimCheckSeconds()).</summary>
    private const float OverloadedSwimCheckSeconds = 5.0f;

    /// <summary>Ours: how long it takes out of the water to get back the breath of a player sunk to the counter's cap.</summary>
    private const float BreathRecoverySeconds = 30.0f;

    /// <summary>The breath still missing out of the water, in units of the drowning counter above 96 (UpdateSwimCount()).</summary>
    private float breathLost;

    /// <summary>
    /// One world tick in water (UW.EXE 0x2b02e, sink_sink_sink, PLAYTIME.C). The load is the weight carried in 32nds of
    /// what can be carried; a Swimming roll against it that fails sinks the player, and above 120 a second roll hurts:
    /// 2d3 on a success, 2d4 on a failure, 2d5 on a critical failure, nothing on a critical success. The original
    /// flashes the view blue and nothing else: no resistance, no halving on Easy, no wear, no grunt, no shake. Ours: a
    /// sound with the flash.
    /// </summary>
    private void Sink()
    {
        int capacity = 2 * PlayerData.sData.strength;
        int load = capacity > 0 ? Mathf.FloorToInt(Inventory.sInv.GetInventoryWeight() * 32.0f / capacity) : 0;
        int swimming = Skills.GetSkill(ESkill.Swimming);

        Skills.ESkillTestResult sink = Skills.GetResult(swimming, load);
        if (sink <= Skills.ESkillTestResult.Failure && swimCount < SwimCountCap)
        {
            swimCount += Utils.DiceRoll(4, sink == Skills.ESkillTestResult.CriticalFailure ? 4 : 3);
            // Ours: a splash each time the player sinks a little lower.
            if (sinkingSound != null && !PlayerData.sData.dead)
            {
                Utils.PlayClip2d(sinkingSound);
            }
        }

        if (swimCount > SwimCountHurt)
        {
            Skills.ESkillTestResult hurt = Skills.GetResult(swimming, load);
            if (hurt != Skills.ESkillTestResult.CriticalSuccess)
            {
                int sides = hurt == Skills.ESkillTestResult.Success ? 3 : hurt == Skills.ESkillTestResult.Failure ? 4 : 5;
                PlayDrowningSound();
                Damage(Skills.ESkillTestResult.Success, Utils.DiceRoll(sides, 2), EDamageType.Drowning, 0, false, false);
            }
        }
    }

    private void PlayDrowningSound()
    {
        if (drowningSounds == null || drowningSounds.Length == 0 || PlayerData.sData.dead)
        {
            return;
        }

        int i = Random.Range(0, drowningSounds.Length);
        if (i == lastDrowningSound && drowningSounds.Length > 1)
        {
            i = (i + 1) % drowningSounds.Length;
        }

        lastDrowningSound = i;
        Utils.PlayClip2d(drowningSounds[i]);
    }

    /// <summary>
    /// Out of the water onto a bank. In the original a bank no more than one step above the water lifts the swimmer onto
    /// it as soon as a corner of the footprint, a quarter of a tile out, is over it (UW.EXE 0x2d782, set_resterr, MOTION.C,
    /// and the lift of get_pcoll); walls, banks two steps up and water never do, and a slope counts by its height at that
    /// point: one whose high end faces the water is two steps high where it is met. Ours: only the bank the
    /// player is heading for, and the player is put right onto it, standing.
    /// </summary>
    private void TryClimbOut(Tile water)
    {
        Vector3 heading = new Vector3(cachedMoveDirection.x, 0.0f, cachedMoveDirection.z);
        if (water == null || heading.sqrMagnitude < 0.01f)
        {
            return;
        }

        heading.Normalize();
        const float reach = 0.25f * Tile.xzScale;
        Vector3 p = transform.position;
        Tile bank = LevelLoader.GetTile(p + heading * reach);
        if (bank == null || bank == water || bank.type == 0 || bank.GetFloorTerrain() == ETerrainType.Water)
        {
            return;
        }

        // how far ahead the bank begins
        float along = 0.0f;
        while (along < reach && LevelLoader.GetTile(p + heading * along) != bank)
        {
            along += 0.05f;
        }

        // The bank's height where it is met, not its tile's: a slope is as high as its edge on the water's side.
        // The original reads the floor's height at each corner of the footprint (UW.EXE 0x28494, GetHgt, COLLIDE.C).
        // On a tile a trap can move, the floor is its platform's top (Tile.GetStandingFloorY()).
        Vector3 edge = p + heading * along;
        if (bank.GetStandingFloorY(edge.x, edge.z) - water.GetStandingFloorY(p.x, p.z) > Tile.yScale + 0.01f)
        {
            return;
        }

        CharacterController c = cachedCharacterController;
        float feet = p.y + c.center.y - 0.5f * c.height;
        float rise = bank.GetStandingFloorY(edge.x, edge.z) - feet + c.skinWidth + 0.02f;
        if (rise > 0.0f)
        {
            c.Move(rise * Vector3.up);
        }

        c.Move(heading * (along + c.radius + c.skinWidth));
        yVelocity = 0.0f;
    }

    /// <summary>
    /// The eye's height in water, plus <paramref name="bob"/>. Going in, it is the original's first dip, 96 of an eye height
    /// of 164 (parse_effect, PLAYMOVE.C, UW.EXE 0x314fd), above the water's surface; then it goes down with the counter.
    /// Ours: the original lowers it by the counter itself, to 13 of 164 at the deepest; here it reaches 8 cm above the
    /// water at the counter's cap, 140, and stays there. The surface is the floor one stands on, so on a water tile a trap
    /// can move it is the platform's top, not the bottom of the level under it (Tile.GetStandingFloorY()).
    /// </summary>
    private float SwimEyeY(float bob)
    {
        Tile t = LevelLoader.GetTile(transform.position);
        float surface = t != null
            ? t.GetStandingFloorY(transform.position.x, transform.position.z)
            : transform.position.y + cachedCharacterController.center.y - 0.5f * cachedCharacterController.height;
        float first = EyeAboveFeet() * (OriginalEyeHeight - SwimCountEntry) / OriginalEyeHeight;
        float above = Mathf.Lerp(first, LowestEyeAboveWater, Mathf.InverseLerp(SwimCountEntry, SwimCountCap, swimCount));
        return surface + Mathf.Max(LowestEyeAboveWater, above + bob);
    }

    /// <summary>
    /// The swimmer's sway, from parse_effect (PLAYMOVE.C, UW.EXE 0x314fd), while the counter is above 0x50: a wave of
    /// one second on the clock in the original (rorEffect, a triangle of 4 over sixteen steps of 1/16 s, from tsteps),
    /// here of SwimWaveSeconds, its size growing with the speed, amp = speed * 4 / (top / 2) - 3 and at least 1: 3
    /// swimming forward, 1 aside, back or still. Moving, the view rolls amp * wave * 64 (4.2 degrees forward); still, the roll is random, up to 1.4
    /// degrees; either way the eye rises and falls by wave * 2 * amp of the eye's 164 (a quarter of a metre forward),
    /// an eighth of the wave ahead, and the heading and the pitch shake by up to amp * 0.35 degrees. Returns the
    /// pitch, heading and roll in degrees, and the eye's rise in <paramref name="bob"/>, in units. The original draws
    /// its random terms every frame; here it draws them once every SwimTrembleSeconds and glides from one draw to the
    /// next: at one frame, and at three, the tremble looked too quick and unpleasant, and a draw a second would jump
    /// (the user, 27 and 28 November 2026).
    /// </summary>
    private Vector3 SwimSway(out float bob)
    {
        // the original's units: a turn is 0x10000; the swim's top 282 and forward 246 (newFPS)
        const float degrees = 360.0f / 65536.0f;
        if (Time.deltaTime <= 0.0f)
        {
            // paused: the view holds, as the original's, whose effects run only on the play screen
            bob = swimSwayBob;
            return swimSwayTilt;
        }

        swimSwayClock += Time.deltaTime;
        swimSwayRedraw -= Time.deltaTime;
        if (swimSwayRedraw <= 0.0f)
        {
            swimSwayRedraw = Mathf.Max(swimSwayRedraw + SwimTrembleSeconds, 0.0f);
            swimSwayFrom = swimSwayTo;
            swimSwayTo = new Vector3(Random.Range(-0x40, 0x40), Random.Range(-0x40, 0x40), Random.Range(-0x100, 0x100));
        }

        // pitch, heading and the still roll, gliding from the last draw to the next
        Vector3 tremble = Vector3.Lerp(swimSwayFrom, swimSwayTo, Mathf.SmoothStep(0.0f, 1.0f, 1.0f - swimSwayRedraw / SwimTrembleSeconds));

        Vector3 velocity = cachedCharacterController.velocity;
        float share = new Vector2(velocity.x, velocity.z).magnitude / ModeWalkSpeed();
        int speed = Mathf.RoundToInt(share * (282 * 28 / 32));
        int amp = Mathf.Max(speed * 4 / (282 >> 1) - 3, 1);
        float phase = 16.0f * swimSwayClock / SwimWaveSeconds;
        float roll = speed == 0 ? tremble.z : amp * SwimWave(phase) * 64.0f;
        bob = swimSwayBob = EyeAboveFeet() * SwimWave(phase + 2.0f) * 2.0f * amp / OriginalEyeHeight;
        return swimSwayTilt = new Vector3(amp * tremble.x, amp * tremble.y, roll) * degrees;
    }

    /// <summary>The original's rorEffect, -4, -3 ... 4 ... -3 over 16 steps, read between its steps.</summary>
    private static float SwimWave(float phase)
    {
        float u = Mathf.Repeat(phase, 16.0f);
        return u <= 8.0f ? u - 4.0f : 12.0f - u;
    }

    // How often the sway's random terms are drawn again: a second, the user's choice of 28 November 2026.
    // The wave's length: the original's second looked too quick, 5 s too slow; 2.5 s, a little quicker than main's
    // sway (the user, 28 November 2026).
    private const float SwimWaveSeconds = 2.5f;

    private const float SwimTrembleSeconds = 1.0f;

    private float swimSwayClock;
    private float swimSwayRedraw;
    private Vector3 swimSwayFrom;
    private Vector3 swimSwayTo;
    private bool swimSwayShown;
    private float swimSwayBob;
    private Vector3 swimSwayTilt;

    /// <summary>How high the eye is above the feet, out of water.</summary>
    private float EyeAboveFeet()
    {
        CharacterController c = cachedCharacterController;
        return c != null ? cameraOffset - (c.center.y - 0.5f * c.height) : cameraOffset;
    }

    // A lit light wears on each world tick, as in the original (UW.EXE 0x2acbd, duration_check, which calls
    // DegradeLights, PLAYTIME.C): every 21 seconds, not 20 (fix 638).
    private float timeToNextLightSourceDecay = WorldTickSeconds;

    /// <summary>
    /// Countdown to the next round of Search rolls for hidden doors, and for traps. Both start
    /// full, as Track's does, so the first roll of a game waits a whole interval.
    /// </summary>
    private float timeToNextSecretDoorCheck = SecretDoorSearch.checkInterval;
    private float timeToNextTrapCheck = TrapSearch.checkInterval;

    /// <summary>Seconds between two Track rolls.</summary>
    private const float trackCheckInterval = 20.0f;

    /// <summary>How far Track reaches, in tiles: the original's F9, UW.EXE 0x812a7.</summary>
    private const int trackRadius = 8;

    private float timeToNextTrackCheck = trackCheckInterval;

    private static bool PlayerPanelsTakeThePad()
    {
        // The inventory and the magic panel take the pad's d-pad and A for their cursor; the stats panel does not.
        // The keyboard is not taken: the arrows walk with any panel open (mod 1180).
        return PlayerPanelState.IsEffectivelyExploringInventory
            || PlayerPanelState.IsEffectivelyExploringMagic;
    }

    private Vector2 ReadMoveVectorConsideringPanels(out bool usingKeyboardMove)
    {
        if (!PlayerPanelsTakeThePad())
        {
            return ReadMoveVectorSeparated(out usingKeyboardMove);
        }

        if (GameInput.LastActiveDevice == GameInputDevice.Gamepad)
        {
            usingKeyboardMove = false;
            return ReadMoveVectorGamepad();
        }

        return PlayerInput.ReadKeyboardMove(out usingKeyboardMove);
    }

    /// <summary>
    /// True when move input qualifies to walk-dismiss a panel: any keyboard movement,
    /// gamepad stick at half deflection or more in any direction, or sprint.
    /// </summary>
    public bool IsPanelWalkDismissMovement(out bool isSprinting)
    {
        isSprinting = false;

        bool allowMove = controlsActive || (controlsDisabled & ~(EControlMask.Magic | EControlMask.Inventory)) == 0;
        if (!allowMove)
        {
            return false;
        }

        Vector2 moveControl = ReadMoveVectorConsideringPanels(out bool usingKeyboardMove);
        if (moveControl.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        const float sprintForwardThreshold = 0.5f;
        bool sprintModifierHeld = usingKeyboardMove
            ? GameActions.KeysWorld.Sprint.IsPressed()
            : GameActions.PadWorld.Sprint.IsPressed();

        bool wantsSprint = sprintModifierHeld
                          && !overloaded
                          && moveControl.y > sprintForwardThreshold
                          && stamina > 0f
                          && cachedCharacterController.isGrounded
                          && !isInWater
                          && !Music.IsInCombat()
                          && !IsWeaponBlockingSprint();
        if (wantsSprint)
        {
            isSprinting = true;
            return true;
        }

        if (usingKeyboardMove)
        {
            return true;
        }

        const float halfStickThreshold = 0.5f;
        return moveControl.magnitude >= halfStickThreshold;
    }

    private Vector2 ReadMoveVectorSeparated(out bool usingKeyboard)
    {
        Vector2 kb = PlayerInput.ReadKeyboardMove(out usingKeyboard);
        return usingKeyboard ? kb : ReadMoveVectorGamepad();
    }

    private static Vector2 ReadMoveVectorGamepad()
    {
        return GameActions.PadWorld.Move.ReadValue<Vector2>();
    }

    private static bool IsJumpPressedSeparated()
    {
        bool kbJump = GameActions.KeysWorld.Jump.WasPressedThisFrame();
        bool gpJump = !PlayerPanelsTakeThePad() && GameActions.PadWorld.Jump.WasPressedThisFrame();
        return gpJump || kbJump;
    }

    private void ResetMouseLookSmoothing()
    {
        smoothedMousePitchDelta = 0f;
        smoothedMouseYawDelta = 0f;
    }

    private void ApplyMouseLookSmoothing(ref float pitch, ref float yaw)
    {
        if (mouseLookSmoothingTime <= 0f || (pitch == 0f && yaw == 0f))
        {
            ResetMouseLookSmoothing();
            return;
        }

        smoothedMousePitchDelta = Utils.DampedApproach(smoothedMousePitchDelta, pitch, mouseLookSmoothingTime);
        smoothedMouseYawDelta = Utils.DampedApproach(smoothedMouseYawDelta, yaw, mouseLookSmoothingTime);
        pitch = smoothedMousePitchDelta;
        yaw = smoothedMouseYawDelta;
    }

    private static void ReadLookGamepad(out float pitchDelta, out float yawDelta)
    {
        Vector2 stick = GameActions.PadWorld.Look.ReadValue<Vector2>();
        // the player's Pad look speed, CONTROLS > INPUT, scales both
        float speed = PlayerInput.PadLookSpeed;
        pitchDelta = 90.0f * speed * Time.deltaTime * Utils.DeadZone(stick.y);
        yawDelta = Utils.DeadZone(stick.x) * 180.0f * speed * Time.deltaTime;
    }

    private static void ReadLookMouseKeyboard(out float pitchDelta, out float yawDelta)
    {
        pitchDelta = 0f;
        yawDelta = 0f;

        if (GameInput.CurrentMouse == null)
            return;
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        if (Interaction.sInt != null && Interaction.sInt.ShouldSuppressMouseLookWhileLeftHeld())
        {
            return;
        }

        float sens = PlayerInput.MouseLookSpeed * 0.12f;
        Vector2 delta = GameInput.CurrentMouse.delta.ReadValue();
        pitchDelta = delta.y * sens;
        yawDelta = delta.x * sens;
    }

    /// <summary>
    /// Takes hit points off the player. <paramref name="mask"/> says what kinds of damage this is,
    /// in the bits of <see cref="Resistance"/>, and 0 for none of them.
    /// </summary>
    /// <remarks>
    /// A damage the player's resistances stop does nothing at all, and nothing shows: no flash,
    /// no grunt, no rumble, no shake and no wear on the armour. Standing in lava under Flameproof
    /// in the original, the user saw none of it. The same goes for a damage Flameproof's third
    /// leaves at nothing (<see cref="Resistance.CutForPlayer"/>).
    /// </remarks>
    public void Damage(Skills.ESkillTestResult result, int damage, EDamageType damageType, int mask = 0)
    {
        Damage(result, damage, damageType, mask, true, true);
    }

    /// <summary>
    /// A creature's blow in melee (Critter.TryDamageTarget()): <see cref="Damage(Skills.ESkillTestResult, int, EDamageType, int)"/>,
    /// and a critical one that reaches the hit points makes the player flinch: a harder rumble, shake
    /// and grunt, and the attack being charged is set back (WeaponBase.LoseCharge()). Ours: the original shows
    /// nothing for a creature's critical on the player. It answers the creatures' own flinch on the
    /// player's criticals (Critter.TryDamage()), which the original does not have either.
    /// </summary>
    public void DamageFromBlow(Skills.ESkillTestResult result, int damage, EDamageType damageType, int mask)
    {
        Damage(result, damage, damageType, mask, true, true, result == Skills.ESkillTestResult.CriticalSuccess);
    }

    /// <summary>
    /// <see cref="Damage(Skills.ESkillTestResult, int, EDamageType, int)"/>, with the grunt and with
    /// the rumble and the screen shake each left out when false: the poison's pulses use it. With
    /// <paramref name="flinch"/>, the flinch of <see cref="DamageFromBlow"/>.
    /// </summary>
    private void Damage(Skills.ESkillTestResult result, int damage, EDamageType damageType, int mask, bool grunt, bool shake,
        bool flinch = false)
    {
        if (damage > 0)
        {
            int left = Resistance.Filter(damage, mask, Resistance.Player);
            if (left > 0)
            {
                left = Resistance.CutForPlayer(left, mask);
            }

            if (left == 0)
            {
                return;
            }

            damage = left;
        }

        if (!PlayerData.sData.dead && !Cheats.sCheats.invincible)
        {
            // Easy is not applied here: only a creature's blow and a missile's hit are halved, before
            // they arrive (EasyCut()); the poison, traps, falls, lava and spells hurt in full.
            PlayerData.sData.hp -= damage;
            // A blow that takes every hit point left kills, as in the original: the damage routine
            // sets the hit points to 0 when the blow is at least what is left (UW.EXE 0x1c3ea), and
            // the world tick calls the death of the player as soon as they are 0 (0x26565).
            if (PlayerData.sData.hp <= 0)
            {
                Die();
            }
            flinch = flinch && !PlayerData.sData.dead;

            // A blow the armour takes whole costs nothing, and shows and sounds as nothing but the armour
            // (Critter.PlayBlowSound()): no flash, no grunt, no rumble, no flinch. It flashed and grunted
            // with the hit points unchanged.
            bool hurt = damage > 0;
            flinch = flinch && hurt;

            DamageFlash flash = hurt ? mainCamera.GetComponentInChildren<DamageFlash>() : null;
            if (flash != null)
            {
                flash.Flash(damage / 4.0f + (result == Skills.ESkillTestResult.CriticalSuccess ? 0.5f : 0.0f), damageType);
            }

            if (shake && hurt)
            {
                if (flinch)
                {
                    Rumble(0.5f, 0.8f, 0.5f);
                }
                else
                {
                    Rumble(0.1f, 0.2f, 0.3f);
                }

                // A blow makes the player louder for a while (UW.EXE 0x24eca).
                blowNoiseTime = Mathf.Max(blowNoiseTime, 0.25f * damage);
            }

            if (grunt && hurt)
            {
                PlayDamageGrunt(Math.Min(0.75f + damage / 8.0f, 1.0f), flinch);
            }

            if (flinch)
            {
                WeaponBase weapon = GetHeldWeapon();
                if (weapon != null)
                {
                    weapon.LoseCharge();
                }
            }

            // No wear here. The original wears armour only on a creature's critical hit, on the piece
            // covering the part struck (Critter.TryDamageTarget(), Inventory.WearFromCriticalHit()),
            // never on missiles, spells, traps, falls or lava.

            if (shake)
            {
                GetComponentInChildren<ScreenShake>().Shake(flinch ? FlinchShake : 1.0f);
            }
        }
    }

    /// <summary>How much harder the screen shakes when the player flinches (DamageFromBlow()).</summary>
    private const float FlinchShake = 1.6f;

    /// <summary>
    /// A spell that backfires: <paramref name="dice"/>d8 taken straight off the hit points, with
    /// no armour, resistance or easy mode. That is the original's damage effect 9 (UW.EXE
    /// 0x34813), with two changes: the original never takes the hit points below 3 and does
    /// nothing at 3 or less, while here a backfire can kill; and it has no grunt, which is kept
    /// here as for any blow.
    /// </summary>
    public void DamageFromBackfire(int dice)
    {
        if (PlayerData.sData.dead || Cheats.sCheats.invincible)
        {
            return;
        }

        int damage = 0;
        for (int i = 0; i < dice; ++i)
        {
            damage += Random.Range(1, 9);
        }

        PlayerData.sData.hp -= damage;
        if (PlayerData.sData.hp <= 0)
        {
            Die();
        }

        DamageFlash flash = mainCamera.GetComponentInChildren<DamageFlash>();
        if (flash != null)
        {
            flash.Flash(damage / 4.0f, EDamageType.Damage);
        }

        Rumble(0.1f, 0.2f, 0.3f);
        PlayDamageGrunt(Math.Min(0.75f + damage / 8.0f, 1.0f));
        GetComponentInChildren<ScreenShake>().Shake();
    }

    /// <summary>
    /// A worn Cursed item's bite (Magic.BiteOfCursedItems()): <paramref name="dice"/>d8 off the hit points, never below
    /// 3 and nothing at 3 or less, with the red flash, as the original's damage effect 9 (UW.EXE 0x34813 (backfire,
    /// SPELLS.C)), which DamageFromBackfire() takes in full. The grunt and the shake are ours, the user's choice of 20
    /// December 2026: the original shows only the flash, and a bite of about 22 hit points went by unnoticed.
    /// </summary>
    public void CursedBite(int dice)
    {
        if (PlayerData.sData.dead || Cheats.sCheats.invincible || PlayerData.sData.hp <= 3)
        {
            return;
        }

        int damage = 0;
        for (int i = 0; i < dice; ++i)
        {
            damage += Random.Range(1, 9);
        }

        PlayerData.sData.hp = Math.Max(PlayerData.sData.hp - damage, 3);
        DamageFlash flash = mainCamera.GetComponentInChildren<DamageFlash>();
        if (flash != null)
        {
            flash.Flash(damage / 4.0f, EDamageType.Damage);
        }

        PlayDamageGrunt(Math.Min(0.75f + damage / 8.0f, 1.0f));
        GetComponentInChildren<ScreenShake>().Shake();
    }

    /// <summary>The player's death, at once: hit points to 0, then the rebirth at the sapling or the end (also Gate Travel's walled-in moonstone).</summary>
    public void Die()
    {
        PlayerData.sData.hp = 0;
        PlayerData.sData.dead = true;
        Music.Dead();

        bool allowSaplingRebirth = PlayerData.sData.saplingPlanted && LevelLoader.sLevelLoader.loadedLevel != 9;
        StartCoroutine(allowSaplingRebirth ? PlayRebirthCutscene() : PlayDeathCutscene());
    }

    public void RestoreHealth(int health)
    {
        if (!PlayerData.sData.dead && PlayerData.sData.hp < PlayerData.sData.vitality)
        {
            PlayerData.sData.hp = Mathf.Min(PlayerData.sData.hp + health, PlayerData.sData.vitality);

            Rumble(0.1f, 0.2f, 0.3f);
        }
    }

    public static void DisableControls(EControlMask mask, bool disable)
    {
        // Ensure only a single bit is set in the mask
        // Check: mask != 0 and (mask & (mask - 1)) == 0
        // This ensures mask is a power of 2 (exactly one bit set)
        if (mask == 0 || ((int)mask & ((int)mask - 1)) != 0)
        {
            Debug.LogError($"DisableControls called with invalid mask: {mask}. Only a single control mask bit should be set.");
            return;
        }
        
        if (Player != null)
        {
            if (disable)
            {
                Player.controlsDisabled |= mask;
            }
            else
            {
                Player.controlsDisabled &= ~mask;
            }
        }
    }
    
    

    /// <summary>
    /// Forgets the motion and the hazard clocks of the game that was running, for a game just
    /// loaded.
    /// </summary>
    /// <remarks>
    /// None of these is in a save, and before this they carried over from the game left behind:
    /// falling to your death and loading a save put you on the saved spot still falling at the
    /// same speed, and the landing killed you there too. A game loaded starts from rest, as a
    /// fresh one does: no fall, no drift, no jump or flight under way, the time spent on lava
    /// counted from zero, and no noise for the creatures to hear. The drowning counter is in the
    /// save, with the clocks (LoadClocks()).
    /// </remarks>
    public void ResetMotionAfterLoad()
    {
        yVelocity = 0.0f;
        previousYVelocity = 0.0f;
        cachedMoveDirection = Vector3.zero;
        flightVelocity = Vector3.zero;
        airMoveSpeed = 0.0f;
        airSpeedScale = 1.0f;
        airTime = 0.0f;
        airGravity = gravity;
        leapFlight = false;
        ceilingStruck = false;
        airSpeedCap = float.MaxValue;
        fallStartDownSpeed = 0.0f;
        wallStruckInAir = false;
        lastHorizontalVelocityFrame = -1;
        timeToNextLavaDamage = 0.0f;
        poisonClock.Reset();
        NoiseLevel = 0;
        noiseFallTime = 0.0f;
        noiseSpeedFraction = 0.0f;
        blowNoiseTime = 0.0f;
    }

    /// <summary>The view's pitch in degrees, positive downwards, which a save keeps beside the heading.</summary>
    public float LookPitch => cameraLookUp;

    /// <summary>
    /// Gives the view back the pitch of a save. The original saves the heading and not the pitch:
    /// UW.EXE 0x7ddc0 (read_player_data, PLAYDATA.C) restores the facing only, and a restore keeps
    /// the pitch of the game it replaced; here the pitch goes up to 89 degrees, not 22.5, so it is
    /// kept with the save, and a save from before it was kept loads looking straight ahead.
    /// </summary>
    public void RestoreLookPitch(float pitch)
    {
        cameraLookUp = Mathf.Clamp(pitch, -89.0f, 89.0f);
        transform.GetChild(0).localEulerAngles = Vector3.right * cameraLookUp;
        ResetMouseLookSmoothing();
    }

    /// <summary>
    /// Drops the speed of a fall and counts the player as on the ground, so no landing damage is due:
    /// for a fall broken by Fly or Levitate, and ended by a teleport (Gate Travel, a level change).
    /// A fall that starts afterwards is measured from there.
    /// </summary>
    private void ForgetFall()
    {
        yVelocity = 0.0f;
        previousYVelocity = 0.0f;
        airGravity = gravity;
        leapFlight = false;
        wasGrounded = true;
        fallStartDownSpeed = 0.0f;
        lastHorizontalVelocityFrame = -1;
    }

    public void TeleportTo(Vector3 pos, Quaternion rot)
    {
        PlayerObject.Player.gameObject.transform.SetPositionAndRotation(pos, rot);
        ForgetFall();
        // don't smooth eye pos
        cameraYPos = transform.position.y + cameraOffset;
        cameraBobOffset = 0.0f;
        cameraBobBlend = 0.0f;
    }

    public float fade = 0.0f; // clear until StartAfterLoad() fades the view in from black
    public bool fadeIn = true;

    /// <summary>
    /// Whether the HUD keeps off the screen: with no player, before the game has started, and while
    /// the screen is all black. Under the fade it would be covered anyway, but not on the frames of
    /// a new player before its game is loaded, as from the main menu: Unity has no depth yet for
    /// the GUI scripts just made and draws them on top of the fade, and the fade itself runs out
    /// over the empty screen while the game is still loading.
    /// </summary>
    public static bool HudHidden => Player == null || !Player.gameStarted || Player.fade >= 1.0f;

    /// <summary>Set once the game is loaded or started, by StartAfterLoad.</summary>
    private bool gameStarted;

    /// <summary>Whether the player is made and its game not loaded or started yet: a black screen.</summary>
    public static bool GameStarting => Player != null && !Player.gameStarted;

    /// <summary>Whether a game is loaded or started: a character is in play, not the title screen or its creation.</summary>
    public static bool GameInPlay => Player != null && Player.gameStarted;

    /// <summary>The most the fade clears in one frame: a twentieth of a second.</summary>
    private const float MaxFadeStep = 0.05f;

    /// <summary>
    /// Fades the view in from black, with the HUD, and puts the automatic rolls - Search, Traps and
    /// Track - a whole interval away. Called when a saved game is loaded and when a new one has its
    /// first level.
    /// </summary>
    public void StartAfterLoad()
    {
        gameStarted = true;
        fade = 1.0f;
        fadeIn = true;
        lookHeldAfterLoad = true;
        timeToNextSecretDoorCheck = SecretDoorSearch.checkInterval;
        timeToNextTrapCheck = TrapSearch.checkInterval;
        timeToNextTrackCheck = trackCheckInterval;
    }

    private void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.PlayerFade;
#if false
       Tile t =
           LevelLoader.GetTile((int)(transform.position.x / Tile.xzScale), (int)(transform.position.z / Tile.xzScale));
       GUI.Label(new Rect(100, 100, 100, 20), $"{t.floorTexture}");
       GUI.Label(new Rect(100, 120, 100, 20), $"{t.GetFloorTerrain()}");
#endif
#if false
        foreach (Outcast oc in FindObjectsByType<Outcast>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (oc.levelIndex == 3 && oc.objectIndex == 254)
            {
                GUI.Label(Screen.safeArea, $"Zack loot count {oc.loot.Count}");
            }
        }
#endif

        if (PlayerData.sData.dead)
        {
            Utils.DrawFade(1.0f);
        }
        else
        {
            if (fade > 0)
            {
                Utils.DrawFade(fade);
            }
        }
    }

    private bool hasGoodContact;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        hasGoodContact |= hit.normal.y > 0.8f;

        // A wall of the level, not an object: the original's rehead() is for the walls, objects have do_objhit().
        // The most head-on contact of the move is kept (StrikeWall()).
        if (Mathf.Abs(hit.normal.y) < 0.3f && (LayerMasks.EnvironmentOnly & (1 << hit.gameObject.layer)) != 0
            && hit.collider.GetComponentInParent<UUObject>() == null)
        {
            Vector3 normal = new Vector3(hit.normal.x, 0.0f, hit.normal.z).normalized;
            Vector3 moving = lastHorizontalVelocity;
            if (wallHitNormal == Vector3.zero || Vector3.Dot(moving, -normal) > Vector3.Dot(moving, -wallHitNormal))
            {
                wallHitNormal = normal;
            }
        }

        UUObject.PushOnContact(hit, walkSpeedForPush, this);
    }

    /// <summary>The horizontal speed the player's last move asked for: nothing he pushes goes faster.</summary>
    private float walkSpeedForPush;

    // watching some YouTube videos, it seems this is how it works
    // Not in the data: the thresholds are code in UW.EXE, absent from every UW1 and UW2 data file.
    // Self-consistent though - over 50 they read 1,2,3,4,6,8,12,16,24,32,48,64,96,128,192, each
    // twice the one two places back from the fifth on: the requirement doubles every two levels.
    // Unverified: that pattern pins down neither the strict > below nor the 20x on displayed XP.
    private static readonly int[] levelUp =
    {
        50, 100, 150, 200, 300, 400, 600, 800, 1200, 1600, 2400, 3200, 4800, 6400, 9600
    };

    /// <summary>The least experience a level needs, in the remake's units: one display point past its threshold.</summary>
    public static int LeastXpForLevel(int level)
    {
        return level <= 1 ? 0 : (levelUp[Math.Min(level, levelUp.Length + 1) - 2] + 1) * 20;
    }

    private static int GetNewLevel(int newXp)
    {
        int level = 1;
        for (int i = 0; i < levelUp.Length; ++i)
        {
            if (newXp > levelUp[i])
            {
                level = 2 + i;
            }
        }

        return level;
    }

    /// <summary>
    /// Adds experience, halved while the character is more than twice the depth plus two levels up.
    /// </summary>
    /// <remarks>
    /// The original halves every gain then, g / 2 + 1 (UW.EXE 0x3424a, in the accumulator 0x341d8):
    /// on level 1 a character earns in full up to his level 4, on level 4 up to his level 10. A
    /// remake unit is half an original one, so the same halving is (x / 4 + 1) * 2 here, never more
    /// than the gain itself: the original gets a gain of one unit or two through whole.
    /// </remarks>
    public static void AddXP(int xpToAdd)
    {
        if (PlayerData.sData.charLevel < 16)
        {
            if (PlayerData.sData.charLevel > 2 * LevelLoader.sLevelLoader.loadedLevel + 2)
            {
                xpToAdd = Math.Min(xpToAdd, (xpToAdd / 4 + 1) * 2);
            }

            PlayerData.sData.xp += xpToAdd;
            ApplyXpProgress();
        }
    }

    /// <summary>
    /// Adds the experience of exploring, a fraction of a unit a tile on the upper levels: the
    /// fractions add up in PlayerData.explorationXpFraction and are paid as whole units.
    /// </summary>
    /// <remarks>
    /// Without the halving of AddXP(), ours: the original halves exploration too, but a level is
    /// rarely left half explored for a character to come back to once far above it.
    /// </remarks>
    public static void AddExplorationXP(float xpToAdd)
    {
        PlayerData.sData.explorationXpFraction += xpToAdd;
        int whole = (int)PlayerData.sData.explorationXpFraction;
        PlayerData.sData.explorationXpFraction -= whole;
        if (whole > 0 && PlayerData.sData.charLevel < 16)
        {
            PlayerData.sData.xp += whole;
            ApplyXpProgress();
        }
    }

    // Awards skill points for newly crossed 300-display-XP tiers and character levels.
    // Uses a high-water XP tier so sapling XP penalties do not re-award the same tiers.
    /// <summary>
    /// The maximum hit points: level * Strength / 5 + 30, the multiply before the divide, as
    /// the original works it out from scratch whenever the level changes (UW.EXE 0x81305,
    /// reached from the level-up routine 0x8138a, both read whole).
    /// </summary>
    public static int GetMaxHitPoints()
    {
        return PlayerData.sData.charLevel * PlayerData.sData.strength / 5 + 30;
    }

    public static void ApplyXpProgress()
    {
        int displayXp = PlayerData.sData.xp / 20;

        int newTier = displayXp / 300;
        if (newTier > PlayerData.sData.skillPointsXpTier)
        {
            PlayerData.sData.skillPoints += newTier - PlayerData.sData.skillPointsXpTier;
            PlayerData.sData.skillPointsXpTier = newTier;
        }

        int newLevel = GetNewLevel(displayXp);
        if (newLevel > PlayerData.sData.charLevel)
        {
            int levelsGained = newLevel - PlayerData.sData.charLevel;
            PlayerData.sData.charLevel = newLevel;
            Messages.Add($"{StringLoader.GetString(1, 147)}{PlayerData.sData.charLevel}.");
            int previousMax = PlayerData.sData.vitality;
            PlayerData.sData.vitality = GetMaxHitPoints();
            // The original raises the ceiling and leaves the current total alone, but the
            // flask is drawn from hp / vitality, so that would empty part of it at every
            // level, even at full health. Kept as it was: what the ceiling
            // gains, the current total gains.
            PlayerData.sData.hp += Mathf.Max(0, PlayerData.sData.vitality - previousMax);
            PlayerData.sData.skillPoints += levelsGained;
            Music.LevelUp();
        }
    }

    /// <summary>The highest poison level: four bits in the original (P1[0x5f], bits 2-5).</summary>
    private const int MaxPoison = 15;

    /// <summary>
    /// Raises the poison to a level when it is lower, with no resistance: the toadstool does this
    /// in the original (UW.EXE 0x374ee, at 0x377a5).
    /// </summary>
    public static void PoisonAtLeast(int level)
    {
        level = Math.Min(level, MaxPoison);
        if (level > PlayerData.sData.poison)
        {
            PlayerData.sData.poison = level;
        }
    }

    /// <summary>
    /// On Easy a creature's blow and a missile's hit on the player are halved, after the armour and
    /// before the resistances: UW.EXE 0x24e4a (do_damage, COMBAT.C), reached only from a melee blow
    /// (do_attack) and a missile's hit (missile_thwack). Every other harm - the poison, traps, falls,
    /// lava, drowning, a spell's burst - reaches the damage gate directly and is not cut. Rounded up
    /// where the original shifts down, the user's choice of 17 November 2026: there a blow of one
    /// point did nothing on Easy, here a blow that gets past the armour always costs a point, as the
    /// creatures' damage roll already rounds up (Critter's blow).
    /// </summary>
    public static int EasyCut(int damage)
    {
        return PlayerData.sData.easy ? (damage + 1) >> 1 : damage;
    }

    /// <summary>
    /// Poisons the player up to a level, the way a venomous bite and a poison trap do in the
    /// original: the level is set when it is higher and nothing is added, unless the player
    /// resists poison (UW.EXE 0x25adf and 0x73e73). Says whether the player was poisoned.
    /// </summary>
    public static bool TryPoison(int level)
    {
        if (Resistance.PlayerResistsPoisoning())
        {
            return false;
        }

        PoisonAtLeast(level);
        return true;
    }

    /// <summary>
    /// Adds to the poison, unless the player resists it. For the rotten food, which is this
    /// project's; the original's own poisonings set a level instead
    /// (<see cref="TryPoison"/>).
    /// </summary>
    public static void AddPoison(int poison)
    {
        if (!Resistance.PlayerResistsPoisoning())
        {
            PlayerData.sData.poison = Math.Min(PlayerData.sData.poison + poison, MaxPoison);
        }
    }

    /// <summary>
    /// Sleep pays the poison left at once: what the minutes still to come would have done,
    /// p + (p - 1) + ... + 1, typed poison, and then the poison is gone (UW.EXE 0x81f8f, at
    /// 0x82073-0x820c1). The original does it before the rest heals anything, so a sleep can kill.
    /// With the damage spread over the minute, the points the minute under way has already done
    /// are not paid twice, and Poison Resistance pays what its slower pulses would have done (ours).
    /// </summary>
    public void PayPoisonInSleep()
    {
        int poison = PlayerData.sData.poison;
        if (poison > 0)
        {
            bool spread = PlayerInput.PartialResistances;
            int left = PoisonClock.Left(poison, spread, Resistance.PoisonResistanceCuts);
            if (spread)
            {
                left = Math.Max(0, left - poisonClock.PulsesThisMinute);
            }

            if (left > 0)
            {
                Damage(Skills.ESkillTestResult.Success, left, EDamageType.Poison, Resistance.Poison);
            }

            PlayerData.sData.poison = 0;
            poisonClock.Reset();
        }
    }

    public void GoToEtherealVoid()
    {
        StartCoroutine(EnterMoonGate());
    }

    private IEnumerator EnterMoonGate()
    {
        // find and remove slasher of veils
        GameObject[] slashers = GameObject.FindGameObjectsWithTag("Slasher");
        Vector3 slasherPosition = Vector3.zero;
        if (slashers.Length > 0)
        {
            slasherPosition = slashers[0].transform.position;
            slashers[0].gameObject.SetActive(false);
        }

        Vector3 forward = mainCamera.transform.position - slasherPosition;
        forward.y = 0.0f;
        forward.Normalize();
        Quaternion rotation = Quaternion.LookRotation(forward);
        float forwardYaw = Mathf.Atan2(-forward.x, -forward.z) * Mathf.Rad2Deg;

        UUObject moongate = LevelLoader.CreateObjectOfType(EObjectType.Moongate);
        moongate.special = 708; // blue gate
        moongate.PostLoadInitialize();
        moongate.WorldInitialize(slasherPosition);
        moongate.gameObject.SetActive(true);
        moongate.transform.SetPositionAndRotation(slasherPosition, rotation);

        GameObject cameraObject = new GameObject();
        Camera c = cameraObject.AddComponent<Camera>();
        
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        Camera old = mainCamera;
        // the flight into the moongate starts from the player's view: the same field of view, or it would jump
        c.fieldOfView = old.fieldOfView;
        c.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
        old.tag = "Untagged";
        c.tag = "MainCamera";
        float yaw = old.transform.eulerAngles.y;
        float pitch = old.transform.eulerAngles.x;
        Vector3 pos;
        DisableControls(EControlMask.EnterMoongate, true);

        yield return new WaitForSeconds(1.0f);

        float time = 2.0f;
        while (time > 0.0f)
        {
            yield return null;

            time -= Time.deltaTime;

            pos = Vector3.Lerp(old.transform.position, slasherPosition + Vector3.up + 0.1f * moongate.transform.forward, 1.0f - time / 2.0f);

            yaw = Mathf.MoveTowardsAngle(yaw, forwardYaw, 0.5f);
            pitch = Mathf.MoveTowardsAngle(pitch, 0.0f, 0.5f);
            float roll = time * 360.0f / 2.0f;
            c.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, roll));
            
            moongate.transform.rotation *= Quaternion.AngleAxis(360.0f * Time.deltaTime, Vector3.up);
        }
        
        // return to normal player camera
        c.tag = "Untagged";
        old.tag = "MainCamera";
        Player.fade = 1.0f;
        
        // wait a frame before destroying camera
        yield return null;
        
        Destroy(cameraObject);

        LevelLoader.sLevelLoader.ChangeLevel(9, 26, 24);

        Player.fadeIn = true;
        
        DisableControls(EControlMask.EnterMoongate, false);
    }

    public Vector3 GetFootPos()
    {
        return transform.position + cachedCharacterController.height * Vector3.down;
    }

    public CutscenePlayer deathCutscene;
    public CutscenePlayer rebirthCutscene;

    private IEnumerator PlayDeathCutscene()
    {
        RumbleStop();

        // little pause to let the death music kick in
        yield return new WaitForSeconds(0.1f);

        CutscenePlayer cut = Instantiate(deathCutscene);
        while (cut != null)
        {
            yield return null;
        }
        // go back to main menu
        SceneManager.LoadScene("World");
    }

    private IEnumerator PlayRebirthCutscene()
    {
        RumbleStop();

        // little pause to let the death music kick in
        yield return new WaitForSeconds(0.1f);

        CutscenePlayer cut = Instantiate(rebirthCutscene);
        while (cut != null)
        {
            yield return null;
        }

        // An eighth of the experience is lost, as in the original, which takes it at every death
        // (UW.EXE 0x82880, at 0x828c1); without a sapling a death there ends the game, as here.
        PlayerData.sData.xp -= PlayerData.sData.xp >> 3;

        PlayerData.sData.dead = false;
        PlayerData.sData.hp = PlayerData.sData.vitality;
        PlayerData.sData.poison = 0;
        Needs.AtRebirth();
        
        // remove all spells and regenerate mana, after the level change: leaving level 7 gives its mana back first
        Magic.sMagic.StopAllSpells();
        LevelLoader.sLevelLoader.ChangeLevel(PlayerData.sData.saplingPlantedLevel, PlayerData.sData.saplingPlantedPosition + Vector3.up);
        PlayerData.sData.mana = PlayerData.sData.maxMana;
    }

    public CritterEncounterData?[] encounteredCritterData = new CritterEncounterData?[64];
    
    public void RegisterEncounteredCritter(EObjectType type, int level, int objectIndex, int originalHp)
    {
        int typeIndex = (int)type - 64;
        if (encounteredCritterData[typeIndex] == null
            || encounteredCritterData[typeIndex].Value.originalHp < originalHp)
        {
            encounteredCritterData[typeIndex] = new CritterEncounterData
            {
                level = level,
                objectIndex = objectIndex,
                originalHp = originalHp
            };
        }
    }
}
