using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

[System.Serializable]
public class UUObjectSaveData : LevelObjectSaveData
{
    public int objectType;
    public int typeNum;
    public int option;
    public int flags;
    public bool isEnchanted;
    public bool isTurned;
    public bool isInvisible;
    public bool isLinked;
    public int z;
    public int angle;
    public int x;
    public int y;
    public int quality;
    public int qualityClass;
    public int chainIndex;
    public int ownerIndex;
    public int special;
    public bool used;
    public bool isStatic;
    public bool alignToFloor;
    public int loreResult;
    public int loreResultLoreLevel;
    public int conversationHandle;
    public string enchantmentName;
    public int quantity;
    public List<ObjectSaveData> contents;
    
    // Rigidbody state
    public bool hasRigidbody;
    public Vector3 velocity;
    public Vector3 angularVelocity;
    public bool useGravity;
    // An item put down upright keeps its rotation frozen (ObjectPlacement.Settle()); false in older saves.
    public bool rotationFrozen;
    // An item set into something keeps still, out of the physics, until it is taken (UUObject.heldInPlace); false
    // in older saves.
    public bool heldInPlace;
}

public enum EAction
{
    Look,
    Use,
    Pickup,
    Open,
    Unlock,
    Trigger
}

public enum EEquipAction
{
    Nothing,
    Equip,
    Use,
    Consume
}

[SelectionBase]
public class UUObject : LevelObject
{
    [FilterableEnumList]
    public EObjectType type;
    public int typeNum;
    public int option;
    public int flags;
    public bool isEnchanted;
    public bool isTurned;
    public bool isInvisible;
    public bool isLinked;
    public int z;
    public int angle;
    public int x;
    public int y;
    public int quality;
    public int qualityClass;
    public int chainIndex;
    public int ownerIndex;
    public int special;

    public Renderer cachedRenderer;
    public List<UUObject> contents;

    [Tooltip("If true, this object is considered incidental (e.g. grass, rubble) and will be lower priority than non-incidental objects when selecting what is under the cursor.")]
    public bool isIncidental;

    public bool used;
    public bool isStatic;
    public bool alignToFloor;

    /// <summary>
    /// Set at creation for a type that never moves once it lies still (<see cref="IsFixedOnceAtRest"/>): the
    /// body goes as soon as it settles, so nothing knocks it about. Made again at every load.
    /// </summary>
    [System.NonSerialized] public bool fixWhenAtRest;

    /// <summary>
    /// The item is set into something and held there, its body kinematic, until it is taken: a gem in a
    /// gravestone (Gravestone.SetItemsIntoStone()). A throw or a putting down gives the body back to the physics,
    /// and from then on this says nothing: it counts only while the body is kinematic.
    /// </summary>
    [System.NonSerialized] public bool heldInPlace;
    private float stillSeconds;
    private int lastPushFrame = -1;
    private int lastPusherId;
    private float stopAfterPushAt;

    public Skills.ESkillTestResult loreResult; // success = magical?, critical success = identified
    public int loreResultLoreLevel = -1; // the lore skill level at which you obtained the loreResult
    // The number a conversation knows this object by, the original's object index (Conversation.ObjectHandle()): 0 until
    // a script first takes the object, then kept and saved, since a script keeps it in its variables from one talk to the next.
    [System.NonSerialized] public int conversationHandle;

    /// <summary>
    /// The object's handle (conversationHandle), given the first time it is asked for, from
    /// PlayerData.lastConversationHandle, and saved with it: a name for the object that outlives a talk and
    /// a load, which objects made in play lack an index for (their objectIndex is 0). Conversations name
    /// objects by it, and a creature names the one it fights (Critter.attackTarget).
    /// </summary>
    public int PersistentHandle()
    {
        if (conversationHandle <= 0)
        {
            PlayerData.sData.lastConversationHandle = PlayerData.sData.lastConversationHandle >= short.MaxValue
                ? 1 : PlayerData.sData.lastConversationHandle + 1;
            conversationHandle = PlayerData.sData.lastConversationHandle;
        }

        return conversationHandle;
    }
    
    // Precached StringBuilder for building lookat names and object descriptions
    private static readonly StringBuilder lookNameBuilder = new StringBuilder(128);

    public string enchantmentName;

    /// <summary>
    /// The enchantment's number: its index in STRINGS.PAK block 6, or <see cref="Enchantment.None"/>.
    /// This is what the game acts on. <see cref="enchantmentName"/> is only what it prints, and it
    /// is rebuilt from this number every time the object is loaded, so it always comes from the
    /// strings file in use.
    /// </summary>
    public int enchantmentNumber = Enchantment.None;

    /// <summary>Sets the enchantment from its block 6 index, keeping the number and the name in step.</summary>
    public void SetEnchantment(int enchantmentIndex)
    {
        enchantmentNumber = enchantmentIndex;
        // the spell renamed Time Warp is named so on what carries it too, the potion of the debris' loot (DebrisLootTables)
        enchantmentName = enchantmentIndex == Magic.StringIndexTimeWarp
            ? Magic.TimeWarpName
            : StringLoader.GetString(6, enchantmentIndex);
    }

    /// <summary>
    /// Works the enchantment out from <see cref="special"/>, which the save carries, so that an
    /// object loaded from a save ends up exactly as one built from the level data. Weapons always
    /// did this; the other kinds only did it on first load, which is why an enchantment used to
    /// depend on the name written into the save.
    /// </summary>
    protected virtual void UpdateEnchantmentState()
    {
    }

    public string singularArticle;
    public string singularName;
    public string pluralArticle;
    public string pluralName;

    public Texture2D inventoryTex;

    public enum EMajorClass
    {
        WeaponsAndArmour,
        Critters,
        ContainersAndFood,
        SceneryAndRunes,
        KeysAndBooks,
        Environment,
        TrapsAndTriggers,
        Misc
    }

    public enum EClass
    {
        Weapons, // 0
        Missiles,
        Armour,
        Armour2,

        CrittersA, // 64
        CrittersB,
        CrittersC,
        CrittersD,

        Containers, // 128
        LampsAndWands,
        Treasure,
        Comestibles,

        SceneryA, // 192
        SceneryB,
        RunesA,
        RunesB,

        Keys, // 256
        QuestItems,
        MiscA,
        Books,

        Doors, // 320
        Furniture,
        Decor,
        Switches,

        TrapsA, // 384
        TrapsB,
        TriggersA, // 416
        TriggersB,

        MiscB,
        UnusedA,
        UnusedB,
        UnusedC
    }

    // looking at the three buttons in level 3, they're evenly spaced, using 1, 3, 5.
    // then decals and doors are centered when x or y is 3 or 4, and set against walls at 0 and 7.
    // so I think it's supposed to look like this (these are divided by 8).
    // it doesn't work for signs though, so I think it might be object dependent :|
    // also doesn't quite work for buttons - see the emerald/vas rune puzzle on lv6
    private static readonly float[] skPartialDoor = { 0.05f * 8.0f / 3.0f, 2, 3, 4, 4, 6, 7, 8 - 0.05f * 8.0f / 3.0f };
    protected static readonly float[] skPartial = { 1 / 3.0f, 2, 3, 4, 4, 6, 7, 8 - 1.0f / 3.0f };
    private static readonly float[] skPartialPortcullis = { 0.1f * 8.0f / 3.0f, 2, 3, 4, 4, 6, 7, 8 - 0.1f * 8.0f / 3.0f };
    private static readonly float[] skPartialDecal = { 1 / 3.0f, 1, 2, 4, 4, 6, 7, 8 - 1.0f / 3.0f };
    protected const float xzScale = 3.0f;
    public const float yScale = 3.0f / 32.0f;

    public virtual void Initialize(ushort[] objData, byte[] critterData)
    {
        ushort s0 = objData[0];
        ushort s1 = objData[1];
        ushort s2 = objData[2];
        ushort s3 = objData[3];

        typeNum = s0 & 511;
        type = (EObjectType)typeNum;
        option = (s0 >> 9) & 7;
        flags = (s0 >> 9) & 15;
        isEnchanted = (s0 & (1 << 12)) > 0;
        isTurned = (s0 & (1 << 13)) > 0;
        isInvisible = (s0 & (1 << 14)) > 0;
        isLinked = (s0 & (1 << 15)) == 0;

        z = s1 & 127;
        angle = (s1 >> 7) & 7;
        y = (s1 >> 10) & 7;
        x = (s1 >> 13) & 7;

        quality = s2 & 63;
        chainIndex = (s2 >> 6) & 1023;

        ownerIndex = s3 & 63;
        special = (s3 >> 6) & 1023;

        qualityClass = (DataLoader.sDataLoader.comObjProps[(int)type].qualityClass >> 2) & 3;
    }
    
    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);

        cachedRenderer = GetComponentInChildren<MeshRenderer>();

        string s = StringLoader.GetString(4, (int)type);
        string[] sp = s.Split('&', StringSplitOptions.RemoveEmptyEntries);
        if (sp.Length == 0)
        {
            singularArticle = "";
            singularName = s;
        }
        else if (sp[0].Length > 0)
        {
            string[] an = sp[0].Split('_', StringSplitOptions.RemoveEmptyEntries);
            if (an.Length == 2)
            {
                singularArticle = an[0] + " ";
                singularName = an[1];
            }
            else
            {
                singularArticle = "";
                singularName = an[0];
            }
        }

        if (sp.Length > 1)
        {
            string[] an = sp[1].Split('_', StringSplitOptions.RemoveEmptyEntries);
            if (an.Length == 2)
            {
                pluralArticle = an[0] + " ";
                pluralName = an[1];
            }
            else
            {
                pluralArticle = "";
                pluralName = an[0];
            }
        }
        else
        {
            pluralArticle = "";
            pluralName = singularName + "s";
        }

        inventoryTex = GetInventoryTex();
        
        // Recursively initialize container contents
        if (contents != null && contents.Count > 0)
        {
            foreach (UUObject contentObj in contents)
            {
                if (contentObj != null)
                {
                    contentObj.PostLoadInitialize(restoredFromSave: restoredFromSave);
                }
            }
        }
    }

    public virtual void WorldInitialize()
    {
        int tx = Tile.GetTileX(transform.position.x);
        int ty = Tile.GetTileY(transform.position.z);
        Tile t = LevelLoader.GetTile(tx, ty);
        WorldInitialize(t, tx, ty);
    }

    public virtual void WorldInitialize(Vector3 pos)
    {
        int tx = Tile.GetTileX(pos.x);
        int ty = Tile.GetTileY(pos.z);
        Tile t = LevelLoader.GetTile(tx, ty);

        x = Tile.GetSubTileX(pos.x);
        y = Tile.GetSubTileY(pos.z);
        z = (int)(pos.y / yScale);

        WorldInitialize(t, tx, ty);
    }

    private void positionInWorldUsingSpawnLocation(float radiusMultiplier, bool castToFloor)
    {
        if (initialTile.type == 0)
        {
            Rigidbody rb = GetComponentInChildren<Rigidbody>();
            if (rb != null)
            {
                Debug.Log($"Level {LevelLoader.sLevelLoader.loadedLevel}: {name} outside world. Removing rigid body.");
                Destroy(rb);
            }
        }

        float[] partial = skPartial;
        if (getClass == EClass.Doors)
        {
            partial = type is EObjectType.Portcullis or EObjectType.OpenPortcullis ? skPartialPortcullis : skPartialDoor;
        }
        else if (type == EObjectType.DecalWithCollision)
        {
            partial = skPartialDecal;
        }

        float ox = xzScale * (initialTile.x + partial[x] / 8.0f);
        float oz = xzScale * (initialTile.y + partial[y] / 8.0f);
        float floorHeight = initialTile.GetFloorY(ox, oz);
        float oy = yScale * z;
        if (type == EObjectType.Decal || type == EObjectType.DecalWithCollision)
        {
            // place these flush. the model is bowed out
            if (x == 0 || x == 7)
            {
                ox = xzScale * (initialTile.x + (x == 0 ? 0 : 1));
            }

            if (y == 0 || y == 7)
            {
                oz = xzScale * (initialTile.y + (y == 0 ? 0 : 1));
            }
            // and don't modify y
        }
        else
        {
            if (z > 0)
            {
                oy = Mathf.Max(yScale * z, floorHeight);
            }
        }

        if (originalLevel == 6 && objectIndex == 727)
        {
            // move the jeweled sword away from the ledge so it doesn't fall into the lava.
            // it's in the lava tile, instead of the neighbouring floor tile, so we can't
            // just set its x and y before calling this function like we do for other objects.
            ox += 0.3f;
            oy += 2.0f;
            castToFloor = false;
        }

        if (originalLevel == 4 && objectIndex == 914)
        {
            // The silver ring of tile 35,5, moved out from under the large boulder in WorldInitialize(): a
            // little south too, less than a cell, so that the boulder of the next tile (34,5) stands partly
            // in front of it as in the data. The user's choice of 27 December 2026, tried in play: at its own
            // place it lay in the open, 75 cm south it was too well hidden, 10 cm was not quite enough.
            oz -= 0.15f;
        }

        transform.position = new Vector3(ox, oy, oz);

        if (radiusMultiplier > 1.0f)
        {
            Debug.DrawLine(transform.position - 0.2f * Vector3.left, transform.position + 0.2f * Vector3.left,
                Color.red, 30.0f);
            Debug.DrawLine(transform.position - 0.2f * Vector3.back, transform.position + 0.2f * Vector3.back,
                Color.red, 30.0f);
        }

        transform.rotation = Quaternion.AngleAxis(45.0f * angle, Vector3.up);
        gameObject.SetActive(true);

        if (!isStatic && 8 * (initialTile.floorHeight + 1) >= z && castToFloor) // close to the floor
        {
            // first check for actual floor height from the tile (could be a slope)
            oy = floorHeight;
            transform.position = new Vector3(ox, oy, oz);
            // move up a bit if we have a rigidbody
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                Collider childCollider = GetComponentInChildren<Collider>();
                if (childCollider != null)
                {
                    transform.position += radiusMultiplier * childCollider.bounds.extents.magnitude * Vector3.up;
                }

                // find normal and move away from diagonal wall
                if (initialTile.type is >= 2 and <= 5)
                {
                    Vector3 normal = Vector3.up;
                    switch (initialTile.type)
                    {
                    case 2: // open to SE
                        normal = Vector3.right + Vector3.back;
                        break;
                    case 3: // open to SW
                        normal = Vector3.left + Vector3.back;
                        break;
                    case 4: // open to NE
                        normal = Vector3.right + Vector3.forward;
                        break;
                    case 5: // open to NW
                        normal = Vector3.left + Vector3.forward;
                        break;
                    }

                    normal *= 0.3f;

                    if (Physics.Raycast(transform.position + normal, -normal.normalized, out RaycastHit hit, 0.8f,
                            LayerMasks.EnvironmentAndCeiling))
                    {
                        transform.position = hit.point + normal;
                    }
                }

                if (childCollider != null)
                {
                    if (rb.SweepTest(Vector3.down, out RaycastHit hit, 2.0f * radiusMultiplier * childCollider.bounds.extents.magnitude,
                            QueryTriggerInteraction.Ignore))
                    {
                        transform.position += hit.distance * Vector3.down;
                    }
                }
            }
            else if (gameObject.layer != LayerMask.NameToLayer("Environment"))
            {
                int layerMask = LayerMasks.EnvironmentAndCeiling;
                if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit r, 2.0f,
                        LayerMasks.EnvironmentOnly))
                {
                    transform.position = r.point;
                }
            }
        }
        else if (isStatic && alignToFloor)
        {
            // ignore self
            MeshCollider meshCollider = gameObject.GetComponentInChildren<MeshCollider>();
            if (meshCollider != null)
            {
                meshCollider.gameObject.SetActive(false);
            }
            int layerMask = LayerMasks.EnvironmentAndCeiling;
            if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit r, 2.0f,
                    layerMask))
            {
                transform.up = r.normal;
            }

            if (meshCollider != null)
            {
                meshCollider.gameObject.SetActive(true);
            }
        }
    }

    public virtual void WorldInitialize(Tile t, int tileX, int tileY)
    {
        initialTile = t;

        bool castToFloor = true;
        bool keepUpright = false;
        
        // patch position of certain objects
        switch (LevelLoader.sLevelLoader.loadedLevel)
        {
        case 1:
            switch (objectIndex)
            {
            case 885: // move drain so it's centered in a tile (necessary for 3d decals cut into wall)
                y = 4;
                break;
            case 665: // move plaque out from behind fountain so it's easier to read
                // The data puts it on the north wall behind the fountain (tile 30,61), where the fountain
                // model hides it. It goes to the middle of the diagonal wall on the alcove's east side (tile
                // 31,61), facing the fountain, as the writing of level 2 at tile 33,16 sits on its own
                // diagonal wall. The user's choice of 13 December 2026, after a player's report that the
                // fountain blocked the sign telling the player to drink from it.
                initialTile = LevelLoader.GetTile(31, 61);
                x = 3;
                y = 3;
                angle = 1;
                z = 56;
                break;
            }
            break;
        case 2:
            switch (objectIndex)
            {
            case 823: // move chest away from the wall so its lid can open
                y = 5;
                break;
            }
            break;
        case 3:
            switch (objectIndex)
            {
            case 926: // excess waterfall decal
                z = 0;
                break;
            case 534: // waterfall decal not positioned correctly over the gap (was 5)
                y = 3;
                break;
            case 538: // the move trigger should also be centered on the gap (was 0)
                y = 3;
                break;
            case 539: // change terrain trap too low (was 88), so move it up
                z = 96;
                break;
            case 729: // stone wall
                z = 64;
                break;
            case 678: // stone wall
                z = 32;
                break;
            case 679: // axe at useless switch
                x = 6;
                y = 5;
                break;
            }
            break;
        case 4:
            switch (objectIndex)
            {
            case 867: // chest is facing the wall, so rotate 180
                angle = (angle + 4) & 7; // eight headings of 45 degrees: % 7 turned 3 into 0, not 7
                break;
            case 914: // move ring out from under rock
                x = 0; // and 15 cm south, in positionInWorldUsingSpawnLocation()
                break;
            case 888: // the skull on top of the pile of tile 35,8
                // The data sets five skulls there by hand: three on the floor around one point, the fourth
                // over that point, three units up, and one apart. As bodies dropped on the floor they rolled
                // apart when the level was built. The top one starts above the others and comes down on them,
                // whatever the order they are made in, and the four keep upright, as an item put down does.
                // The user's request of 27 December 2026, after seeing the pile in the original.
                castToFloor = false;
                z = 70;
                keepUpright = true;
                break;
            case 889: // the three it lies on
            case 891:
            case 892:
                keepUpright = true;
                break;
            case 685: // gold chain on same tile as static debris — raycast snaps to floor under pile; spawn above and drop
                castToFloor = false;
                z = 98;
                break;
            }
            break;
        case 6:
            switch (objectIndex)
            {
            case 586: // a wand hidden in a pile of debris
                x = 5;
                break;
            case 1011: // stairway leading down
                y = 7;
                break;
            }
            break;
        case 7:
            switch (objectIndex)
            {
            case 976: // caved in passageway
                // so it doesn't stick up above the ceiling when casting roaming sight
                z = 96;
                break;
            }
            break;
        case 8:
            switch (objectIndex)
            {
            case 761: // ring buried in debris
                z = 2;
                castToFloor = false;
                break;
            }
            break;
        }

        positionInWorldUsingSpawnLocation(1.0f, castToFloor);

        if (keepUpright)
        {
            // as ObjectPlacement.Settle() leaves an item put down: it does not roll, it falls if what holds it
            // goes, and it turns freely again once thrown; a save keeps it (rotationFrozen)
            Rigidbody rb = GetComponentInChildren<Rigidbody>();
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezeRotation;
            }
        }

        LevelLoader.AddToWorld(this);
        levelIndex = LevelLoader.sLevelLoader.loadedLevel;
    }

    public virtual void Update()
    {
        if (fixWhenAtRest)
        {
            FixOnceAtRest();
        }

        if (watchFlight)
        {
            WatchFlight();
        }

        if (stopAfterPushAt > 0.0f && Time.time >= stopAfterPushAt)
        {
            StopAfterPush();
        }

        // the resilient sphere alone has its body on a child, and falls without its root
        Transform falling = type == EObjectType.ResilientSphere && cachedRenderer != null ? cachedRenderer.transform : transform;
        if (falling.position.y < -1.0f)
        {
            // A creature goes back to its own place, and so does an object of another level left active in this one, as
            // some saves have them: brought to this level's floor it would be lost from its own.
            if (initialTile != null && (isCritter || levelIndex != LevelLoader.sLevelLoader.loadedLevel))
            {
                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                }

                positionInWorldUsingSpawnLocation(2.0f, true);
                Vector3 offset = Random.insideUnitCircle;
                transform.position += new Vector3(offset.x, 0.0f, offset.y);
            }
            else
            {
                ReturnToFloor(falling);
            }
            Debug.LogFormat(gameObject, $"Level {LevelLoader.sLevelLoader.loadedLevel}: {name} falling out of world. Respawning.");
        }
    }

    // How far above the floor an object that fell under the level is let go again, and how far from the edges of its
    // tile: from here it lands at 1 m/s, two centimetres a physics step, too slow to go through once more.
    private const float ReturnGap = 0.05f;

    /// <summary>
    /// An object that went through a floor or a wall and fell under the level comes back on the floor where it went
    /// through, or, when that is in the rock, on the nearest open tile, so that the player finds it where it was let go.
    /// A thin body can go through a floor in one physics step, and a thrown one is put back only so many times
    /// (WatchFlight()). Not at the place the level gave it: the player may have carried it from another tile, or another
    /// level.
    /// </summary>
    private void ReturnToFloor(Transform falling)
    {
        // back along the fall to where it went through: with a speed to the side it has moved on since, by metres
        Vector3 fell = falling.position;
        Rigidbody body = falling.GetComponent<Rigidbody>();
        Vector3 speed = body != null ? body.linearVelocity : Vector3.zero;
        float depth = LevelLoader.GetClosestTile(fell).GetStandingFloorY(fell.x, fell.z) - fell.y;
        float g = -Physics.gravity.y;
        float seconds = (-speed.y - Mathf.Sqrt(Mathf.Max(0.0f, speed.y * speed.y - 2.0f * g * depth))) / g;
        Vector3 at = fell - Mathf.Max(0.0f, seconds) * new Vector3(speed.x, 0.0f, speed.z);

        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // in the pose a level gives it: let go again as it had tumbled, a chain sank through once more
        falling.rotation = Quaternion.AngleAxis(falling.eulerAngles.y, Vector3.up);
        Physics.SyncTransforms();
        Bounds box = new Bounds(falling.position, Vector3.zero);
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.enabled && !c.isTrigger)
            {
                box.Encapsulate(c.bounds);
            }
        }

        // whole on one tile: across a wall or the edge of a step it would go through again
        Tile t = LevelLoader.GetClosestTile(at);
        Vector3 half = box.extents;
        if (t.type is >= 2 and <= 5)
        {
            at = t.GetCenter();
        }
        else
        {
            Vector3 middle = t.GetGridCenter();
            float x = Mathf.Max(0.0f, 0.5f * Tile.xzScale - half.x - ReturnGap);
            float z = Mathf.Max(0.0f, 0.5f * Tile.xzScale - half.z - ReturnGap);
            at.x = Mathf.Clamp(at.x, middle.x - x, middle.x + x);
            at.z = Mathf.Clamp(at.z, middle.z - z, middle.z + z);
        }

        // over the highest corner of it, on a slope
        at.y = Mathf.Max(Mathf.Max(t.GetStandingFloorY(at.x - half.x, at.z - half.z), t.GetStandingFloorY(at.x + half.x, at.z - half.z)),
            Mathf.Max(t.GetStandingFloorY(at.x - half.x, at.z + half.z), t.GetStandingFloorY(at.x + half.x, at.z + half.z)))
            + ReturnGap + half.y;
        transform.position += at - box.center;
    }

    /// <summary>
    /// Snaps a wall-mounted object to the tile boundary indicated by its <see cref="angle"/> and <see cref="initialTile"/>.
    /// When the tile has a door on the same wall axis, snaps to the door frame face instead so signs
    /// above doorways are not pushed through to the far tile edge.
    /// This avoids physics casts (raycasts) and matches the optimized behavior used by decals.
    /// </summary>
    protected void SnapToWallUsingTileBoundaries()
    {
        if (initialTile == null)
        {
            return;
        }

        Vector3 pos = transform.position;

        bool isDiagonal = (angle & 1) == 1;
        if (isDiagonal)
        {
            // Project current position onto the diagonal line perpendicular to the forward vector
            float offset = Vector3.Dot(transform.forward, pos - initialTile.GetGridCenter());
            transform.position = pos - offset * transform.forward;
            return;
        }

        Door door = FindDoorOnTile(initialTile, levelIndex);
        // Sharing an axis is not enough: north and south are the same axis but opposite edges of
        // the tile, and a control on one of them has nothing to do with a door on the other. The
        // sub tile coordinate says which edge each of them is actually on - 0 to 3 is the low
        // side, 4 to 7 the high side - so require them to agree before treating the door's face
        // as the surface to mount on.
        // Without this, the lever in the secret door niche on level 3 (tile 52,13: door at y = 0
        // facing south, lever at y = 7 facing north) is dragged three metres across the tile onto
        // the outside of the door, and ends up hanging in the corridor once the niche opens.
        bool doorSharesWall = door != null
            && ((angle == 0 || angle == 4) && (door.angle == 0 || door.angle == 4)
                    && SameTileEdge(y, door.y)
                || (angle == 2 || angle == 6) && (door.angle == 2 || door.angle == 6)
                    && SameTileEdge(x, door.x));

        if (doorSharesWall)
        {
            // Match Door.CreateDoorGeometry frame half-thickness. Forward points into the wall, so the
            // readable face is on the opposite side of the door center (away along -forward).
            float t = door.type is EObjectType.Portcullis or EObjectType.OpenPortcullis ? 0.1f : 0.05f;
            Vector3 doorFace = door.transform.position - transform.forward * t;
            switch (angle)
            {
            case 0: // North
            case 4: // South
                pos.z = doorFace.z;
                break;
            case 2: // East
            case 6: // West
                pos.x = doorFace.x;
                break;
            }
        }
        else
        {
            // For non-diagonal walls, snap to the tile edge in the direction of the wall normal.
            // Forward vector points into the wall, so we snap to the edge it's pointing toward.
            switch (angle)
            {
            case 0: // North -> snap to north edge (maxZ)
                pos.z = (initialTile.y + 1) * Tile.xzScale;
                break;
            case 2: // East -> snap to east edge (maxX)
                pos.x = (initialTile.x + 1) * Tile.xzScale;
                break;
            case 4: // South -> snap to south edge (minZ)
                pos.z = initialTile.y * Tile.xzScale;
                break;
            case 6: // West -> snap to west edge (minX)
                pos.x = initialTile.x * Tile.xzScale;
                break;
            }
        }

        transform.position = pos;
    }

    /// <summary>
    /// Whether two sub tile coordinates fall on the same half of the tile, and so on the same
    /// wall of the pair that share an axis.
    /// </summary>
    private static bool SameTileEdge(int a, int b)
    {
        return (a < 4) == (b < 4);
    }

    /// <summary>
    /// Finds a door on the tile. Prefers <see cref="Tile.door"/> when already set; otherwise walks the
    /// object chain (needed when this runs before Door.PostLoadInitialize assigns the tile reference).
    /// The chain is walked on <paramref name="level"/>, the tile's own level: a save load initializes
    /// the objects of every level while the loaded level is the save's, and the same index on another
    /// level can be a door, which would pull a control on level 1 onto a door's face on level 6.
    /// </summary>
    private static Door FindDoorOnTile(Tile tile, int level)
    {
        if (tile == null)
        {
            return null;
        }

        if (tile.door != null)
        {
            return tile.door;
        }

        UUObject tileObj = LevelLoader.GetObj(tile.firstObject, level);
        while (tileObj != null)
        {
            if (tileObj.getClass == EClass.Doors)
            {
                return tileObj.GetComponent<Door>();
            }

            tileObj = tileObj.chainIndex > 0 ? LevelLoader.GetObj(tileObj.chainIndex, level) : null;
        }

        return null;
    }

    protected void TryStolen()
    {
        // seems the ownership is pretty broad - just a race
        if (DataLoader.sDataLoader.comObjProps[(int)type].canBeOwned || type == EObjectType.DoTrap)
        {
            // Counted from the object, and looked at 12 height units (an eighth of a floor step each)
            // above it (UW.EXE 0x71727).
            Critter.TheftCheck(ownerIndex & 63, transform.position + 12.0f / 8.0f * Tile.yScale * Vector3.up);
        }

        if (LevelLoader.sLevelLoader.loadedLevel == 2)
        {
            Tile t = LevelLoader.GetClosestTile(PlayerObject.Player.mainCamera.transform.position);
            if (t.x is >= 4 and <= 10 && t.y is >= 20 and <= 26)
            {
                if (type is EObjectType.Coin or EObjectType.GoldCoin or EObjectType.GoldChain or EObjectType.GoldPlate or EObjectType.Sceptre)
                {
                    PlayerData.sData.raidedTreasury = true;
                }
            }
        }
    }

    /// <summary>
    /// What the player picks up belongs to nobody from then on, so dropping it and taking it
    /// again is no second theft. The original clears the owner of an ownable object after the
    /// theft check, whether or not anyone saw it, unless the owner's low five bits are above 27
    /// (UW.EXE 0x719ca, player_grabbed, CRITTIME.C). Called on the part taken, so the rest of a
    /// pile left on the floor keeps its owner, as the original's copy does (AskHowMany,
    /// INVPANEL.C).
    /// </summary>
    protected void ForgetOwnerOnPickUp()
    {
        if (DataLoader.sDataLoader.comObjProps[(int)type].canBeOwned && (ownerIndex & 31) <= 27)
        {
            ownerIndex = 0;
        }
    }

    public virtual void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        if (sender == null && action == EAction.Use) // change to pickup...
        {
            if (isPortable)
            {
                // A trap found on the object stops the pick-up and asks instead (TrapSearch.TryPickup).
                if (TrapSearch.TryPickup(this))
                {
                    Interaction.sInt?.ClearWorldPickupIntentFlags();
                    return;
                }

                if (quantity > 1)
                {
                    // pop up the how many dialog 
                    HowMany.AskHowMany(EHowManyReason.Pickup, this);
                    return;
                }
                else
                {
                    // too heavy, it stays where it is (PlayerObject.RefuseTooHeavy(); a part of a pile in PickUpSome())
                    if (PlayerObject.RefuseTooHeavy(carryWeightWithContents))
                    {
                        Interaction.sInt?.ClearWorldPickupIntentFlags();
                        return;
                    }

                    if (Interaction.sInt != null
                        && (Interaction.sInt.MouseLeftHoldPortablePickupUse
                            || Interaction.sInt.TryConsumeWorldPickupIntentForImmediatePickup()))
                    {
                        TryStolen();
                        ForgetOwnerOnPickUp();
                        SendPickupToTrigger();
                        gameObject.SetActive(false);
                        LevelLoader.worldObj.Remove(this);
                        Utils.PlayClip2d(PlayerObject.Player.pickupClip);
                        RemoveFromLevelObjectsRecursive();
                        Inventory.sInv.BeginWorldPickupFromGround(this);
                        Interaction.sInt.ClearWorldPickupIntentFlags();
                        return;
                    }

                    TryStolen();
                    ForgetOwnerOnPickUp();
                    SendPickupToTrigger();
            
                    gameObject.SetActive(false);
                    Inventory.Add(this);
                    Utils.PlayClip2d(PlayerObject.Player.pickupClip);
                    LevelLoader.worldObj.Remove(this);
                    
                    // Remove from level.objects[] array recursively (handles containers and their contents)
                    RemoveFromLevelObjectsRecursive();
                    TutorialManager.NotifyPickup();
                    if (Interaction.sInt != null && Interaction.sInt.KeyboardUse)
                    {
                        Inventory.sInv.ShowPanelOn(this);
                    }

                    // A pick-up does not hand the object's list a use: that is what a use is for.
                    return;
                }
            }
            else if (!isLinked || link == 0 || stackable)
            {
                Messages.Add(1, 96); // can't pick up
            }
        }

        // only check for linked when interacting - not for example entering a move trigger
        if (isLinked)
        {
            TryChainInteraction(action);
        }
    }

    public void PickUpSome(int howMany)
    {
        PickUpSome(howMany, false);
    }

    /// <param name="worldDragToHandOnly">From right-hold/drag pickup: hold in cursor only; do not merge or add to inventory until placed.</param>
    /// <param name="showInInventory">From the F key: open the inventory on what was put in the pack.</param>
    public void PickUpSome(int howMany, bool worldDragToHandOnly, bool showInInventory = false)
    {
        if (howMany == 0)
            return;

        // The part asked for is weighed after the how many, as the original does (player_3dget, INTERACT.C): too
        // heavy, the whole pile stays on the floor.
        if (PlayerObject.RefuseTooHeavy(howMany == quantity ? carryWeightWithContents : carryWeight * howMany))
        {
            return;
        }

        TryStolen();
        SendPickupToTrigger();
        Utils.PlayClip2d(PlayerObject.Player.pickupClip);

        if (worldDragToHandOnly)
        {
            if (howMany == quantity)
            {
                ForgetOwnerOnPickUp();
                gameObject.SetActive(false);
                LevelLoader.worldObj.Remove(this);
                RemoveFromLevelObjectsRecursive();
                Inventory.sInv.BeginWorldPickupFromGround(this);
            }
            else
            {
                UUObject obj = LevelLoader.CreateObjectOfType(type);
                Inventory.CopyPeeledStackProperties(this, obj);
                obj.quantity = howMany;
                obj.PostLoadInitialize();
                obj.ForgetOwnerOnPickUp();
                quantity -= howMany;
                Inventory.sInv.BeginWorldPickupFromGround(obj);
            }
            TutorialManager.NotifyPickup();
            return;
        }

        UUObject picked = this;
        if (howMany == quantity)
        {
            ForgetOwnerOnPickUp();
            gameObject.SetActive(false);
            LevelLoader.worldObj.Remove(this);
            Inventory.Add(this);
            RemoveFromLevelObjectsRecursive();
        }
        else
        {
            UUObject obj = LevelLoader.CreateObjectOfType(type);
            Inventory.CopyPeeledStackProperties(this, obj);
            obj.quantity = howMany;
            obj.PostLoadInitialize();
            obj.ForgetOwnerOnPickUp();
            Inventory.Add(obj);
            quantity -= howMany;
            picked = obj;
        }

        if (showInInventory)
        {
            Inventory.sInv.ShowPanelOn(picked);
        }

        TutorialManager.NotifyPickup();
    }

    public void TryChainInteraction(EAction action)
    {
        if (link != 0 && !stackable)
        {
            UUObject chained = LevelLoader.GetObj(link);
            if (chained != null)
            {
                chained.TryInteract(this, this, action);
            }
        }
    }
    
    protected void TryChainInteraction(UUObject originator, UUObject sender, EAction action)
    {
        if (link != 0 && !stackable)
        {
            UUObject chained = LevelLoader.GetObj(link);
            if (chained != null)
            {
                chained.TryInteract(originator, this, action);
            }
        }
    }

    protected void TryChainLinkedInteraction(EAction action)
    {
        if (isLinked && link != 0)
        {
            UUObject chained = LevelLoader.GetObj(link);
            if (chained != null)
            {
                chained.TryInteract(this, this, action);
            }
        }
    }

    /// <summary>
    /// A look at this object sets off the look trigger its list starts with.
    /// </summary>
    /// <remarks>
    /// In the original a look sends event 5 down the list of the object looked at, from the view
    /// (UW.EXE 0x26e10) and from the inventory (0x2718b) alike, and a look trigger is the one
    /// thing that answers event 5. Only a trigger is handed the look, because a door, say, opens
    /// or closes on any action at all.
    /// </remarks>
    public void SendLookToTrigger()
    {
        if (GetFirstTrigger() != null)
        {
            TryChainInteraction(EAction.Look);
        }
    }

    /// <summary>Whether a look at this object sets off a look trigger (SendLookToTrigger()): what Reveal looks for (Magic.CastReveal()).</summary>
    public bool HasLookTrigger => GetFirstTrigger() is { type: EObjectType.LookTrigger };

    /// <summary>The kind of the trap a look at this object sets off first, 0 when none: what Reveal tells of it.</summary>
    public EObjectType LookTriggerTrapType =>
        GetFirstTrigger() is { type: EObjectType.LookTrigger } trigger && trigger.link != 0
        && LevelLoader.GetObj(trigger.link) is UUObject trap ? trap.type : 0;

    /// <summary>
    /// The pick-up trigger that taking this object from the world sets off, or null.
    /// </summary>
    public Trigger GetPickupTrigger()
    {
        Trigger trigger = GetFirstTrigger();
        return trigger != null && trigger.type == EObjectType.PickupTrigger ? trigger : null;
    }

    /// <summary>
    /// Taking this object from the world sets off the pick-up trigger its list starts with.
    /// </summary>
    /// <remarks>
    /// In the original the Get handler (UW.EXE 0x26b8e) takes an object through 0x26b3e, which
    /// sends event 2 down the object's list while the object is still on its tile, and only then
    /// unhooks it from that tile (0x29f99). Event 2 has no other sender - 0x26b60 is the only call
    /// of the event dispatch that pushes it - so taking an object out of a container in the
    /// inventory sets nothing off. A pick-up trigger answers it with no roll (0x83b3b: the Search
    /// roll is on event 5 only), and a trap hung straight on the object does not, since the
    /// dispatch fires one of those only on a use (0x385d6).
    /// </remarks>
    private void SendPickupToTrigger()
    {
        if (GetPickupTrigger() != null)
        {
            TryChainInteraction(EAction.Pickup);
        }
    }

    /// <summary>
    /// The trigger this object's list starts with, or null.
    /// </summary>
    /// <remarks>
    /// Not when the link is not a list: the original returns at once for an object with its
    /// quantity bit set (0x385df), which is isLinked false here, and UUObject.stackable is the
    /// remake's own test for a link that is a count.
    ///
    /// Only on the level the object came from. Here a carried object keeps its link, an index in
    /// that level's data, and the trigger stays behind on that level, so elsewhere the index is
    /// another object. The original fires it on any level: a carried object takes its list along
    /// from level to level (0x78476, 0x7863b), but the trigger's own link to its trap is copied as
    /// a bare number, so on another level the chain starts from whatever object has that number
    /// there, run as a trap chosen by the low bits of its type (0x83dad). On its own level the
    /// two agree. An object whose level is not known is taken to be at home, as
    /// Wand.GetLinkedSpell() does.
    /// </remarks>
    private Trigger GetFirstTrigger()
    {
        int loadedLevel = LevelLoader.sLevelLoader.loadedLevel;
        int homeLevel = originalLevel > 0 ? originalLevel : loadedLevel;
        if (isLinked && link != 0 && !stackable && homeLevel == loadedLevel)
        {
            return LevelLoader.GetObj(link) as Trigger;
        }
        return null;
    }

    /// <summary>
    /// A look at this object in the inventory or on the paperdoll: the look trigger first, as the
    /// original's inventory look sends event 5 before the description (UW.EXE 0x2718b), and then
    /// the primary action.
    /// </summary>
    public void InventoryLook()
    {
        SendLookToTrigger();
        TryInventoryUse();
    }

    /// <summary>Inventory / paperdoll primary action — same as gamepad A on an item (inspect by default).</summary>
    public virtual void TryInventoryUse()
    {
        Messages.Add($"You see {GetLookName()}.");
        AddCloseLookLine();
    }

    /// <summary>
    /// A line a look adds after the description, at hand's reach or in the inventory, as UW.EXE
    /// 0x7c621 (SpecialLook, LOOK.C) prints after LookAt's: the world's look passes it a detail of 1
    /// within the pick range and 0 beyond (player_3dlook, INTERACT.C), the inventory's at least 1
    /// (inv_look). Null when there is none; the bones' is whose they are (Bones).
    /// </summary>
    public virtual string GetCloseLookLine()
    {
        return null;
    }

    public void AddCloseLookLine()
    {
        string line = GetCloseLookLine();
        if (!string.IsNullOrEmpty(line))
        {
            Messages.Add(line);
        }
    }

    /// <summary>Inventory / paperdoll secondary action — mouse RMB; default none.</summary>
    public virtual void TryInventorySecondaryUse()
    {
    }

    public bool ContainsRecursive(EObjectType typeId)
    {
        bool found = false;
        if (type == typeId)
        {
            found = true;
        }
        else if (contents != null)
        {
            foreach (UUObject obj in contents)
            {
                if (obj.ContainsRecursive(typeId))
                {
                    found = true;
                    break;
                }
            }
        }

        return found;
    }

    public void GetAllContents(List<UUObject> allContents)
    {
        if (contents != null && contents.Count > 0)
        {
            allContents.AddRange(contents);
            foreach (UUObject item in contents)
            {
                item.GetAllContents(allContents);
            }
        }
    }
    
    /// <summary>
    /// Removes this object from the level's objects[] array.
    /// Once picked up, an object can't be referenced by scripting.
    /// </summary>
    private void RemoveFromLevelObjects()
    {
        if (objectIndex > 0 && levelIndex == LevelLoader.sLevelLoader.loadedLevel)
        {
            if (LevelLoader.sLevelLoader.levels[levelIndex] != null)
            {
                // Only clear the slot for a portable object that actually owns it. Non-portable
                // script objects (locks, triggers, doors) are never picked up and must never be
                // blanked, even if a foreign object happens to share this objectIndex.
                if (isPortable && LevelLoader.GetObj(objectIndex, levelIndex) == this)
                {
                    LevelLoader.AssignLevelObjectSlot(levelIndex, objectIndex, null);
                }
            }
        }
    }
    
    /// <summary>
    /// Recursively removes this object and all contained items from the level's objects[] array.
    /// Used when picking up containers to ensure all nested items are removed.
    /// </summary>
    private void RemoveFromLevelObjectsRecursive()
    {
        // Remove this object
        RemoveFromLevelObjects();
        
        // Recursively remove all contained items
        if (contents != null && contents.Count > 0)
        {
            foreach (UUObject contentObj in contents)
            {
                if (contentObj != null)
                {
                    contentObj.RemoveFromLevelObjectsRecursive();
                }
            }
        }
    }

    /// <summary>Undo a world pickup that only set <see cref="Inventory.usingItem"/> (item was never added to a list).</summary>
    public void RestoreToWorldAfterCancelledHandPickup()
    {
        if (this == null)
            return;
        gameObject.SetActive(true);
        LevelLoader.worldObj.AddLast(this);
        if (objectIndex > 0 && levelIndex == LevelLoader.sLevelLoader.loadedLevel)
        {
            Level level = LevelLoader.sLevelLoader.levels[levelIndex];
            if (level != null)
                level.objects[objectIndex] = this;
        }
    }

    protected int GetTileX()
    {
        return (int)(transform.position.x / xzScale);
    }

    protected int GetTileY()
    {
        return (int)(transform.position.z / xzScale);
    }

    public virtual Tile GetTargetTile()
    {
        return LevelLoader.GetTile(quality, ownerIndex);
    }

    public EClass getClass => GetClass(type);

    public static EClass GetClass(EObjectType type)
    {
        if (type is EObjectType.Sling or EObjectType.Bow or EObjectType.JeweledBow or EObjectType.Crossbow)
        {
            return EClass.Weapons;
        }
        return (EClass)((int)type >> 4);
    }

    public int link
    {
        get => special;
        set => special = value;
    }

    public int weight => DataLoader.sDataLoader.comObjProps[(int)type].massStuff >> 4;

    public bool isCritter => getClass is >= EClass.CrittersA and <= EClass.CrittersD;

    public bool stackable => DataLoader.sDataLoader.comObjProps[(int)type].stackable && special < 368;

    public int quantity
    {
        get
        {
            if (stackable)
            {
                return special > 0 ? special : 1;
            }

            return 1;
        }
        set
        {
            if (stackable)
            {
                special = value;
            }
        }
    }

    public int totalWeight => weight * quantity;

    protected void PositionPossessedObject(UUObject obj, float maxDistance = 1.0f)
    {
        obj.PostLoadInitialize();

        Vector3 castStart = transform.position + Vector3.up;
        Vector2 randomCircle = Random.insideUnitCircle;
        randomCircle /= randomCircle.magnitude;
        Vector3 castDir = new Vector3(randomCircle.x, 0.0f, randomCircle.y);
        int layerMask = LayerMasks.EnvironmentAndCeiling;
        if (Physics.Raycast(castStart, castDir, out RaycastHit hit, maxDistance + 0.2f, layerMask))
        {
            obj.WorldInitialize(castStart + Mathf.Max(0, hit.distance - 0.2f) * castDir);
        }
        else
        {
            obj.WorldInitialize(castStart + maxDistance * castDir);
        }

        //Debug.DrawLine(castStart, obj.transform.position, Color.red, 100.0f);
    }

    protected void SpawnInventory()
    {
        int child = link;
        while (child != 0)
        {
            UUObject obj = LevelLoader.GetObj(child);
            child = obj.chainIndex;

            PositionPossessedObject(obj);
        }
    }

    public virtual bool isPortable => DataLoader.sDataLoader.comObjProps[(int)type].isPortable;

    public virtual bool IsDamageable()
    {
        return false;
    }

    public virtual int GetDefence()
    {
        return 0;
    }

    /// <summary>
    /// What the player is entitled to see of this item's protection. The same as
    /// <see cref="GetDefence"/> unless the piece carries an enchantment he has not identified: that
    /// still protects him in combat, it just must not announce itself through a number in the panel.
    /// </summary>
    public virtual int GetKnownDefence()
    {
        return GetDefence();
    }

    /// <summary>
    /// The magic protection this piece gives the body part it covers. The original keeps this apart
    /// from armour: armour is subtracted from the damage of a blow that lands, while this is
    /// subtracted from the attacker's attack score, so it stops the blow from landing at all. It
    /// lives in the four bytes at DS:0x266a, one per body part, rebuilt from the worn pieces
    /// (UW.EXE 0x7e1d0) and read by the to-hit roll (UW.EXE 0x24b8a).
    /// </summary>
    public virtual int GetMagicProtection()
    {
        return 0;
    }

    /// <summary>
    /// What the player is entitled to see of <see cref="GetMagicProtection"/>, on the same rule as
    /// <see cref="GetKnownDefence"/>: an enchantment he has not identified goes on protecting him
    /// without announcing itself.
    /// </summary>
    public virtual int GetKnownMagicProtection()
    {
        return GetMagicProtection();
    }

    /// <summary>
    /// The damage this piece takes off a blow that lands on the body part it covers, over and above
    /// its own armour. It is the other half of <see cref="GetMagicProtection"/>: the same effect 12,
    /// with bit 3 of the parameter set, which sends the value to the player's armour bytes instead
    /// of to the to-hit protection (UW.EXE 0x7e19c, 0x7e1d4).
    /// </summary>
    public virtual int GetToughness()
    {
        return 0;
    }

    /// <summary>
    /// What the player is entitled to see of <see cref="GetToughness"/>, on the same rule as
    /// <see cref="GetKnownDefence"/>.
    /// </summary>
    public virtual int GetKnownToughness()
    {
        return GetToughness();
    }

    /// <summary>
    /// Durability from this object's own stat table, used both for wear from damage and for repair
    /// difficulty. 255 means indestructible, which is the right default: a class with no durability
    /// table can be neither worn down nor repaired.
    /// </summary>
    public virtual int GetDurability()
    {
        return 255;
    }

    public virtual void TryDamage(int damage, Skills.ESkillTestResult result)
    {
    }

    /// <summary>
    /// Takes quality off a weapon or a piece of armour, worn or lying, as the original's
    /// damage_object does for every object that is not a creature or a door (UW.EXE 0x25f97,
    /// DAMAGE.C): the amount is shifted right by the quality class of the type (COMOBJ.DAT byte 6
    /// bits 2-3), so class 0 takes it whole, class 1 half, class 2 a quarter, and class 3 nothing;
    /// bit 13 of the object's first word spares it too. A piece at 0 is destroyed.
    /// </summary>
    /// <remarks>
    /// The durability of the type plays no part: that is the anvil's difficulty, not how fast a
    /// piece wears. So a jeweled weapon (class 2) or the jeweled shield (class 1) wears, slowly,
    /// and a crown (class 0) at full rate, while the anvil still refuses all of them, as the
    /// original's does (get_rep_diff, WORLDEV.C, reads durability 255 as -1). A worn or carried
    /// piece says so, as the original's DamageInventory (INVDATA.C) does, and when it breaks it
    /// leaves its remains at the player's feet (<see cref="GetBrokenRemainsType"/>).
    /// </remarks>
    public void WearDown(int amount)
    {
        int wearClass = GetWearClass();
        if (wearClass == 3 || isTurned)
        {
            return;
        }

        amount >>= wearClass;
        if (amount <= 0)
        {
            return;
        }

        quality = Mathf.Max(0, quality - amount);
        bool destroyed = quality == 0;
        if (!Inventory.sInv.IsInEquipmentSlot(this))
        {
            if (destroyed)
            {
                Utils.DestroyItem(this);
            }

            return;
        }

        string wasSlashWere = singularName.EndsWith('s') ? "were" : "was";
        if (destroyed)
        {
            Messages.Add($"Your {singularName} {wasSlashWere} destroyed.");
            Inventory.sInv.DropNearPlayer(GetBrokenRemainsType());
            Inventory.sInv.DestroyEquippedItem(this);
        }
        else
        {
            Messages.Add($"Your {singularName} {wasSlashWere} damaged.");
        }
    }

    /// <summary>The quality class <see cref="WearDown"/> shifts by: the type's, unless a class says otherwise.</summary>
    protected virtual int GetWearClass()
    {
        return qualityClass;
    }

    /// <summary>
    /// What a worn piece leaves when it breaks. The original drops a pile of debris for every piece,
    /// type 213 or 214 at random (UW.EXE 0x79c7f, DamageInventory, INVDATA.C); weapons and shields
    /// leave something that looks like them here (<see cref="WeaponBase"/>, <see cref="Armour"/>).
    /// </summary>
    public virtual EObjectType GetBrokenRemainsType()
    {
        return Random.Range(0, 2) == 0 ? EObjectType.PileOfDebrisD : EObjectType.PileOfDebrisE;
    }

    /// <summary>The kinds of damage this object is immune to, from its type (COMOBJ.DAT byte 8).</summary>
    public int resistances => DataLoader.sDataLoader.comObjProps[(int)type].resistances;

    /// <summary>
    /// Damage of a kind, with <paramref name="mask"/> in the bits of <see cref="Resistance"/>: the
    /// original filters it first (UW.EXE 0x25f0a), and a damage stopped there still reaches the
    /// target as 0, so a creature turns on whoever hit it all the same (0x1c2d2).
    /// </summary>
    public void TryDamage(int damage, Skills.ESkillTestResult result, int mask)
    {
        TryDamage(CutByWornResistance(Resistance.Filter(damage, mask, DamageResistances), mask), result);
    }

    /// <summary>
    /// What reaches the object of a damage the filter let through. All of it, but on a creature wearing a resistance
    /// that cuts rather than stops (Critter.CutByWornResistance()).
    /// </summary>
    protected virtual int CutByWornResistance(int amount, int mask)
    {
        return amount;
    }

    /// <summary>
    /// The resistances a damage meets: the type's own, and on a creature those of what it wears
    /// (Critter.GetWornGear()). <see cref="resistances"/> stays the type's, for what depends on the
    /// creature's nature rather than on what it carries, such as walking into lava.
    /// </summary>
    public virtual int DamageResistances => resistances;

    public virtual bool IsRepairable()
    {
        return false;
    }

    /// <summary>Held-item use at cursor/camera aim (pole, rock hammer, etc.). Default false.</summary>
    protected virtual bool TryUseAtAim()
    {
        return false;
    }

    /// <summary>
    /// Ray for cursor-held throw, mouse aim, or camera forward (gamepad).
    /// Priority: pending mouse throw ray, live screen ray, then camera forward.
    /// </summary>
    public static bool TryGetPlayerAimRay(out Vector3 origin, out Vector3 direction)
    {
        origin = default;
        direction = default;

        if (PlayerObject.Player == null || PlayerObject.Player.mainCamera == null)
        {
            return false;
        }

        Camera cam = PlayerObject.Player.mainCamera;

        if (Inventory.sInv != null && Inventory.sInv.TryPeekPendingMouseScreenRayWorldQuery(out Ray mouseRay))
        {
            origin = mouseRay.origin;
            direction = mouseRay.direction.sqrMagnitude > 1e-10f ? mouseRay.direction.normalized : cam.transform.forward;
            return true;
        }

        origin = cam.transform.position;
        direction = cam.transform.forward;

        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                origin = ray.origin;
                Vector3 d = ray.direction;
                direction = d.sqrMagnitude > 1e-10f ? d.normalized : cam.transform.forward;
            }
        }

        return true;
    }

    public static bool TryRaycastFromPlayerAim(out RaycastHit hit, float maxDistance, int layerMask)
    {
        hit = default;
        if (!TryGetPlayerAimRay(out Vector3 origin, out Vector3 direction))
        {
            return false;
        }

        return Physics.Raycast(origin, direction, out hit, maxDistance, layerMask);
    }

    public static bool TryRaycastFromPlayerAim<T>(out T component, float maxDistance, int layerMask) where T : Component
    {
        component = null;
        if (!TryRaycastFromPlayerAim(out RaycastHit hit, maxDistance, layerMask))
        {
            return false;
        }

        component = hit.collider.transform.root.GetComponent<T>();
        return component != null;
    }

    /// <summary>
    /// The anvil and the large boulder (type 340, MediumBoulder here; 339 is static already) never move in the
    /// original: a mover meets only a static object with a height, which the anvil has not (UW.EXE 0x29086
    /// (ObjectCheck, COLLIDE.C)), and pushes only one with a mass, which the boulder has not (UW.EXE 0x2b213
    /// (bounce_obj, OBJPHYS.C)). One a Tremor or a trap makes falls first, and once it lands lies as still as
    /// the others, as in the original.
    /// </summary>
    public static bool IsFixedOnceAtRest(EObjectType type)
    {
        return type is EObjectType.Anvil or EObjectType.MediumBoulder;
    }

    /// <summary>
    /// How much bigger than the model that is drawn an object's collider is, for the types whose collider is
    /// made from their mesh (LevelLoader.CreateObjectOfType()). The large boulder (type 340, MediumBoulder
    /// here) is the one a trap drops behind the player in a corridor one tile wide, to close the way back, and
    /// in the original nothing passes it: a jump on that floor rises 7 units against the boulder's 15, and a
    /// body in the air is stopped by an object it overlaps (UW.EXE 0x1d1bc (do_player_input, PHYSICS.C),
    /// 0x2d7e9 (get_pcoll, MOTION.C)). Our model is uneven, and on its low side a jump got onto it and past:
    /// a tenth more, about its bottom, closes the corridor (the user's tests and choice, 27 December 2026:
    /// the shape alone, not the model, which stays as it looks).
    /// </summary>
    public static float ColliderScale(EObjectType type)
    {
        return type == EObjectType.MediumBoulder ? 1.1f : 1.0f;
    }

    /// <summary>
    /// The kilograms in a stone, for the bodies' masses only: COMOBJ.DAT weighs every type in tenths of one.
    /// Not the imperial 6.35 kg, which made a dagger weigh 5 kg; the user's scale of 1 December 2026.
    /// </summary>
    public const float KgPerStone = 2.0f;

    /// <summary>What the object weighs with everything in it, in tenths of a stone, as COMOBJ.DAT gives it.</summary>
    public int weightWithContents
    {
        get
        {
            int w = totalWeight;
            if (contents != null)
            {
                foreach (UUObject inside in contents)
                {
                    if (inside != null)
                    {
                        w += inside.weightWithContents;
                    }
                }
            }

            return w;
        }
    }

    /// <summary>
    /// What the object weighs in the load the player carries, in hundredths of a stone: COMOBJ.DAT's tenths, but
    /// for the small things the format cannot weigh below a tenth (ours, mod 160): a common coin, a key, the lockpick
    /// and the strong thread 0.02 stones, a gem 0.05. At the data's 0.1 fifty coins weighed five stones, more than a
    /// broadsword, and the keys of a whole game two. Rings and the gold coin keep the data's weight.
    /// </summary>
    public int carryWeight
    {
        get
        {
            if (type is EObjectType.Coin or EObjectType.KeyA or EObjectType.Lockpick or EObjectType.StrongThread
                or >= EObjectType.KeyB and <= EObjectType.KeyN)
            {
                return 2;
            }

            if (type is >= EObjectType.Ruby and <= EObjectType.Emerald)
            {
                return 5;
            }

            return 10 * weight;
        }
    }

    /// <summary>The load of the object with everything in it, in hundredths of a stone: a stack counts its quantity.</summary>
    public int carryWeightWithContents
    {
        get
        {
            int w = carryWeight * quantity;
            if (contents != null)
            {
                foreach (UUObject inside in contents)
                {
                    if (inside != null)
                    {
                        w += inside.carryWeightWithContents;
                    }
                }
            }

            return w;
        }
    }

    /// <summary>
    /// The mass of the object's body in kilograms: its weight in COMOBJ.DAT with what it holds, a stone being
    /// 2 kg, so a dagger is 1.6 kg, a chair 16 and a boulder 25.6; a type the data gives no weight is 1 kg. The
    /// exceptions: the nightstand, which has no weight there; the orb, whose 0.4 stones rolled away at a touch
    /// (5 kg, the user's choice); the anvil and the large boulder, whose 0.4 and 0 stones are no weight at all
    /// for things nothing moves (<see cref="IsFixedOnceAtRest"/>).
    /// </summary>
    public float BodyMass()
    {
        switch (type)
        {
        case EObjectType.Nightstand:
            return 24.0f;
        case EObjectType.Orb:
            return 5.0f;
        case EObjectType.Anvil:
        case EObjectType.MediumBoulder:
            return 200.0f;
        }

        int w = weightWithContents;
        return w > 0 ? w * (KgPerStone / 10.0f) : 1.0f;
    }

    /// <summary>Gives the object's bodies its mass now: at its creation, and before a throw, when a pile or a bag may have changed.</summary>
    public void RefreshBodyMass()
    {
        float mass = BodyMass();
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
        {
            rb.mass = mass;
        }
    }

    /// <summary>
    /// What a walker pushes: the static objects the original's mover pushes - the orb, the chair and the
    /// boulder (type 341), which have a height and a mass (UW.EXE 0x2b213 (bounce_obj, OBJPHYS.C)) - and the
    /// nightstand, ours. Everything else lying on the floor has no height there, and every mover passes it.
    /// </summary>
    public static bool IsPushable(EObjectType type)
    {
        return type is EObjectType.Orb or EObjectType.Chair or EObjectType.Boulder or EObjectType.Nightstand;
    }

    /// <summary>
    /// The pushable types on the layer Objects, which the player and the creatures walk through: each gets a
    /// copy of its colliders on the layer Default, which both meet, as the barrel's PlayerCollision does.
    /// </summary>
    public static bool NeedsBumper(EObjectType type)
    {
        return type is EObjectType.Orb or EObjectType.Chair;
    }

    /// <summary>
    /// The push of a walk, in newtons. The floor's friction takes 0.6 g of it, so it moves a body of up to
    /// 68 kg: the orb (5 kg) at 74 m/s2, a chair (16 kg) at 19, the nightstand (24) at 11, a boulder (25.6) at 10.
    /// </summary>
    private const float PushForce = 400.0f;

    /// <summary>A pushed body is stopped this long after the last push, so that it does not rock for good.</summary>
    private const float StopAfterPushSeconds = 2.0f;

    /// <summary>
    /// A walker's controller meets something: the player's or a creature's. A pushable body is pushed, as the
    /// original's mover pushes what it walks into, whoever it is (UW.EXE 0x2b383 (do_objhit, OBJPHYS.C) hands
    /// it to 0x2b213 (bounce_obj)): along the walk, at the height of the body's centre, so it slides and turns
    /// but does not tip. Its mass and the floor's friction decide how soon it gets going, and it never goes
    /// faster than <paramref name="speed"/>, the walk that pushes it. Once a frame for each walker.
    /// </summary>
    public static void PushOnContact(ControllerColliderHit hit, float speed, Component pusher)
    {
        // A side the walk meets, not a top it stands on: the move's own direction leans down by the few m/s
        // that keep a walker on the ground.
        Rigidbody body = hit.rigidbody;
        if (body == null || body.isKinematic || hit.normal.y > 0.7f)
        {
            return;
        }

        UUObject pushed = body.GetComponent<UUObject>();
        Vector3 along = new Vector3(hit.moveDirection.x, 0.0f, hit.moveDirection.z);
        if (pushed == null || !IsPushable(pushed.type) || along.sqrMagnitude < 0.0001f)
        {
            return;
        }

        int pusherId = pusher.GetInstanceID();
        if (pushed.lastPushFrame == Time.frameCount && pushed.lastPusherId == pusherId)
        {
            return;
        }

        pushed.lastPushFrame = Time.frameCount;
        pushed.lastPusherId = pusherId;
        pushed.stopAfterPushAt = Time.time + StopAfterPushSeconds;
        along.Normalize();
        float gain = Mathf.Min(PushForce * Time.deltaTime / body.mass, speed - Vector3.Dot(body.linearVelocity, along));
        if (gain > 0.0f)
        {
            Vector3 at = new Vector3(hit.point.x, body.worldCenterOfMass.y, hit.point.z);
            body.AddForceAtPosition(body.mass * gain * along, at, ForceMode.Impulse);
        }
    }

    /// <summary>
    /// Two seconds after the last push the body is stopped and put to sleep: a nightstand pushed on an uneven
    /// floor rocked for good. One falling is left to fall.
    /// </summary>
    private void StopAfterPush()
    {
        stopAfterPushAt = 0.0f;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic || rb.linearVelocity.y < -1.0f)
        {
            return;
        }

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();
    }

    // A thrown or fired object is watched until it rests (WatchUntilRest()).
    [System.NonSerialized] private bool watchFlight;
    private bool hasOpenPose;
    private Vector3 openPosition;
    private Quaternion openRotation;
    private float watchStillSeconds;
    private int watchedFrame;
    private int putBacks;

    // How far below its tile's floor a point of a thrown object may go before it counts as through the floor: its
    // centre of mass a few centimetres, since a body resting on the floor holds it above; its origin a little more,
    // since a model's origin, usually at its base, can sit a little under it.
    private const float CentreThroughFloor = 0.05f;
    private const float OriginThroughFloor = 0.1f;

    // How many times one flight may be put back: if the body is still found through at the place it is put back, it
    // is left where it is, rather than put back over and over.
    private const int MaxPutBacks = 3;

    /// <summary>
    /// Watches a thrown or fired object until it comes to rest: should its centre go through a wall or a floor of
    /// the level, it is put back where it last was in the open, at rest, and falls from there. The level's walls
    /// are one-sided, so a long object spinning in flight could cross one within a physics step and be pushed out
    /// on the far side, inside the rock or under the floor, where nobody could reach it; the Standard of Honor
    /// did so against a wall. The original's objects never leave the open tiles.
    /// </summary>
    public void WatchUntilRest()
    {
        watchFlight = true;
        hasOpenPose = false;
        putBacks = 0;
        watchStillSeconds = 0.0f;
        watchedFrame = Time.frameCount;
    }

    private void WatchFlight()
    {
        // the body may be on a child of the object, as Inventory.TryThrow() finds it
        Rigidbody rb = GetComponentInChildren<Rigidbody>();
        // gone back to a hand or a pack in between (an inactive object is not updated), or its body taken away
        if (rb == null || rb.isKinematic || Time.frameCount - watchedFrame > 1)
        {
            watchFlight = false;
            return;
        }
        watchedFrame = Time.frameCount;

        // the centre of mass, and the body's origin: the foot of a long object such as the Standard is 0.75 m from
        // its centre, and could stay in the rock with the centre in the open
        if (IsInTheOpen(rb.worldCenterOfMass, CentreThroughFloor) && IsInTheOpen(rb.position, OriginThroughFloor))
        {
            hasOpenPose = true;
            openPosition = rb.position;
            openRotation = rb.rotation;
        }
        else if (hasOpenPose)
        {
            if (++putBacks > MaxPutBacks)
            {
                Debug.Log($"Level {LevelLoader.sLevelLoader.loadedLevel}: {name} still through a wall or a floor at {rb.worldCenterOfMass} after {MaxPutBacks} put-backs. Left there.");
                watchFlight = false;
                return;
            }
            Debug.Log($"Level {LevelLoader.sLevelLoader.loadedLevel}: {name} went through a wall or a floor at {rb.worldCenterOfMass}, origin {rb.position}. Put back in the open.");
            rb.position = openPosition;
            rb.rotation = openRotation;
            rb.transform.SetPositionAndRotation(openPosition, openRotation);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        bool still = rb.IsSleeping()
            || (rb.linearVelocity.sqrMagnitude < 0.0025f && rb.angularVelocity.sqrMagnitude < 0.01f);
        watchStillSeconds = still ? watchStillSeconds + Time.deltaTime : 0.0f;
        if (rb.IsSleeping() || watchStillSeconds >= 0.5f)
        {
            watchFlight = false;
        }
    }

    /// <summary>
    /// True when a point is in the open part of a tile, not deeper than <paramref name="belowFloor"/> under its floor:
    /// not in a solid tile, nor in the solid half of a diagonal one (Tile.GetCenter() gives the open half's corner).
    /// </summary>
    private static bool IsInTheOpen(Vector3 p, float belowFloor)
    {
        Tile t = LevelLoader.GetTile(p);
        if (t == null || t.type == 0)
        {
            return false;
        }

        float u = p.x / Tile.xzScale - t.x;
        float v = p.z / Tile.xzScale - t.y;
        bool openHalf = t.type switch
        {
            2 => u > v,
            3 => u + v < 1.0f,
            4 => u + v > 1.0f,
            5 => u < v,
            _ => true,
        };
        return openHalf && p.y >= t.GetStandingFloorY(p.x, p.z) - belowFloor;
    }

    /// <summary>Takes the body away once it has been still for half a second: from then on nothing moves it.</summary>
    private void FixOnceAtRest()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            fixWhenAtRest = false;
            return;
        }

        bool still = rb.IsSleeping()
            || (rb.linearVelocity.sqrMagnitude < 0.0025f && rb.angularVelocity.sqrMagnitude < 0.01f);
        stillSeconds = still ? stillSeconds + Time.deltaTime : 0.0f;
        if (rb.IsSleeping() || stillSeconds >= 0.5f)
        {
            Destroy(rb);
            fixWhenAtRest = false;
        }
    }

    public static Anvil FindAnvil()
    {
        int layerMask = 1 << LayerMask.NameToLayer("Objects");
        if (TryRaycastFromPlayerAim(out Anvil anvil, 4.0f, layerMask))
        {
            return anvil;
        }

        return null;
    }

    /// <summary>
    /// Gamepad inventory X-hold row: label beside the charge ring when not using mouse UI.
    /// Non-null replaces the default &quot;Throw&quot; label; <see cref="Inventory"/> still draws &quot;Repair&quot; first when <see cref="IsRepairable"/> and an anvil are in range.
    /// </summary>
    public virtual string GetGamepadChargeThrowVerbOrNull()
    {
        return null;
    }

    public virtual bool Throw()
    {
        if (IsRepairable())
        {
            Anvil anvil = FindAnvil();
            if (anvil)
            {
                anvil.TryInteract(this, this, EAction.Use);
                return true;
            }
        }

        return false;
    }

    public virtual Texture2D GetInventoryTex()
    {
        if (typeNum < DataLoader.sDataLoader.objTex.Length)
        {
            return DataLoader.sDataLoader.objTex[typeNum];
        }
        return null;
    }

    public virtual void NameEnchantment(bool spawnParticleEffect = true)
    {
        // A talisman is named too: the spell describes it by its own text (UW.EXE 0x7c6d3 (talisman_desc, LOOK.C)).
        if (!string.IsNullOrEmpty(enchantmentName) || IsTalisman)
        {
            loreResult = Skills.ESkillTestResult.CriticalSuccess;
            if (spawnParticleEffect)
            {
                ParticleSpawner.SpawnParticle(EParticleType.MagicNameEnchantment, transform.position);
            }
        }
        Messages.Add($"You see {GetLookName()}.");
    }

    protected virtual void GetQualityString(StringBuilder sb)
    {
        int qualityOffset = GetQualityOffset();
        if (qualityOffset != -1)
        {
            sb.Append(StringLoader.GetString(5, qualityOffset + GetQualityIndex()));
            sb.Append(" ");
        }
    }

    /// <summary>
    /// When Lore has increased since the last evaluation, roll once (same rules as the old GetLookName side effect).
    /// Invoked at the start of GetLookName and from PopulateSaveData before serializing.
    /// </summary>
    public void ApplyLoreSkillCatchUpIfNeeded()
    {
        if (!String.IsNullOrEmpty(enchantmentName) || IsTalisman)
        {
            int loreSkill = Skills.GetSkill(ESkill.Lore);
            if (loreResultLoreLevel < loreSkill)
            {
                loreResultLoreLevel = loreSkill;
                // Difficulty 10, as the original's look at an item: UW.EXE 0x2723e (inv_look, INTERACT.C).
                // 8 is the sequel's.
                Skills.ESkillTestResult newLoreResult = Skills.GetResult(loreSkill, 10);
                if (newLoreResult > loreResult)
                {
                    loreResult = newLoreResult;
                }
            }
        }
    }

    /// <summary>
    /// A talisman is known as one only once a critical Lore result, or Name Enchantment, has named it; until then
    /// it is a shiny sword, an iron ring, a taper, with its condition word. In the original a critical result of the
    /// look in the pack names it (UW.EXE 0x2718b (inv_look, INTERACT.C), lore 3 to UW.EXE 0x7c6d3 (talisman_desc,
    /// LOOK.C)); the remake rolls on any look, as for an enchanted item.
    /// </summary>
    private bool IsTalisman => DataLoader.sDataLoader.comObjProps[(int)type].isTalisman;

    private void AddArticle(StringBuilder sb)
    {
        string article = quantity > 1 ? pluralArticle : singularArticle;
        if (article == "a " || article == "an ")
        {
            // Check first character of the current StringBuilder content
            if (sb.Length > 0)
            {
                article = Utils.IsVowel(sb[0]) ? "an " : "a ";
            }
        }

        if (quantity > 1 && article == "")
        {
            sb.Insert(0, " ");
            sb.Insert(0, quantity);
        }
        else
        {
            sb.Insert(0, article);
        }
    }

    public virtual string GetLookName()
    {
        ApplyLoreSkillCatchUpIfNeeded();
        lookNameBuilder.Clear();
        
        GetQualityString(lookNameBuilder);

        // One routine gives both words, in the same place before the noun: "magical " at the
        // second level of detail, and at the third "cursed " for a cursed object, which then gets
        // no " of ..." (UW.EXE 0x7bd5a; the words are at DS:0x1920 and DS:0x1929).
        if (!String.IsNullOrEmpty(enchantmentName) && loreResult == Skills.ESkillTestResult.Success)
        {
            lookNameBuilder.Append("magical ");
        }
        else if (IsKnownCursed())
        {
            lookNameBuilder.Append("cursed ");
        }

        AppendLookAdjectives(lookNameBuilder);
        lookNameBuilder.Append(quantity > 1 ? pluralName : singularName);

        AddArticle(lookNameBuilder);

        if (loreResult != Skills.ESkillTestResult.CriticalSuccess)
        {
            return lookNameBuilder.ToString();
        }

        return GetIdentifiedName(lookNameBuilder.ToString());
    }

    /// <summary>
    /// The name at a given level of detail, as GetLookName() gives it, without a Lore roll and
    /// without changing what the object keeps: for the trader's goods on the trade table.
    /// </summary>
    public string GetLookNameAt(Skills.ESkillTestResult detail)
    {
        Skills.ESkillTestResult keptResult = loreResult;
        int keptLevel = loreResultLoreLevel;
        loreResult = detail;
        loreResultLoreLevel = int.MaxValue;
        try
        {
            return GetLookName();
        }
        finally
        {
            loreResult = keptResult;
            loreResultLoreLevel = keptLevel;
        }
    }

    public virtual string GetUnderCursorName()
    {
        return GetLookName();
    }

    /// <summary>
    /// Words of the object's own state, put just before its noun in the look and under the cursor,
    /// after the quality and "magical": a spiked door is "a sturdy spiked door".
    /// </summary>
    protected virtual void AppendLookAdjectives(StringBuilder sb)
    {
    }

    protected virtual string GetIdentifiedName(string baseName)
    {
        // A cursed object already says so before its noun; see GetLookName().
        if (loreResult == Skills.ESkillTestResult.CriticalSuccess && !String.IsNullOrEmpty(enchantmentName)
            && !IsKnownCursed())
        {
            lookNameBuilder.Clear();
            lookNameBuilder.Append(baseName);
            lookNameBuilder.Append(" of ");
            lookNameBuilder.Append(enchantmentName);
            return lookNameBuilder.ToString();
        }

        return baseName;
    }

    /// <summary>
    /// Identified, and cursed: every one of the sixteen grades, 144 to 159, not just the first.
    /// </summary>
    private bool IsKnownCursed()
    {
        return loreResult == Skills.ESkillTestResult.CriticalSuccess && !String.IsNullOrEmpty(enchantmentName)
               && Enchantment.KindOf(enchantmentNumber) == Enchantment.KindCursed;
    }

    public string GetNonMagicalName()
    {
        lookNameBuilder.Clear();
        GetQualityString(lookNameBuilder);
        lookNameBuilder.Append(quantity > 1 ? pluralName : singularName);
        AddArticle(lookNameBuilder);
        return lookNameBuilder.ToString();
    }

    /// <summary>
    /// Where the six condition words of this type start in block 5, or -1 for none: the set COMOBJ.DAT gives the
    /// type (ComObjProps.qualityWords), as the original's look reads it (UW.EXE 0x7ba10 (LookAt, LOOK.C)). A type
    /// without a name has none.
    /// </summary>
    protected virtual int GetQualityOffset()
    {
        int words = DataLoader.sDataLoader.comObjProps[(int)type].qualityWords;
        if (words == ComObjProps.NoQualityWords || StringLoader.GetString(4, (int)type) == "")
        {
            return -1;
        }
        return 6 * words;
    }

    public virtual int GetQualityIndex()
    {
        return QualityIndexOf(quality);
    }

    /// <summary>
    /// Which of the six words a quality takes: the first at quality 0, the sixth for quality class 3, which does not
    /// wear, otherwise one for each sixteen points (UW.EXE 0x7ba10 (LookAt, LOOK.C)).
    /// </summary>
    protected int QualityIndexOf(int someQuality)
    {
        if (someQuality <= 0)
        {
            return 0;
        }
        return qualityClass == 3 ? 5 : 1 + someQuality / 16;
    }

    public virtual float GetInteractionDistance()
    {
        return 3.0f;
    }

    /// <summary>
    /// Casts the spell of an item used from the pack, through the items' wait (Magic.BeginItemSpell()).
    /// Returns whether the use is spent: false only when it is too soon, so that a wand keeps its charge
    /// (itemKept); a potion or a scroll is used up either way.
    /// </summary>
    protected bool UseEnchantedScrollOrPotion(bool anonymous = false, bool itemKept = false)
    {
        if (!String.IsNullOrEmpty(enchantmentName))
        {
            switch (Magic.sMagic.BeginItemSpell(itemKept))
            {
            case Magic.EItemSpell.TooSoon:
                return false;
            case Magic.EItemSpell.Forbidden:
                return true;
            }

            // all potions and wands accounted for

            if (enchantmentNumber == Magic.StringIndexManaBoost)
            {
                Magic.sMagic.RestoreMana(Magic.ManaPotionGain(3));
                if (Magic.sMagic.defaultCastSound != null)
                {
                    Utils.PlayClip2d(Magic.sMagic.defaultCastSound);
                }
                return true;
            }

            if (enchantmentNumber == Magic.StringIndexHallucination)
            {
                // Kind 13 parameter 5, carried by five red potions, a green one and a scroll: the
                // message, then the original's hallucination counter at 3 (UW.EXE 0x34619), which
                // the remake shows as the mushroom's trip, started at once.
                Messages.Add(1, 228); // "Your vision distorts and you feel light headed."
                PlayerObject.Player.GetComponent<PlayerEffectsController>()?.StartHallucination();
                return true;
            }

            if (enchantmentNumber == Magic.StringIndexRestoreMana)
            {
                Magic.sMagic.RestoreMana(Magic.ManaPotionGain(9));
                if (Magic.sMagic.defaultCastSound != null)
                {
                    Utils.PlayClip2d(Magic.sMagic.defaultCastSound);
                }
                return true;
            }

            if (enchantmentNumber != Enchantment.None)
            {
                return Magic.sMagic.TryCastEnchantment(enchantmentNumber, anonymous);
            }

            // No number could be worked out, so the saved name is all there is. A potion from an
            // older save no longer gets here, because Potion recovers its number from that name.
            // What is left is a linked wand whose spell object was not found when it loaded.
            return Magic.sMagic.TryCastEnchantmentFromSavedName(enchantmentName, anonymous);
        }

        // find linked 
        // try and find a linked spell
        TryChainInteraction(EAction.Use);
        return true;
    }

    protected void EquipEnchantedItem()
    {
        if (isEnchanted && !isLinked)
        {
            Magic.sMagic.EquipEnchantedItem(this);
        }
    }

    protected void UnequipEnchantedItem()
    {
        if (isEnchanted && !isLinked)
        {
            Magic.sMagic.UnequipEnchantedItem(this);
        }
    }

    protected bool TryDestroyTalisman(Tile t)
    {
        bool destroyed = false;
        if (LevelLoader.sLevelLoader.loadedLevel == 8
            && !PlayerData.sData.garamonAtRest
            && !PlayerData.sData.dead
            && t.x is >= 30 and <= 34 && t.y is >= 31 and <= 34
            && GetComponent<Talisman>() != null)
        {
            // Too early: Garamon is not yet buried, and he says so in dream 3 (UW.EXE 0x2be7f,
            // mob_to_static, OBJPHYS.C, which does it for any object of the talismans' types).
            PlayerData.sData.SetTalismanInLavaTooEarly();
        }
        else if (LevelLoader.sLevelLoader.loadedLevel == 8
            && PlayerData.sData.garamonAtRest
            && t.x is >= 30 and <= 34 && t.y is >= 31 and <= 34)
        {
            Talisman talisman = GetComponent<Talisman>();
            if (talisman != null)
            {
                gameObject.SetActive(false);
                Utils.PlayClipOccluded(DataLoader.sDataLoader.lavaBurn, transform.position);
                Magic.sMagic.CastTremor();
                ++PlayerData.sData.talismansDestroyed;
                if (PlayerData.sData.talismansDestroyed == 8)
                {
                    // Stop all MagicContainment effects spawned by SlasherOfVeils instances
                    Game.Scripts.CritterVariants.SlasherOfVeils.StopAllMagicContainmentEffects();
                    PlayerObject.Player.GoToEtherealVoid();
                }

                destroyed = true;
            }
        }
        return destroyed;
    }

    public static bool CloseToFloor(Vector3 point, Tile t)
    {
        float y = t.GetFloorY(point.x, point.z);
        return point.y < y + 0.1f;
    }

    private static bool CloseToFloor(ContactPoint c, Tile t)
    {
        return CloseToFloor(c.point, t);
    }

    /// <summary>
    /// Whether lava spares this type. The original's rule: a type of the indestructible quality
    /// class, or one that resists fire (UW.EXE 0x2c46c, and the filter at 0x2c48c), so every key
    /// and rune stone comes through and a moonstone does not. Ours on top of it: incense, and the
    /// containers of cloth, leather or wood, burn, though the data makes them indestructible.
    /// </summary>
    private bool IsSparedByLava()
    {
        switch (type)
        {
        case EObjectType.Sack:
        case EObjectType.OpenSack:
        case EObjectType.Pack:
        case EObjectType.OpenPack:
        case EObjectType.Box:
        case EObjectType.OpenBox:
        case EObjectType.Pouch:
        case EObjectType.OpenPouch:
        case EObjectType.BlockOfIncense:
        case EObjectType.BlockOfBurningIncense:
            return false;
        }

        ComObjProps props = DataLoader.sDataLoader.comObjProps[(int)type];
        return ((props.qualityClass >> 2) & 3) == 3 || (props.resistances & Resistance.Fire) != 0;
    }

    /// <summary>Whether this object, come to rest in lava on <paramref name="t"/>, burns there.</summary>
    private bool BurnsInLava(Tile t)
    {
        // Tyball's key (marked with quality = 255) is invulnerable to lava
        bool isTyballKey = this is Key && quality == 255;
        return !TryDestroyTalisman(t) && !IsSparedByLava() && !isTyballKey;
    }

    /// <summary>
    /// Until when an object spilled from a container that burned stays in the lava before its own
    /// turn comes, so the player sees what was in it.
    /// </summary>
    private float lavaGraceUntil;

    private const float LavaSpillSeconds = 1.0f;

    private void BurnInLava()
    {
        Utils.PlayClipOccluded(DataLoader.sDataLoader.lavaBurn, transform.position);
        if (getClass == EClass.Books || type == EObjectType.ExplodingBook)
        {
            ++PlayerData.sData.booksBurned;
        }
        SpillIntoLava();
        Utils.DestroyItem(this);
    }

    /// <summary>
    /// What a burning container holds falls out into the lava where it burns, and after a second
    /// each piece burns or not by its own type.
    /// </summary>
    private void SpillIntoLava()
    {
        if (contents == null || contents.Count == 0)
        {
            return;
        }

        var spilled = new List<UUObject>(contents);
        contents.Clear();
        foreach (UUObject item in spilled)
        {
            if (item == null)
            {
                continue;
            }

            if (item.transform.IsChildOf(transform))
            {
                item.transform.SetParent(transform.parent, true);
            }

            Vector2 jitter = 0.3f * Random.insideUnitCircle;
            item.transform.position = transform.position + new Vector3(jitter.x, 0.25f, jitter.y);
            item.lavaGraceUntil = Time.time + LavaSpillSeconds;
            LevelLoader.AddToWorld(item);

            if (item.GetComponentInChildren<Rigidbody>() == null)
            {
                item.gameObject.AddComponent<Rigidbody>();
            }

            foreach (Rigidbody rig in item.GetComponentsInChildren<Rigidbody>())
            {
                rig.isKinematic = false;
                ObjectPlacement.Release(rig);
                rig.WakeUp();
            }
        }

        LevelLoader.sLevelLoader.StartCoroutine(BurnSpilledAfterGrace(spilled));
    }

    private static IEnumerator BurnSpilledAfterGrace(List<UUObject> spilled)
    {
        yield return new WaitForSeconds(LavaSpillSeconds);

        foreach (UUObject item in spilled)
        {
            if (item == null || !item.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 p = item.transform.position;
            Tile t = LevelLoader.GetClosestTile(p);
            if (t != null && t.GetFloorTerrain() == ETerrainType.Lava && p.y < t.GetFloorY(p.x, p.z) + 0.5f
                && item.BurnsInLava(t))
            {
                item.BurnInLava();
            }
        }
    }

    public virtual void OnCollisionEnter(Collision collision)
    {
        bool floating = false;

        ContactPoint c = collision.GetContact(0);
        Tile t = LevelLoader.GetClosestTile(c.point);
        ETerrainType tt = CloseToFloor(c, t) ? t.GetFloorTerrain() : ETerrainType.Normal;
        switch (tt)
        {
        case ETerrainType.Lava:
            {
                if (BurnsInLava(t) && Time.time >= lavaGraceUntil)
                {
                    BurnInLava();
                }
                else
                {
                    floating = true;
                }
                SpawnSplash(DataLoader.sDataLoader.lavaSplash, DataLoader.sDataLoader.lavaSplashParticle, collision.relativeVelocity);
            }
            break;
        case ETerrainType.Water:
            {
                if (!DataLoader.sDataLoader.comObjProps[(int)type].floats)
                {
                    Utils.DestroyItem(this);
                }
                else
                {
                    floating = true;
                }
                SpawnSplash(DataLoader.sDataLoader.splash, DataLoader.sDataLoader.waterSplashParticle, collision.relativeVelocity);

                if (type == EObjectType.Fish)
                {
                    PlayerData.sData.releasedFish = true;
                }
            }
            break;
        default:
            if (DataLoader.sDataLoader.impact != null && Time.realtimeSinceStartupAsDouble - LevelLoader.sLevelLoader.levelLoadedTime > 1.0)
            {
                if (Time.realtimeSinceStartupAsDouble - timeSinceLastImpactSound > 0.15f)
                {
                    float vol = collision.relativeVelocity.magnitude / 10.0f;
                    if (vol > 0.05f)
                    {
                        Utils.PlayClipOccluded(DataLoader.sDataLoader.impact, transform.position, vol);
                    }
                    timeSinceLastImpactSound = Time.realtimeSinceStartupAsDouble;
                }
            }
            break;            
        }

        if (floating)
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity *= 1.0f - Mathf.Pow(0.08f, 60.0f * Time.deltaTime);
            }
        }
    }

    private double timeSinceLastImpactSound;

    protected void SpawnSplash(AudioClip splashClip, GameObject splashParticle, Vector3 relativeVelocity)
    {
        float vol = relativeVelocity.magnitude / 10.0f;

        if (vol > 0.05f)
        {
            Utils.PlayClipOccluded(splashClip, transform.position, vol);

            // Cast down from object position to find ground
            Vector3 splashPos = transform.position;
            Vector3 splashNormal = Vector3.up;
            int layerMask = LayerMasks.EnvironmentAndCeiling;
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 2.0f, LayerMasks.EnvironmentOnly))
            {
                splashPos = hit.point;
                splashNormal = hit.normal;
            }

            GameObject splash = Instantiate(splashParticle, splashPos, Quaternion.identity);
            splash.transform.up = splashNormal;

            float boundsScale = 0.2f;
            if (cachedRenderer != null)
            {
                boundsScale = cachedRenderer.bounds.size.magnitude;
            }
            else
            {
                SkinnedMeshRenderer renderer = GetComponentInChildren<SkinnedMeshRenderer>();
                if (renderer != null)
                {
                    boundsScale = renderer.bounds.size.magnitude;
                }
            }

            float scale = Mathf.Max(0.3f, boundsScale * vol);
            splash.transform.localScale = new Vector3(scale, scale, scale);
        }
    }

    public virtual EEquipAction Equip()
    {
        return EEquipAction.Nothing;
    }

    public virtual void Unequip()
    {
    }

    public virtual int GetCombinationType()
    {
        return (int)type;
    }

    public virtual string GetUseText()
    {
        return null;
    }

    /// <summary>Stuff-grid RMB secondary use (gamepad Y is unaffected).</summary>
    public virtual bool SupportsStuffGridMouseSecondaryUse => true;

    public virtual string GetLookText()
    {
        return "Look";
    }

    public virtual bool TryCombine(UUObject obj)
    {
        return false;
    }
    
    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);
        
        if (data is UUObjectSaveData uuData)
        {
            ApplyLoreSkillCatchUpIfNeeded();
            uuData.objectType = (int)type;
            uuData.typeNum = typeNum;
            uuData.conversationHandle = conversationHandle;
            uuData.option = option;
            uuData.flags = flags;
            uuData.isEnchanted = isEnchanted;
            uuData.isTurned = isTurned;
            uuData.isInvisible = isInvisible;
            uuData.isLinked = isLinked;
            uuData.z = z;
            uuData.angle = angle;
            uuData.x = x;
            uuData.y = y;
            uuData.quality = quality;
            uuData.qualityClass = qualityClass;
            uuData.chainIndex = chainIndex;
            uuData.ownerIndex = ownerIndex;
            uuData.special = special;
            uuData.used = used;
            uuData.isStatic = isStatic;
            uuData.alignToFloor = alignToFloor;
            uuData.loreResult = (int)loreResult;
            uuData.loreResultLoreLevel = loreResultLoreLevel;
            uuData.enchantmentName = enchantmentName;
            uuData.quantity = quantity;
            
            if (contents != null && contents.Count > 0)
            {
                uuData.contents = new List<ObjectSaveData>();
                foreach (UUObject contentObj in contents)
                {
                    if (contentObj != null)
                    {
                        uuData.contents.Add(contentObj.SaveToData());
                    }
                }
            }
            
            // Save rigidbody state if present
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                uuData.hasRigidbody = true;
                // at its own pace, should Time Warp or Freeze Time be holding it (WorldTime)
                WorldTime.OwnMotion(rb, out uuData.velocity, out uuData.angularVelocity);
                uuData.useGravity = rb.useGravity;
                uuData.rotationFrozen = rb.constraints == RigidbodyConstraints.FreezeRotation;
                uuData.heldInPlace = heldInPlace && rb.isKinematic;
            }
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        
        if (data is UUObjectSaveData uuData)
        {
            typeNum = uuData.typeNum;
            option = uuData.option;
            flags = uuData.flags;
            isEnchanted = uuData.isEnchanted;
            isTurned = uuData.isTurned;
            isInvisible = uuData.isInvisible;
            isLinked = uuData.isLinked;
            z = uuData.z;
            angle = uuData.angle;
            x = uuData.x;
            y = uuData.y;
            quality = uuData.quality;
            qualityClass = uuData.qualityClass;
            chainIndex = uuData.chainIndex;
            ownerIndex = uuData.ownerIndex;
            special = uuData.special;
            used = uuData.used;
            isStatic = uuData.isStatic;
            alignToFloor = uuData.alignToFloor;
            if (type is EObjectType.Plant or EObjectType.SpellEffect && !isStatic && initialTile != null)
            {
                // From a save made while the plant was a body, which could lie anywhere, under the floor too, or the
                // spell effect a picture that fell to the floor: it goes back to its place in the data. The object may be on another level, so its activity is kept.
                isStatic = true;
                bool active = gameObject.activeSelf;
                positionInWorldUsingSpawnLocation(1.0f, false);
                gameObject.SetActive(active);
            }
            loreResult = (Skills.ESkillTestResult)uuData.loreResult;
            loreResultLoreLevel = uuData.loreResultLoreLevel;
            conversationHandle = uuData.conversationHandle;
            // The saved name is kept as a fallback for anything UpdateEnchantmentState() does not
            // cover; where it does, the name it derives wins, and the saved one is never consulted.
            enchantmentName = uuData.enchantmentName;
            UpdateEnchantmentState();
            quantity = uuData.quantity;
            
            if (uuData.contents != null && uuData.contents.Count > 0)
            {
                contents = new List<UUObject>();
                foreach (ObjectSaveData contentData in uuData.contents)
                {
                    LevelObject contentObj = SaveGameManager.sInstance.CreateObjectFromSaveData(contentData);
                    if (contentObj is UUObject uuContentObj)
                    {
                        contents.Add(uuContentObj);
                    }
                }
            }
            
            // Restore rigidbody state if it was saved
            if (uuData.hasRigidbody)
            {
                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = uuData.velocity;
                    rb.angularVelocity = uuData.angularVelocity;
                    rb.useGravity = uuData.useGravity;
                    if (uuData.rotationFrozen)
                    {
                        rb.constraints = RigidbodyConstraints.FreezeRotation;
                    }
                    if (uuData.heldInPlace)
                    {
                        // after the speeds above, which a kinematic body does not take
                        heldInPlace = true;
                        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                        rb.isKinematic = true;
                    }
                }
            }
        }
    }

    public override ObjectSaveData SaveToData()
    {
        UUObjectSaveData data = new UUObjectSaveData();
        PopulateSaveData(data);
        
        return new ObjectSaveData
        {
            objectName = name,
            objectTypeName = GetType().Name,
            objectType = (int)type,
            objectIndex = objectIndex,
            level = levelIndex,
            originalLevel = originalLevel,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
            return;
        
        UUObjectSaveData data = JsonUtility.FromJson<UUObjectSaveData>(objData.jsonData);
        if (data == null)
        {
            Debug.LogError($"Failed to deserialize JSON for objectIndex={objData.objectIndex}, jsonData={objData.jsonData}");
            return;
        }
        RestoreFromSaveData(data);
    }

    public virtual void DeleteFromTrap()
    {
        
    }
}
