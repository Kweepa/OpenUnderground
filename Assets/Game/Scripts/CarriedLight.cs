using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The light a human carries: the best one it holds - a lantern, a torch, a candle - or, holding none, the one its
/// kind would have: an outcast a candle, a knight a torch, a mage the Light spell's glow. Nothing with a shield in its
/// inventory carries one, the shield taking that hand. The light is not an object: it is not added to what the
/// creature carries and drops, and it goes out and is gone when the creature dies.
/// </summary>
/// <remarks>
/// Ours, asked by the user on 13 December 2026 (mod 2310, DynamicLights). Who needs a light is read from the
/// general type of the creature's row of OBJECTS.DAT (byte 09h, the name in STRINGS.PAK block 1 from 370): 13 a
/// knight, 19 a mage, 27 an outcast, and 25, Tyball, are the humans; goblins, mountainmen, lizardmen, trolls, the
/// undead, golems and beasts see in the dark. The original's loot already gives outcasts and knights lanterns and
/// torches.
/// A torch or a candle is held up in the left hand, the forearm forward, the elbow bent square and the fingers half
/// closed round it; a lantern hangs from the hand; a mage's glow shines from the head of its staff, or ahead of its forehead;
/// in a fight the light is put away and the arm is the animation's, but a mage's light, being magic, stays (the
/// user's choices of 13 December 2026).
/// </remarks>
public class CarriedLight : MonoBehaviour
{
    private const int RaceKnight = 13;
    private const int RaceMage = 19;
    private const int RaceOutcast = 27;
    private const int RaceTyball = 25;     // a mage too, with a general type of his own (the user, 13 December 2026)

    private enum EHeld
    {
        None,
        Candle,
        Torch,
        Lantern,
        Glow
    }

    private Critter critter;
    // every human model is on the same rig; the weapon is in the right hand
    private Transform hand;
    private Transform lowerArm;
    private Transform upperArm;
    private Transform neck;
    private Transform staff;
    private Vector3 staffEndA, staffEndB;   // the two ends of the staff, in its own space
    private Transform[,] fingers;           // index, middle, ring, pinky; three joints each
    private Quaternion[,] fingerRest;
    private Transform thumbTip;
    private bool fingersCurled;

    private EHeld held = EHeld.None;
    private const float LanternDrop = 0.08f;   // how far below the hand a lantern's handle hangs
    private GameObject holder;      // upright, follows the hand
    private bool lanternBound;      // the lantern follows the hand's turns and tilts, from the pose it was taken in
    private Vector3 lanternLocalPosition;
    private Quaternion lanternLocalRotation;
    private GameObject staffGlow;   // what shows at the head of a staff
    private Transform staffHalo;
    private float nextCheck;

    /// <summary>Gives the creature a CarriedLight if it is one of the kinds that cannot see in the dark.</summary>
    public static void Attach(Critter critter)
    {
        if (critter.race is RaceKnight or RaceMage or RaceOutcast or RaceTyball && critter.GetComponent<CarriedLight>() == null)
        {
            critter.gameObject.AddComponent<CarriedLight>();
        }
    }

    private void Awake()
    {
        critter = GetComponent<Critter>();
        hand = Utils.FindDeepChild(transform, "hand_l");
        lowerArm = Utils.FindDeepChild(transform, "lowerarm_l");
        upperArm = Utils.FindDeepChild(transform, "upperarm_l");
        // The mage's and the sorceress's rigs (Mage.fbx, Sorceress.fbx) have no head bone: the mage's "Head" is the
        // mesh of its face, at the feet, and the glow went there; neck_01 is a bone in both.
        neck = Utils.FindDeepChild(transform, "neck_01");
        FindFingers();
        ShadowsOfSeeThroughParts();

        if (critter is Game.Scripts.CritterVariants.Mage mage)
        {
            staff = mage.staff != null ? mage.staff.transform : Utils.FindDeepChild(transform, "Staff");
        }
        MeshFilter staffMesh = staff != null ? staff.GetComponent<MeshFilter>() : null;
        if (staffMesh != null && staffMesh.sharedMesh != null)
        {
            Bounds b = staffMesh.sharedMesh.bounds;
            Vector3 size = b.size;
            Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            float half = 0.5f * Vector3.Dot(size, axis);
            staffEndA = b.center + half * axis;
            staffEndB = b.center - half * axis;
        }
        else
        {
            staff = null;
        }
    }

    private void LateUpdate()
    {
        if (critter == null || critter.state == Critter.EState.Initialize)
        {
            // its inventory is made when it first runs
            return;
        }

        if (!critter.IsAlive)
        {
            Show(EHeld.None);
            enabled = false;
            return;
        }

        // what it holds can change in a trade
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 1.0f;
            Show(Choose());
        }

        if (holder == null)
        {
            return;
        }

        // in a fight the light is put away and the arm left to the animation: more natural (the user, 13 December 2026)
        bool fighting = held != EHeld.Glow && critter.state is Critter.EState.TurnToApproach or Critter.EState.Approach
            or Critter.EState.CombatIdle or Critter.EState.CombatTurn or Critter.EState.Attack or Critter.EState.ProjectileIdle
            or Critter.EState.ProjectileAttack or Critter.EState.Flinch;
        if (holder.activeSelf == fighting)
        {
            holder.SetActive(!fighting);
        }
        bool fist = !fighting && (held is EHeld.Torch or EHeld.Candle) && hand != null;
        bool lanternInHand = !fighting && held == EHeld.Lantern && hand != null;
        if (!fist && !lanternInHand && fingersCurled)
        {
            OpenFingers();
        }
        if (fighting)
        {
            return;
        }

        Quaternion yaw = Quaternion.Euler(0.0f, transform.eulerAngles.y, 0.0f);
        Vector3 at;
        if (held == EHeld.Glow)
        {
            at = GlowPoint(yaw, out bool onStaff);
            if (staffGlow != null)
            {
                if (staffGlow.activeSelf != onStaff)
                {
                    staffGlow.SetActive(onStaff);
                }
                Camera eye = Camera.main;
                if (onStaff && staffHalo != null && eye != null)
                {
                    staffHalo.rotation = Quaternion.LookRotation(staffHalo.position - eye.transform.position, eye.transform.up);
                }
            }
        }
        else if (hand != null)
        {
            if (fist)
            {
                BendArm(yaw);
                // the fist turned 25 degrees round the forearm, anticlockwise as the creature itself would see it,
                // looking down its arm from the elbow (the user, 13 December 2026: the first way round was the wrong
                // one); the torch stays upright in it
                if (lowerArm != null)
                {
                    Vector3 forearm = hand.position - lowerArm.position;
                    if (forearm.sqrMagnitude > 1e-6f)
                    {
                        hand.rotation = Quaternion.AngleAxis(25.0f, forearm.normalized) * hand.rotation;
                    }
                }
                CurlFingers();
                // into the fist, past the wrist; a candle 2 cm to the creature's right (the user's measures, 13 December 2026)
                at = hand.position + yaw * (held == EHeld.Torch ? new Vector3(0.0f, 0.0f, 0.095f) : new Vector3(0.02f, 0.0f, 0.0925f));
            }
            else
            {
                // the lantern hangs from the hand and turns and tilts with it, as it does in the animation; its place
                // against the hand is taken in the pose of the first frame, 2 cm forward and 8 cm below it
                if (!lanternBound)
                {
                    // and 2 cm out from the body, to the creature's left
                    Vector3 handle = hand.position + yaw * new Vector3(-0.02f, 0.0f, 0.02f) + LanternDrop * Vector3.down;
                    lanternLocalPosition = hand.InverseTransformPoint(handle);
                    lanternLocalRotation = Quaternion.Inverse(hand.rotation) * yaw;
                    lanternBound = true;
                }
                holder.transform.SetPositionAndRotation(hand.TransformPoint(lanternLocalPosition), hand.rotation * lanternLocalRotation);
                CurlFingers(0.5f);
                return;
            }
        }
        else
        {
            at = transform.position + yaw * new Vector3(-0.3f, 1.1f, 0.3f);
        }
        holder.transform.SetPositionAndRotation(at, yaw);
    }

    /// <summary>
    /// The left arm as a torch is held: the upper arm down at the side, the forearm forward, the elbow square. Set
    /// over the animation every frame, after it has run.
    /// </summary>
    private void BendArm(Quaternion yaw)
    {
        if (upperArm == null || lowerArm == null || hand == null)
        {
            return;
        }

        Vector3 forward = yaw * Vector3.forward;
        Vector3 outward = yaw * Vector3.left;
        Aim(upperArm, lowerArm.position, (-Vector3.up + 0.15f * forward + 0.15f * outward).normalized);
        Aim(lowerArm, hand.position, (forward + 0.1f * Vector3.up).normalized);
    }

    private static Material shadowOnlyMaterial;

    /// <summary>
    /// A shadow for the parts drawn see-through: a female mage's hair is a Standard material in Transparent mode, which
    /// casts no shadow of its own (the user, 13 December 2026: let it). Each such skinned part gets a twin on the same
    /// bones that draws nothing but its shadow, opaque; a child of the part, so it is shown and hidden with it.
    /// </summary>
    private void ShadowsOfSeeThroughParts()
    {
        foreach (SkinnedMeshRenderer part in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (part.sharedMesh == null || part.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
            {
                continue;
            }
            bool seeThrough = false;
            foreach (Material m in part.sharedMaterials)
            {
                seeThrough |= m != null && m.renderQueue >= (int)RenderQueue.AlphaTest + 50;
            }
            if (!seeThrough)
            {
                continue;
            }

            if (shadowOnlyMaterial == null)
            {
                shadowOnlyMaterial = new Material(Shader.Find("Standard"));
            }
            GameObject twin = new GameObject(part.name + " shadow");
            twin.transform.SetParent(part.transform, false);
            SkinnedMeshRenderer shadow = twin.AddComponent<SkinnedMeshRenderer>();
            shadow.sharedMesh = part.sharedMesh;
            shadow.rootBone = part.rootBone;
            shadow.bones = part.bones;
            shadow.localBounds = part.localBounds;
            Material[] mats = new Material[part.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; ++i)
            {
                mats[i] = shadowOnlyMaterial;
            }
            shadow.sharedMaterials = mats;
            shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            shadow.receiveShadows = false;
        }
    }

    private void FindFingers()
    {
        string[] names = { "index", "middle", "ring", "pinky" };
        fingers = new Transform[4, 3];
        fingerRest = new Quaternion[4, 3];
        for (int f = 0; f < 4; ++f)
        {
            for (int j = 0; j < 3; ++j)
            {
                Transform bone = hand != null ? Utils.FindDeepChild(hand, $"{names[f]}_0{j + 1}_l") : null;
                if (bone == null)
                {
                    fingers = null;
                    return;
                }
                fingers[f, j] = bone;
                fingerRest[f, j] = bone.localRotation;
            }
        }
        thumbTip = Utils.FindDeepChild(hand, "thumb_03_l");
    }

    /// <summary>
    /// The four fingers half closed, as round a torch's shaft: each joint from its rest pose, turned towards the palm,
    /// 40, 45 and 30 degrees, times <paramref name="share"/> - half for a lantern's handle, a little tighter than the
    /// open hand (the user, 13 December 2026). The palm is the side of the knuckles the thumb is on.
    /// </summary>
    private void CurlFingers(float share = 1.0f)
    {
        if (fingers == null)
        {
            return;
        }

        for (int f = 0; f < 4; ++f)
        {
            for (int j = 0; j < 3; ++j)
            {
                fingers[f, j].localRotation = fingerRest[f, j];
            }
        }

        Vector3 across = fingers[3, 0].position - fingers[0, 0].position;
        Vector3 along = fingers[1, 1].position - fingers[1, 0].position;
        Vector3 palm = Vector3.Cross(across, along).normalized;
        if (thumbTip != null && Vector3.Dot(palm, thumbTip.position - fingers[1, 0].position) < 0.0f)
        {
            palm = -palm;
        }

        float[] angles = { 40.0f, 45.0f, 30.0f };
        for (int f = 0; f < 4; ++f)
        {
            for (int j = 0; j < 3; ++j)
            {
                Transform bone = fingers[f, j];
                Vector3 dir = j < 2 ? fingers[f, j + 1].position - bone.position : bone.position - fingers[f, j - 1].position;
                Vector3 axis = Vector3.Cross(dir, palm);
                if (axis.sqrMagnitude > 1e-8f)
                {
                    bone.rotation = Quaternion.AngleAxis(share * angles[j], axis.normalized) * bone.rotation;
                }
            }
        }
        fingersCurled = true;
    }

    // Back to the rest pose once, for a model whose clips do not move the fingers.
    private void OpenFingers()
    {
        if (fingers != null)
        {
            for (int f = 0; f < 4; ++f)
            {
                for (int j = 0; j < 3; ++j)
                {
                    fingers[f, j].localRotation = fingerRest[f, j];
                }
            }
        }
        fingersCurled = false;
    }

    private static void Aim(Transform bone, Vector3 childPosition, Vector3 direction)
    {
        Vector3 now = childPosition - bone.position;
        if (now.sqrMagnitude > 1e-6f)
        {
            bone.rotation = Quaternion.FromToRotation(now, direction) * bone.rotation;
        }
    }

    /// <summary>
    /// The head of the staff, the end of it that is higher; without a staff, ahead of the face at the height of the
    /// forehead (GlowAboveNeck, GlowAhead), for a mage and a sorceress alike, the places the user set in play on 20
    /// December 2026. A mage's glow was under its robe, between the feet: the "Head" it was put above is a mesh whose
    /// origin is at the feet.
    /// </summary>
    private Vector3 GlowPoint(Quaternion yaw, out bool onStaff)
    {
        onStaff = staff != null && staff.gameObject.activeInHierarchy;
        if (onStaff)
        {
            Vector3 a = staff.TransformPoint(staffEndA), b = staff.TransformPoint(staffEndB);
            return (a.y >= b.y ? a : b) + 0.05f * Vector3.up;
        }
        Vector3 ahead = yaw * new Vector3(0.0f, 0.0f, GlowAhead);
        if (neck != null)
        {
            return neck.position + GlowAboveNeck * Vector3.up + ahead;
        }
        return transform.position + GlowNoNeckHeight * Vector3.up + ahead;
    }

    /// <summary>How far above the neck bone a staffless mage's glow is: the forehead.</summary>
    private const float GlowAboveNeck = 0.52f;

    /// <summary>How far ahead of the neck a staffless mage's glow is, in the direction the mage faces.</summary>
    private const float GlowAhead = 0.25f;

    /// <summary>The glow's height above the feet for a model with no neck bone.</summary>
    private const float GlowNoNeckHeight = 1.7f;

    private EHeld Choose()
    {
        EHeld best = EHeld.None;
        foreach (UUObject obj in critter.loot)
        {
            if (obj == null)
            {
                continue;
            }
            if (obj.type is EObjectType.ShinyShield or >= EObjectType.TowerShield and <= EObjectType.JeweledShield)
            {
                return EHeld.None;
            }
            if (obj.quality <= 0)
            {
                // burnt out
                continue;
            }
            EHeld kind = obj.type switch
            {
                EObjectType.Lantern or EObjectType.LitLantern => EHeld.Lantern,
                EObjectType.Torch or EObjectType.LitTorch => EHeld.Torch,
                EObjectType.Candle or EObjectType.LitCandle => EHeld.Candle,
                _ => EHeld.None
            };
            if (kind > best)
            {
                best = kind;
            }
        }

        if (best != EHeld.None)
        {
            return best;
        }

        return critter.race switch
        {
            RaceOutcast => EHeld.Candle,
            RaceKnight => EHeld.Torch,
            _ => EHeld.Glow
        };
    }

    private void Show(EHeld kind)
    {
        if (kind == held)
        {
            return;
        }
        held = kind;

        if (holder != null)
        {
            Destroy(holder);
            holder = null;
        }
        if (kind == EHeld.None)
        {
            return;
        }

        holder = new GameObject("CarriedLight");
        holder.transform.SetParent(transform, false);
        // its own size whatever the size the creature's model is drawn at
        Vector3 scale = transform.lossyScale;
        holder.transform.localScale = new Vector3(1.0f / Mathf.Max(scale.x, 0.01f), 1.0f / Mathf.Max(scale.y, 0.01f),
            1.0f / Mathf.Max(scale.z, 0.01f));
        lanternBound = false;
        staffGlow = null;
        staffHalo = null;

        Vector3 lightAt = Vector3.zero;
        if (kind == EHeld.Glow)
        {
            // seen at the head of a staff (the user, 13 December 2026); ahead of the forehead the light alone (the user, 20
            // December 2026: the sphere was tried there and taken away)
            staffGlow = DynamicLights.MakeGlow(holder.transform, new Color(0.85f, 0.92f, 1.0f), out staffHalo);
            staffGlow.SetActive(false);
        }
        else
        {
            DynamicLights.Shape shape = DynamicLights.GetShape(kind switch
            {
                EHeld.Lantern => EObjectType.Lantern,
                EHeld.Torch => EObjectType.Torch,
                _ => EObjectType.Candle
            });
            if (shape != null)
            {
                // a torch lies on the floor as an object, its head is turned up; a lantern is turned 80 degrees,
                // clockwise from above, and hangs 8 cm below the hand; sizes against the objects' own: a lantern 60%, a
                // torch 60%, a candle 50% (the user, 13 December 2026)
                Quaternion turn = kind switch
                {
                    EHeld.Torch => shape.WideEndTo(Vector3.up),
                    EHeld.Lantern => Quaternion.AngleAxis(80.0f, Vector3.up),
                    _ => Quaternion.identity
                };
                float size = kind switch
                {
                    EHeld.Lantern => 0.6f,
                    EHeld.Torch => 0.6f,
                    _ => 0.5f
                };
                // the candle 80% as thick and 4 cm taller (the user, 13 December 2026); its turn is none, so the
                // stretch is along the holder's own axes
                shape.Bounds(turn, out Vector3 min, out Vector3 max);
                float thick = kind == EHeld.Candle ? 0.8f : 1.0f;
                float tall = size;
                if (kind == EHeld.Candle && max.y > min.y)
                {
                    tall = size + 0.04f / (max.y - min.y);
                }
                Vector3 stretch = new Vector3(size * thick, tall, size * thick);
                min = Vector3.Scale(min, stretch);
                max = Vector3.Scale(max, stretch);
                float height = max.y - min.y;
                Vector3 centre = 0.5f * (min + max);
                // held round the shaft's own middle, which a torch's head pushes 4 cm off its box's
                Vector3 grip = kind == EHeld.Lantern ? new Vector3(centre.x, max.y, centre.z)
                    : Vector3.Scale(shape.AxisCentre(turn, (min.y + height / 3.0f) / stretch.y), stretch);
                Vector3 flame = kind == EHeld.Lantern ? centre
                    : Vector3.Scale(shape.AxisCentre(turn, (max.y - 0.05f * height) / stretch.y), stretch);
                if (kind != EHeld.Lantern)
                {
                    flame.y = max.y;
                }
                shape.Place(holder.transform, -grip, turn, stretch);
                lightAt = flame - grip;
                if (kind != EHeld.Lantern)
                {
                    if (kind == EHeld.Torch)
                    {
                        // wider and taller, wrapping the top 7 cm of the shaft rather than sitting on it (the user,
                        // 13 December 2026)
                        DynamicLights.MakeFlames(holder.transform, lightAt - new Vector3(0.0f, DynamicLights.TorchFlameDrop, 0.0f),
                            DynamicLights.TorchFlameScale * size, DynamicLights.TorchFlameTaller, DynamicLights.TorchFlameWider);
                    }
                    else
                    {
                        DynamicLights.MakeFlames(holder.transform, lightAt, 0.05f * size);
                    }
                    lightAt += new Vector3(0.0f, 0.08f, 0.0f);
                }
            }
            else
            {
                lightAt = new Vector3(0.0f, 0.3f, 0.0f);
            }
        }

        GameObject lightObj = new GameObject("Light");
        lightObj.transform.SetParent(holder.transform, false);
        lightObj.transform.localPosition = lightAt;
        DynamicLights.AddLight(lightObj, kind switch
        {
            EHeld.Candle => DynamicLights.EKind.Candle,
            EHeld.Torch => DynamicLights.EKind.Torch,
            EHeld.Lantern => DynamicLights.EKind.Lantern,
            _ => DynamicLights.EKind.Glow
        });
    }

    private void OnDestroy()
    {
        if (holder != null)
        {
            Destroy(holder);
        }
    }
}
