using System.Collections.Generic;
using UnityEngine;

public class ParticleSpawner : MonoBehaviour
{
    public static ParticleSpawner sParticleSpawner;

    [EnumNamedArray(typeof(EParticleType))]
    public GameObject[] particleBlueprints;

    protected void Awake()
    {
        // Singleton pattern - destroy duplicate ParticleSpawner instances
        if (sParticleSpawner != null && sParticleSpawner != this)
        {
            Debug.LogWarning("Duplicate ParticleSpawner detected and destroyed");
            Destroy(gameObject);
            return;
        }
        
        sParticleSpawner = this;
        DontDestroyOnLoad(gameObject);
    }

    public static GameObject SpawnParticle(EParticleType particleType, Vector3 position, Quaternion rotation = default)
    {
        // default quaternion is identity
        return sParticleSpawner.SpawnParticleInternal(particleType, position, rotation);
    }

    private GameObject SpawnParticleInternal(EParticleType particleType, Vector3 position, Quaternion rotation)
    {

        int typeIndex = (int)particleType;
        if (particleBlueprints == null || typeIndex < 0 || typeIndex >= particleBlueprints.Length)
        {
            Debug.LogWarning($"Invalid particle type index {typeIndex} for EParticleType.{particleType}");
            return null;
        }

        GameObject blueprint = particleBlueprints[typeIndex];
        if (blueprint == null)
        {
            // this is expected for many particles during development
            return null;
        }

        GameObject instance = Instantiate(blueprint, position, rotation);
        return instance;
    }

    // ---- The spell effect: object 455 of the original, built here from code

    /// <summary>How long one light of the spell effect lasts, fading in and out (SpawnSpellEffect()).</summary>
    private const float SpellLightSeconds = 0.5f;

    /// <summary>Over how long the lights of the spell effect start, one after another: the user's choice, 5 December 2026.</summary>
    private const float SpellLightStagger = 0.75f;

    /// <summary>How many lights the spell effect has: the user's choice, 5 December 2026.</summary>
    private const int SpellLightCount = 15;

    /// <summary>The colours of the spell effect's lights, as the user saw them in the original: red, yellow, green and blue.</summary>
    private static readonly Color[] SpellLightColours =
    {
        new Color(1.0f, 0.3f, 0.25f), new Color(1.0f, 0.95f, 0.3f), new Color(0.3f, 1.0f, 0.45f), new Color(0.35f, 0.55f, 1.0f),
    };

    // One colour for each spell, the user's choice of 16 December 2026: the lights tell which spell took.
    public static readonly Color FearLights = new(1.0f, 1.0f, 1.0f);
    public static readonly Color ParalyzeLights = new(1.0f, 0.3f, 0.25f);
    public static readonly Color AllyLights = new(0.3f, 1.0f, 0.45f);
    public static readonly Color ConfusionLights = new(0.35f, 0.55f, 1.0f);

    private static Material spellLightMaterial;

    /// <summary>How many of the spell effect's lights always gather about the creature's head: the user's choice, 5 December 2026.</summary>
    private const int SpellLightsAtHead = 5;

    /// <summary>
    /// The size of each light, the same on every creature: the size a troll's had, the largest, the user's choice of 16
    /// December 2026. It was 6% of the creature's height between 5 and 15 cm, so on a small creature they could hardly be
    /// seen.
    /// </summary>
    private const float SpellLightSize = 0.15f;

    /// <summary>
    /// The sign that a spell has taken on a creature: fifteen small lights in the spell's colour (FearLights and the
    /// others; red, yellow, green and blue at random with none given), that
    /// come and go about its body, starting one after another within three quarters of a second: five about
    /// its head, three of the rest gathered close about its middle, the others over the body from the hips
    /// up, none at the feet (the user's numbers, tuned by eye on 5 December 2026; the original's lights, as
    /// he saw them, are about ten and start within 0.2 s). The original puts object 455, *a spell effect*
    /// (animation class 7, five frames of ANIMO.GR, 40-44), on the creature when Poison, Cause Fear,
    /// Paralyze, Confusion or Ally takes (UW.EXE 0x34c29, hit_critter_goal, and 0x34c98, sp_charm, SPELLS.C,
    /// through put_effect, EFFECT.C); the remake had no such effect, and the slot of this list it would have
    /// used was empty. The places come from the creature's mesh as it stands (SpellLightPlaces()), not from
    /// its capsule, which a goblin's hunched body sits forward of: lights inside the body are hidden, and
    /// more showed behind its back than in front. Built from code, the lights following the creature, so
    /// nothing in the assets changes: the material is a copy of the Name Enchantment effect's glow with a
    /// texture of its own (SpellLightMaterial()).
    /// </summary>
    public static void SpawnSpellEffect(Critter target, Color? colour = null)
    {
        if (sParticleSpawner == null || target == null)
        {
            return;
        }

        Material material = SpellLightMaterial();
        if (material == null)
        {
            return;
        }

        SpellLightPlaces(target, out Bounds body, out Bounds head, out _);

        GameObject effect = new GameObject("SpellEffect");
        effect.transform.SetParent(target.transform, false);

        // on the surface of the body's box and of a box a little larger than the head, where the mesh does not hide them
        int rest = SpellLightCount - SpellLightsAtHead;
        int gathered = rest / 3;
        float size = SpellLightSize;
        AddSpellLights(effect, rest - gathered, body.center, Vector3.Scale(body.size, new Vector3(1.0f, 0.95f, 1.0f)), size, material, colour);
        AddSpellLights(effect, gathered, body.center, Vector3.Scale(body.size, new Vector3(0.6f, 0.5f, 0.6f)), size, material, colour);
        AddSpellLights(effect, SpellLightsAtHead, head.center, Vector3.Scale(head.size, new Vector3(1.15f, 1.0f, 1.15f)), size, material, colour);

        Destroy(effect, SpellLightStagger + SpellLightSeconds + 0.2f);
    }

    /// <summary>
    /// How many of the lights of a lasting spell effect start each second in a cubic metre, and their size (AddLastingSpellEffect()):
    /// the user's choices of 29 December 2026, by eye beside the original's.
    /// </summary>
    private const float LastingLightsPerSecond = 54.0f;
    private const float LastingLightSize = 1.25f * SpellLightSize;

    /// <summary>
    /// The spell effect that stands in a place instead of on a creature (PlacedSpellEffect): the same lights, of the four
    /// colours, that come and go without end in a box of <paramref name="box"/> metres above the object's origin.
    /// </summary>
    public static void AddLastingSpellEffect(GameObject place, Vector3 box)
    {
        Material material = sParticleSpawner != null ? SpellLightMaterial() : null;
        if (material != null)
        {
            float perSecond = LastingLightsPerSecond * box.x * box.y * box.z;
            int most = Mathf.CeilToInt(perSecond * SpellLightSeconds) + 2;
            AddSpellLights(place, most, 0.5f * box.y * Vector3.up, box, LastingLightSize, material, null, perSecond);
        }
    }

    // A mesh the creature's skinned meshes are baked into, kept between casts.
    private static Mesh bakedSpellMesh;
    private static readonly List<Vector3> spellMeshPoints = new List<Vector3>();

    /// <summary>
    /// Where the spell effect's lights go, in the creature's own space: <paramref name="body"/> the box of its
    /// mesh between 30% and 90% of its height, <paramref name="head"/> the box of the top 15%, from its
    /// meshes as they stand this frame (a skinned mesh baked in its pose). With no mesh to read, the capsule's
    /// boxes.
    /// </summary>
    private static void SpellLightPlaces(Critter target, out Bounds body, out Bounds head, out float height)
    {
        Transform root = target.transform;
        spellMeshPoints.Clear();
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer)
            {
                continue;
            }

            Vector3[] vertices;
            Matrix4x4 toWorld;
            if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                bakedSpellMesh ??= new Mesh();
                // baked without the renderer's scale, in its position and rotation
                skinned.BakeMesh(bakedSpellMesh);
                vertices = bakedSpellMesh.vertices;
                toWorld = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
            }
            else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null
                     && filter.sharedMesh.isReadable)
            {
                vertices = filter.sharedMesh.vertices;
                toWorld = r.transform.localToWorldMatrix;
            }
            else
            {
                continue;
            }

            // a few thousand points are plenty
            int step = Mathf.Max(1, vertices.Length / 2000);
            for (int v = 0; v < vertices.Length; v += step)
            {
                spellMeshPoints.Add(root.InverseTransformPoint(toWorld.MultiplyPoint3x4(vertices[v])));
            }
        }

        CharacterController capsule = target.GetComponentInChildren<CharacterController>();
        float capsuleHeight = capsule != null ? capsule.height : 1.8f;
        float capsuleRadius = capsule != null ? capsule.radius : 0.4f;
        if (spellMeshPoints.Count < 8)
        {
            height = capsuleHeight;
            body = new Bounds(new Vector3(0.0f, 0.6f * height, 0.0f), new Vector3(2.0f * capsuleRadius, 0.6f * height, 2.0f * capsuleRadius));
            head = new Bounds(new Vector3(0.0f, 0.92f * height, 0.0f), new Vector3(capsuleRadius, 0.15f * height, capsuleRadius));
            return;
        }

        float bottom = float.MaxValue;
        float top = float.MinValue;
        foreach (Vector3 point in spellMeshPoints)
        {
            bottom = Mathf.Min(bottom, point.y);
            top = Mathf.Max(top, point.y);
        }
        height = Mathf.Max(top - bottom, 0.1f);

        body = BoxOfBand(bottom + 0.3f * height, bottom + 0.9f * height);
        head = BoxOfBand(top - 0.15f * height, top);
    }

    /// <summary>The box of the mesh points between two heights (SpellLightPlaces()).</summary>
    private static Bounds BoxOfBand(float low, float high)
    {
        bool any = false;
        Bounds box = default;
        foreach (Vector3 point in spellMeshPoints)
        {
            if (point.y < low || point.y > high)
            {
                continue;
            }
            if (!any)
            {
                box = new Bounds(point, Vector3.zero);
                any = true;
            }
            else
            {
                box.Encapsulate(point);
            }
        }

        if (!any)
        {
            box = new Bounds(new Vector3(0.0f, 0.5f * (low + high), 0.0f), Vector3.zero);
        }
        box.size = new Vector3(Mathf.Max(box.size.x, 0.1f), Mathf.Max(box.size.y, 0.05f), Mathf.Max(box.size.z, 0.1f));
        return box;
    }

    /// <summary>
    /// <paramref name="count"/> lights of the spell effect (SpawnSpellEffect()) on the surface of a box of
    /// <paramref name="scale"/> centred at <paramref name="centre"/>, in the creature's space, on a child
    /// object of their own: each once, or, with <paramref name="perSecond"/>, that many each second without end, anywhere in the box.
    /// </summary>
    private static void AddSpellLights(GameObject effect, int count, Vector3 centre, Vector3 scale, float size, Material material,
                                       Color? colour, float perSecond = 0.0f)
    {
        bool lasting = perSecond > 0.0f;
        GameObject group = new GameObject("SpellLights");
        group.transform.SetParent(effect.transform, false);
        group.transform.localPosition = centre;

        ParticleSystem lights = group.AddComponent<ParticleSystem>();
        lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = lights.main;
        main.duration = SpellLightStagger;
        main.loop = lasting;
        main.playOnAwake = lasting; // it starts again each time its level is entered
        main.startLifetime = SpellLightSeconds;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        // the box in the creature's units, the lights in metres
        main.scalingMode = ParticleSystemScalingMode.Shape;

        // one of the four colours each, not a blend: a fixed gradient picked at random
        Gradient colours = new Gradient();
        colours.mode = GradientMode.Fixed;
        GradientColorKey[] keys = new GradientColorKey[SpellLightColours.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = new GradientColorKey(SpellLightColours[i], (i + 1) / (float)keys.Length);
        }
        colours.SetKeys(keys, new[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) });
        main.startColor = colour.HasValue
            ? new ParticleSystem.MinMaxGradient(colour.Value)
            : new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };

        // the lights start one at a time, at random within the stagger
        ParticleSystem.EmissionModule emission = lights.emission;
        emission.rateOverTime = perSecond;
        ParticleSystem.Burst[] bursts = new ParticleSystem.Burst[lasting ? 0 : count];
        for (int i = 0; i < bursts.Length; i++)
        {
            bursts[i] = new ParticleSystem.Burst(Random.Range(0.0f, SpellLightStagger), 1);
        }
        emission.SetBursts(bursts);

        ParticleSystem.ShapeModule shape = lights.shape;
        shape.shapeType = lasting ? ParticleSystemShapeType.Box : ParticleSystemShapeType.BoxShell;
        shape.scale = scale;

        // fading in and out
        ParticleSystem.ColorOverLifetimeModule fade = lights.colorOverLifetime;
        fade.enabled = true;
        Gradient alpha = new Gradient();
        alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
            new[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(1.0f, 0.35f), new GradientAlphaKey(1.0f, 0.6f), new GradientAlphaKey(0.0f, 1.0f) });
        fade.color = new ParticleSystem.MinMaxGradient(alpha);

        ParticleSystemRenderer renderer = group.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;

        lights.Play();
    }

    /// <summary>
    /// The spell effect's material: a copy of the first particle material of the Name Enchantment effect,
    /// its texture replaced by a small soft light with a cross of rays, drawn here, white so that each
    /// light's colour shows. Made once.
    /// </summary>
    private static Material SpellLightMaterial()
    {
        if (spellLightMaterial != null)
        {
            return spellLightMaterial;
        }

        int index = (int)EParticleType.MagicNameEnchantment;
        GameObject blueprint = sParticleSpawner.particleBlueprints != null && index < sParticleSpawner.particleBlueprints.Length
            ? sParticleSpawner.particleBlueprints[index] : null;
        Material source = null;
        if (blueprint != null)
        {
            foreach (ParticleSystemRenderer r in blueprint.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r.sharedMaterial != null && r.sharedMaterial.name.Contains("glow"))
                {
                    source = r.sharedMaterial;
                    break;
                }
            }
        }
        if (source == null)
        {
            return null;
        }

        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SpellLight" };
        Color32[] pixels = new Color32[size * size];
        float half = 0.5f * (size - 1);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - half) / half;
                float dy = Mathf.Abs(y - half) / half;
                float dot = Mathf.Clamp01(1.0f - Mathf.Sqrt(dx * dx + dy * dy) * 1.6f);
                float ray = Mathf.Max(Mathf.Clamp01(1.0f - dx) * Mathf.Clamp01(1.0f - dy * 8.0f),
                                      Mathf.Clamp01(1.0f - dy) * Mathf.Clamp01(1.0f - dx * 8.0f));
                float a = Mathf.Clamp01(Mathf.Max(dot * dot * 1.5f, ray * 0.8f));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255.0f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();

        spellLightMaterial = new Material(source) { name = "SpellLight", mainTexture = texture };
        return spellLightMaterial;
    }
}
