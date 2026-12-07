using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class LevelWorldSaveData
{
    public List<ObjectSaveData> objects = new List<ObjectSaveData>();
    /// <summary>Objects in this level's objects[] that are not in worldObj (e.g. inactive/picked up slot placeholders).</summary>
    public List<ObjectSaveData> inactiveObjects = new List<ObjectSaveData>();
}

[System.Serializable]
public class SaveGameData
{
    public int version = 1;
    public int currentLevel;
    // Optional metadata for listings
    public string slotName;
    public string displayName;
    public string savedAtIso;
    public PlayerSaveData playerData;
    public InventorySaveData inventoryData;
    public List<ObjectSaveData> worldObjects = new List<ObjectSaveData>();
    public LevelWorldSaveData[] worldObjectsByLevel;
    public MapSaveData mapData;
    // The message history, oldest first, conversations included, to read again after a load, and
    // the kind of each line (Messages.EHistoryKind), which gives it its colour. An older save has
    // none, and loads with the history empty.
    public List<string> messageHistory;
    public List<int> messageHistoryKinds;
    // Coins keep their own quality since piles join within a band of qualities; an older save, where this
    // reads false, gave every coin 63 (Coin.RestoreFromSaveData()). No initializer: a missing field must read false.
    public bool coinsKeepQuality;
    // Goldthirst's coins are gold, the six piles at his feet full heaps; an older save, where this reads false, gets
    // them at its load (SaveGameManager.GoldthirstsGoldInOlderSave()). No initializer: a missing field must read false.
    public bool goldthirstsGold;
    // The build that wrote the save: the version on the title screen (FrontEnd.DisplayVersion) and
    // Unity's id of the build, so a save attached to a report says which version made it. An older
    // save has neither and reads them empty.
    public string gameVersion;
    public string buildGuid;

    public SaveGameData()
    {
        playerData = new PlayerSaveData();
        inventoryData = new InventorySaveData();
        mapData = new MapSaveData();
    }
}

// The fields of a save its header is made from, to make the header again from a save that has none
// (SaveGameManager.RebuildHeader()): JsonUtility reads these and skips the rest.
[System.Serializable]
public class SaveGameDataHeader
{
    public int version = 1;
    public int currentLevel;
    public string slotName;
    public string displayName;
    public string savedAtIso;
    public PlayerSaveData playerData;
    public string gameVersion;
    public string buildGuid;
}

// Minimal header data for fast slot listing (stored in separate .header.json file)
[System.Serializable]
public class SaveSlotHeader
{
    public string slotName;
    public string displayName;
    public string savedAtIso;
    public int currentLevel;
    public string playerName;
    public int xp;
    public int playerClass;
    public string inGameTime;
    public int charLevel;
    // The same two as SaveGameData's, readable without unpacking the save.
    public string gameVersion;
    public string buildGuid;
}

[System.Serializable]
public class PlayerSaveData
{
    public Vector3 position;
    public Quaternion rotation;
    // the view's pitch (PlayerObject.LookPitch), positive downwards; 0, straight ahead, in an older save
    public float lookPitch;
    
    // Core stats
    public bool female;
    public bool leftHanded;
    public int portrait;
    public int playerClass;
    public string playerName;
    public int vitality;
    public int hp;
    public int maxMana;
    public int mana;
    public int xp;
    public float explorationXpFraction;
    public int charLevel;
    public int skillPoints;
    public int skillPointsXpTier;
    public int autoSavedLevels;
    public double[] repopulationClock;
    public bool easy;
    public bool dead;
    
    // Attributes
    public int strength;
    public int intellect;
    public int dexterity;
    
    // Status
    public int poison;
    public int hunger;
    public int fatigue;
    public int drunkenness;
    // What the next meal heals (PlayerData.foodHeal); an older save has no such field and reads false, and the
    // counter starts full, at the creation's 64. No initializer: a missing field must read false.
    public int foodHeal;
    public bool foodHealSaved;
    // The mushroom's trip, which the original saves as its hallucination counter: the stage it is
    // at and the seconds spent in that stage. 0 is no trip, and an older save reads as that.
    public int tripStage;
    public float tripTimer;
    
    // Skills
    public int[] skill;
    
    // Quest and game state
    public int[] questFlags;
    public int[] globalVars;
    
    // Dreams
    public int dreamBits;
    public int dreamsShown;
    // false in a save made before dreamBits, whose dreams are in dreamsRemaining
    public bool dreamBitsSaved;
    public List<int> dreamsRemaining;
    public double timeOfLastDream;
    public int cupDreamIndex;
    
    // Special flags
    public bool cupFound;
    public bool saidFanlo;
    public bool saplingPlanted;
    public Vector3 saplingPlantedPosition;
    public int saplingPlantedLevel;
    public bool moonstoneDropped;
    public Vector3 moonstoneDroppedPosition;
    public int moonstoneDroppedLevel;
    public int talismansDestroyed;
    public int talismansCollected;
    public bool garamonAtRest;
    public bool enteredGreenMoongate;
    public bool releasedArial;
    public bool raidedTreasury;
    
    // Game time
    public double gameTime;
    
    // Player movement state
    public bool wasGrounded;
    public float stamina = 1.0f;
    public float staminaRecoverDelayRemaining;

    // The clocks of hunger, fatigue, their damage and the poison (fixes 507, 525). A save of an earlier build has
    // none, and its zeros would read as due now: clocksSaved says they are there.
    public bool clocksSaved;
    public float timeToNextHunger;
    public float timeToNextFatigue;
    public float timeToNextHungerDamage;
    public float timeToNextFatigueDamage;
    // the eight minutes to the next point of PlayerData.foodHeal (PlayerObject.SaveClocks())
    public float timeToNextFoodHeal;
    public PoisonClockData poisonClock;
    // The drowning counter and the time to the next world tick (mod 13): a save in water keeps the breath it had.
    public int swimCount;
    public float timeToNextSwimCheck;
    public float breathLost;
    
    // Encountered critters for summon spell
    public List<EncounteredCritterEntry> encounteredCritters;
    
    // Magic state
    public MagicSaveData magicData;

    // Achievement-related progress (per save slot)
    public int numRepairs;
    public bool[] openedChest;
    public int numFishCaught;
    public int booksRead;
    // Absent from a save made before mod 1930: then none is known.
    public bool[] knownMantras;
    // Absent from a save made before mod 160: false, no ceiling on a pick-up (PlayerData.carryCeiling).
    public bool carryCeiling;
    public int lastConversationHandle;
    public int mapTilesRevealed;
    public float gateTravelDistance;
    public int waterWalkSteps;
    public int lavaWalkSteps;
    public double playTime;
    public int booksBurned;
    public bool pacifistStopped;

    public TutorialSaveData tutorialData;
}

[System.Serializable]
public class EncounteredCritterEntry
{
    public int critterType; // EObjectType as int (64-127)
    public int level;
    public int objectIndex;
    public int originalHp;
}

[System.Serializable]
public class InventorySaveData
{
    public List<ObjectSaveData> mainInventory = new List<ObjectSaveData>();
    public List<ObjectSaveData> equippedItems = new List<ObjectSaveData>();

    /// <summary>Mouse-held portable (not in main list / slots). Missing in older saves: JsonUtility defaults bool to false.</summary>
    public bool hasMouseCursorCarriedPortable;

    public ObjectSaveData mouseCursorCarriedPortableData;

    /// <summary>Gamepad-style floating use item when not on cursor. Omitted when same object as cursor carry.</summary>
    public bool hasUsingItem;

    public ObjectSaveData usingItemData;
    
    public InventorySaveData()
    {
        mainInventory = new List<ObjectSaveData>();
        equippedItems = new List<ObjectSaveData>();
    }
}

[System.Serializable]
public class ObjectSaveData
{
    public string objectName;      // for debugging
    public string objectTypeName;  // For CreateObject routing (class name)
    public int objectType;         // EObjectType as int (for routing)
    public int objectIndex;        // Object index (for CreateObject routing)
    public int level;              // Level index (for routing)
    public int originalLevel;      // Level where objectIndex was originally defined (0 = not set/runtime-created)
    public bool inWorldObj;        // Whether object was in worldObj list when saved
    public string jsonData;        // Serialized type-specific data
}
