using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public class WeaponBase : UUObject
{
    protected enum EState
    {
        Reset,
        Hold,
        Prepare,
        Swing,
        PostSwing
    }

    public Vector3[] positions =
    {
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
    };

    public Vector3[] rotations =
    {
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
        new(0.2f, -0.2f, 1.0f),
    };

    public float[] times =
    {
        0.5f,
        0.6f,
        0.2f,
        0.1f,
        0.5f,
    };

    public float attackTime = 0.1f; // 0 on the bows and the crossbow, 0.05 on the longsword
    public float hitPause = 0.15f;

    public AudioClip swingSound;
    public AudioClip prepareSound;
    public ESkill skill = ESkill.Sword;

    public SphereCollider tipCollider;

    protected float prepareTime;
    protected EState state;
    private float swingTime;
    private bool hasAttacked;
    private float attackHit;
    private float resetTime;
    private float postSwingTime;
    private bool wasCancelled;
    private bool ignoreTriggerUntilRelease;
    private float lastSwingEndTime = -999f;

    private int enchantmentIndex;
    
    private readonly Collider[] cachedColliders = new Collider[32];

    private Vector3 position;
    private Vector3 rotation;
    //private bool previousLeftHanded;
    private Vector3 originalScale;

    /// <summary>
    /// The three strokes of a melee blow, the original's bash, slash and thrust: each takes its own of the weapon's
    /// three damages (UW.EXE 0x25406, DoPlayerWeapon, COMBAT.C) and lands at its own height, the bash high and the
    /// thrust low (towhere in resolve_attack, COMBAT.C, UW.EXE 0x24876).
    /// </summary>
    private enum EStroke
    {
        Slash,
        Bash,
        Thrust
    }

    // The weapon's own stroke, the one a plain attack and the pad make, and the one its prefab's poses draw: each
    // weapon's most powerful (Kweepa's table; the shortsword's thrust and slash are both 6). Indexed by type & 15,
    // the fist last: bare hands do the same damage with every stroke (UW.EXE 0x25406), so the fist's own is the
    // slash, and a plain punch lands where it is aimed.
    private static readonly EStroke[] ownStrokes =
    {
        EStroke.Slash, EStroke.Slash, EStroke.Slash, // axes
        EStroke.Thrust, EStroke.Thrust, EStroke.Slash, EStroke.Slash, // swords
        EStroke.Bash, EStroke.Bash, EStroke.Bash, // maces
        EStroke.Slash, EStroke.Slash, EStroke.Slash, EStroke.Slash, EStroke.Bash, // jewelled etc
        EStroke.Slash // fist
    };

    private EStroke OwnStroke => ownStrokes[(int)type & 15];

    // The stroke of the blow under way, chosen as its charge starts (ChooseStroke()); between blows, the own stroke.
    private EStroke? blowStroke;

    private EStroke Stroke => blowStroke ?? OwnStroke;

    /// <summary>Whether this weapon strikes with strokes: the melee ones and the fist, not the launchers.</summary>
    private bool HasStrokes => (int)type <= (int)EObjectType.Fist;

    /// <summary>How many parts above the one aimed at a stroke lands: the bash one higher, the thrust one lower.</summary>
    private static int StrokeSteps(EStroke stroke) => stroke switch
    {
        EStroke.Bash => 1,
        EStroke.Thrust => -1,
        _ => 0,
    };

    // The poses of a stroke not the weapon's own, prepare then swing, and the user's corrections of 17 December 2026 on
    // how each should look. Every weapon lies along its +z, the pommel behind the origin, the blade ahead of it.
    //
    // The slash: the swords' and axes' sweep from right to left.
    private static readonly Vector3[] slashPositions = { new(0.6f, -0.2f, 0.5f), new(-0.6f, -0.2f, 0.4f) };
    private static readonly Vector3[] slashRotations = { new(-10.0f, 70.0f, 0.0f), new(-10.0f, -80.0f, 0.0f) };

    // The thrust of every weapon, its own included: drawn back below the view, the point up, until only the end of
    // the blade shows at the bottom (DrawnPoint()); then out at 20 degrees up as the dagger strikes (its prefab's swing
    // pose: the origin at (0.1, -0.2, 0.7), its model 0.376 m behind), turned in toward the middle of the view.
    private static readonly Vector3 ThrustDrawnRotation = new(-30.0f, 0.0f, 0.0f);
    private const float ThrustSwingPitch = -20.0f;
    // the pommel at the end: where the dagger's goes, but half as far in from where it was drawn back (the user, 18
    // December 2026), the weapon then turned so that its point ends on the middle of the view, from the right hand
    private static readonly Vector3 ThrustSwingPommel = new(0.15f, -0.33f, 0.35f);
    // where the point is when drawn back: aside as the dagger is held, this far ahead
    private const float ThrustDrawnTipAside = 0.2f;
    private const float ThrustDrawnTipAhead = 0.45f;
    // the weapon's picture is drawn for a view 60 degrees high whatever the Field of view row (PlayerObject.WeaponView)
    private static readonly float ViewHalfHeight = Mathf.Tan(30.0f * Mathf.Deg2Rad);

    // How much of the dagger and of the shortsword shows at the bottom of the view while a thrust is drawn back,
    // from the point: a twentieth and a tenth (the user, 18 December 2026). A longer weapon is drawn back with its point
    // where the shortsword's is, then a tenth of its own length further along (the user, the same day).
    private const float DaggerPointShowing = 0.05f;
    private const float ShortswordPointShowing = 0.1f;
    private const float LongerPointAhead = 0.1f;
    private static readonly Vector3 LongerThrustLower = new(0.0f, -0.1f, 0.0f);
    // the shortsword's length, pommel to point (004_lp.fbx)
    private const float ShortswordLength = 0.604f;

    /// <summary>
    /// Where the point is with the thrust drawn back, for a weapon pointing <paramref name="along"/>: aside and ahead
    /// as the dagger is held, and high enough that <paramref name="showing"/> metres of it are above the bottom of the
    /// view.
    /// </summary>
    private static Vector3 DrawnPoint(Vector3 along, float showing)
    {
        float edgeZ = ThrustDrawnTipAhead - showing * along.z;
        return new Vector3(ThrustDrawnTipAside, -ViewHalfHeight * edgeZ + showing * along.y, ThrustDrawnTipAhead);
    }

    // The bash: raised overhead until only the hilt shows at the top of the view, the pommel here and the blade up
    // and a little forward, out of sight; then down onto the target as the maces strike.
    private static readonly Vector3 BashPommel = new(0.3f, 0.12f, 0.45f);
    private static readonly Vector3 BashRaised = new(-80.0f, 0.0f, 0.0f);
    private static readonly Vector3 BashSwingPosition = new(0.1f, -0.5f, 0.7f);
    private static readonly Vector3 BashSwingRotation = new(20.0f, 0.0f, 0.0f);

    // A blade turned a quarter round its own length, so that it strikes with the edge: anticlockwise as the player
    // sees it (a positive roll) for the bash of a sword or an axe; clockwise for the slash of the dagger and the
    // shortsword, whose models lie turned in the hand for their thrust, and their bash not turned at all (the user's
    // corrections of 17 and 18 December 2026).
    private const float EdgeTurn = 90.0f;

    // Bare hands draw no stroke of their own, the arm being made for the one punch: Attack modifier 1 punches with the
    // other hand, Attack modifier 2 throws a one-two, the hand in use then the other. Only a look: the blow is one, its
    // damage the same (the user's idea, 17 December 2026).
    private bool OneTwoPunch => type == EObjectType.Fist && Stroke == EStroke.Bash;

    // How long the one-two's first punch stays out before the second: the plain punch's after-swing, cut short.
    private const float OneTwoPause = 0.1f;

    /// <summary>The after-swing: for a one-two, the pause, the second punch and then the plain after-swing.</summary>
    private float PostSwingSeconds => OneTwoPunch ? OneTwoPause + times[3] + times[4] : times[4];

    /// <summary>Whether the fist is the other hand now: the whole blow of the lower stroke, the second punch of a one-two.</summary>
    private bool PunchesWithTheOtherHand()
    {
        if (type != EObjectType.Fist || state is not (EState.Prepare or EState.Swing or EState.PostSwing))
        {
            return false;
        }
        return Stroke == EStroke.Thrust || (OneTwoPunch && state == EState.PostSwing && postSwingTime >= OneTwoPause);
    }

    /// <summary>
    /// Half a turn round its blade for the dagger in a left hand, in every pose: the mirroring shows the other side of
    /// it, in the hand at rest as in the thrust and the bash (the user, 18 December 2026; the shortsword needs none).
    /// </summary>
    private float LeftHandedDaggerTurn() => type == EObjectType.Dagger && PlayerData.sData.leftHanded ? 180.0f : 0.0f;

    private bool modelMeasured;
    private float pommelZ;
    private float pointZ;

    /// <summary>The weapon's pommel in its own frame: the back end of its model along +z (0 without a model).</summary>
    private float PommelZ()
    {
        MeasureModel();
        return pommelZ;
    }

    /// <summary>The weapon's point in its own frame: the front end of its model along +z.</summary>
    private float PointZ()
    {
        MeasureModel();
        return pointZ;
    }

    private void MeasureModel()
    {
        if (modelMeasured)
        {
            return;
        }
        modelMeasured = true;
        MeshFilter model = GetComponentInChildren<MeshFilter>(true);
        if (model == null || model.sharedMesh == null)
        {
            return;
        }
        Bounds b = model.sharedMesh.bounds;
        pommelZ = float.PositiveInfinity;
        pointZ = float.NegativeInfinity;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 c = b.center + Vector3.Scale(b.extents,
                new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
            float z = transform.InverseTransformPoint(model.transform.TransformPoint(c)).z;
            pommelZ = Mathf.Min(pommelZ, z);
            pointZ = Mathf.Max(pointZ, z);
        }
    }

    /// <summary>
    /// The pose of state <paramref name="i"/> for the blow under way: the weapon's own, but the prepare, swing and
    /// after-swing of a thrust or a bash are those strokes' for every weapon (the user, 18 December 2026: the maces bash
    /// as the longsword does, and the dagger shows its point drawn back), and a slash not the weapon's own is the swords'.
    /// Bare hands keep their punch for every stroke: the arm is drawn for it alone.
    /// </summary>
    private void GetPose(int i, out Vector3 pose, out Vector3 turn)
    {
        pose = positions[i];
        turn = rotations[i];
        if (!HasStrokes || type == EObjectType.Fist || (Stroke == EStroke.Slash && OwnStroke == EStroke.Slash)
            || i < (int)EState.Prepare)
        {
            return;
        }

        int k = i == (int)EState.Prepare ? 0 : 1;
        float roll = rotations[0].z;
        bool modelledToThrust = OwnStroke == EStroke.Thrust;
        switch (Stroke)
        {
        case EStroke.Slash:
            pose = slashPositions[k];
            turn = slashRotations[k] + new Vector3(0.0f, 0.0f, roll - (modelledToThrust ? EdgeTurn : 0.0f));
            if (LeftHandedDaggerTurn() != 0.0f)
            {
                // the left hand's slash wants the dagger's other side again: the half turn undone, the way that turns it
                // a quarter from its rest (80 to 170 degrees) rather than three quarters (the user, 18 December 2026)
                turn.z += 180.0f;
            }
            break;
        case EStroke.Thrust:
            // a longer weapon than the dagger and the shortsword: turned a quarter anticlockwise round its length and
            // carried 10 cm lower all the way (the user, 18 December 2026)
            bool longer = type is not (EObjectType.Dagger or EObjectType.Shortsword);
            float thrustRoll = roll + (longer ? EdgeTurn : 0.0f);
            Vector3 lower = longer ? LongerThrustLower : Vector3.zero;
            if (k == 0)
            {
                // the point placed so that the end of the weapon shows above the bottom of the view
                turn = ThrustDrawnRotation + new Vector3(0.0f, 0.0f, thrustRoll);
                Vector3 along = Quaternion.Euler(turn) * Vector3.forward;
                float length = PointZ() - PommelZ();
                Vector3 point = type switch
                {
                    EObjectType.Dagger => DrawnPoint(along, DaggerPointShowing * length),
                    EObjectType.Shortsword => DrawnPoint(along, ShortswordPointShowing * length),
                    _ => DrawnPoint(along, ShortswordPointShowing * ShortswordLength) + LongerPointAhead * length * along,
                };
                pose = point - Quaternion.Euler(turn) * new Vector3(0.0f, 0.0f, PointZ()) + lower;
            }
            else
            {
                // turned in so that the point, a length ahead of the pommel, is on the middle of the view
                float length = Mathf.Max(PointZ() - PommelZ(), 0.01f);
                float across = ThrustSwingPommel.x / (length * Mathf.Cos(ThrustSwingPitch * Mathf.Deg2Rad));
                float yaw = -Mathf.Asin(Mathf.Min(across, 1.0f)) * Mathf.Rad2Deg;
                turn = new Vector3(ThrustSwingPitch, yaw, thrustRoll);
                pose = ThrustSwingPommel - Quaternion.Euler(turn) * new Vector3(0.0f, 0.0f, PommelZ()) + lower;
            }
            break;
        case EStroke.Bash:
            float edge = roll + (modelledToThrust ? 0.0f : EdgeTurn);
            if (k == 0)
            {
                turn = BashRaised + new Vector3(0.0f, 0.0f, edge);
                pose = BashPommel - Quaternion.Euler(turn) * new Vector3(0.0f, 0.0f, PommelZ());
            }
            else
            {
                turn = BashSwingRotation + new Vector3(0.0f, 0.0f, edge);
                pose = BashSwingPosition;
            }
            break;
        }
    }

    /// <summary>One of the two stroke modifiers, as ChooseStroke() reads it.</summary>
    private sealed class StrokeModifier
    {
        public float downAt = float.NegativeInfinity;
        // whether the player has walked since it went down: it was then the Sprint's or the Walk quietly's
        public bool movedWith;
    }

    private static readonly StrokeModifier lowerModifier = new StrokeModifier();
    private static readonly StrokeModifier higherModifier = new StrokeModifier();
    private static float battleSince = float.PositiveInfinity;
    private static bool wasInBattle;

    /// <summary>Keeps what <see cref="ChooseStroke"/> reads: run every frame by the weapon in hand.</summary>
    private static void TrackStrokeModifiers()
    {
        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        bool moving = PlayerObject.Player != null && PlayerObject.Player.IsMoving;
        Track(keys.AttackModifier1, lowerModifier, moving);
        Track(keys.AttackModifier2, higherModifier, moving);

        bool inBattle = PlayerObject.Player != null && PlayerObject.Player.InBattle;
        if (inBattle && !wasInBattle)
        {
            battleSince = Time.time;
        }
        wasInBattle = inBattle;
    }

    private static void Track(UnityEngine.InputSystem.InputAction key, StrokeModifier modifier, bool moving)
    {
        if (key.WasPressedThisFrame())
        {
            modifier.downAt = Time.time;
            modifier.movedWith = false;
        }
        if (moving && key.IsPressed())
        {
            modifier.movedWith = true;
        }
    }

    /// <summary>
    /// Whether a stroke modifier held now chooses the stroke: unless the player has walked with it held, which makes
    /// it the move's - on its default key, the Sprint of a player running into the fight or the Walk quietly of one
    /// creeping up - and the blow the weapon's own; but one pressed after the fight began counts even on the move.
    /// </summary>
    private static bool StrokeModifierCounts(UnityEngine.InputSystem.InputAction key, StrokeModifier modifier)
    {
        if (!key.IsPressed())
        {
            return false;
        }

        return !modifier.movedWith || (wasInBattle && modifier.downAt >= battleSince);
    }

    /// <summary>
    /// The stroke of a blow whose charge is starting. The original takes it from the third of the view clicked, or
    /// from its keys P, ; and . (UW.EXE 0x26fa9, player_3dattack, INTERACT.C; the keys in game/PLAYER.C). Here the
    /// mouse turns the view, so the choice has keys of its own: Bash, Slash and Thrust (the original's on the Classic
    /// keys), and on the right click Attack modifier 1 for the lower of the other two strokes and Attack modifier 2
    /// for the higher, thrust being below slash and slash below bash. A plain right click, and the pad, make
    /// the weapon's own stroke: a choice on the pad would cost the fight its flow. The user's choices of 17 December
    /// 2026; the maintainer asked on itch for a choice that keeps the fight fluid (31 March 2026).
    /// </summary>
    private EStroke ChooseStroke()
    {
        if (!HasStrokes || GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return OwnStroke;
        }

        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        if (keys.Bash.IsPressed())
        {
            return EStroke.Bash;
        }
        if (keys.Slash.IsPressed())
        {
            return EStroke.Slash;
        }
        if (keys.Thrust.IsPressed())
        {
            return EStroke.Thrust;
        }

        EStroke own = OwnStroke;
        if (StrokeModifierCounts(keys.AttackModifier1, lowerModifier))
        {
            return own == EStroke.Thrust ? EStroke.Slash : EStroke.Thrust;
        }
        if (StrokeModifierCounts(keys.AttackModifier2, higherModifier))
        {
            return own == EStroke.Bash ? EStroke.Slash : EStroke.Bash;
        }
        return own;
    }

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);
        
        // Initialize originalScale from current transform scale (or Vector3.one if zero)
        originalScale = transform.localScale;
        if (originalScale.sqrMagnitude < 0.0001f)
        {
            originalScale = Vector3.one;
        }

        UpdateEnchantmentState();
    }

    /// <summary>
    /// Whether the player is holding his weapon up rather than carrying it at rest.
    /// </summary>
    /// <remarks>
    /// The attack button raises it and it falls back to Reset by itself after three seconds
    /// without a swing, so this is a state the player enters on purpose and leaves by losing
    /// interest - which is what the original's fight stance was, and what its own track is for.
    /// Written every frame by whichever weapon is the equipped one, and only by that one: the
    /// others all have hold false, and the fist stands in when the hand is empty.
    /// </remarks>
    public static bool IsRaised { get; private set; }

    /// <summary>
    /// A new game starts with the weapon down. The static outlives the scene, and a death in a fight
    /// leaves it up: the death cutscene stops the clock that lowers the weapon.
    /// </summary>
    public static void ForgetRaised() => IsRaised = false;

    // Whether this weapon went up because the player asked. Being in Hold is not enough, and
    // that is the whole point: Equip() sets resetTime to zero on purpose to show off the weapon
    // just put in hand, and loading a game equips whatever was held, so a weapon comes up on
    // every load. Worth seeing - it is a deliberate touch - but not worth the warning music.
    private bool raisedOnPurpose;

    /// <summary>
    /// How loud charging this weapon makes the player, held for as long as the charge lasts. The original
    /// makes it 10 for a melee weapon or the fist (UW.EXE 0x25706); here it is silent, so a blow from
    /// behind can still come as a surprise and only the swing gives it away: the user's choice, 11
    /// October 2026.
    /// </summary>
    protected virtual int ChargeNoise => 0;

    /// <summary>How loud the swing makes the player: 15 for a melee weapon or the fist (UW.EXE 0x257fd).</summary>
    protected virtual int SwingNoise => 15;

    protected virtual void ChangeState(EState newState)
    {
        state = newState;
        switch (state)
        {
        case EState.Reset:
            blowStroke = null;
            break;
        case EState.Prepare:
            prepareTime = 0.0f;
            break;
        case EState.Hold:
            blowStroke = null;
            WeaponChargeGem.sChargeGem.power = 0.0f;
            resetTime = 0.0f;
            hasAttacked = false;
            break;
        case EState.Swing:
            swingTime = 0.0f;
            Utils.PlayClip2d(swingSound);
            TutorialManager.NotifyAttack();
            if (SwingNoise > 0)
            {
                // The swing is as loud as the player can be (UW.EXE 0x257fd).
                PlayerObject.Player.MakeNoise(SwingNoise);
            }
            break;
        case EState.PostSwing:
            postSwingTime = 0.0f;
            break;
        }
    }

    /// <summary>
    /// The thing the player's swing lands on: the best placed of what is in front of him that his
    /// line of sight meets in height, and in <paramref name="aimedPart"/> the body part it meets and
    /// in <paramref name="aimedPoint"/> where (<see cref="Utils.AimAtBody"/>). A blow aimed over a
    /// rat or under a bat meets nothing. On a gamepad the bodies count a little taller. The swing passes
    /// over the player's allies when anything else is there to strike, as the original's does
    /// (UW.EXE 0x24493, set_hitobj, COMBAT.C: the blow's search skips an ally of the player's unless it
    /// is all there is).
    /// </summary>
    private UUObject FindObjectToDamage(float maxDistance, out EBodyPart aimedPart, out Vector3 aimedPoint)
    {
        UUObject best = null;
        float bestCost = 0.0f;
        float bestShare = 0.5f;
        aimedPoint = Vector3.zero;
        UUObject bestAlly = null;
        float bestAllyCost = 0.0f;
        float bestAllyShare = 0.5f;
        Vector3 bestAllyPoint = Vector3.zero;
        float margin = GameInput.LastActiveDevice == GameInputDevice.Gamepad ? Utils.AimMargin : 0.0f;

        // doors are marked Environment so things collide with them. need to gather them anyway
        int mask = (1 << LayerMask.NameToLayer("Characters")) | (1 << LayerMask.NameToLayer("Objects")) | LayerMasks.EnvironmentAndCeiling;

        Vector3 cameraPos = PlayerObject.Player.mainCamera.transform.position;
        List<UUObject> alreadyChecked = new List<UUObject>();
        int count = Physics.OverlapSphereNonAlloc(
                     cameraPos + 0.5f * maxDistance * PlayerObject.Player.mainCamera.transform.forward, 0.5f * maxDistance, cachedColliders, mask);
        for (int i = 0; i < count; i++)
        {
            Collider col = cachedColliders[i];
            UUObject obj = col.transform.root.gameObject.GetComponent<UUObject>();
            if (obj != null && obj.IsDamageable() && !alreadyChecked.Contains(obj))
            {
                alreadyChecked.Add(obj);

                Vector3 objPos;
                float radius;
                float bottom;
                float top;
                CharacterController cc = obj.GetComponentInChildren<CharacterController>();
                if (cc != null)
                {
                    objPos = obj.gameObject.transform.TransformPoint(cc.center);
                    float halfHeight = 0.5f * Mathf.Max(cc.height, 2.0f * cc.radius);
                    radius = cc.radius;
                    bottom = objPos.y - halfHeight;
                    top = objPos.y + halfHeight;
                }
                else
                {
                    Bounds bounds = obj.cachedRenderer != null ? obj.cachedRenderer.bounds : col.bounds;
                    objPos = obj.cachedRenderer != null ? bounds.center : obj.transform.position;
                    radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
                    bottom = bounds.min.y;
                    top = bounds.max.y;
                }

                if (!Utils.AimAtBody(cameraPos, PlayerObject.Player.mainCamera.transform.forward, objPos, radius,
                                     bottom, top, margin, out float share, out Vector3 point))
                {
                    continue;
                }
                Vector3 direction = objPos - cameraPos;
                float distance = direction.magnitude;

                Rigidbody rb = obj.GetComponentInChildren<Rigidbody>();
                if (rb == null || rb.linearVelocity.magnitude < 1.0f)
                {
                    direction /= distance;
                    // include objects so that you can't hit hidden doors through decals
                    int envLayerMask = LayerMasks.EnvironmentAndCeiling | 1 << LayerMask.NameToLayer("Objects");
                    bool hit = Physics.Raycast(cameraPos, direction, out RaycastHit castHit, distance, envLayerMask);
                    if (!hit || castHit.transform.root.gameObject == obj.gameObject)
                    {
                        float dot = Vector3.Dot(direction, PlayerObject.Player.mainCamera.transform.forward);
                        float cost = Mathf.Pow(dot, 1.0f) * (20.0f - distance);
                        if (obj is Critter { playerAlly: true })
                        {
                            if (cost > bestAllyCost)
                            {
                                bestAlly = obj;
                                bestAllyCost = cost;
                                bestAllyShare = share;
                                bestAllyPoint = point;
                            }
                        }
                        else if (cost > bestCost)
                        {
                            best = obj;
                            bestCost = cost;
                            bestShare = share;
                            aimedPoint = point;
                        }
                    }
                }
            }
        }
        if (best == null && bestAlly != null)
        {
            best = bestAlly;
            bestShare = bestAllyShare;
            aimedPoint = bestAllyPoint;
        }
        float legsBelow = Utils.AimLegsBelow;
        float headAbove = Utils.AimHeadAbove;
        if (best is Critter aimedCritter)
        {
            aimedCritter.GetAimLines(out legsBelow, out headAbove);
        }
        float roll = Random.value;
        aimedPart = best != null ? Utils.AimedBodyPart(bestShare, roll, legsBelow, headAbove) : EBodyPart.Torso;
        if (best is Critter)
        {
            // a bash lands a part higher than the aim, a thrust a part lower, within the body
            aimedPart = Utils.ShiftedBodyPart(aimedPart, StrokeSteps(Stroke), roll, legsBelow, headAbove);
        }
        return best;
    }

    public override void Update()
    {
        base.Update();
        
        // Detect handedness change and reset position/rotation
        // this breaks the positioning of objects in barrels, so don't do it
        #if false
        bool currentLeftHanded = PlayerData.sData.leftHanded;
        if (previousLeftHanded != currentLeftHanded)
        {
            // Reset to base position/rotation for new handedness
            position = positions[0];
            rotation = rotations[0];
            if (currentLeftHanded)
            {
                position.x = -position.x;
                rotation.y = -rotation.y;
            }
            // Flip scale: weapons flip for left-handed, fist (left-handed model) flips for right-handed
            Vector3 currentScale = originalScale.sqrMagnitude > 0.0001f ? originalScale : Vector3.one;
            bool shouldFlip = (type == EObjectType.Fist) ? !currentLeftHanded : currentLeftHanded;
            if (shouldFlip)
            {
                currentScale.x = -Mathf.Abs(currentScale.x);
            }
            else
            {
                currentScale.x = Mathf.Abs(currentScale.x);
            }
            transform.localScale = currentScale;
            previousLeftHanded = currentLeftHanded;
        }
        #endif

        EInvSlot slot = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
        bool hold = Inventory.sInv.invSlotContents[(int)slot] == this || (type == EObjectType.Fist && Inventory.sInv.invSlotContents[(int)slot] == null);

        // Keep gamepad vs mouse/keyboard controls separate at the callsite level.
        // PlayerObject refreshes this too, but weapons can update independently.
        GameInput.RefreshLastActiveDevice();

        bool usingKeyboardMouse = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard;
        bool panelBlocksWeapon = usingKeyboardMouse
            && (PlayerPanelState.IsEffectivelyExploringInventory || PlayerPanelState.IsEffectivelyExploringMagic
                || (PlayerPanelState.ArePanelsAvailable
                    && StatsPanel.sStatsPanel != null
                    && StatsPanel.sStatsPanel.ShouldDismissWithEscape()));
        bool cancelHeld = usingKeyboardMouse ? IsCancelHeldMouseKeyboard() : IsCancelHeldGamepad();
        bool cancelPressed = usingKeyboardMouse ? IsCancelPressedMouseKeyboard() : IsCancelPressedGamepad();
        bool attackPressed = usingKeyboardMouse ? IsAttackPressedMouseKeyboard() : IsAttackPressedGamepad();
        bool attackHeld = usingKeyboardMouse ? IsAttackHeldMouseKeyboard() : IsAttackHeldGamepad();

        // A screen that takes the controls - the map, a conversation, a dialog - has the button and
        // the trigger to itself: on the map the right click erases a note, and it raised the weapon
        // behind the map as well, which the music takes for trouble. A press made there is ignored
        // until it is let go, so a right click that closes a screen does not raise the weapon either.
        // A charge already under way when the screen opens is still held. The two panels are left
        // to panelBlocksWeapon above.
        bool screenTakesControls =
            (PlayerObject.Player.controlsDisabled & ~(EControlMask.Inventory | EControlMask.Magic)) != 0;
        if (screenTakesControls)
        {
            cancelPressed = false;
            cancelHeld = false;
            if (attackHeld && state != EState.Prepare)
            {
                ignoreTriggerUntilRelease = true;
            }
        }
        // With a spell waiting for its target, the right click puts the spell away (Magic) and does
        // not raise the weapon as well.
        // On the pad the trigger casts it (mod 800), and does not raise the weapon either.
        if (Magic.sMagic != null
            && (usingKeyboardMouse ? Magic.sMagic.HasMousePrimedSpellAwaitingAim : Magic.sMagic.HasPadPrimedSpellAwaitingAim)
            && attackHeld
            && state != EState.Prepare)
        {
            ignoreTriggerUntilRelease = true;
        }
        if (!attackHeld)
        {
            ignoreTriggerUntilRelease = false;
        }
        if (ignoreTriggerUntilRelease)
        {
            attackPressed = false;
            attackHeld = false;
        }

        if (wasCancelled)
        {
            if (!cancelHeld && attackPressed && !panelBlocksWeapon)
            {
                wasCancelled = false;
            }
        }
        bool pressingTrigger = !wasCancelled && attackHeld && !panelBlocksWeapon;

        if (pressingTrigger)
        {
            raisedOnPurpose = true;
        }
        else if (state == EState.Reset)
        {
            raisedOnPurpose = false;
        }

        if (hold)
        {
            IsRaised = raisedOnPurpose && state != EState.Reset;
            TrackStrokeModifiers();
        }

        switch (state)
        {
        case EState.Reset:
            SetPosition(hold);
            if (!cancelHeld)
            {
                if (hold && (resetTime < 3.0f || pressingTrigger) && !PlayerObject.Player.isInWater)
                {
                    ChangeState(EState.Hold);
                    // The press that lifts a lowered weapon is this frame. Hold does not run
                    // until the next one, when the button is no longer newly down, so a
                    // launcher with nothing to launch would refuse without saying so.
                    if (pressingTrigger)
                    {
                        TryStartAttack(attackPressed);
                    }
                }
            }
            break;
        case EState.Hold:
            SetPosition(hold);
            if (!hold || PlayerObject.Player.isInWater)
            {
                ChangeState(EState.Reset);
            }
            else if (pressingTrigger)
            {
                TryStartAttack(attackPressed);
            }
            else
            {
                resetTime += Time.deltaTime;
                if (resetTime >= 3.0f)
                {
                    ChangeState(EState.Reset);
                }
            }
            break;
        case EState.Prepare:
            SetPosition(hold);
            // A charge held through the player's death is dropped, not swung when the button is let go
            // under the death cutscene.
            if (!hold || PlayerObject.Player.isInWater || PlayerData.sData.dead)
            {
                ChangeState(EState.Reset);
            }
            else if (attackHeld && !panelBlocksWeapon)
            {
                if (ChargeNoise > 0)
                {
                    // Charging makes noise for as long as it lasts (UW.EXE 0x25706).
                    PlayerObject.Player.MakeNoise(ChargeNoise);
                }

                bool wasWoundUp = prepareTime > WindUpSeconds;
                // a modifier pressed just after the button, while the weapon is still being raised, still chooses
                if (!wasWoundUp && blowStroke == OwnStroke && usingKeyboardMouse
                    && (GameActions.KeysWorld.AttackModifier1.WasPressedThisFrame()
                        || GameActions.KeysWorld.AttackModifier2.WasPressedThisFrame()))
                {
                    blowStroke = ChooseStroke();
                }
                prepareTime += Time.deltaTime;
                if (!wasWoundUp && prepareTime > WindUpSeconds)
                {
                    Utils.PlayClip2d(prepareSound);
                }

                // The gem shows the charge itself, so it stays dark through the wind-up - where a
                // release throws the swing away here and in the original alike - and then climbs
                // in the same steps the charge does.
                WeaponChargeGem.sChargeGem.power = GetChargePercent() / 100.0f;

                if (cancelPressed)
                {
                    wasCancelled = true;
                    ChangeState(EState.Reset);
                }
            }
            else
            {
                if (prepareTime > WindUpSeconds)
                {
                    ChangeState(EState.Swing);
                }
                else
                {
                    ChangeState(EState.Reset);
                }
            }
            break;
        case EState.Swing:
            if (hasAttacked && attackHit > 0.0f)
            {
                attackHit -= Time.deltaTime;
            }
            else
            {
                swingTime += Time.deltaTime;
            }
            if (!hasAttacked && swingTime > attackTime)
            {
                attackHit = Attack() ? hitPause : 0.0f;
                hasAttacked = true;
            }
            // this needs to go before updating swingTime so that the swing follows the correct curve
            SetPosition(hold);
            if (swingTime > times[3])
            {
                ChangeState(EState.PostSwing);
            }
            break;
        case EState.PostSwing:
            SetPosition(hold);
            postSwingTime += Time.deltaTime;
            if (postSwingTime > PostSwingSeconds)
            {
                lastSwingEndTime = Time.time;
                ChangeState(EState.Hold);
            }
            break;
        }

        ApplyLoweredWeaponVisuals();
    }

    private static bool IsCancelPressedMouseKeyboard()
    {
        return GameActions.KeysWorld.CancelCharge.WasPressedThisFrame();
    }

    private static bool IsCancelHeldMouseKeyboard()
    {
        return GameActions.KeysWorld.CancelCharge.IsPressed();
    }

    /// <summary>The right button, or a key of a stroke (<see cref="ChooseStroke"/>), pressed this frame.</summary>
    private static bool IsAttackPressedMouseKeyboard()
    {
        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        return (GameInput.CurrentMouse?.rightButton.wasPressedThisFrame ?? false)
               || keys.Bash.WasPressedThisFrame() || keys.Slash.WasPressedThisFrame() || keys.Thrust.WasPressedThisFrame();
    }

    /// <summary>The right button, or a key of a stroke, held: either charges the blow, as the original's keys did.</summary>
    private static bool IsAttackHeldMouseKeyboard()
    {
        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        return (GameInput.CurrentMouse?.rightButton.isPressed ?? false)
               || keys.Bash.IsPressed() || keys.Slash.IsPressed() || keys.Thrust.IsPressed();
    }

    /// <summary>The trigger of the weapon hand: <see cref="GameActions.Refresh"/> follows the hand.</summary>
    private static bool IsAttackPressedGamepad()
    {
        return PlayerData.sData != null && GameActions.PadWorld.Attack.WasPressedThisFrame();
    }

    private static bool IsAttackHeldGamepad()
    {
        return PlayerData.sData != null && GameActions.PadWorld.Attack.IsPressed();
    }

    private static bool IsCancelPressedGamepad()
    {
        return GameActions.PadWorld.Cancel.WasPressedThisFrame();
    }

    private static bool IsCancelHeldGamepad()
    {
        return GameActions.PadWorld.Cancel.IsPressed();
    }

    /// <summary>Direct child transform excluded from lowered-hide toggling (e.g. ranged projectile).</summary>
    protected virtual Transform GetLoweredHideExemptChild()
    {
        return null;
    }

    private void ApplyLoweredWeaponVisuals()
    {
        Transform exempt = GetLoweredHideExemptChild();
        // Hide only once the lowered slide has finished (DampedApproach), not on the first Reset frame.
        bool hideLowered = state == EState.Reset && IsAtLoweredRestPose();
        bool show = !hideLowered;
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (exempt != null && child == exempt)
            {
                continue;
            }

            if (child.gameObject.activeSelf != show)
            {
                child.gameObject.SetActive(show);
            }
        }
    }

    /// <summary>Undo first-person lowered hiding so inventory/world meshes are visible after unequip.</summary>
    private void RestoreWeaponVisualChildrenForUnequip()
    {
        Transform exempt = GetLoweredHideExemptChild();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            bool wantActive = exempt == null || child != exempt;
            if (child.gameObject.activeSelf != wantActive)
            {
                child.gameObject.SetActive(wantActive);
            }
        }
    }

    private bool IsAtLoweredRestPose()
    {
        const float posEpsilon = 0.01f;
        return (position - positions[0]).sqrMagnitude < posEpsilon * posEpsilon;
    }

    private void SetPosition(bool hold)
    {
        if (hold)
        {
            int stateIndex = (int)state;
            float time = times[stateIndex];
            GetPose(stateIndex, out Vector3 pose, out Vector3 turn);
            bool oneTwo = OneTwoPunch;
            if (state == EState.Swing)
            {
                GetPose(stateIndex - 1, out Vector3 fromPose, out Vector3 fromTurn);
                float t = Mathf.Min(swingTime / times[3], 1.0f);
                position = Vector3.Lerp(fromPose, pose, t * t);
                rotation = Vector3.Lerp(fromTurn, turn, t * t);
            }
            else if (state == EState.PostSwing && oneTwo && postSwingTime >= OneTwoPause)
            {
                // the second punch of the one-two, with the other hand, as the first went: drawn back and thrown out
                GetPose((int)EState.Prepare, out Vector3 fromPose, out Vector3 fromTurn);
                GetPose((int)EState.Swing, out Vector3 toPose, out Vector3 toTurn);
                float t = Mathf.Min((postSwingTime - OneTwoPause) / times[3], 1.0f);
                position = Vector3.Lerp(fromPose, toPose, t * t);
                rotation = Vector3.Lerp(fromTurn, toTurn, t * t);
            }
            else
            {
                position = Utils.DampedApproach(position, pose, time);
                rotation = Utils.DampedApproach(rotation, turn, time);
            }
            
            // Flip for left-handed players, and for the other hand's punch
            bool otherHand = PunchesWithTheOtherHand();
            Vector3 finalPosition = position;
            Vector3 finalRotation = rotation;
            if (PlayerData.sData.leftHanded != otherHand)
            {
                finalPosition.x = -finalPosition.x;
                finalRotation.y = -finalRotation.y;
            }
            finalRotation.z += LeftHandedDaggerTurn();
            if (type == EObjectType.Fist)
            {
                // the fist's model is a left arm: flipped for a right-handed player (Equip()), and back for the other hand
                Vector3 scale = transform.localScale;
                scale.x = PlayerData.sData.leftHanded == otherHand ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
                transform.localScale = scale;
            }
            
            transform.SetLocalPositionAndRotation(finalPosition, Quaternion.Euler(finalRotation));

            // cast a sphere from the player's center to the tip of the weapon,
            // then pull back the weapon along this line to keep out of the environment
            Vector3 centerToTip = 0.6f * transform.forward;
            Vector3 tip = transform.position + centerToTip;
            float radius = 0.1f;
            if (tipCollider != null)
            {
                centerToTip = tipCollider.transform.position - transform.position;
                tip = tipCollider.transform.position;
                radius = tipCollider.radius;
            }
            Vector3 start = PlayerObject.Player.transform.position;
            float dist = (tip - start).magnitude;
            Vector3 dir = (tip - start) / dist;

            RaycastHit hit;
            int layerMask = LayerMasks.EnvironmentAndCeiling;
            if (Physics.SphereCast(start, radius, dir, out hit, dist, layerMask))
            {
                transform.position = start + hit.distance * dir - centerToTip;
            }
        }
    }

    /// <summary>
    /// The pause between the button going down and the charge starting to build. The original
    /// spends it raising the weapon, on the same 32-tick mask the charge's clock drives: the
    /// click arms the animation's bit at once (UW.EXE 0x3210b), the dispatcher runs it on the
    /// next boundary (0x32145), and its state counter has to climb before the charge starts
    /// accumulating (0x330c9). A release inside it throws the swing away rather than landing a
    /// weak blow, here and in the original alike (0x255ca, the branch for that counter below 3).
    /// </summary>
    /// <remarks>
    /// 176 ticks, and the last word here is play rather than the listing. Reading the state
    /// machine accounts for 112 - half a boundary's wait on average plus three whole periods -
    /// and timing the original gives 64 more, which is two more periods somewhere between the
    /// click and the animation being asked for. Where they go has not been found, so the number
    /// is the measured one and this note is the reason it is not the counted one.
    /// </remarks>
    protected const float WindUpSeconds = 0.6875f;

    /// <summary>
    /// One step of the charge. The original adds the weapon's WeaponSpeed byte to a percentage
    /// once every 16 ticks of that same clock and stops at a hundred (UW.EXE 0x2574e, clamped at
    /// 0x25752), so the charge climbs in steps rather than smoothly and the number of steps is
    /// ceil(100 / WeaponSpeed) - a dagger at 30 and a hand axe at 25 both take four of them.
    /// </summary>
    /// <remarks>
    /// Both constants are in seconds, which the original is not: it counts ticks of a clock whose
    /// rate the executable does not fix, since a timer library reprograms the PIT for whatever
    /// period is asked of it. The rate comes instead from the gap between two weapons timed by
    /// hand under DOSBox - a battle axe at two seconds and a dagger at one, 320 ticks of charge
    /// against 64, so 256 ticks are a second and a tick is 1/256s. A stopwatch adds the same
    /// constant to both readings and it cancels in the difference, which is why the gap pins the
    /// rate where a single reading could not. It also lands on a round number, and on a
    /// prediction: a long sword should take 1.19s, and measured 1.20 afterwards.
    /// </remarks>
    private const float ChargeStepSeconds = 0.0625f;

    /// <summary>How quickly this weapon builds an attack charge, on the data's 5-30 scale.</summary>
    protected virtual int GetWeaponSpeed()
    {
        return DataLoader.sDataLoader.objectsData.weaponStats[(int)type & 15].WeaponSpeed;
    }

    /// <summary>How far the charge has climbed for the hold so far, from 0 to 100.</summary>
    protected virtual int GetChargePercent()
    {
        if (prepareTime <= WindUpSeconds)
        {
            return 0;
        }

        int steps = (int)((prepareTime - WindUpSeconds) / ChargeStepSeconds);
        return Mathf.Clamp(steps * GetWeaponSpeed(), 0, 100);
    }

    /// <summary>
    /// The player's flinch at a creature's critical blow (PlayerObject.DamageFromBlow()), while the
    /// button stays down: an attack still in its wind-up, the cursor grey, starts again from nothing;
    /// one already charged, red or more, goes back to its first step, the start of the red, so the
    /// wind-up is not lost too (the user's rule of 26 October 2026). A swing already let go is not
    /// touched.
    /// </summary>
    public virtual void LoseCharge()
    {
        if (state == EState.Prepare)
        {
            prepareTime = GetChargePercent() > 0 ? WindUpSeconds + ChargeStepSeconds : 0.0f;
            WeaponChargeGem.sChargeGem.power = GetChargePercent() / 100.0f;
        }
    }

    private void TryStartAttack(bool announce)
    {
        if (CanStartAttack(announce))
        {
            // before the state changes: the prepare pose is the stroke's
            blowStroke = ChooseStroke();
            ChangeState(EState.Prepare);
        }
    }

    /// <summary>
    /// Whether an attack can begin at all. A weapon that swings always can; one that launches
    /// something cannot without anything to launch.
    /// </summary>
    /// <param name="announce">
    /// True only on the frame the attack button goes down, so a refusal is said once rather than
    /// once per frame for as long as the button is held.
    /// </param>
    protected virtual bool CanStartAttack(bool announce)
    {
        return true;
    }

    /// <summary>True when the player is preparing, swinging, in post-swing, or within 2 seconds of finishing a swing (sprint blocked).</summary>
    public bool IsSprintBlocked()
    {
        if (state == EState.Prepare || state == EState.Swing || state == EState.PostSwing)
            return true;
        return Time.time - lastSwingEndTime < 2.0f;
    }

    /// <summary>The largest damage one swing can roll, before the charge scales it.</summary>
    /// <remarks>
    /// Bare hands are not a special case in the original: the choice between the two formulas
    /// comes from the weapon row's own skill byte, clamped into the four melee skills, and the
    /// fist's row is the only one that falls outside them - it reads 6 where the others read 3,
    /// 4 or 5 - so bare hands are the only thing that lands on Unarmed. With a weapon the damage
    /// is the row's value for the attack plus a ninth of Strength; bare-handed it is two fifths
    /// of Unarmed plus a sixth of Strength plus four, which puts the skill at the head of the sum
    /// instead of leaving it out (UW.EXE 0x25406, read from its prologue to the lret; the
    /// bare-handed arm starts at 0x2545e). Strength is read there through the player's row in the
    /// creature table, whose byte 5 is copied from the attribute at 0x7ddee.
    /// Only a melee type asks the row: past 15 the rows belong to other weapons, and in the
    /// original a launcher's shot never comes through this routine at all.
    /// </remarks>
    public int GetMaxDamage()
    {
        return GetMaxDamage(false);
    }

    /// <summary>
    /// The same figure as the player knows it, for the panel: an enchantment he has not identified
    /// is left out of the number while going on adding its damage to every blow. The armour side
    /// of the panel has done this since it was split in two - see
    /// <see cref="UUObject.GetKnownDefence"/>.
    /// </summary>
    public int GetKnownMaxDamage()
    {
        return GetMaxDamage(true);
    }

    protected virtual int GetMaxDamage(bool asKnown)
    {
        ObjectsData.MeleeData meleeData = DataLoader.sDataLoader.objectsData.weaponStats[(int)type & 15];

        int rowSkill = meleeData.Skill;
        if (rowSkill < (int)ESkill.Unarmed || rowSkill >= (int)ESkill.Missile)
        {
            rowSkill = (int)ESkill.Unarmed;
        }

        int maxDamage;
        if (rowSkill == (int)ESkill.Unarmed && (int)type <= (int)EObjectType.Fist)
        {
            maxDamage = 2 * Skills.GetSkill(ESkill.Unarmed) / 5
                        + PlayerData.sData.strength / 6
                        + 4;
        }
        else
        {
            // the blow's stroke; the panel shows the own stroke's, the one a plain attack makes
            int weaponDamage = 0;
            switch (asKnown ? OwnStroke : Stroke)
            {
            case EStroke.Slash:
                weaponDamage = meleeData.Slash;
                break;
            case EStroke.Bash:
                weaponDamage = meleeData.Bash;
                break;
            case EStroke.Thrust:
                weaponDamage = meleeData.Stab;
                break;
            }
            maxDamage = weaponDamage + PlayerData.sData.strength / 9;
        }

        if (!(asKnown && loreResult != Skills.ESkillTestResult.CriticalSuccess))
        {
            maxDamage += GetDamageEnchantment();
        }

        bool cursed = asKnown
            ? Magic.sMagic.IsSpellKnownActive(Magic.ESpell.Cursed)
            : Magic.sMagic.IsSpellActive(Magic.ESpell.Cursed);
        if (cursed)
        {
            maxDamage /= 2;
        }
        
        return maxDamage;
    }

    /// <summary>The score the swing is rolled with, before the target's defence.</summary>
    /// <remarks>
    /// Half of Attack, the weapon's own skill in full and a seventh of Dexterity: the original
    /// weights the two skills that way round, so the weapon's skill is worth nearly twice a point
    /// of Attack (UW.EXE 0x255ca). An accuracy enchantment on the weapon adds its own points.
    /// </remarks>
    public virtual int GetAttackScore()
    {
        return GetAttackScore(false);
    }

    /// <summary>
    /// The same score as the player knows it, for the panel: an accuracy enchantment he has not
    /// identified is left out of the number and still added to every swing.
    /// </summary>
    public virtual int GetKnownAttackScore()
    {
        return GetAttackScore(true);
    }

    protected int GetAttackScore(bool asKnown)
    {
        int hitChance = Skills.GetSkill(ESkill.Attack) / 2
                        + Skills.GetSkill(skill)
                        + PlayerData.sData.dexterity / 7;
        // Easy adds 7 to the attack score: UW.EXE 0x2544d (DoPlayerWeapon, COMBAT.C)
        if (PlayerData.sData.easy)
        {
            hitChance += 7;
        }
        if (!(asKnown && loreResult != Skills.ESkillTestResult.CriticalSuccess))
        {
            hitChance += GetAccuracyEnchantment();
        }

        return hitChance;
    }

    /// <summary>
    /// What an Accuracy enchantment adds to the attack score, 1 to 8, or 0: specials 704-711. The player's swing
    /// and a creature carrying the weapon (Critter.GetWornGear()) both read it here.
    /// </summary>
    public int GetAccuracyEnchantment()
    {
        return HasBonusEnchantment && enchantmentIndex < 8 ? 1 + enchantmentIndex : 0;
    }

    /// <summary>What a Damage enchantment adds to the damage, 1 to 8, or 0: specials 712-719.</summary>
    public int GetDamageEnchantment()
    {
        return HasBonusEnchantment && enchantmentIndex >= 8 ? 1 + enchantmentIndex - 8 : 0;
    }

    private bool HasBonusEnchantment => isEnchanted && !string.IsNullOrEmpty(enchantmentName);

    public override int GetDurability()
    {
        return DataLoader.sDataLoader.objectsData.weaponStats[(int)type & 15].Durability;
    }

    /// <summary>
    /// A blow on the weapon itself, wielded or lying, wears it by the original's rule for any object
    /// (<see cref="UUObject.WearDown"/>). The player's own swings wear it in <see cref="Attack"/>.
    /// </summary>
    public override void TryDamage(int damage, Skills.ESkillTestResult result)
    {
        WearDown(damage);
    }

    /// <summary>
    /// What a broken weapon leaves at the player's feet: a broken sword, axe or mace by its skill,
    /// wood chips for the cudgel, a pile of debris for anything else. Ours: the original drops a pile
    /// of debris whatever broke (UW.EXE 0x79c7f, DamageInventory, INVDATA.C).
    /// </summary>
    public override EObjectType GetBrokenRemainsType()
    {
        if (type == EObjectType.Cudgel)
        {
            return EObjectType.PileOfWoodChips;
        }

        return skill switch
        {
            ESkill.Sword => EObjectType.BrokenSword,
            ESkill.Axe => EObjectType.BrokenAxe,
            ESkill.Mace => EObjectType.BrokenMace,
            _ => base.GetBrokenRemainsType()
        };
    }

    /// <summary>
    /// What a surprise blow multiplies the damage by, before the facing bonus: 1 + Sneak/30, so twice at
    /// Sneak 30 or under Stealth (PlayerObject.SneakForNoise()). Ours, the user's choice of 11 October 2026.
    /// </summary>
    public static float SurpriseDamageScale()
    {
        return 1.0f + PlayerObject.SneakForNoise() / 30.0f;
    }

    protected virtual bool Attack()
    {
        UUObject obj = FindObjectToDamage(3.0f, out EBodyPart aimedPart, out Vector3 aimedPoint);
        if (obj != null)
        {
            // What the swing gains for landing on a back. The original works it out once, before
            // the roll, and spends it on the score and again on the damage (UW.EXE 0x2522c, read
            // at 0x24ba0 and 0x24d45). It stays out of GetAttackScore() on purpose: that number
            // describes the weapon and is what the inventory panel shows, while this one belongs
            // to one blow. Only a creature is rolled against for it - the original leaves the
            // roll behind before the bonus for anything else (0x24b65) - but the damage half
            // lands on whatever was struck.
            int flankingBonus = Utils.CalcFlankingBonus(PlayerObject.Player.transform, obj.transform);
            int rollBonus = obj is Critter ? flankingBonus : 0;
            // A creature wearing a "of Protection" piece on the part aimed at takes it off the score, as the
            // player's takes it off a creature's (Critter.GetWornGear(), ours, under an option).
            if (obj is Critter wearer)
            {
                rollBonus -= wearer.GetWornGear().protection[(int)aimedPart];
            }
            Skills.ESkillTestResult res = Skills.GetResult(GetAttackScore() + rollBonus, obj.GetDefence());

            // Anything but a creature is always hit, with no roll and so no critical either: a blow on a
            // door that cannot break used to fail the roll now and then and look like a swing through it
            // (UW.EXE 0x24ac9 (frp_check, COMBAT.C) returns a hit at once for a defender that is not a
            // creature; the wear it may give the player's weapon on a door is another matter).
            if (obj is not Critter)
            {
                res = Skills.ESkillTestResult.Success;
            }

            // A surprise blow, ours, the user's choice of 11 October 2026: a hostile creature that has
            // not noticed the player, not even heard him near, is not defending, so the blow lands, and
            // it lands harder the better he sneaks. The original has only the facing bonus above.
            bool surprise = obj is Critter { attitude: Critter.EAttitude.Hostile } unaware && !unaware.NoticedPlayer;
            if (surprise && res is Skills.ESkillTestResult.CriticalFailure or Skills.ESkillTestResult.Failure)
            {
                res = Skills.ESkillTestResult.Success;
            }
            // A blow the creature's defence turns aside whooshes past it (Critter.PlayBlowSound()).
            if (obj is Critter evader && res is Skills.ESkillTestResult.CriticalFailure or Skills.ESkillTestResult.Failure)
            {
                evader.PlayBlowSound(Critter.EBlowEnd.Evaded, 0);
            }

            switch (res)
            {
            case Skills.ESkillTestResult.CriticalFailure:
                // damage weapon
                if (type == EObjectType.Fist)
                {
                    int weaponDamage = Random.Range(1, 4);
                    int finalHp = PlayerData.sData.hp - weaponDamage;
                    if (finalHp <= 0)
                    {
                        // make sure punching can't kill you
                        weaponDamage = PlayerData.sData.hp - 1;
                    }
                    if (weaponDamage > 0)
                    {
                        PlayerObject.Player.Damage(res, weaponDamage, EDamageType.Direct);
                    }
                }
                else if (obj is Critter { IsPassive: false })
                {
                    // The original wears the weapon by 2d3 on the player's critical miss, unless the
                    // creature's record has the passive bit (UW.EXE 0x24ac9, frp_check, COMBAT.C).
                    WearDown(Utils.DiceRoll(3, 2));
                }
                break;
            case Skills.ESkillTestResult.Failure:
                if (obj is Critter critterMiss)
                {
                    // A miss gives offence only when it was meant: charged, the cursor at least red, and
                    // within two tiles of the creature. A click that only lifts the weapon swings it too, and
                    // turned a friendly camp. The user's rule, 12 October 2026.
                    Vector3 apart = critterMiss.transform.position - PlayerObject.Player.transform.position;
                    apart.y = 0.0f;
                    critterMiss.ReactToMissedAttack(offends: GetChargePercent() > 0 && apart.magnitude <= 2.0f * Tile.xzScale);
                }
                break;
            case Skills.ESkillTestResult.Success:
            case Skills.ESkillTestResult.CriticalSuccess:
                {
                    ObjectsData.MeleeData meleeData =  DataLoader.sDataLoader.objectsData.weaponStats[(int)type & 15];
                    int maxDamage = GetMaxDamage();
                    if (res == Skills.ESkillTestResult.CriticalSuccess)
                    {
                        // The original resolves the player's blow and a creature's in one routine,
                        // so the doubling that creatures already get here belongs to the player
                        // too - it sits in the shared routine's critical branch, not in either
                        // caller (UW.EXE 0x24ac9, reached from 0x255ca for the player and from
                        // 0x259ee for a creature). It applies to the nominal damage, which is why
                        // it goes before the roll and before the charge scale.
                        maxDamage = Utils.GetCriticalDamage(maxDamage);
                    }
                    int rolledDamage = Utils.GetDamageRoll(maxDamage);
                    int prepTime = GetChargePercent();
                    int scaledForDamage = meleeData.MinCharge +
                                          (meleeData.MaxCharge - meleeData.MinCharge) * prepTime / 100;
                    int damage = scaledForDamage * rolledDamage / 128;
                    if (surprise)
                    {
                        damage = Mathf.RoundToInt(damage * SurpriseDamageScale());
                    }
                    damage += flankingBonus;

                    if (Cheats.sCheats.boostDamageFromPlayer)
                    {
                        damage *= 10;
                    }

                    //Debug.Log($"Damage: max {maxDamage}; roll {rolledDamage}; prep {prepTime}; scale {scaledForDamage}; dam {damage}");

                    Critter critter = obj as Critter;
                    if (critter != null)
                    {
                        // The creature's own armour eats the blow, the same way the player's eats
                        // one coming the other way: the original runs both through one routine and
                        // subtracts the protection covering wherever the blow landed
                        // (UW.EXE 0x24dc1, 0x24e14).
                        int beforeArmour = damage;
                        damage = critter.AbsorbWithArmour(damage, aimedPart);
                        critter.PlayBlowSound(Critter.BlowEnd(beforeArmour, damage), damage);
                        critter.MarkNextBlow(aimedPart, aimedPoint);
                    }

                    obj.TryDamage(damage, res, Resistance.Blow);

                    // Striking a door may wear the weapon by 2d4: 2 x (door type & 7) chances in 12,
                    // so never on the plain door, always on the portcullis and the secret door
                    // (UW.EXE 0x24ac9, frp_check, COMBAT.C). Not the fist, which is no weapon there.
                    if (obj is Door && type != EObjectType.Fist && Random.Range(0, 12) < 2 * ((int)obj.type & 7))
                    {
                        WearDown(Utils.DiceRoll(4, 2));
                    }
                
                    PlayerObject.Rumble(0.05f, 0.4f, 0.2f);
                
                    if (critter != null)
                    {
                        critter.StruckByPlayer();
                        
                        // If attack succeeded but did zero damage, ensure enemy reacts if facing player
                        if (damage == 0)
                        {
                            critter.ReactToMissedAttack(offends: false);
                        }
                    }
                }
                break;
            }
            if (obj is Critter)
            {
                Critter c = obj as Critter;
                // A blow at a body is not a fight, and the killing blow is already past it.
                if (c.attitude == Critter.EAttitude.Hostile && c.hp > 0)
                {
                    Music.InCombat(c);
                }
            }

            return res >= Skills.ESkillTestResult.Success;
        }
        else
        {
            // A charged swing at nothing taunts the creatures in front.
            if (GetChargePercent() > 0)
            {
                Critter.TauntInFront();
            }

            // Check for wall hit when no damageable object is found
            Vector3 cameraPos = PlayerObject.Player.mainCamera.transform.position;
            Vector3 forward = PlayerObject.Player.mainCamera.transform.forward;
            float maxDistance = 1.5f;
            int wallLayerMask = LayerMasks.EnvironmentAndCeiling;
            
            if (Physics.Raycast(cameraPos, forward, out RaycastHit wallHit, maxDistance, wallLayerMask))
            {
                // Pull impact point out of wall by 0.1m so spark doesn't intersect and sound isn't occluded
                Vector3 sparkPosition = wallHit.point + wallHit.normal * 0.15f;
                
                if (ParticleSpawner.sParticleSpawner != null)
                {
                    GameObject particle = ParticleSpawner.SpawnParticle(EParticleType.SparkSplat, sparkPosition);
                    if (particle == null)
                    {
                        Utils.CreateFallbackSplat(sparkPosition, SplatType.Spark);
                    }
                }
                else
                {
                    Utils.CreateFallbackSplat(sparkPosition, SplatType.Spark);
                }
                
                // Play impact sound
                if (DataLoader.sDataLoader != null && DataLoader.sDataLoader.impact != null)
                {
                    Utils.PlayClipOccluded(DataLoader.sDataLoader.impact, sparkPosition);
                }
            }
        }
        return false;
    }

    public override EEquipAction Equip()
    {
        enabled = true;
        gameObject.SetActive(true);
        
        Rigidbody rb = gameObject.GetComponentInChildren<Rigidbody>();
        if (rb)
        {
            rb.isKinematic = true;
        }

        Collider col = gameObject.GetComponentInChildren<Collider>();
        if (col != null)
        {
            col.enabled = false;
        }

        // under the camera's WeaponView, which keeps the weapon's picture whatever the Field of view row sets
        transform.SetParent(PlayerObject.Player.WeaponView, false);
        position = positions[0];
        rotation = rotations[0];
        
        // Store original scale before any modifications (if not already set)
        if (originalScale.sqrMagnitude < 0.0001f)
        {
            originalScale = transform.localScale;
            if (originalScale.sqrMagnitude < 0.0001f)
            {
                originalScale = Vector3.one;
            }
        }
        
        // Initialize handedness tracking
        //previousLeftHanded = PlayerData.sData.leftHanded;
        
        // Flip for left-handed players
        if (PlayerData.sData.leftHanded)
        {
            position.x = -position.x;
            rotation.y = -rotation.y;
        }
        
        transform.SetLocalPositionAndRotation(position, Quaternion.Euler(rotation + new Vector3(0.0f, 0.0f, LeftHandedDaggerTurn())));
        
        // Flip scale: weapons flip for left-handed, fist (left-handed model) flips for right-handed
        Vector3 scale = originalScale;
        bool shouldFlip = (type == EObjectType.Fist) ? !PlayerData.sData.leftHanded : PlayerData.sData.leftHanded;
        if (shouldFlip)
        {
            scale.x = -Mathf.Abs(scale.x);
        }
        else
        {
            scale.x = Mathf.Abs(scale.x);
        }
        transform.localScale = scale;

        // show it for a bit
        resetTime = 0.0f;
        if (PlayerData.sData.xp == 0)
        {
            // unless it's the start of the game
            resetTime = 5.0f;
        }

        TutorialManager.NotifyWeaponEquipped(this);
        
        return EEquipAction.Equip;
    }

    public override void Unequip()
    {
        RestoreWeaponVisualChildrenForUnequip();

        Collider col = gameObject.GetComponentInChildren<Collider>();
        if (col != null)
        {
            col.enabled = true;
        }

        ChangeState(EState.Reset);
        enabled = false;
        gameObject.SetActive(false);
        gameObject.transform.SetParent(null);
        // Detached keeping its world pose, it would carry PlayerObject.WeaponView's squash along the view into its own
        // scale (and a left-handed player's mirroring), and be dropped or thrown thinner or thicker: its own size back.
        gameObject.transform.localScale = originalScale;
    }
    
    /// <summary>
    /// Whether the anvil takes it up: every piece, so that one aimed at the anvil stays in the hand
    /// instead of being thrown. A type of durability 255 - the shiny, jeweled and black swords, and
    /// every missile weapon - is refused there with "You cannot repair that." (Anvil.TryInteract()), as
    /// the original's anvil refuses it (get_rep_diff, WORLDEV.C, reads 255 as -1). Those wear now
    /// (UUObject.WearDown()), so the player must be told.
    /// </summary>
    public override bool IsRepairable()
    {
        return true;
    }

    protected override string GetIdentifiedName(string baseName)
    {
        if (type == EObjectType.ShinySword)
        {
            return StringLoader.GetString(1, 268);
        }

        return base.GetIdentifiedName(baseName);
    }

    public override string GetUseText()
    {
        return "Equip";
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        // The base class rebuilds the enchantment now, so there is nothing to do here.
        base.RestoreFromSaveData(data);
    }

    protected override void UpdateEnchantmentState()
    {
        if (!isLinked && isEnchanted)
        {
            int spellIndex = special - 704;
            if (spellIndex is >= 0 and < 16)
            {
                SetEnchantment(448 + spellIndex);
                enchantmentIndex = spellIndex;
            }
        }
    }
}
