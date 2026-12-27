using UnityEngine;
using System.Collections;
using Random = UnityEngine.Random;

[System.Serializable]
public class TrapTextClip
{
    public string contains;
    public AudioClip clip;
    public int tileX;
    public int tileY;
}

[System.Serializable]
public class TrapSaveData : UUObjectSaveData
{
    // Absent in an older save, so a trap that has made nothing yet.
    public int creatureCopiesMade;

    // Absent in an older save, so a trap the repopulation has used for nothing yet.
    public int repopulationCopiesMade;
}

public class Trap : UUObject
{
    public TrapTextClip[] textClips;
    public AudioClip teleportSound;
    public AudioClip movingPlatformSound;
    
    private readonly Collider[] cachedColliders = new Collider[16];

    // How many creatures this trap has made when the player set it off (CountCreatureCopy).
    private int creatureCopiesMade;

    // How many creatures the repopulation has made with this trap (DoCreateObjectTrap()).
    private int repopulationCopiesMade;
    
    public override void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        bool doChain = true;

        switch (type)
        {
        case EObjectType.DamageTrap:
            // An owner makes it a poison trap: the original passes minus the quality, which on the
            // player sets the poison to that level, unless resisted, and does no damage
            // (UW.EXE 0x840bd, 0x73e22, the resistance at 0x73e73). Otherwise it is a blow.
            if (ownerIndex > 0)
            {
                PlayerObject.TryPoison(quality);
            }
            else
            {
                PlayerObject.Player.Damage(Skills.ESkillTestResult.Success, quality, EDamageType.Damage, Resistance.Blow);
            }
            break;
        case EObjectType.TeleportTrap:
            {
                int level = z;
                int tileX = quality;
                int tileY = ownerIndex;
                bool isTeleport = (level == 0 || level == LevelLoader.sLevelLoader.loadedLevel) && LevelLoader.sLevelLoader.loadedLevel != 2; 
                if (LevelLoader.sLevelLoader.loadedLevel == 1 && level == 2 && tileX == 47 && tileY == 53)
                {
                    PlayerData.sData.usedGoblinToilet = true;
                    // TODO: play a toilet flush sound
                }
                LevelLoader.sLevelLoader.ChangeLevel(level, tileX, tileY);
                if (isTeleport)
                {
                    Utils.PlayClip2d(teleportSound);
                    GameObject particle = ParticleSpawner.SpawnParticle(EParticleType.MagicTeleport, PlayerObject.Player.transform.position - Vector3.up);
                    if (particle != null)
                    {
                        particle.transform.SetParent(PlayerObject.Player.transform);
                    }
                }
                //Debug.LogFormat( gameObject, "Teleport to {0}: {1},{2}", level, tileX, tileY );
            }
            break;
        case EObjectType.ArrowTrap:
            {
                EObjectType typeToCreate = (EObjectType)((quality << 5) | ownerIndex);
                if (typeToCreate != 0)
                {
                    // arrow can refer to anything really - e.g., a boulder
                    UUObject arrow = LevelLoader.CreateObjectOfType(typeToCreate);
                    Tile t = sender != null ? sender.initialTile : initialTile;
                    if (t != null)
                    {
                        arrow.x = x;
                        arrow.y = y;
                        arrow.z = z;
                        arrow.WorldInitialize(t, t.x, t.y);
                        arrow.PostLoadInitialize();
                        Debug.Log($"Trap spawned {arrow.name} ({typeToCreate})");

                        // Level 5's crossbow-bolt trap (object 563) hangs near the ceiling, and its bolt came
                        // down on the player from above, too fast to be seen. Ours, the user's choice of
                        // 28 November 2026: it leaves from tile 19,48, in front of him as he steps on the
                        // trigger at 19,51, at the height it is aimed at, so it flies flat toward him.
                        if (originalLevel == 5 && objectIndex == 563 && PlayerObject.Player != null)
                        {
                            Vector3 start = LevelLoader.GetTile(19, 48).GetCenter();
                            start.y = PlayerObject.Player.transform.position.y + 1.0f;
                            arrow.transform.position = start;
                            Physics.SyncTransforms();
                        }

                        // Whatever it throws leaves with the original's sound 10 (Whoosh): the trap fires it
                        // through the routine every missile takes (UW.EXE 0x27ef1 (missile_fire, MISSILE.C),
                        // from trap_fire).
                        Utils.PlayClipOccluded(DataLoader.sDataLoader.missileLaunched, arrow.transform.position);
                        
                        // Check if spawned object is a rock/boulder and spawn ceiling dust
                        if (typeToCreate is EObjectType.LargeBoulder or EObjectType.MediumBoulder)
                        {
                            // Cast upward to find the ceiling
                            Vector3 spawnPosition = arrow.transform.position;
                            int environmentLayerMask = LayerMasks.EnvironmentAndCeiling;
                            float maxDistance = 50.0f; // Reasonable ceiling height
                            
                            if (Physics.Raycast(spawnPosition, Vector3.up, out RaycastHit ceilingHit, maxDistance, environmentLayerMask))
                            {
                                // Spawn ceiling dust particle at the ceiling hit point
                                ParticleSpawner.SpawnParticle(EParticleType.CeilingDust, ceilingHit.point);
                            }
                        }
                        
                        // fire it at the player. depending on mass, will reach
                        if (arrow is Projectile or Bones)
                        {
                            Rigidbody rb = arrow.GetComponentInChildren<Rigidbody>();
                            if (rb != null)
                            {
                                Vector3 target = PlayerObject.Player.transform.position;
                                target.y += 1.0f;
                                Vector3 off = (target - arrow.transform.position).normalized;
                                arrow.transform.LookAt(target);
                                float force = 10.0f;
                                Projectile projectile = arrow as Projectile;
                                if (projectile != null)
                                {
                                    projectile.doDamage = true;
                                    projectile.projectileOwner = gameObject;
                                    force = 30.0f;
                                }
                                // times the mass, which comes from the data: the same speed as ever
                                rb.AddForce(force * rb.mass * off, ForceMode.Impulse);
                            }
                        }
                    }
                    else
                    {
                        // maybe there are tile coords somewhere?
                        Debug.Log($"Trap tried to spawn but it and its chain parent were inactive");
                    }

                    // once it's fired, turn it off
                    quality = 0;
                    ownerIndex = 0;
                }
                else
                {
                    // once it's fired, prevent it rechaining
                    doChain = false;
                }
            }
            break;
        case EObjectType.DoTrap:
            {
                switch (quality)
                {
                case 2:
                    // camera trap
                    DoCameraTrap();
                    break;
                case 3:
                    initialTile.movingPlatform.Advance();
                    break;
                case 5:
                    DoAlertTrap(originator);
                    break;
                case 24:
                    DoBullfrogTrap(sender);
                    break;
                case 40:
                    // gems in corners of room puzzle
                    DoEmeraldTrap();
                    break;
                case 42:
                    // chat with door
                    DoTalkingDoorTrap();
                    break;
                case 50:
                    // something to do with lv7 prison trap
                    DoPrisonTrap();
                    break;
                case 63:
                    // end the game
                    PlayerData.sData.enteredGreenMoongate = true;
                    // pass control to the front end
                    Instantiate(PlayerObject.Player.endGame);
                    break;
                }
            }
            break;
        case EObjectType.PitTrap:
            // Nothing: in the original a pit trap is an entry of the trap table that points at the
            // chain's tail (UW.EXE 0x83d96, 0x84803), and the one in the game, #583 on level 3 by
            // the three buttons, links nothing. The skeleton that used to be made here comes from
            // the check variable trap's other branch, below, as in the original.
            break;
        case EObjectType.WardTrap:
        case EObjectType.TellTrap:
        case EObjectType.CombinationTrap:
            {
                Debug.LogFormat(gameObject, $"{type}. Supposedly unused!");
            }
            break;
        case EObjectType.ChangeTerrainTrap:
            // changes one or more tiles according to the encoded info
            DoChangeTerrainTrap(originator);
            break;
        case EObjectType.SpellTrap:
            CastTrapSpell(sender);
            break;
        case EObjectType.CreateObjectTrap:
            CountCreatureCopy(DoCreateObjectTrap(sender));
            doChain = false;
            break;
        case EObjectType.DoorTrap:
            {
                // find the door
                Tile t = sender.GetTargetTile();
                UUObject tileObj = LevelLoader.GetObj(t.firstObject);
                while (tileObj != null)
                {
                    if (tileObj.getClass == EClass.Doors)
                    {
                        Door door = tileObj.GetComponent<Door>();
                        switch (quality)
                        {
                        case 1:
                            door.Open();
                            break;
                        case 2:
                            door.Close();
                            break;
                        case 3:
                            door.Toggle();
                            break;
                        }

                        break;
                    }

                    tileObj = tileObj.chainIndex > 0 ? LevelLoader.GetObj(tileObj.chainIndex) : null;
                }
            }
            break;
        case EObjectType.DeleteObjectTrap:
            {
                UUObject toBeDeleted = LevelLoader.GetObj(link);
                if (toBeDeleted != null)
                {
                    LevelLoader.worldObj.Remove(toBeDeleted);
                    toBeDeleted.gameObject.SetActive(false);
                    
                    toBeDeleted.DeleteFromTrap();

                    Debug.LogFormat(gameObject, "DeleteObject {0}", toBeDeleted.name);

                    // since the link is used for the object to delete and
                    // the object to chain interaction, stop here
                    doChain = false;
                }
            }
            break;
        case EObjectType.InventoryTrap:
            {
                doChain = false;
                if (z > 0)
                {
                    EObjectType typeToFind = (EObjectType)((quality << 5) | ownerIndex);
                    if (Inventory.Contains(typeToFind))
                    {
                        doChain = true;
                    }
                }
            }
            break;
        case EObjectType.SetVariableTrap:
            {
                int value = ((quality << 8) | ((ownerIndex & 31) << 3) | y);
                int var = PlayerData.sData.globalVars[z];
                if (z == 0)
                {
                    SetQuestFlagBit(value, angle);
                    break;
                }
                else
                {
                    switch (angle)
                    {
                    case 0: // add
                        var += value;
                        break;
                    case 1: // sub
                        var -= value;
                        break;
                    case 2: // set
                        var = value;
                        break;
                    case 3: // and
                        var &= value;
                        break;
                    case 4: // or
                        var |= value;
                        break;
                    case 5: // xor
                        var ^= value;
                        break;
                    case 6: // shl
                        var <<= value;
                        break;
                    }

                    var &= 0x3f;
                }

                PlayerData.sData.globalVars[z] = var;
            }
            break;
        case EObjectType.CheckVariableTrap:
            {
                int value = (quality << 8) | ((ownerIndex & 31) << 3) | y;
                int cmp = 0;
                for (int i = z; i <= z + angle; ++i)
                {
                    if (x != 0)
                    {
                        cmp += PlayerData.sData.globalVars[i];
                    }
                    else
                    {
                        cmp <<= 3;
                        cmp |= PlayerData.sData.globalVars[i] & 7;
                    }
                }

                // On a match the link fires, through the chain below. On a mismatch the original fires
                // the NEXT object of the link instead, with no event, and skips the chain (UW.EXE
                // 0x84042-0x840b4): the level 3 buttons' wrong presses make a skeleton that way.
                if (cmp != value)
                {
                    doChain = false;
                    UUObject linked = link != 0 ? LevelLoader.GetObj(link) : null;
                    UUObject miss = linked != null && linked.chainIndex != 0 ? LevelLoader.GetObj(linked.chainIndex) : null;
                    if (miss != null)
                    {
                        miss.TryInteract(originator, this, EAction.Trigger);
                    }
                }
            }
            break;
        case EObjectType.TextStringTrap:
            {
                int index = 64 * (LevelLoader.sLevelLoader.loadedLevel - 1) + ownerIndex;
                string messageText = StringLoader.GetString(9, index);
                float duration = 7.0f;
                foreach (var textClip in textClips)
                {
                    if (messageText.Contains(textClip.contains))
                    {
                        if (textClip.tileX > 0)
                        {
                            Tile t = LevelLoader.GetTile(textClip.tileX, textClip.tileY);
                            Utils.PlayClip(textClip.clip, t.GetCenter(), 96.0f, AudioRolloffMode.Linear);
                        }
                        else
                        {
                            Utils.PlayClip2d(textClip.clip, false);
                        }
                        duration = Mathf.Max(duration, textClip.clip.length);
                    }
                }

                Messages.Add(messageText, duration);
            }
            break;
        }


        if (doChain)
        {
            // chain the interaction
            TryChainInteraction(EAction.Trigger);
        }
    }

    void DoCameraTrap()
    {
        StartCoroutine(CameraTrap(3.0f));
    }

    private IEnumerator CameraTrap(float time)
    {
        PlayerObject.DisableControls(EControlMask.Cutscene, true);

        Camera c = gameObject.AddComponent<Camera>();
        Light l = c.gameObject.AddComponent<Light>();
        l.range = 30.0f;
        l.intensity = 1.3f;
        Camera old = PlayerObject.Player.mainCamera;
        old.tag = "Untagged";
        tag = "MainCamera";
        yield return new WaitForSeconds(time);
        tag = "Untagged";
        old.tag = "MainCamera";
        Destroy(c);
        Destroy(l);
        PlayerObject.DisableControls(EControlMask.Cutscene, false);
    }

    void DoBullfrogTrap(UUObject sender)
    {
        // bullfrog puzzle. pretty hardcoded.
        // there are two rotary switches, for x and y, and two buttons, for up and down
        // sender should be the type, dial or button.
        // for the dial do nothing, for the buttons go find the dials and check their settings

        // from up and down button (dials are 2 and 3)
        if (ownerIndex == 0 || ownerIndex == 1)
        {
            // check which button it is,
            // so we know whether to raise or lower the ground
            int dir = ownerIndex == 0 ? 1 : -1;

            int cx = 48;
            int cy = 48;

            Tile switchTile = LevelLoader.GetTile(46, 47);
            int objIndex = switchTile.firstObject;
            while (objIndex != 0)
            {
                UUObject obj = LevelLoader.GetObj(objIndex);
                if (obj != null)
                {
                    switch (obj.type)
                    {
                    case EObjectType.RotaryLever:
                        {
                            // determine which based on the rotation angle
                            switch (obj.angle)
                            {
                            case 4:
                                cx += obj.flags & 7;
                                break;
                            case 6:
                                cy += obj.flags & 7;
                                break;
                            }
                        }
                        break;
                    }
                }

                objIndex = LevelLoader.sLevelLoader.GetChainIndexFromObjectData(objIndex);
            }

            for (int tx = cx - 1; tx <= cx + 1; ++tx)
            {
                for (int ty = cy - 1; ty <= cy + 1; ++ty)
                {
                    Tile t = LevelLoader.GetTile(tx, ty);
                    if (t.movingPlatform != null)
                    {
                        t.movingPlatform.Move(tx == cx && ty == cy ? 2 * dir : dir);
                    }
                }
            }
        }
    }

    void DoChangeTerrainTrap(UUObject originator)
    {
        int floorTex = quality >> 1;
        int wallTex = ownerIndex;
        int tileType = quality & 1;

        // tile type 0 - move up to the ceiling
        int newHeight = tileType == 0 ? 128 : z;

        // if revealing a secret door behind a decal, place the floor at the decal height
        // x == 0 and y == 0 means a single tile of terrain to change
        if (originator as Decal != null && x == 0 && y == 0)
        {
            newHeight = originator.z;
        }

        newHeight >>= 3;

        if (initialTile.movingPlatform != null && initialTile.movingPlatform.h != newHeight)
        {
            Vector3 center = Vector3.zero;
            for (int xx = initialTile.x; xx <= initialTile.x + x; ++xx)
            {
                for (int yy = initialTile.y; yy <= initialTile.y + y; ++yy)
                {
                    Tile t = LevelLoader.GetTile(xx, yy);
                    if (t != null && t.movingPlatform != null)
                    {
                        t.movingPlatform.SetHeight(newHeight);
                        t.movingPlatform.SetMaterials(t, wallTex, floorTex);

                        Vector3 tileCenter = t.GetCenter();
                        tileCenter.y = t.movingPlatform.transform.position.y;
                        center += tileCenter;
                    }
                }
            }
            Utils.PlayClipOccluded(movingPlatformSound, center);
        }
    }

    void DoEmeraldTrap()
    {
        // all hard coded :(
        Vector3[] pillars =
        {
            new(148, 10, 67),
            new(172, 10, 43),
            new(148, 10, 43),
            new(172, 10, 67)
        };
        int count = 0;
        foreach (var pillar in pillars)
        {
            int colCount = Physics.OverlapSphereNonAlloc(pillar, 5.0f, cachedColliders, 1 << LayerMask.NameToLayer("Objects"));
            for (int i = 0; i < colCount; i++)
            {
                UUObject obj = cachedColliders[i].gameObject.transform.root.GetComponent<UUObject>();
                if (obj != null && obj.type == EObjectType.Emerald)
                {
                    ++count;
                    break;
                }
            }
        }

        if (count == 4)
        {
            // spawn the Vas rune
            UUObject rune = LevelLoader.CreateObjectOfType(EObjectType.RunestoneVas);
            rune.x = 3;
            rune.y = 3;
            rune.WorldInitialize(initialTile, initialTile.x, initialTile.y);
            rune.PostLoadInitialize();
        }
    }

    void DoPrisonTrap()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        StartCoroutine(PrisonTrap());
    }

    private IEnumerator PrisonTrap()
    {
        PlayerObject.DisableControls(EControlMask.Conversation, true);
        
        Door door = LevelLoader.GetObj(1000) as Door;
        if (door != null)
        {
            door.Close();
        }

        yield return new WaitForSeconds(1.0f);

        PlayerObject.DisableControls(EControlMask.Conversation, false);

        Critter jailor = LevelLoader.GetObj(251) as Critter;
        if (jailor != null && jailor.whoami == EWhoAmI.Jailor && jailor.hp > 0)
        {
            // start conversation
            jailor.TryInteract(null, null, EAction.Use);
        }
    }

    private Critter doorCritter; 

    void DoTalkingDoorTrap()
    {
        if (doorCritter == null)
        {
            doorCritter = gameObject.AddComponent<Critter>();
            doorCritter.whoami = EWhoAmI.Door;
            doorCritter.name = StringLoader.GetString(7, 16 + (int) doorCritter.whoami);
        }
        Conversations.StartConversation(doorCritter);
    }

    /// <summary>
    /// The do trap of quality 5: the original's theft check, run for the trap's owner race as if the
    /// player had taken something of theirs (UW.EXE 0x84b0f -> 0x74329 -> 0x7193c). Level 1 has two,
    /// behind the open triggers of two goblin doors. The original counts from the door's tile, with
    /// the player's own place inside his tile carried onto it, not from the trap, which lies on a
    /// solid tile beside the door.
    /// </summary>
    void DoAlertTrap(UUObject originator)
    {
        Door door = originator as Door;
        if (door == null)
        {
            TryStolen();
            return;
        }

        Vector3 playerPos = PlayerObject.Player.transform.position;
        Vector3 within = new Vector3(playerPos.x - Tile.xzScale * Tile.GetTileX(playerPos.x), 0.0f,
            playerPos.z - Tile.xzScale * Tile.GetTileY(playerPos.z));
        // Looked at from the creatures' eyes at the player's own eye: 0x7193c hands the check the
        // player object, whose height the line of sight aims at.
        Vector3 point = new Vector3(Tile.xzScale * door.initialTile.x, PlayerObject.Player.mainCamera.transform.position.y,
            Tile.xzScale * door.initialTile.y) + within;
        Critter.TheftCheck(ownerIndex & 63, point);
    }

    /// <summary>
    /// A set variable trap whose variable is 0 works on the quest flags: bit value of the 32 flags is
    /// cleared with heading 1, toggled with 5 and set with any other (UW.EXE 0x83ea4, the set at
    /// 0x83f3d). Level 3's #577, behind the open trigger of the prisoner's cell, sets flag 7, which
    /// his conversation reads; it is the only such trap in the game.
    /// </summary>
    private static void SetQuestFlagBit(int bit, int heading)
    {
        if (bit < 0 || bit >= 32)
        {
            return;
        }

        int[] flags = PlayerData.sData.questFlags;
        flags[bit] = heading switch
        {
            1 => 0,
            5 => flags[bit] == 0 ? 1 : 0,
            _ => 1
        };
    }

    public override Tile GetTargetTile()
    {
        return initialTile;
    }

    /// <summary>The missile of each parameter of the missile spells' class.</summary>
    private static readonly EObjectType[] TrapMissiles =
    {
        EObjectType.MagicMissile, EObjectType.LightningBolt, EObjectType.Fireball, EObjectType.Acid
    };

    /// <summary>
    /// A spell trap casts its spell from itself, its quality the spell's class and its owner the parameter (UW.EXE
    /// 0x83d96 (UseTrap, TRIGGER.C), UW.EXE 0x73ee4 (inanimate_spell, WORLDEV.C), UW.EXE 0x34418 (do_spell, SPELLS.C)).
    /// Of the two in the game, level 5's #562, class 5 parameter 3, fires a fireball flat from its own spot, on the tile
    /// its trigger names, along its heading (UW.EXE 0x3488e (release_missile, SPELLS.C), spell_fire, MISSILE.C), set off
    /// once by the player stepping on its move trigger; a tile that forbids magic refuses it. Level 7's #761, class 14,
    /// plays a cutscene, which Door.ArialFree() plays by another way, so every other class does nothing here (fix 267;
    /// the remake cast the trap's link as the player's spell, and only for a trap with none, which neither has).
    /// </summary>
    private void CastTrapSpell(UUObject sender)
    {
        Tile tile = sender != null ? sender.GetTargetTile() : null;
        if (quality != 5 || ownerIndex is < 1 or > 4 || tile == null || tile.NoMagic)
        {
            return;
        }

        Vector3 start = new(xzScale * (tile.x + skPartial[x] / 8.0f), yScale * z,
            xzScale * (tile.y + skPartial[y] / 8.0f));
        Vector3 dir = Quaternion.AngleAxis(45.0f * angle, Vector3.up) * Vector3.forward;
        Magic.LaunchSpellMissile(TrapMissiles[ownerIndex - 1], start, dir, null);
    }

    /// <summary>
    /// Counts a creature this trap has just made because the player set it off, and marks it as a
    /// repeat from the second one on.
    /// </summary>
    /// <remarks>
    /// Ours, not the original's, which pays experience for every kill, a trap's copies included
    /// (UW.EXE 0x25b35): a trap the player can set off again and again was a well of experience and
    /// loot, and the level 3 skeleton behind the three buttons is the case. The mark is only a fact
    /// about the creature; whether it costs the reward is the player's option,
    /// PlayerInput.RewardOnlyFirstTrapCopy, read when the reward would come (Critter.WithholdsReward).
    /// Only the triggers reach this, and every trigger is the player's doing: the repopulation calls
    /// DoCreateObjectTrap() directly, so the creatures the dungeon brings back by itself are never
    /// counted.
    /// </remarks>
    private void CountCreatureCopy(UUObject made)
    {
        if (made is Critter critter)
        {
            ++creatureCopiesMade;
            critter.repeatTrapCopy = creatureCopiesMade > 1;
        }
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);

        if (data is TrapSaveData trapData)
        {
            trapData.creatureCopiesMade = creatureCopiesMade;
            trapData.repopulationCopiesMade = repopulationCopiesMade;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);

        if (data is TrapSaveData trapData)
        {
            creatureCopiesMade = trapData.creatureCopiesMade;
            repopulationCopiesMade = trapData.repopulationCopiesMade;
        }
    }

    // The same record UUObject.SaveToData() writes, with the count.
    public override ObjectSaveData SaveToData()
    {
        TrapSaveData data = new TrapSaveData();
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
        {
            return;
        }

        TrapSaveData data = JsonUtility.FromJson<TrapSaveData>(objData.jsonData);
        RestoreFromSaveData(data);
    }

    /// <summary>
    /// Makes a copy of the trap's template on the sender's target tile (UW.EXE 0x8418f). The copy is
    /// made unless rand() * 63 / 32768, 0..62, is below the quality, and for the repopulation not
    /// while a creature it made stands near the template (Repopulation.MarkedCreatureNear()). The
    /// original applies that cap to a trap a trigger fires too, but it deletes those creatures at a
    /// level exit; here they are kept, so the cap could stop such a trap for good. A creature
    /// copy is placed by Critter.PlaceCopy(); when there is no room, a creature of COMOBJ value 10 or
    /// less is not made and one above 12 is forced in where it is (0x296bb, 0x29b66(10), 0x29ae6).
    /// A copy the repopulation asks for carries its mark and its trap, and leaves the trap in place;
    /// any other switches the trap off.
    /// </summary>
    public UUObject DoCreateObjectTrap(UUObject sender, bool fromRepopulation = false)
    {
        if (Random.Range(0, 63) < quality || link == 0)
        {
            return null;
        }

        UUObject templateObject = LevelLoader.GetObj(link);
        if (templateObject == null)
        {
            return null;
        }

        if (fromRepopulation && templateObject is Critter template
            && Repopulation.MarkedCreatureNear(new Vector2Int(template.xhome, template.yhome)))
        {
            return null;
        }

        UUObject newObject = Instantiate(templateObject);
        newObject.name = templateObject.name;
        // A copy is made at run time, like a shelf or a summoned creature. Keeping the
        // template's level let a save put the copy in the template's slot of objects[],
        // and once that copy died the trap found nothing to copy: the level 3 skeleton
        // stopped coming after a reload. The index stays, for the logs.
        newObject.originalLevel = 0;
        newObject.gameObject.SetActive(true);

        if (newObject is Critter spawnedFromTemplate)
        {
            spawnedFromTemplate.PrepareVisibilityAfterTemplateClone();
            if (fromRepopulation)
            {
                spawnedFromTemplate.repopulationMark = true;
                spawnedFromTemplate.repopulationTrap = objectIndex;
            }
        }

        // At the template's own place within the tile, which Instantiate() has copied.
        Tile t = sender.GetTargetTile();
        newObject.WorldInitialize(t, t.x, t.y);
        newObject.PostLoadInitialize();

        if (newObject is Critter copy && !copy.PlaceCopy())
        {
            if (DataLoader.sDataLoader.comObjProps[(int)copy.type].keepValue <= 10 + Random.Range(0, 3))
            {
                Debug.Log($"Trap {name}: no room for {copy.name}, not made.", this);
                LevelLoader.worldObj.Remove(copy);
                Destroy(copy.gameObject);
                return null;
            }

            Debug.Log($"Trap {name}: no room for {copy.name}, forced in.", this);
        }

        // Counted only once the copy is in the world: its number decides its loot and its experience.
        if (fromRepopulation && newObject is Critter counted)
        {
            counted.repopulationCopy = ++repopulationCopiesMade;
        }

        if (!fromRepopulation)
        {
            // clear the trap so it can't spawn again
            gameObject.SetActive(false);
        }

        // A large boulder a trap makes is the one that closes a corridor behind the player (level 7), with the
        // words "You hear rocks falling behind you!": so it is heard, at its place, with the sound of a boulder
        // breaking. Ours, the user's choice of 27 December 2026: the original prints the words and plays nothing.
        if (newObject is Boulder fallen && fallen.type is EObjectType.LargeBoulder or EObjectType.MediumBoulder)
        {
            Utils.PlayClip(fallen.breakSound, fallen.transform.position);
        }

        Debug.Log($"Trap creating object {name}", this);
        Debug.Log($"-> New object {newObject.name}.", newObject);

        return newObject;
    }
}
