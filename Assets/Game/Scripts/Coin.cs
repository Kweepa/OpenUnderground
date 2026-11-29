using System.Collections.Generic;
using UnityEngine;

public class Coin : UUObject
{
    private int cachedQuantity;

    public GameObject singleCoin;
    public GameObject multipleCoins;

    // One silver copy per source texture, made the first time it is asked for and kept for the rest
    // of the session: the two icons, and the one the coin models share.
    private static readonly Dictionary<Texture2D, Texture2D> silverTextures = new Dictionary<Texture2D, Texture2D>();

    // One silver copy per source material, for the models lying in the world.
    private static readonly Dictionary<Material, Material> silverMaterials = new Dictionary<Material, Material>();

    private bool modelSilvered;

    /// <summary>
    /// The icon for this pile, by its count as the pile lying in the world (CountStep()): one, two or three coins, a
    /// heap of 8 for 4 to 12, of 16 for 13 to 20, and from 21 the original's heap. A common coin gets a silver copy.
    /// </summary>
    /// <remarks>
    /// The original draws each kind with its own picture whatever the count (OBJECTS.GR 160, a heap, for the common
    /// coin; 161, one coin seen as a small lump, for the gold coin). Here the icon follows the count: the coins and
    /// heaps below are drawn for this game, and the largest piles show the original's heap. Silver is the obvious
    /// answer to which pile is which, and the original has no picture of it, so it is made at run time from the
    /// picture already in memory: nothing new is shipped but the pixels below.
    /// </remarks>
    public override Texture2D GetInventoryTex()
    {
        int step = CountStep(quantity);
        Texture2D tex = step == CountSteps - 1 ? DataLoader.sDataLoader.objTex[160] : CoinsIcon(step);
        return type == EObjectType.GoldCoin ? tex : Silvered(tex);
    }

    // How a pile is shown, in the pack and in the world: 1, 2, 3 coins, 4-12, 13-20, 21 and more.
    private const int CountSteps = 6;

    private static int CountStep(int count)
    {
        return count <= 3 ? Mathf.Max(count, 1) - 1 : count <= 12 ? 3 : count <= 20 ? 4 : 5;
    }

    // The icons' pixels, drawn by unbroken75, one letter each; '.' is no pixel.
    private static readonly Dictionary<char, uint> IconColours = new Dictionary<char, uint>
    {
        { 'k', 0x000000 }, { 'a', 0xF2D37D }, { 'b', 0xFFCA4C }, { 'c', 0xEDC13C }, { 'd', 0xFFC10C },
        { 'e', 0xE4B935 }, { 'f', 0xDCB02D }, { 'g', 0xD3A325 }, { 'h', 0xDC9B09 },
        { 'j', 0xC68E1A }, { 'l', 0xCA8A09 }, { 'm', 0xBD8613 }, { 'n', 0xB47909 }, { 'o', 0x9B6D0C },
        { 'p', 0xA36909 }, { 'q', 0x956306 }, { 'r', 0x906005 }, { 's', 0x925803 }, { 't', 0x815403 },
        { 'u', 0x754800 }, { 'v', 0x482D00 }, { 'x', 0x543500 }, { 'y', 0xFFDC4C },
    };

    // The icons of 1, 2 and 3 coins and the heaps of 8 and 16: rows 16 wide, from the row of IconTops down (row 0 at
    // the top).
    private static readonly int[] IconTops = { 11, 11, 9, 9, 7 };

    private static readonly string[][] IconPictures =
    {
        new[]
        {
            "......xyfmk.....",
            "......kjttk.....",
            ".......kkk......",
        },
        new[]
        {
            "...xyfmvbfmk....",
            "...kjttkjttk....",
            "....kkk.kkk.....",
        },
        new[]
        {
            ".......yfmk.....",
            "......xeotk.....",
            "...xyfmvkkmk....",
            "...kjtukjtsk....",
            "....kkk.kkk.....",
        },
        new[]
        {
            "......kk........",
            "....kkcnkk......",
            "...kgqvkphk.....",
            "....khjrklpk....",
            ".....kkk.kk.....",
        },
        new[]
        {
            "........kk......",
            "......kkphk.....",
            "....kklnkplkk...",
            "...klnklnkkhhk..",
            "..klakppkllkpdk.",
            "...kkphhpkk.kk..",
            "..khnkkkk.......",
            "...kk...........",
        },
    };

    private static readonly Texture2D[] coinsIcons = new Texture2D[CountSteps - 1];

    private static Texture2D CoinsIcon(int step)
    {
        if (coinsIcons[step] == null)
        {
            const int size = 16;
            Color[] pixels = new Color[size * size];
            int top = IconTops[step];
            string[] rows = IconPictures[step];
            for (int y = 0; y < rows.Length; ++y)
            {
                for (int x = 0; x < rows[y].Length && x < size; ++x)
                {
                    int py = top + y;
                    if (py < size && IconColours.TryGetValue(rows[y][x], out uint rgb))
                    {
                        // a texture's rows run from the bottom
                        pixels[(size - 1 - py) * size + x] =
                            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                    }
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "coins " + step,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(pixels);
            tex.Apply();
            coinsIcons[step] = tex;
        }

        return coinsIcons[step];
    }

    /// <summary>
    /// A silver copy of a texture: every pixel taken down to its own brightness, alpha untouched.
    /// </summary>
    /// <remarks>
    /// The icons come from GraphicsLoader, which builds them with SetPixels and a plain Apply, so
    /// they read back straight away. The one the models share is an imported asset and does not,
    /// so it goes past the GPU first. If neither works the original is handed back and the two
    /// coins look the same again, which is where this started rather than a crash.
    /// </remarks>
    private static Texture2D Silvered(Texture2D source)
    {
        if (source == null)
        {
            return null;
        }

        if (silverTextures.TryGetValue(source, out Texture2D silver))
        {
            return silver;
        }

        silver = source;
        try
        {
            Color[] pixels = ReadPixels(source);
            for (int i = 0; i < pixels.Length; ++i)
            {
                float luminance = pixels[i].grayscale;
                pixels[i] = new Color(luminance, luminance, luminance, pixels[i].a);
            }

            silver = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipChain: false)
            {
                name = source.name + " (silver)",
                filterMode = source.filterMode,
                wrapMode = source.wrapMode
            };
            silver.SetPixels(pixels);
            silver.Apply();
        }
        catch (UnityException)
        {
        }

        silverTextures[source] = silver;
        return silver;
    }

    /// <summary>
    /// The pixels of a texture, whether or not the import settings left it readable.
    /// </summary>
    /// <remarks>
    /// A texture imported with Read/Write off keeps no copy in memory, so GetPixels throws. The
    /// way round it that needs nothing new shipped is to draw it once into a render target and
    /// read that back, which is a copy and not a conversion: no shader, no material, no asset.
    /// It happens once per texture in a session. The read back needs no particular moment in the
    /// frame: what has to wait for the end of one is reading the screen, and this reads a render
    /// target of its own, made and made active two lines above.
    /// </remarks>
    private static Color[] ReadPixels(Texture2D source)
    {
        if (source.isReadable)
        {
            return source.GetPixels();
        }

        RenderTexture target = RenderTexture.GetTemporary(
            source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            Texture2D copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipChain: false);
            copy.ReadPixels(new Rect(0.0f, 0.0f, source.width, source.height), 0, 0);
            copy.Apply();
            Color[] pixels = copy.GetPixels();
            Destroy(copy);
            return pixels;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    /// <summary>
    /// Silvers the models lying in the world, so a pile reads as silver from across the
    /// room the same way it does in the pack.
    /// </summary>
    /// <remarks>
    /// Both models - the single coin and the heap - share one material, so one silver copy covers
    /// every pile in the game. The copy is assigned to the renderer, which swaps the reference
    /// and leaves the material asset alone; the gold coin keeps the one it came with.
    /// </remarks>
    private void SilverModel()
    {
        foreach (Renderer rend in GetComponentsInChildren<Renderer>(true))
        {
            Material source = rend.sharedMaterial;
            if (source == null)
            {
                continue;
            }

            if (!silverMaterials.TryGetValue(source, out Material silver))
            {
                silver = new Material(source) { name = source.name + " (silver)" };
                silver.mainTexture = Silvered(source.mainTexture as Texture2D);
                silverMaterials[source] = silver;
            }

            rend.sharedMaterial = silver;
        }
    }

    // A coin keeps its own quality, 40 for nearly every coin of the original's levels, since piles join within a
    // band of qualities as the original's do (Inventory.SameStackMergeIdentity()): a trade values a coin by it
    // (Inventory.AssessValue()). Saves made before that gave every coin 63, and they come back at 40.
    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        if (SaveGameManager.LoadingCoinsAtSixtyThree && quality == 63)
        {
            quality = 40;
        }
    }

    public override void Update()
    {
        if (!modelSilvered && type != EObjectType.GoldCoin)
        {
            // Here and not in PostLoadInitialize because a pile also arrives from a drop, from a
            // container and from a conversation, and every one of those paths reaches Update.
            modelSilvered = true;
            SilverModel();
        }

        if (quantity != cachedQuantity)
        {
            ShowCount(quantity);
            cachedQuantity = quantity;
        }
        base.Update();
    }

    // Shown by count from the start, before the first step of the physics where it can: a pile from a level or a save
    // comes through here, one split from a pile or dropped reaches Update() first.
    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);
        ShowCount(quantity);
        cachedQuantity = quantity;
    }

    // A pile lying in the world is shown by its count (CountStep()), with the same steps as its icon in the pack: one
    // coin, two side by side, two with a third lying across them, a heap of 8 for 4 to 12, of 16 for 13 to 20, and the
    // full heap from 21. Showing the count is Kweepa's way: the original draws a coin with its type's own picture
    // whatever the count. The prefabs hold a flat coin and one larger model each (the common coin's flat coin with a
    // second one leaning on it as its child, and the full heap; the gold coin's, three coins), so every model is laid
    // out here of copies of the flat coin, but the full heap, copied from the common coin's prefab; each count's model
    // is made the first time it is shown.
    private GameObject[] countModels;
    private Bounds[] countBounds;

    // The pile's one collider, on the pile itself, a box around the model shown. The models' own colliders are taken
    // out: in a heap laid out of coins, each leaning coin's convex collider reaches into the floor, and the pile falls
    // through it. Every model is raised so that its lowest point is the pile's origin, so the bottom of the box stays
    // there whatever the count: a pile that grows or shrinks on the floor keeps lying on it, and a pile set down by
    // its origin (positionInWorldUsingSpawnLocation(), a save) rests on it.
    private BoxCollider pileBox;

    // A box at least this tall, upwards from the floor, so it is never a plate a coin thick that the physics could
    // push through the floor rather than out of it.
    private const float MinBoxHeight = 0.02f;

    private void ShowCount(int count)
    {
        PrepareModels();
        int step = CountStep(count);
        if (countModels[step] == null)
        {
            countModels[step] = BuildCountModel(step, out countBounds[step]);
        }

        for (int k = 0; k < CountSteps; ++k)
        {
            if (countModels[k] != null)
            {
                countModels[k].SetActive(k == step);
            }
        }

        Bounds bounds = countBounds[step];
        Vector3 size = bounds.size;
        Vector3 centre = bounds.center;
        if (size.y < MinBoxHeight)
        {
            size.y = MinBoxHeight;
            centre.y = bounds.min.y + 0.5f * MinBoxHeight;
        }
        pileBox.center = centre;
        pileBox.size = size;

        // what the reach and the aim measure against (Interaction.GetWorldInteractionDistance()), as Decal does
        cachedRenderer = countModels[step].GetComponentInChildren<MeshRenderer>(true);
    }

    // Once per pile: the prefab's own models become templates, switched off and without colliders, and the pile gets
    // its box.
    private void PrepareModels()
    {
        if (countModels != null)
        {
            return;
        }

        countModels = new GameObject[CountSteps];
        countBounds = new Bounds[CountSteps];
        foreach (GameObject model in new[] { singleCoin, multipleCoins })
        {
            if (model == null)
            {
                continue;
            }

            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                DestroyImmediate(collider);
            }
            model.SetActive(false);
        }

        pileBox = GetComponent<BoxCollider>();
        if (pileBox == null)
        {
            pileBox = gameObject.AddComponent<BoxCollider>();
        }
    }

    // A coin is 6.8 cm across and 1.1 cm thick, its origin the middle of its lower face; the full heap is some 35 cm
    // across and 8 cm high.
    private const float CoinRadius = 0.034f;
    private const float CoinThickness = 0.011f;

    // For each flat coin of a model: its centre on the floor of the pile (x and z, in metres), the height of its lower
    // face, and how far it leans, in degrees, away from the middle.
    private static readonly Vector4[][] CoinLayouts =
    {
        new[] { new Vector4(0f, 0f, 0f, 0f) },
        new[] { new Vector4(-0.036f, 0f, 0f, 0f), new Vector4(0.036f, 0f, 0f, 0f) },
        // the third lies flat across the other two, a little towards the second, as in its icon
        new[]
        {
            new Vector4(-0.036f, 0.004f, 0f, 0f), new Vector4(0.036f, -0.004f, 0f, 0f),
            new Vector4(0.006f, 0.010f, CoinThickness, 0f),
        },
        new[]
        {
            new Vector4(0.040f, 0.010f, 0.000f, 4f), new Vector4(-0.015f, 0.040f, 0.001f, 5f),
            new Vector4(-0.042f, -0.012f, 0.002f, 4f), new Vector4(-0.006f, -0.045f, 0.001f, 5f),
            new Vector4(0.034f, -0.036f, 0.002f, 6f), new Vector4(0.012f, 0.014f, 0.009f, 9f),
            new Vector4(-0.016f, -0.010f, 0.010f, 8f), new Vector4(0.002f, -0.002f, 0.018f, 12f),
        },
        new[]
        {
            new Vector4(0.070f, 0.000f, 0.000f, 4f), new Vector4(0.050f, 0.050f, 0.002f, 5f),
            new Vector4(0.000f, 0.072f, 0.001f, 4f), new Vector4(-0.052f, 0.048f, 0.002f, 5f),
            new Vector4(-0.071f, 0.000f, 0.001f, 4f), new Vector4(-0.048f, -0.051f, 0.002f, 6f),
            new Vector4(0.000f, -0.070f, 0.001f, 4f), new Vector4(0.052f, -0.049f, 0.002f, 5f),
            new Vector4(0.000f, 0.000f, 0.003f, 2f), new Vector4(0.032f, 0.012f, 0.011f, 9f),
            new Vector4(-0.010f, 0.034f, 0.012f, 8f), new Vector4(-0.034f, -0.004f, 0.011f, 9f),
            new Vector4(-0.004f, -0.034f, 0.012f, 8f), new Vector4(0.026f, -0.026f, 0.012f, 10f),
            new Vector4(0.010f, 0.006f, 0.021f, 11f), new Vector4(-0.010f, -0.010f, 0.022f, 12f),
        },
    };

    // The model of one count, under a holder of its own that is switched on and off as one, raised so that its lowest
    // point is the pile's origin; bounds is where it lies, in the pile's own space.
    private GameObject BuildCountModel(int step, out Bounds bounds)
    {
        GameObject holder = new GameObject("coins " + step) { layer = gameObject.layer };
        holder.transform.SetParent(transform, false);

        // what this pile is drawn with, silver already if SilverModel() has run: a gold pile's heap stays gold
        Renderer own = singleCoin != null ? singleCoin.GetComponent<Renderer>() : null;
        Material material = own != null ? own.sharedMaterial : null;

        Coin common = PrefabCoin(EObjectType.Coin);
        GameObject heap = common != null ? common.multipleCoins : null;
        if (step < CoinLayouts.Length || heap == null)
        {
            LayCoins(holder.transform, CoinLayouts[Mathf.Min(step, CoinLayouts.Length - 1)]);
        }
        else
        {
            GameObject copy = Instantiate(heap, holder.transform);
            copy.name = heap.name;
            copy.SetActive(true);
        }

        foreach (Collider collider in holder.GetComponentsInChildren<Collider>(true))
        {
            DestroyImmediate(collider);
        }
        foreach (MeshRenderer rend in holder.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (material != null)
            {
                rend.sharedMaterial = material;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        bounds = ModelBounds(holder);
        holder.transform.localPosition = new Vector3(0f, -bounds.min.y, 0f);
        bounds.center += new Vector3(0f, -bounds.min.y, 0f);
        return holder;
    }

    // Copies of this pile's flat coin, alone: the coin leaning on the common coin's is left out.
    private void LayCoins(Transform holder, Vector4[] coins)
    {
        if (singleCoin == null)
        {
            return;
        }

        Quaternion flat = singleCoin.transform.localRotation;
        foreach (Vector4 coin in coins)
        {
            GameObject copy = Instantiate(singleCoin, holder);
            copy.name = singleCoin.name;
            for (int c = copy.transform.childCount - 1; c >= 0; --c)
            {
                DestroyImmediate(copy.transform.GetChild(c).gameObject);
            }
            copy.SetActive(true);

            // raised by what its lean takes its low edge down, so it rests where its layout says
            float lift = CoinRadius * Mathf.Sin(coin.w * Mathf.Deg2Rad);
            Vector3 outward = new Vector3(coin.x, 0f, coin.y);
            Vector3 axis = outward.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, outward.normalized) : Vector3.right;
            copy.transform.localPosition = new Vector3(coin.x, coin.z + lift, coin.y);
            copy.transform.localRotation = Quaternion.AngleAxis(coin.w, axis) * flat;
        }
    }

    // One array of vertices per mesh, read once: every pile of the game measures the same two meshes.
    private static readonly Dictionary<Mesh, Vector3[]> meshVertices = new Dictionary<Mesh, Vector3[]>();

    // Where a model lies in the pile's own space, from its vertices, so a leaning coin is measured by its rim and not
    // by the corners of its box; from the mesh's bounds if the mesh cannot be read.
    private Bounds ModelBounds(GameObject model)
    {
        Bounds bounds = new Bounds();
        bool any = false;
        Matrix4x4 toPile = transform.worldToLocalMatrix;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null)
            {
                continue;
            }

            if (!meshVertices.TryGetValue(mesh, out Vector3[] points))
            {
                if (mesh.isReadable)
                {
                    points = mesh.vertices;
                }
                else
                {
                    Bounds b = mesh.bounds;
                    points = new Vector3[8];
                    for (int corner = 0; corner < 8; ++corner)
                    {
                        points[corner] = b.center + Vector3.Scale(b.extents, new Vector3(
                            (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    }
                }
                meshVertices[mesh] = points;
            }

            Matrix4x4 matrix = toPile * filter.transform.localToWorldMatrix;
            foreach (Vector3 point in points)
            {
                Vector3 p = matrix.MultiplyPoint3x4(point);
                if (any)
                {
                    bounds.Encapsulate(p);
                }
                else
                {
                    bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
            }
        }

        return any
            ? bounds
            : new Bounds(new Vector3(0f, 0.5f * CoinThickness, 0f),
                new Vector3(2f * CoinRadius, CoinThickness, 2f * CoinRadius));
    }

    private static Coin PrefabCoin(EObjectType coinType)
    {
        GameObject[] prefabs = LevelLoader.sLevelLoader != null && LevelLoader.sLevelLoader.objectModelMap != null
            ? LevelLoader.sLevelLoader.objectModelMap.objects
            : null;
        GameObject prefab = prefabs != null && (int)coinType < prefabs.Length ? prefabs[(int)coinType] : null;
        return prefab != null ? prefab.GetComponent<Coin>() : null;
    }

    // Ours, not the original's: the piles of coins around Goldthirst and in his treasure room, the one the golem guards,
    // are gold coins, which the level data has as common ones (LevelLoader.CreateObject()): the dwarf king loves gold and
    // would not keep silver about him. The six at his feet, 13 to 17 coins in the data, hold 21 to 23, so they show the
    // full heap. Both coins are worth 3.
    public static bool IsGoldthirstsPile(int level, int objectIndex)
    {
        return level == 2 && objectIndex is >= 610 and <= 615 or 764 or 765 or 941 or 951 or 952 or 953 or 986;
    }

    // How many coins a pile at Goldthirst's feet holds, or 0 for any other pile.
    public static int GoldthirstsFeetCount(int objectIndex)
    {
        return objectIndex is >= 610 and <= 615 ? 21 + objectIndex % 3 : 0;
    }

    // Their counts in the level data (LEV.ARK, level 2, objects 610-615), which an older save may still hold.
    private static readonly int[] FeetDataCounts = { 15, 13, 17, 13, 13, 15 };

    public static int GoldthirstsFeetDataCount(int objectIndex)
    {
        return objectIndex is >= 610 and <= 615 ? FeetDataCounts[objectIndex - 610] : 0;
    }

    // A common coin made a gold one where it is, for a save made before Goldthirst's coins were gold: the models are the
    // same, so only the silver goes and the names follow the type.
    public void BecomeGold()
    {
        type = EObjectType.GoldCoin;
        typeNum = (int)EObjectType.GoldCoin;
        name = DataLoader.GetCleanedObjectName(type);
        if (modelSilvered)
        {
            foreach (Renderer rend in GetComponentsInChildren<Renderer>(true))
            {
                foreach (KeyValuePair<Material, Material> pair in silverMaterials)
                {
                    if (rend.sharedMaterial == pair.Value)
                    {
                        rend.sharedMaterial = pair.Key;
                        break;
                    }
                }
            }
        }
        PostLoadInitialize(restoredFromSave: true);
    }
}
