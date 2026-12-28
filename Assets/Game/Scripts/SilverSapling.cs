using UnityEngine;

public class SilverSapling : UUObject
{
    public AudioClip saplingShrink;

    // Whether this tree has been looked at since it came into play: one planted by an earlier version, in a
    // save, still hangs where its seed lay.
    private bool floorChecked;

    /// <summary>
    /// Where a tree planted at pos stands: on the floor of its tile. The model stands on its origin, and the seed
    /// it grows from rests on its middle, 7 cm above the dirt: planted where the seed lay, the tree grew hanging
    /// that far over the floor. The original's stands at the tile's own height (UW.EXE 0x8256b (plant_seed,
    /// SKILLS.C)). Only a place a seed takes root at is moved: flat floor, no more than the seed's reach below.
    /// </summary>
    public static Vector3 OnFloor(Vector3 pos)
    {
        Tile tile = LevelLoader.GetTile(pos);
        if (tile != null && tile.type == 1)
        {
            float floorY = tile.GetFloorY(pos.x, pos.z);
            if (pos.y > floorY && pos.y - SilverSeed.RootReach < floorY)
            {
                pos.y = floorY;
            }
        }
        return pos;
    }

    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);

        growTime = 0.001f; // avoid divide by zero
        transform.root.localScale = new Vector3(0.1f, 0.1f, 0.1f);
    }

    public override void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        if (action == EAction.Use)
        {
            // pretend to pick it up but instead put silver seed in inventory
            UUObject seed = LevelLoader.CreateObjectOfType(EObjectType.SilverSeed);
            if (seed != null)
            {
                seed.PostLoadInitialize();
                Inventory.GrantNewItemToMouseOrInventory(seed);
                Utils.PlayClip(saplingShrink, transform.position);
                ParticleSpawner.SpawnParticle(EParticleType.SilverSaplingUproot, transform.position);
                Utils.DestroyItem(this);

                Messages.Add(1, 9);

                PlayerData.sData.saplingPlanted = false;
            }
        }
    }
    
    private float growTime;

    public override void Update()
    {
        base.Update();

        // Here and not at the load: only the trees of the level in play are updated, and the tile is read from
        // that level.
        if (!floorChecked)
        {
            floorChecked = true;
            transform.position = OnFloor(transform.position);
        }

        // grow
        growTime += Time.deltaTime;
        growTime = Mathf.Min(growTime, 1.0f);
        // An Update() before PostLoadInitialize(), or in a frame with no time (the level's first, while it loads),
        // left growTime at 0 and the scale at {0.1, NaN, 0.1}, which Unity refuses with a warning every frame.
        float t = Mathf.Max(growTime, 0.001f);
        float xScale = 0.1f + Mathf.Sin(1.8f * t);
        float yScale = 1.0f - 0.9f * Mathf.Sin(4.0f * Mathf.PI * t) / (4.0f * Mathf.PI * t);
        transform.root.localScale = new Vector3(xScale, yScale, xScale);
    }
}
