using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The lights the world gives off besides the player's own: the light a human carries (CarriedLight), the
/// torches on the walls beside banners and standards (orbs beside the seers' standards), and the faint glow of
/// the glowing rocks. It flickers the flames and decides which lights cast shadows, as OPTIONS, DISPLAY, Shadows
/// says: none; the player's own light only; or all of them within ten tiles of him.
/// </summary>
/// <remarks>
/// Ours, asked by the user on 13 December 2026 (mod 2310): the original lights the scene from the player's light
/// alone (FixPlayerEquips, PLAYDATA.C, UW.EXE 0x7e444; set_light, LIGHTING.C, UW.EXE 0x81010), and the dungeon it
/// shows is inhabited by people who could not see a step without one. The campfires and the lava already give
/// light in the remake, Kweepa's additions; this goes on from there.
/// </remarks>
public class DynamicLights : MonoBehaviour
{
    /// <summary>Which lights cast shadows: the setting Shadows (DISPLAY).</summary>
    public enum EShadows
    {
        Off,
        Player,     // the player's own light only
        All
    }

    public const string ShadowsKey = "Options_Shadows";
    public const EShadows DefaultShadows = EShadows.All;
    public static readonly string[] ShadowsNames = { "Off", "Your light", "All" };

    /// <summary>
    /// The setting, a place in <see cref="ShadowsNames"/>. A setting of three values rather than the reach in tiles the
    /// first builds had (the user, 13 December 2026): on a weaker machine, a Steam Deck say, they can be turned off, or
    /// kept for the player's light alone, which costs one light; how far is no choice a player needs to make.
    /// </summary>
    public static EShadows Shadows => (EShadows)Mathf.Clamp(PlayerPrefs.GetInt(ShadowsKey, (int)DefaultShadows), 0, 2);

    /// <summary>
    /// How near the player a light casts shadows at All, in tiles. Ten: the frame rate measured on the user's PC
    /// (SELFTEST.md, the lights suite) lost 1-3% at 10 tiles except where a crowd of lit humans stood round him.
    /// </summary>
    private const int ShadowReachTiles = 10;

    /// <summary>The kinds of light, each with its own reach, brightness, colour and flicker.</summary>
    public enum EKind
    {
        Candle,
        Torch,
        Lantern,
        Glow,       // a mage's Light spell
        WallTorch,
        WallOrb,    // beside the seers' standards
        Zanium      // a glowing rock
    }

    private struct Look
    {
        public float range;
        public float intensity;
        public float flicker;   // the lowest fraction of the intensity a flicker reaches; 1 for a steady light
        public Color color;

        public Look(float range, float intensity, float flicker, Color color)
        {
            this.range = range;
            this.intensity = intensity;
            this.flicker = flicker;
            this.color = color;
        }
    }

    // Ranges in metres, a tile being 3. A carried light reaches less than the same light in the player's hands
    // (FlickerLight: candle 15, torch 20, lantern 25, each split over two lights), so that a lit creature is a
    // pool of light seen from afar rather than a second player.
    private static readonly Color flame = new Color(1.0f, 0.82f, 0.6f);

    private static Look LookOf(EKind kind)
    {
        return kind switch
        {
            EKind.Candle => new Look(7.0f, 0.9f, 0.85f, flame),
            EKind.Torch => new Look(12.0f, 1.3f, 0.8f, flame),
            EKind.Lantern => new Look(15.0f, 1.5f, 0.95f, new Color(1.0f, 0.88f, 0.7f)),
            EKind.Glow => new Look(12.0f, 1.2f, 0.97f, new Color(0.8f, 0.88f, 1.0f)),
            EKind.WallTorch => new Look(10.0f, 1.3f, 0.8f, flame),
            EKind.WallOrb => new Look(10.0f, 1.2f, 1.0f, new Color(0.95f, 0.97f, 1.0f)),
            _ => new Look(4.5f, 0.5f, 1.0f, new Color(0.55f, 0.8f, 1.0f)),
        };
    }

    /// <summary>Soft shadows: hard ones at this resolution are jagged (the user, 13 December 2026).</summary>
    public const LightShadows ShadowType = LightShadows.Soft;

    /// <summary>
    /// The shadow map and its biases, the same for every light here and the player's. At low resolution with a normal
    /// bias of 0.4 a giant rat, the humans' limbs and level 1's slim pillars left no shadow (the user, 13 December
    /// 2026): the bias pulls a caster in along its normals by a share of a texel, and a texel of a low cube map is wide.
    /// </summary>
    public static void ShadowSettings(Light light)
    {
        light.shadowResolution = LightShadowResolution.Medium;
        light.shadowStrength = 0.9f;
        light.shadowBias = 0.03f;
        light.shadowNormalBias = 0.1f;
        light.shadowNearPlane = 0.2f;
    }

    private class Entry
    {
        public Light light;
        public float intensity;
        public float flicker;
        public float nextFlicker;
        public bool castsShadows;
    }

    private static DynamicLights sInstance;
    private readonly List<Entry> entries = new List<Entry>();
    private static readonly List<GameObject> wallLights = new List<GameObject>();

    // What the quality level said before the first light here asked for shadows, put back at Off.
    private static ShadowQuality? qualityShadows;
    private float nextShadowPass;

    private static DynamicLights Instance
    {
        get
        {
            if (sInstance == null)
            {
                sInstance = new GameObject("DynamicLights").AddComponent<DynamicLights>();
            }
            return sInstance;
        }
    }

    /// <summary>
    /// The shadows of the player's own light: on while Shadows is not Off and he carries a light or has cast one,
    /// off in the dark and under Night Vision, which lights nothing (the user, 13 December 2026). Asked every frame by
    /// FlickerLight, it keeps this object alive, which turns the quality level's shadows on and off.
    /// </summary>
    public static LightShadows PlayerShadows()
    {
        return Instance != null && Shadows != EShadows.Off && PlayerHasLight() ? ShadowType : LightShadows.None;
    }

    private static bool PlayerHasLight()
    {
        Magic magic = Magic.sMagic;
        if (magic != null && magic.IsSpellActive(Magic.ESpell.NightVision))
        {
            return false;
        }
        if (magic != null && (magic.IsSpellActive(Magic.ESpell.Light) || magic.IsSpellActive(Magic.ESpell.Daylight)))
        {
            return true;
        }
        if (Inventory.sInv == null)
        {
            return false;
        }

        float range = 0.0f, intensity = 0.0f, flicker = 1.0f;
        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            UUObject obj = Inventory.sInv.invSlotContents[(int)slot];
            if (obj != null)
            {
                obj.GetLightProps(ref range, ref intensity, ref flicker);
            }
        }
        return range > 0.0f;
    }

    /// <summary>Adds a point light of this kind to the object, at its own position; it flickers if a flame.</summary>
    public static Light AddLight(GameObject holder, EKind kind)
    {
        Look look = LookOf(kind);
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = look.range;
        light.intensity = look.intensity;
        light.color = look.color;
        light.shadows = LightShadows.None;
        ShadowSettings(light);
        // The glowing rocks' glow casts none: 54 of them within ten tiles on level 5 cost 12% of the frames at All, for
        // lights too faint to show a shadow (the suite's run of 13 December 2026, 23:41; the user's choice the next day).
        Instance.entries.Add(new Entry
        {
            light = light, intensity = look.intensity, flicker = look.flicker, castsShadows = kind != EKind.Zanium
        });
        return light;
    }

    private void Update()
    {
        bool shadowPass = Time.unscaledTime >= nextShadowPass;
        if (shadowPass)
        {
            nextShadowPass = Time.unscaledTime + 0.25f;
        }

        EShadows setting = Shadows;
        SetQualityShadows(setting != EShadows.Off);
        int reach = setting == EShadows.All ? ShadowReachTiles : 0;
        float reachSqr = reach * LevelLoader.xzScale * reach * LevelLoader.xzScale;
        Vector3 eye = PlayerObject.Player != null ? PlayerObject.Player.transform.position : Vector3.zero;

        for (int i = entries.Count - 1; i >= 0; --i)
        {
            Entry e = entries[i];
            if (e.light == null)
            {
                entries.RemoveAt(i);
                continue;
            }
            if (!e.light.isActiveAndEnabled)
            {
                continue;
            }

            if (e.flicker < 1.0f && Time.time >= e.nextFlicker)
            {
                e.light.intensity = Random.Range(e.flicker, 1.0f) * e.intensity;
                e.nextFlicker = Time.time + Random.Range(0.02f, 0.1f);
            }

            if (shadowPass)
            {
                bool near = e.castsShadows && reach > 0 && PlayerObject.Player != null
                    && (e.light.transform.position - eye).sqrMagnitude <= reachSqr;
                e.light.shadows = near ? ShadowType : LightShadows.None;
            }
        }
    }

    // The default quality level, Fantastic, has shadows off: nothing in the game cast one before this mod. They are
    // turned on only while a light may cast them, and the quality level's own value comes back at Off.
    private static void SetQualityShadows(bool on)
    {
        if (on)
        {
            qualityShadows ??= QualitySettings.shadows;
            if (QualitySettings.shadows != ShadowQuality.All)
            {
                QualitySettings.shadows = ShadowQuality.All;
            }
        }
        else if (qualityShadows.HasValue)
        {
            QualitySettings.shadows = qualityShadows.Value;
            qualityShadows = null;
        }
    }

    private void OnDestroy()
    {
        if (sInstance == this)
        {
            sInstance = null;
            SetQualityShadows(false);
        }
    }

    // ---------------------------------------------------------------- shapes from the objects' prefabs

    /// <summary>
    /// The meshes of an object's prefab, copied under an inactive template with no object behind them and casting no
    /// shadow (a light is inside or beside them), with the points of their vertices in the template's space.
    /// </summary>
    public class Shape
    {
        public GameObject template;
        public List<Vector3> points;

        /// <summary>The box of the points turned by <paramref name="rotation"/>.</summary>
        public void Bounds(Quaternion rotation, out Vector3 min, out Vector3 max)
        {
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
            foreach (Vector3 p in points)
            {
                Vector3 q = rotation * p;
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
        }

        /// <summary>
        /// The turn that points the wider end of the shape's longest axis (a torch's head, a spike's head) along
        /// <paramref name="dir"/>.
        /// </summary>
        public Quaternion WideEndTo(Vector3 dir)
        {
            Bounds(Quaternion.identity, out Vector3 min, out Vector3 max);
            Vector3 size = max - min;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 centre = 0.5f * (min + max);
            float low = min[axis] + 0.25f * size[axis], high = max[axis] - 0.25f * size[axis];
            float lowSpread = 0.0f, highSpread = 0.0f;
            int lowCount = 0, highCount = 0;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - centre;
                d[axis] = 0.0f;
                if (p[axis] <= low)
                {
                    lowSpread += d.magnitude;
                    ++lowCount;
                }
                else if (p[axis] >= high)
                {
                    highSpread += d.magnitude;
                    ++highCount;
                }
            }

            bool wideHigh = highCount == 0 || lowCount == 0 || highSpread / highCount >= lowSpread / lowCount;
            Vector3 end = Vector3.zero;
            end[axis] = wideHigh ? 1.0f : -1.0f;
            return Quaternion.FromToRotation(end, dir);
        }

        /// <summary>
        /// The middle of the shape at a height, after <paramref name="rotation"/>: the mean of its points within 3% of
        /// its height of that level, in x and z. A torch's shaft is not in the middle of its box, which its head widens
        /// to one side: 4 cm off at a third of its length.
        /// </summary>
        public Vector3 AxisCentre(Quaternion rotation, float y)
        {
            Bounds(rotation, out Vector3 min, out Vector3 max);
            float slab = 0.03f * (max.y - min.y);
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Vector3 p in points)
            {
                Vector3 q = rotation * p;
                if (Mathf.Abs(q.y - y) <= slab)
                {
                    sum += q;
                    n++;
                }
            }
            Vector3 c = n > 0 ? sum / n : 0.5f * (min + max);
            return new Vector3(c.x, y, c.z);
        }

        /// <summary>The turn that puts the shape's shortest axis (a ring's hole) along <paramref name="dir"/>.</summary>
        public Quaternion ThinAxisTo(Vector3 dir)
        {
            Bounds(Quaternion.identity, out Vector3 min, out Vector3 max);
            Vector3 size = max - min;
            int axis = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            Vector3 a = Vector3.zero;
            a[axis] = 1.0f;
            return Quaternion.FromToRotation(a, dir);
        }

        /// <summary>A copy of the template under <paramref name="parent"/>, active, turned and scaled.</summary>
        public GameObject Place(Transform parent, Vector3 localPosition, Quaternion localRotation, float scale = 1.0f)
        {
            return Place(parent, localPosition, localRotation, Vector3.one * scale);
        }

        /// <summary>The same, stretched along the copy's own axes.</summary>
        public GameObject Place(Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 scale)
        {
            GameObject copy = Instantiate(template, parent);
            copy.transform.localPosition = localPosition;
            copy.transform.localRotation = localRotation;
            copy.transform.localScale = scale;
            copy.SetActive(true);
            return copy;
        }
    }

    private static readonly Dictionary<EObjectType, Shape> shapes = new Dictionary<EObjectType, Shape>();
    private static GameObject flamesTemplate;

    /// <summary>The shape of an object's prefab, built once; null if the type has no model.</summary>
    public static Shape GetShape(EObjectType type)
    {
        if (shapes.TryGetValue(type, out Shape cached))
        {
            return cached;
        }

        LevelLoader loader = LevelLoader.sLevelLoader;
        GameObject prefab = loader != null && loader.objectModelMap != null ? loader.objectModelMap.objects[(int)type] : null;
        Shape shape = prefab != null ? BuildShape(prefab, type.ToString()) : null;
        shapes[type] = shape;
        return shape;
    }

    private static Shape BuildShape(GameObject prefab, string name)
    {
        GameObject root = new GameObject("LightShape_" + name);
        root.SetActive(false);
        DontDestroyOnLoad(root);

        Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
        List<Vector3> points = new List<Vector3>();
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null)
            {
                continue;
            }

            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            GameObject part = new GameObject(mf.name);
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            part.transform.localScale = m.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer r = part.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;

            Mesh mesh = mf.sharedMesh;
            if (mesh.isReadable)
            {
                foreach (Vector3 v in mesh.vertices)
                {
                    points.Add(m.MultiplyPoint3x4(v));
                }
            }
            else
            {
                Bounds b = mesh.bounds;
                for (int i = 0; i < 8; ++i)
                {
                    Vector3 c = new Vector3((i & 1) != 0 ? b.max.x : b.min.x, (i & 2) != 0 ? b.max.y : b.min.y,
                        (i & 4) != 0 ? b.max.z : b.min.z);
                    points.Add(m.MultiplyPoint3x4(c));
                }
            }
        }

        if (points.Count == 0)
        {
            Destroy(root);
            return null;
        }
        return new Shape { template = root, points = points };
    }

    /// <summary>
    /// A torch's flames: the campfire's at this share of their size for a torch of its full size, started this far
    /// below the top of the shaft so that they wrap its head (the user, 13 December 2026: wider, round the top 7 cm).
    /// </summary>
    public const float TorchFlameScale = 0.24f;
    public const float TorchFlameDrop = 0.07f;

    /// <summary>
    /// The torch's flames drawn this much taller, and this much wider (the user, 13 December 2026: too short; 1.25 and
    /// 1.1 too wide).
    /// </summary>
    public const float TorchFlameTaller = 1.8f;
    public const float TorchFlameWider = 0.8f;

    /// <summary>A small copy of the campfire's flames, for the head of a torch or the wick of a candle.</summary>
    public static GameObject MakeFlames(Transform parent, Vector3 localPosition, float scale, float taller = 1.0f, float wider = 1.0f)
    {
        if (flamesTemplate == null)
        {
            LevelLoader loader = LevelLoader.sLevelLoader;
            GameObject campfire = loader != null && loader.objectModelMap != null
                ? loader.objectModelMap.objects[(int)EObjectType.Campfire] : null;
            Transform flames = campfire != null ? Utils.FindDeepChild(campfire.transform, "Flames Particle System") : null;
            if (flames == null)
            {
                return null;
            }
            flamesTemplate = flames.gameObject;
        }

        GameObject copy = Instantiate(flamesTemplate, parent);
        copy.transform.localPosition = localPosition;
        copy.transform.rotation = flamesTemplate.transform.rotation;
        // Stretched along whichever of its own axes points up, and widened along the other two: the campfire's flames
        // fly in the system's own space, so the stretch lengthens them as it lengthens the cone they leave.
        Vector3 up = copy.transform.InverseTransformDirection(Vector3.up);
        up = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
        int axis = up.x >= up.y && up.x >= up.z ? 0 : up.y >= up.z ? 1 : 2;
        Vector3 stretch = Vector3.one * wider;
        stretch[axis] = taller;
        copy.transform.localScale = Vector3.Scale(flamesTemplate.transform.localScale * scale, stretch);
        foreach (ParticleSystem ps in copy.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        return copy;
    }

    // ---------------------------------------------------------------- the fixed lights

    /// <summary>A faint glow on a glowing rock lying in the world, as its name says it gives.</summary>
    public static void AddZaniumGlow(GameObject rock)
    {
        if (rock.transform.Find("ZaniumGlow") != null)
        {
            return;
        }

        GameObject glow = new GameObject("ZaniumGlow");
        glow.transform.SetParent(rock.transform, false);
        glow.transform.localPosition = new Vector3(0.0f, 0.3f, 0.0f);
        AddLight(glow, EKind.Zanium);
    }

    /// <summary>
    /// Lights on the walls of the loaded level, a pair on each wall that shows a banner, a standard or a tapestry:
    /// the halls of the people who live down here. Torches in iron rings; beside the seers' standards, and on all of
    /// level 6, orbs on their stands. No wall texture of the original shows a sconce, so these are where a wall says
    /// someone lives (PORTING_NOTES.md section 364).
    /// </summary>
    public static void CreateWallLights()
    {
        ClearWallLights();
        // none after Armageddon, which takes every object (Magic.SweepAfterArmageddon())
        if (PlayerData.sData != null && PlayerData.sData.armageddon)
        {
            return;
        }

        LevelLoader loader = LevelLoader.sLevelLoader;
        Level level = loader.levels[loader.loadedLevel];
        if (level == null)
        {
            return;
        }

        int[,] sides = { { -1, 0 }, { 1, 0 }, { 0, -1 }, { 0, 1 } };
        for (int y = 1; y < 63; ++y)
        {
            for (int x = 1; x < 63; ++x)
            {
                Tile t = level.tiles[x, y];
                if (t.type != 1 || t.floorHeight >= 15)
                {
                    continue;
                }
                string wall = WallName(level.walls[t.wallTexture]);
                if (!IsHallWall(wall))
                {
                    continue;
                }
                // the seers' own standards, and every hall of level 6, the mages' level (the user, 13 December 2026)
                bool orbs = wall.Contains("seers") || loader.loadedLevel == 6;

                for (int s = 0; s < 4; ++s)
                {
                    int dx = sides[s, 0], dy = sides[s, 1];
                    if (level.tiles[x + dx, y + dy].type != 0)
                    {
                        continue;
                    }

                    Vector3 wallCentre = new Vector3((x + 0.5f + 0.5f * dx) * LevelLoader.xzScale,
                        t.floorHeight * LevelLoader.yScale, (y + 0.5f + 0.5f * dy) * LevelLoader.xzScale);
                    Vector3 inward = new Vector3(-dx, 0.0f, -dy);
                    Vector3 along = new Vector3(-dy, 0.0f, dx);
                    foreach (float side in new[] { -1.0f, 1.0f })
                    {
                        Vector3 at = wallCentre + side * 1.05f * along + 1.8f * Vector3.up;
                        GameObject made = orbs ? MakeWallOrb(at, inward) : MakeWallTorch(at, inward);
                        if (made != null)
                        {
                            wallLights.Add(made);
                        }
                    }
                }
            }
        }
    }

    private static readonly string[] hallWords = { "banner", "standard", "tapestry" };

    private static string WallName(int wallTextureIndex)
    {
        return StringLoader.GetString(10, wallTextureIndex)?.ToLowerInvariant() ?? "";
    }

    private static bool IsHallWall(string name)
    {
        foreach (string word in hallWords)
        {
            if (name.Contains(word))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// A torch in an iron ring on an iron arm, the arm a spike driven into the wall, the ring the iron ring's model:
    /// the torch leans out a little, held at a third of its length. <paramref name="wallPoint"/> is on the wall.
    /// </summary>
    private static GameObject MakeWallTorch(Vector3 wallPoint, Vector3 inward)
    {
        Shape torch = GetShape(EObjectType.Torch);
        if (torch == null)
        {
            return null;
        }

        GameObject holder = new GameObject("WallTorch");
        holder.transform.SetPositionAndRotation(wallPoint, Quaternion.LookRotation(inward));
        // in the holder's space +z leaves the wall, +y is up
        const float armLength = 0.13f;
        Vector3 ringAt = new Vector3(0.0f, 0.0f, armLength);

        // the torch, head up, leaning 15 degrees out of the wall, its grip in the ring
        Quaternion lean = Quaternion.AngleAxis(15.0f, Vector3.right);
        Quaternion up = torch.WideEndTo(Vector3.up);
        torch.Bounds(up, out Vector3 min, out Vector3 max);
        // the ring round the shaft's own middle (the user, 13 December 2026: 2 cm off it)
        Vector3 grip = torch.AxisCentre(up, min.y + (max.y - min.y) / 3.0f);
        Vector3 top = torch.AxisCentre(up, max.y - 0.05f * (max.y - min.y));
        top.y = max.y;
        Quaternion torchTurn = lean * up;
        Vector3 torchAt = ringAt - lean * grip;
        torch.Place(holder.transform, torchAt, torchTurn);
        float width = Mathf.Max(max.x - min.x, max.z - min.z);

        // the ring around it, flat, round the shaft (at 1.6 times the torch's widest it was too big: 55% of that)
        Shape ring = GetShape(EObjectType.IronRing);
        if (ring != null)
        {
            Quaternion flat = ring.ThinAxisTo(Vector3.up);
            ring.Bounds(flat, out Vector3 rmin, out Vector3 rmax);
            float across = Mathf.Max(rmax.x - rmin.x, rmax.z - rmin.z);
            float scale = across > 0.0001f ? 0.88f * width / across : 1.0f;
            Vector3 rcentre = 0.5f * (rmin + rmax) * scale;
            // 4 cm to the left of someone facing the wall, +x here (the user, 13 December 2026)
            ring.Place(holder.transform, ringAt + new Vector3(0.04f, 0.0f, 0.0f) - rcentre, flat, scale);
        }

        // the arm, a spike from the wall to the ring, its point in the wall
        Shape spike = GetShape(EObjectType.Spike);
        if (spike != null)
        {
            Quaternion outward = spike.WideEndTo(Vector3.forward);
            spike.Bounds(outward, out Vector3 smin, out Vector3 smax);
            float length = smax.z - smin.z;
            float scale = length > 0.0001f ? (armLength + 0.03f) / length : 1.0f;
            Vector3 point = new Vector3(0.5f * (smin.x + smax.x), 0.5f * (smin.y + smax.y), smin.z) * scale;
            spike.Place(holder.transform, new Vector3(0.0f, 0.0f, -0.03f) - point, outward, scale);
        }

        Vector3 flameAt = torchAt + lean * top;
        MakeFlames(holder.transform, flameAt - lean * new Vector3(0.0f, TorchFlameDrop, 0.0f), TorchFlameScale, TorchFlameTaller,
            TorchFlameWider);
        GameObject lightObj = new GameObject("Light");
        lightObj.transform.SetParent(holder.transform, false);
        lightObj.transform.localPosition = flameAt + new Vector3(0.0f, 0.1f, 0.0f);
        AddLight(lightObj, EKind.WallTorch);
        return holder;
    }

    private static Material orbWhite;

    /// <summary>
    /// The orb of the first level on its stand, the stand's foot flat on the wall and the orb standing out of it, the
    /// orb white and glowing (the user's choice, 13 December 2026, for the seers' halls).
    /// </summary>
    private static GameObject MakeWallOrb(Vector3 wallPoint, Vector3 inward)
    {
        Shape orb = GetShape(EObjectType.Orb);
        if (orb == null)
        {
            return null;
        }

        GameObject holder = new GameObject("WallOrb");
        holder.transform.SetPositionAndRotation(wallPoint, Quaternion.LookRotation(inward));
        // the model's up out of the wall, its foot on the wall
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
        orb.Bounds(turn, out Vector3 min, out Vector3 max);
        Vector3 foot = new Vector3(0.5f * (min.x + max.x), 0.5f * (min.y + max.y), min.z);
        GameObject copy = orb.Place(holder.transform, new Vector3(0.0f, 0.0f, 0.01f) - foot, turn);
        Vector3? sphere = WhitenOrb(copy);

        GameObject lightObj = new GameObject("Light");
        lightObj.transform.SetParent(holder.transform, false);
        // in the sphere, a little out of it so that it lights the wall round the stand too
        lightObj.transform.localPosition = sphere.HasValue
            ? holder.transform.InverseTransformPoint(sphere.Value) + new Vector3(0.0f, 0.0f, 0.12f)
            : new Vector3(0.0f, 0.0f, 0.01f + 0.7f * (max.z - min.z));
        AddLight(lightObj, EKind.WallOrb);
        return holder;
    }

    // The sphere's triangles are those its texture paints blue (T_279_an_orb_D.png: the sphere blue, the stand gold),
    // moved to a submesh of their own, white. The first version cut the picture with a rectangle, u below 0.62 and v
    // below 0.68, and whitened one half (the user, 13 December 2026: the white below, a step on one side): half the
    // sphere's UVs run from 1 to 1.6, the texture repeating, and three of its quads on the edge reach u 0.66. Read
    // in the model's FBX, 106 polygons of 620 are the sphere, 10 to 13 cm from its centre.
    private static readonly Dictionary<Mesh, Mesh> whitened = new Dictionary<Mesh, Mesh>();
    private static readonly Dictionary<Mesh, Vector3> sphereCentres = new Dictionary<Mesh, Vector3>();

    /// <summary>Whitens the orb's sphere; the sphere's centre in the world, if one was found.</summary>
    private static Vector3? WhitenOrb(GameObject orb)
    {
        Vector3? centre = null;
        if (orbWhite == null)
        {
            orbWhite = new Material(Shader.Find("Standard"));
            orbWhite.color = Color.white;
            orbWhite.EnableKeyword("_EMISSION");
            orbWhite.SetColor("_EmissionColor", new Color(0.8f, 0.82f, 0.85f));
        }

        foreach (MeshFilter mf in orb.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable)
            {
                continue;
            }
            MeshRenderer r = mf.GetComponent<MeshRenderer>();
            Material stand = r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : orbWhite;
            if (!whitened.TryGetValue(mesh, out Mesh split))
            {
                split = SplitSphere(mesh, stand != null ? stand.mainTexture as Texture2D : null, out Vector3 c);
                whitened[mesh] = split;
                sphereCentres[mesh] = c;
            }
            if (split == null)
            {
                continue;
            }
            mf.sharedMesh = split;
            r.sharedMaterials = new[] { stand, orbWhite };
            centre = mf.transform.TransformPoint(sphereCentres[mesh]);
        }
        return centre;
    }

    private static Mesh SplitSphere(Mesh mesh, Texture2D picture, out Vector3 centre)
    {
        centre = Vector3.zero;
        Vector2[] uv = mesh.uv;
        Vector3[] vertices = mesh.vertices;
        int[] tris = mesh.triangles;
        if (uv == null || uv.Length == 0)
        {
            return null;
        }

        Color[] pixels = picture != null ? UiScale.ReadPixels(picture) : null;
        List<int> standTris = new List<int>(), sphereTris = new List<int>();
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int i = 0; i + 2 < tris.Length; i += 3)
        {
            Vector2 c = (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3.0f;
            c = new Vector2(c.x - Mathf.Floor(c.x), c.y - Mathf.Floor(c.y));
            bool blue;
            if (pixels != null)
            {
                int x = Mathf.Clamp((int)(c.x * picture.width), 0, picture.width - 1);
                int y = Mathf.Clamp((int)(c.y * picture.height), 0, picture.height - 1);
                Color p = pixels[y * picture.width + x];
                blue = p.b > p.r + 0.08f;
            }
            else
            {
                blue = c.x < 0.66f && c.y < 0.68f;
            }
            List<int> to = blue ? sphereTris : standTris;
            for (int k = 0; k < 3; ++k)
            {
                to.Add(tris[i + k]);
                if (blue)
                {
                    min = Vector3.Min(min, vertices[tris[i + k]]);
                    max = Vector3.Max(max, vertices[tris[i + k]]);
                }
            }
        }
        if (sphereTris.Count == 0)
        {
            return null;
        }

        centre = 0.5f * (min + max);
        Mesh split = Instantiate(mesh);
        split.subMeshCount = 2;
        split.SetTriangles(standTris, 0);
        split.SetTriangles(sphereTris, 1);
        return split;
    }

    // ---------------------------------------------------------------- the glow of a mage's staff

    private static Mesh haloMesh;
    private static Material haloMaterial;
    private static Material coreMaterial;

    /// <summary>
    /// A glow that can be seen at the head of a mage's staff (the user, 13 December 2026): a small white-blue core and
    /// a soft halo round it, the halo a quad the caller turns to the camera, drawn with the campfire flames' own
    /// material over a round texture made here.
    /// </summary>
    public static GameObject MakeGlow(Transform parent, Color color, out Transform halo)
    {
        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(parent, false);

        if (coreMaterial == null)
        {
            coreMaterial = new Material(Shader.Find("Standard"));
            coreMaterial.color = color;
            coreMaterial.EnableKeyword("_EMISSION");
            coreMaterial.SetColor("_EmissionColor", color * 1.5f);
        }
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(core.GetComponent<Collider>());
        core.name = "Core";
        core.transform.SetParent(glow.transform, false);
        core.transform.localScale = Vector3.one * 0.05f;
        MeshRenderer coreRenderer = core.GetComponent<MeshRenderer>();
        coreRenderer.sharedMaterial = coreMaterial;
        coreRenderer.shadowCastingMode = ShadowCastingMode.Off;

        halo = null;
        if (haloMaterial == null)
        {
            LevelLoader loader = LevelLoader.sLevelLoader;
            GameObject campfire = loader != null && loader.objectModelMap != null
                ? loader.objectModelMap.objects[(int)EObjectType.Campfire] : null;
            ParticleSystemRenderer flames = campfire != null ? campfire.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
            if (flames == null || flames.sharedMaterial == null)
            {
                return glow;
            }
            haloMaterial = new Material(flames.sharedMaterial) { mainTexture = RoundTexture() };
            haloMaterial.SetColor("_Color", color);
            haloMaterial.SetColor("_TintColor", color * 0.5f);
        }
        if (haloMesh == null)
        {
            haloMesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0)
                },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
        }
        GameObject quad = new GameObject("Halo");
        quad.transform.SetParent(glow.transform, false);
        quad.transform.localScale = Vector3.one * 0.35f;
        quad.AddComponent<MeshFilter>().sharedMesh = haloMesh;
        MeshRenderer haloRenderer = quad.AddComponent<MeshRenderer>();
        haloRenderer.sharedMaterial = haloMaterial;
        haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
        haloRenderer.receiveShadows = false;
        halo = quad.transform;
        return glow;
    }

    private static Texture2D RoundTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; ++y)
        {
            for (int x = 0; x < size; ++x)
            {
                float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                float a = Mathf.Clamp01(1.0f - d);
                a *= a;
                pixels[y * size + x] = new Color(a, a, a, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    public static void ClearWallLights()
    {
        foreach (GameObject made in wallLights)
        {
            if (made != null)
            {
                Destroy(made);
            }
        }
        wallLights.Clear();
    }
}
