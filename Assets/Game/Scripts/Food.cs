using System;
using UnityEngine;

[Serializable]
public class FoodSaveData : UUObjectSaveData
{
    // When the player first saw this piece of food (Food.NoticeSeen()). No initializers: an older save reads false, and
    // the food is seen afresh.
    public bool seen;
    public double firstSeenTime;
}

public class Food : UUObject
{
    public AudioClip eat;
    public AudioClip cook;

    // Food going stale is ours, by the user's choice (7 December 2026): the original never ages food, though its data
    // names the ages - day-old, stale, rotten - and food that spoils makes what the player carries matter. Whether the
    // player has seen this piece, and the game time (PlayerData.gameTime) when it was first seen, are kept whether or
    // not the option is on, so that turning it on ages the food as if it had always been on. The stored quality is
    // never rewritten: CurrentQuality works the age out each time.
    private bool seen;
    private double firstSeenTime;

    private const double SecondsPerDay = 24 * 60 * 60;
    // Two bands of the age words a day: food found at 40, day-old, is at 0 after five days.
    private const int StaleQualityPerDay = 8;

    /// <summary>
    /// Whether this food has an age: the eight whose taste goes by their quality, the seven with an age word in their
    /// name (meat, the two loaves, cheese, apple, corn, fish) and the popcorn. The rest - mushrooms, plants, the dead
    /// rotworm, the stew - have a message of their own, and the drinks are not food that rots.
    /// </summary>
    private bool HasAge => type is >= EObjectType.PieceOfMeat and <= EObjectType.Popcorn;

    /// <summary>
    /// The player has this piece in sight: the crosshair is on it, its name is shown, it comes into the pack, or it is
    /// eaten. The first time, it takes the day and hour (the user's design for mod 980, 7 December 2026); food in a
    /// creature's pack or on the floor that is never seen does not age.
    /// </summary>
    public void NoticeSeen()
    {
        if (!seen && HasAge && PlayerData.sData != null)
        {
            seen = true;
            firstSeenTime = PlayerData.sData.gameTime;
        }
    }

    /// <summary>The quality aged from the first sight, whatever the option: one point every three hours, floor 0.</summary>
    private int AgedQuality
    {
        get
        {
            if (!seen)
            {
                return quality;
            }

            double days = Math.Max(0.0, PlayerData.sData.gameTime - firstSeenTime) / SecondsPerDay;
            return Mathf.Max(0, quality - (int)Math.Floor(StaleQualityPerDay * days));
        }
    }

    /// <summary>
    /// The quality the player meets - in the age word and the taste - and by which piles join: aged with the stale food
    /// option (PlayerInput.FoodGoingStale), the stored quality without it, as in the original, which ages no food.
    /// </summary>
    public int CurrentQuality => PlayerInput.FoodGoingStale ? AgedQuality : quality;

    public override int GetQualityIndex()
    {
        return QualityIndexOf(CurrentQuality);
    }

    public override string GetLookName()
    {
        NoticeSeen();
        return base.GetLookName();
    }

    /// <summary>A piece peeled off a pile is as old as the pile (Inventory.CopyPeeledStackProperties()).</summary>
    public void CopyAgeFrom(Food source)
    {
        seen = source.seen;
        firstSeenTime = source.firstSeenTime;
    }

    /// <summary>
    /// <paramref name="howMany"/> of <paramref name="other"/> join this pile, whose quantity is not yet raised. Both
    /// qualities are averaged by the counts, rounded (Inventory.JoinStack()): the stored one, which is what the pile is
    /// with the option off, and the aged one. Averaging the aged one is a choice of the user's (7 December 2026), to be
    /// kind to the player: the worse part comes out a little better, where keeping the worse age would spoil the whole
    /// pile. The first sight is then put back so that the aged average falls out of the stored one.
    /// </summary>
    public void JoinPile(Food other, int howMany)
    {
        int total = quantity + howMany;
        int stored = (quality * quantity + other.quality * howMany + total / 2) / total;
        if (seen || other.seen)
        {
            int aged = (AgedQuality * quantity + other.AgedQuality * howMany + total / 2) / total;
            seen = true;
            // half a point more of age, so that the floor in AgedQuality cannot come out one short
            firstSeenTime = PlayerData.sData.gameTime - (stored - aged + 0.5) * SecondsPerDay / StaleQualityPerDay;
        }

        quality = stored;
    }

    /// <summary>
    /// The two things the original lets the player eat that are not food: an unlit candle and the leeches, put down on
    /// the head (UW.EXE 0x374ee, UseFood, USEITEMS.C, from the head slot of INVPANEL.C). From the pack they are a light
    /// and a cure.
    /// </summary>
    public static bool IsEatenOnlyFromHead(UUObject obj)
    {
        return obj != null && obj.type is EObjectType.Candle or EObjectType.Leeches;
    }

    /// <summary>
    /// Eats the candle or the leeches: a line, 230 or 229, and nothing else. Their nutrition is the original's
    /// "not food", so they are eaten even when full, heal nothing and empty nothing, and the leeches eaten cure no
    /// poison.
    /// </summary>
    public static EEquipAction EatOddity(UUObject obj)
    {
        Messages.Add(1, obj.type == EObjectType.Candle ? 230 : 229);
        return EEquipAction.Consume;
    }

    /// <summary>
    /// Eats a solid food of <paramref name="foodValue"/> nutrition, as the original's player_eat (UW.EXE 0x82377,
    /// SKILLS.C): refused when it would fill the stomach past full, message 126; otherwise it heals what fasting has
    /// earned, an eighth of PlayerData.foodHeal and at most 8, and empties that, whatever the food and its quality.
    /// A food of no nutrition, the mushroom, is not a meal: it neither heals nor empties the count (UW.EXE 0x374ee,
    /// UseFood, USEITEMS.C).
    /// </summary>
    protected EEquipAction EatSolid(int foodValue)
    {
        if (PlayerData.sData.hunger < foodValue)
        {
            Messages.Add(1, 126);
            return EEquipAction.Nothing;
        }

        if (foodValue > 0)
        {
            int heal = Mathf.Min(8, PlayerData.sData.foodHeal / 8);
            if (heal > 0)
            {
                PlayerObject.Player.RestoreHealth(heal);
            }

            PlayerData.sData.foodHeal = 0;
        }

        PlayerData.sData.hunger = Mathf.Max(0, PlayerData.sData.hunger - foodValue);
        Utils.PlayClip2d(eat);

        CastEnchantmentOnEating();

        return EEquipAction.Consume;
    }

    /// <summary>
    /// What is eaten or drunk fires its enchantment only when bit 11 is set (UW.EXE 0x384e4, at
    /// 0x3850b). The ale on level 1 has it; the enchanted loaf on level 8 does not, so it is named
    /// Cure Poison and eating it does nothing more than any loaf.
    /// </summary>
    private void CastEnchantmentOnEating()
    {
        // through the items' wait, like a potion (Magic.BeginItemSpell()): eaten too soon, the food
        // is eaten and its spell lost
        if (isEnchanted && Enchantment.HasBit11(this) && Magic.sMagic.BeginItemSpell(false) == Magic.EItemSpell.Cast)
        {
            Magic.sMagic.TryCastEnchantment(enchantmentNumber, anonymous: true);
        }
    }

    protected EEquipAction EatSolidWithMessage(int messageId, int foodValue)
    {
        EEquipAction action = EatSolid(foodValue);
        if (action == EEquipAction.Consume)
        {
            Messages.Add(1, messageId);
        }

        return action;
    }
    
    protected override void UpdateEnchantmentState()
    {
        if (!isEnchanted)
        {
            return;
        }

        int enchantmentIndex = special;
        if (option == 0)
        {
            // just the loaf of bread on level 8
            enchantmentIndex &= 255;
        }
        else
        {
            // just the bottle of ale on level 1
            enchantmentIndex = 256 + (special & 63);
        }
        SetEnchantment(enchantmentIndex);
    }

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);

        UpdateEnchantmentState();
    }
    
    public override EEquipAction Equip() // consume/eat
    {
        NoticeSeen();

        // Cook corn into popcorn when looking at campfire or lava
        if (type == EObjectType.EarOfCorn && (IsLookingAtCampfire() || IsLookingAtLava()))
        {
            UUObject popcorn = LevelLoader.CreateObjectOfType(EObjectType.Popcorn);
            if (popcorn != null)
            {
                // Cooking takes the age away, by the user's choice (7 December 2026), since cooking kills what
                // spoiled the corn: the popcorn has the quality the corn was found with, as before, and its own
                // age from today.
                popcorn.quality = quality;
                (popcorn as Food)?.NoticeSeen();
                popcorn.PostLoadInitialize(); // Initialize name properties so popcorn has proper name
                Inventory.Add(popcorn);
                Messages.Add($"You cook the {singularName} into {popcorn.singularName}.");
                Utils.PlayClip2d(cook);
                return EEquipAction.Consume;
            }
        }

        if (type == EObjectType.BottleOfWine)
        {
            Messages.Add(1, 127); // unable to open
            return EEquipAction.Use; // don't try anything else
        }

        // actual food - restore some health & reduce hunger, depending on various factors :|
        int foodValue = DataLoader.sDataLoader.objectsData.nutritionStats[(int)type & 15].FoodValue;

        // The two plants are outside the food table, and the original writes their nutrition in the
        // eating code (UW.EXE 0x374ee, UseFood, USEITEMS.C): 4 for the thorny one, 23 for the plain one.
        if (type == EObjectType.PlantB)
        {
            foodValue = 4;
        }
        else if (type == EObjectType.PlantC)
        {
            foodValue = 23;
        }

        if (foodValue > 127)
        {
            foodValue = 256 - foodValue;

            Utils.PlayClip2d(eat);

            CastEnchantmentOnEating();

            switch (type)
            {
            case EObjectType.BottleOfWater:
                Messages.Add(1, 237);
                PlayerData.sData.hp = Mathf.Min(PlayerData.sData.hp + 2, PlayerData.sData.vitality);
                return EEquipAction.Consume;
            case EObjectType.FlaskOfPort:
                Messages.Add(1, 238);
                break;
            case EObjectType.BottleOfAle:
                Messages.Add(1, 239);
                break;
            }
            
            // it's alcohol...
            PlayerData.sData.drunkenness += foodValue;

            Skills.ESkillTestResult result = Skills.GetResult(PlayerData.sData.strength, PlayerData.sData.drunkenness);

            switch (result)
            {
            case Skills.ESkillTestResult.CriticalFailure:
                Messages.Add(1, 241);
                PlayerObject.Player.StartCoroutine(Sleeping.Collapse());
                break;
            case Skills.ESkillTestResult.Failure:
                // screenshake
                PlayerObject.Player.GetComponentInChildren<ScreenShake>().Shake();
                break;
            case Skills.ESkillTestResult.Success:
                // nuffim
                break;
            case Skills.ESkillTestResult.CriticalSuccess:
                Messages.Add(1, 242);
                PlayerData.sData.hp = Mathf.Min(PlayerData.sData.hp + 2, PlayerData.sData.vitality);
                break;
            }

            return EEquipAction.Consume;
        }
        else
        {
            EEquipAction action = EatSolid(foodValue);
            if (action != EEquipAction.Consume)
            {
                return action;
            }

            bool defaultMessage = true;

            switch (type)
            {
            case EObjectType.Popcorn:
                PlayerData.sData.atePopcorn = true;
                break;
            case EObjectType.Mushroom:
                Messages.Add(1, 232);
                defaultMessage = false;
                // Three points of mana, every time. The original rolls Intelligence against 20 and on
                // any result but a plain failure adds 0, 1 or 2 points (UW.EXE 0x37615, 0x34656): about
                // half a point on average, less than any spell of the first circle costs, so this is a
                // choice and not the original's rule.
                Magic.sMagic.RestoreMana(3);
                // turn on hallucination effect
                PlayerObject.Player.GetComponent<PlayerEffectsController>().StartMushroomTrip();
                PlayerData.sData.tripped = true;
                break;
            case EObjectType.Toadstool:
            {
                Messages.Add(1, 231);
                defaultMessage = false;
                // The original sets the poison straight, with no resistance: to 4 when it is
                // lower, 2 higher from 4 to 12, and from 13 up not at all (UW.EXE 0x374ee, at
                // 0x377a5-0x377ef).
                int poison = PlayerData.sData.poison;
                if (poison <= 12)
                {
                    PlayerObject.PoisonAtLeast(poison < 4 ? 4 : poison + 2);
                }
                break;
            }
            case EObjectType.PlantB:
                Messages.Add(1, 236); // eat around thorny flowers
                defaultMessage = false;
                break;
            case EObjectType.PlantC:
                Messages.Add(1, 233); // plain tasting but nourishing
                defaultMessage = false;
                break;
            }

            if (defaultMessage)
            {
                // The original's taste, text only: (quality + rand() * 20 / 32768) >> 4, at most 4, strings
                // 172-176 from putrid to great (UW.EXE 0x374ee, UseFood, USEITEMS.C). Food at 40 is bland or
                // pretty good, and a great taste needs 45.
                // Ours, by the user's choice (7 December 2026): at 0, worm-infested or mold-covered, always putrid,
                // so the worst food never tastes merely rancid. Its poison: PoisonFromSpoiledFood().
                int current = CurrentQuality;
                int taste = current == 0 ? 0 : Mathf.Min(4, (current + UnityEngine.Random.Range(0, 20)) >> 4);
                Messages.Add($"That {singularName}{StringLoader.GetString(1, 172 + taste)}");
                if (current < 16)
                {
                    PoisonFromSpoiledFood(current);
                }
            }

            return action;
        }
    }

    /// <summary>
    /// Ours, by the user's choice (7 December 2026; the original's spoiled food never poisons): food below 16 - rotten
    /// or moldy, whatever its taste says - poisons, 1 to 3 points, or one more when the player is already poisoned; at
    /// 0, worm-infested or mold-covered, it poisons as the toadstool does (UW.EXE 0x374ee, UseFood, USEITEMS.C): up to
    /// 4, two more from 4 to 12, nothing from 13. The reasons: spoiled food should be a danger, and a fair one, since
    /// the word in its name warns before it is eaten; and the worst of it is as bad as the one food the original lets
    /// poison. A putrid meal of 1-3 points costs 1, 3 or 6 hit points over a few minutes, the toadstool's 4 costs 10.
    /// Poison Resistance stops both, as any poisoning, when it is whole (Resistance.PlayerResistsPoisoning()); with
    /// Partial resistances it lets the poison in and cuts its damage to a third.
    /// </summary>
    private static void PoisonFromSpoiledFood(int current)
    {
        if (Resistance.PlayerResistsPoisoning())
        {
            return;
        }

        int poison = PlayerData.sData.poison;
        if (current == 0)
        {
            if (poison <= 12)
            {
                PlayerObject.PoisonAtLeast(poison < 4 ? 4 : poison + 2);
            }
        }
        else
        {
            PlayerObject.AddPoison(poison > 0 ? 1 : UnityEngine.Random.Range(1, 4));
        }
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);

        if (data is FoodSaveData foodData)
        {
            foodData.seen = seen;
            foodData.firstSeenTime = firstSeenTime;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);

        if (data is FoodSaveData foodData)
        {
            seen = foodData.seen;
            firstSeenTime = foodData.firstSeenTime;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        FoodSaveData data = new FoodSaveData();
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

        FoodSaveData data = JsonUtility.FromJson<FoodSaveData>(objData.jsonData);
        if (data == null)
        {
            Debug.LogError($"Failed to deserialize JSON for food objectIndex={objData.objectIndex}, jsonData={objData.jsonData}");
            return;
        }
        RestoreFromSaveData(data);
    }

    /// <summary>
    /// The age words COMOBJ.DAT gives (UUObject.GetQualityOffset()): worm-infested to fresh for the meat, the loaf
    /// of type 177, the apple, the corn and the fish, mold-covered to fresh for the cheese and the loaf of type 181,
    /// none for the rest. The popcorn has none in the data either, but it goes stale with the option, and then it
    /// keeps the words the remake gave it, the cheese's, so that its age shows: the user's choice (8 December 2026,
    /// mod 2150). Without the option it has none, as in the original.
    /// </summary>
    protected override int GetQualityOffset()
    {
        if (type == EObjectType.Popcorn && PlayerInput.FoodGoingStale)
        {
            return 6 * DataLoader.sDataLoader.comObjProps[(int)EObjectType.PieceOfCheese].qualityWords;
        }
        return base.GetQualityOffset();
    }

    protected override string GetIdentifiedName(string baseName)
    {
        if (type == EObjectType.BottleOfWine)
        {
            return StringLoader.GetString(1, 264);
        }

        return base.GetIdentifiedName(baseName);
    }

    private bool IsLookingAtCampfire()
    {
        if (Interaction.sInt == null || Interaction.sInt.centeredObject == null)
        {
            return false;
        }
        
        float thresholdDist = Interaction.sInt.GetInteractionDistance();
        float distance = Vector3.Distance(
            PlayerObject.Player.mainCamera.transform.position,
            Interaction.sInt.centeredObject.transform.position);
        return Interaction.sInt.centeredObject.type == EObjectType.Campfire 
            && distance < thresholdDist;
    }

    private bool IsLookingAtLava()
    {
        if (Interaction.sInt == null)
        {
            return false;
        }
        
        float maxDist = Interaction.sInt.GetInteractionDistance();
        int layerMask = LayerMasks.EnvironmentAndCeiling;
        
        if (Physics.Raycast(PlayerObject.Player.mainCamera.transform.position, 
            PlayerObject.Player.mainCamera.transform.forward, 
            out RaycastHit hit, maxDist, layerMask))
        {
            // Check that the hit normal is facing upwards (not a wall)
            if (hit.normal.y <= 0.5f)
            {
                return false;
            }
            
            Tile t = LevelLoader.GetClosestTile(hit.point);
            if (t != null && t.GetFloorTerrain() == ETerrainType.Lava)
            {
                // Check that we're close to the actual floor height (not looking at a bridge over lava)
                // Similar to how TouchingTerrain checks: hit point should be close to floor height
                float floorY = t.GetFloorY(hit.point.x, hit.point.z);
                if (hit.point.y < floorY + 1.0f)
                {
                    return true;
                }
            }
        }
        
        return false;
    }

    public override string GetUseText()
    {
        if (type == EObjectType.EarOfCorn && (IsLookingAtCampfire() || IsLookingAtLava()))
        {
            return "Cook";
        }
        
        return type is < EObjectType.BottleOfAle or >= EObjectType.PlantB ? "Eat" : "Drink";
    }
}
