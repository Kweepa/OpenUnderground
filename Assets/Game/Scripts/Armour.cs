
using UnityEngine;

enum EEnchantmentType
{
    None,
    Normal,
    Protection,
    Toughness
}

[System.Serializable]
public class ArmourSaveData : UUObjectSaveData
{
    public int enchantmentType; // EEnchantmentType as int
    public int enchantmentIndex;
}

public class Armour : UUObject
{
    private EEnchantmentType enchantmentType;
    private int enchantmentIndex;

    public override int GetQualityIndex()
    {
        if (type is EObjectType.ShinyShield or EObjectType.IronRing)
        {
            return 5;
        }
        return base.GetQualityIndex();
    }

    protected override int GetQualityOffset()
    {
        if (type >= EObjectType.TowerShield)
        {
            return 30;
        }
        // The crowns and the rings take the words of quality type 7 (COMOBJ.DAT byte 10), as in the
        // original's look: tarnished, undamaged, perfect rather than worn, servicable, excellent.
        if (type is >= EObjectType.CrownA and <= EObjectType.RedRing and not EObjectType.ShinyShield)
        {
            return 42;
        }
        return 6;
    }

    public override int GetDurability()
    {
        return DataLoader.sDataLoader.objectsData.armourStats[(int)type & 31].durability;
    }

    /// <summary>
    /// The quality word, for every piece that can wear: the original's look leaves it out only at
    /// quality 0 and gives quality class 3 a fixed word (LookAt, LOOK.C). The jeweled shield and the
    /// crowns wear, so their word shows how far they have gone before they break.
    /// </summary>
    protected override void GetQualityString(System.Text.StringBuilder sb)
    {
        if (qualityClass == 3)
        {
            return;
        }
        base.GetQualityString(sb);
    }

    public override int GetDefence()
    {
        // armor rating depends on quality
        // A Protection enchantment is deliberately not part of this. The original spends it on the
        // attack roll instead of on the damage - see GetMagicProtection() - and the loop that fills
        // the armour bytes reads the table value alone (UW.EXE 0x7e47f).
        // A Toughness enchantment is not part of it either. That one does soak damage, but the
        // original spreads it over the body parts by a rule of its own, so it is spread by
        // Inventory.GetToughnessByBodyPart() rather than carried on the piece's armour value.
        int protection = DataLoader.sDataLoader.objectsData.armourStats[(int)type & 31].protection;
        if (type == EObjectType.JeweledShield)
        {
            // A choice of this remake: 4 instead of the table's 2, which was less than the tower
            // shield's 3. The three jeweled shields of the game are placed at quality 40 and no
            // creature carries one; they never wear, so they stay there and give 3 a part, as much
            // as a tower shield at its best or the Shield of Valor.
            protection = 4;
        }

        return 1 + protection * quality / 64;
    }

    /// <summary>
    /// A "of Toughness" piece soaks damage on the part it covers. Same effect 12 as
    /// <see cref="GetMagicProtection"/> with bit 3 of the parameter set, which sends the value to
    /// the player's armour bytes instead (UW.EXE 0x7e19c, 0x7e1d4). Specials 712-719 give parameter
    /// 8-15, so <c>(parameter &amp; 7) + 1</c> is again the enchantment index plus one.
    /// </summary>
    public override int GetToughness()
    {
        if (enchantmentType == EEnchantmentType.Toughness)
        {
            return 1 + enchantmentIndex;
        }

        return 0;
    }

    /// <summary>
    /// Nothing until a critical Lore result names the enchantment, the same rule
    /// <see cref="GetKnownMagicProtection"/> follows.
    /// </summary>
    public override int GetKnownToughness()
    {
        return loreResult == Skills.ESkillTestResult.CriticalSuccess ? GetToughness() : 0;
    }

    /// <summary>
    /// A "of Protection" piece makes the part it covers harder to hit rather than soaking damage
    /// there. The original decodes the enchantment to effect 12, parameter <c>special &amp; 15</c>
    /// (UW.EXE 0x38cb6), and effect 12 adds <c>(parameter &amp; 7) + 1</c> to the byte of the part
    /// the piece covers (UW.EXE 0x7e1bf). For specials 704-711 that is the enchantment index plus
    /// one, the same 1..8 the panel used to add to the armour.
    /// </summary>
    public override int GetMagicProtection()
    {
        if (enchantmentType == EEnchantmentType.Protection)
        {
            return 1 + enchantmentIndex;
        }

        return 0;
    }

    /// <summary>
    /// Nothing until a critical Lore result names the enchantment, on the same rule the armour
    /// number follows in <see cref="GetKnownDefence"/>.
    /// </summary>
    public override int GetKnownMagicProtection()
    {
        return loreResult == Skills.ESkillTestResult.CriticalSuccess ? GetMagicProtection() : 0;
    }

    /// <summary>
    /// The armour number of the piece itself is entirely visible on it - the flat point every piece
    /// gets plus the table protection scaled by quality - so there is nothing to hide here. What an
    /// unidentified enchantment hides lives in <see cref="GetKnownToughness"/> and
    /// <see cref="GetKnownMagicProtection"/>, next to the enchantments themselves.
    /// </summary>
    public override int GetKnownDefence()
    {
        return GetDefence();
    }

    /// <summary>
    /// A blow on the piece itself, worn or lying, wears it by the original's rule for any object
    /// (<see cref="UUObject.WearDown"/>). What a creature's critical hit does to the player's
    /// armour is <see cref="Inventory.WearFromCriticalHit"/>.
    /// </summary>
    public override void TryDamage(int damage, Skills.ESkillTestResult result)
    {
        WearDown(damage);
    }

    /// <summary>
    /// The jeweled shield wears as the other metal shields do, a quarter of each amount (class 2).
    /// Ours, the user's choice of 29 November 2026: its type has class 1 in COMOBJ.DAT, so it wore
    /// twice as fast as a tower shield or a buckler, and it cannot be repaired.
    /// </summary>
    protected override int GetWearClass()
    {
        return type == EObjectType.JeweledShield ? 2 : base.GetWearClass();
    }

    /// <summary>
    /// What a broken piece leaves at the player's feet: wood chips for the wooden shield, a broken
    /// shield for the other shields, a pile of debris for the rest. Ours: the original drops a pile
    /// of debris whatever broke (UW.EXE 0x79c7f, DamageInventory, INVDATA.C).
    /// </summary>
    public override EObjectType GetBrokenRemainsType()
    {
        if (type == EObjectType.WoodenShield)
        {
            return EObjectType.PileOfWoodChips;
        }

        if (type is >= EObjectType.TowerShield and <= EObjectType.JeweledShield or EObjectType.ShinyShield)
        {
            return EObjectType.BrokenShield;
        }

        return base.GetBrokenRemainsType();
    }

    protected override void UpdateEnchantmentState()
    {
        if (isLinked || !isEnchanted)
        {
            return;
        }

        if (special is >= 704 and < 712)
        {
            enchantmentIndex = special - 704;
            SetEnchantment(464 + enchantmentIndex);
            enchantmentType = EEnchantmentType.Protection;
        }
        else if (special is >= 712 and < 720)
        {
            enchantmentIndex = special - 712;
            SetEnchantment(472 + enchantmentIndex);
            enchantmentType = EEnchantmentType.Toughness;
        }
        else if (special >= 512)
        {
            enchantmentIndex = special - 512;
            SetEnchantment(enchantmentIndex);
            enchantmentType = EEnchantmentType.Normal;
        }
    }

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);
    
        UpdateEnchantmentState();
        if (!isLinked && isEnchanted)
        {
            name += " of " + enchantmentName;
        }

        // identify Shield of Valor and Ring of Humility immediately
        if (type is EObjectType.ShinyShield or EObjectType.IronRing)
        {
            loreResult = Skills.ESkillTestResult.CriticalSuccess;
        }
    }
    
    public override EEquipAction Equip()
    {
        if (isEnchanted)
        {
            if (!isLinked)
            {
                if (enchantmentIndex == 212) // maze navigation
                {
                    // find the blocks to recolor
                    LevelLoader.sLevelLoader.ShowMazePath(true);
                }
                else if (enchantmentType == EEnchantmentType.Normal)
                {
                    EquipEnchantedItem();
                }
            }
            else
            {
                TryInteract(this, this, EAction.Trigger);
            }
        }

        return EEquipAction.Equip;
    }

    public override void Unequip()
    {
        if (isEnchanted && !isLinked)
        {
            if (enchantmentIndex == 212) // maze navigation
            {
                // find the blocks to recolor
                LevelLoader.sLevelLoader.ShowMazePath(false);
            }
            else if (enchantmentType == EEnchantmentType.Normal)
            {
                UnequipEnchantedItem();
            }
        }
    }

    /// <summary>
    /// Whether the anvil takes it up: every piece, so that one aimed at the anvil stays in the hand
    /// instead of being thrown. A type of durability 255 - the crowns, the rings, the dragon skin
    /// boots, the jeweled and the shiny shield - is refused there with "You cannot repair that."
    /// (Anvil.TryInteract()), as the original's anvil refuses it (get_rep_diff, WORLDEV.C, reads 255 as
    /// -1). Those wear now (UUObject.WearDown()), so the player must be told.
    /// </summary>
    public override bool IsRepairable()
    {
        return true;
    }

    protected override string GetIdentifiedName(string baseName)
    {
        if (type == EObjectType.ShinyShield)
        {
            return StringLoader.GetString(1, 266);
        }
        else if (type == EObjectType.IronRing)
        {
            return StringLoader.GetString(1, 269);
        }

        return base.GetIdentifiedName(baseName);
    }

    public override string GetUseText()
    {
        return "Equip";
    }

    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);
        
        if (data is ArmourSaveData armourData)
        {
            armourData.enchantmentType = (int)enchantmentType;
            armourData.enchantmentIndex = enchantmentIndex;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        
        if (data is ArmourSaveData armourData)
        {
            enchantmentType = (EEnchantmentType)armourData.enchantmentType;
            enchantmentIndex = armourData.enchantmentIndex;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        ArmourSaveData data = new ArmourSaveData();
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
        
        ArmourSaveData data = JsonUtility.FromJson<ArmourSaveData>(objData.jsonData);
        if (data == null)
        {
            Debug.LogError($"Failed to deserialize JSON for armour objectIndex={objData.objectIndex}, jsonData={objData.jsonData}");
            return;
        }
        RestoreFromSaveData(data);
    }
}
