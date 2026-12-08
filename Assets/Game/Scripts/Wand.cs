using System;
using UnityEngine;

[System.Serializable]
public class WandSaveData : UUObjectSaveData
{
    public int charges;
    public int spellQuality;
}

public class Wand : UUObject
{
    public AudioClip snap;
    public AudioClip frogReset;
    private int charges;
    /// <summary>Charge capacity from the linked spell's quality. Wand quality is item condition.</summary>
    private int spellQuality;
    /// <summary>True when loading a pre-Wand save (e.g. sceptre as Treasure) that omitted charges.</summary>
    private bool recoverChargesFromLinkedSpell;

    public int ChargesRemaining => charges;

    private bool IsBrokenWand => type is >= EObjectType.BrokenWandA and <= EObjectType.BrokenWandD;

    private bool IsSpentSceptre => type == EObjectType.Sceptre && charges <= 0;

    private bool BehavesAsBroken => IsBrokenWand || IsSpentSceptre;

    private void ClearMagicalState()
    {
        enchantmentName = null;
        enchantmentNumber = Enchantment.None;
        isEnchanted = false;
        loreResult = Skills.ESkillTestResult.Failure;
        loreResultLoreLevel = -1;
    }

    protected override void UpdateEnchantmentState()
    {
        if (isLinked || IsBrokenWand)
        {
            return;
        }

        // An unlinked wand carries its enchantment itself, and only with bit 12 set
        // (UW.EXE 0x38b5c). The frog wand on level 4 is the one in the game.
        if (isEnchanted)
        {
            SetEnchantment(Enchantment.NameIndexOf(special, Enchantment.HasBit11(this)));
        }
    }

    public override void Initialize(ushort[] objData, byte[] critterData)
    {
        base.Initialize(objData, critterData);

        if (!isLinked && !IsBrokenWand)
        {
            if (isEnchanted)
            {
                UpdateEnchantmentState();

                name = $"{name} of {enchantmentName} ({special})";
            }
            else
            {
                //Debug.LogFormat(gameObject, $"Wand on level {LevelLoader.sLevelLoader.loadedLevel} has special {special}");
            }
        }
    }

    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);

        if (IsBrokenWand)
        {
            ClearMagicalState();
            return;
        }

        if (isLinked)
        {
            UUObject obj = GetLinkedSpell();
            if (obj != null && obj.type == EObjectType.Spell)
            {
                int spellIndex = obj.special;
                if (spellIndex >= 512)
                {
                    // The spell's own bit 11 picks the decoding (UW.EXE 0x38b5c). Every linked
                    // spell in the game has it set and a special of 512-575, which names a spell.
                    SetEnchantment(Enchantment.NameIndexOf(spellIndex, Enchantment.HasBit11(obj)));

                    if (!restoredFromSave || recoverChargesFromLinkedSpell)
                    {
                        ApplyChargesFromLinkedSpell(obj);
                    }
                    else if (spellQuality <= 0)
                    {
                        spellQuality = obj.quality;
                    }

                    name = $"{name} of {enchantmentName} with {charges} full charges";
                }
            }

            if (String.IsNullOrEmpty(enchantmentName))
            {
                enchantmentName = "(Linked)";
            }
        }

        if (IsSpentSceptre && !recoverChargesFromLinkedSpell)
        {
            ClearMagicalState();
        }
    }

    /// <summary>
    /// Retry charge recovery after world objects[] is populated (inventory may PLI before spells exist).
    /// </summary>
    public void TryFinishLegacyChargeRecovery()
    {
        if (!recoverChargesFromLinkedSpell || IsBrokenWand || !isLinked)
        {
            return;
        }

        UUObject obj = GetLinkedSpell();
        if (obj != null && obj.type == EObjectType.Spell && obj.special >= 512)
        {
            ApplyChargesFromLinkedSpell(obj);
        }

        if (IsSpentSceptre)
        {
            ClearMagicalState();
        }
    }

    private UUObject GetLinkedSpell()
    {
        if (link == 0)
        {
            return null;
        }

        UUObject obj = null;
        if (originalLevel > 0)
        {
            obj = LevelLoader.GetObj(link, originalLevel);
        }
        if (obj == null && levelIndex > 0)
        {
            obj = LevelLoader.GetObj(link, levelIndex);
        }
        if (obj == null)
        {
            obj = LevelLoader.GetObj(link);
        }
        return obj;
    }

    private void ApplyChargesFromLinkedSpell(UUObject spell)
    {
        charges = spell.quality;
        spellQuality = spell.quality;
        recoverChargesFromLinkedSpell = false;
    }
    
    public override string GetUseText()
    {
        if (BehavesAsBroken)
        {
            return null;
        }

        return "Use";
    }

    public override EEquipAction Equip()
    {
        if (enchantmentNumber == Magic.StringIndexTheFrog)
        {
            // a spell like any other wand's, through the items' wait (Magic.BeginItemSpell())
            if (Magic.sMagic.BeginItemSpell(true) == Magic.EItemSpell.TooSoon)
            {
                return EEquipAction.Nothing;
            }

            // reset bullfrog puzzle
            if (LevelLoader.sLevelLoader.loadedLevel == 4)
            {
                for (int tx = 48; tx <= 57; ++tx)
                {
                    for (int ty = 48; ty <= 57; ++ty)
                    {
                        Tile t = LevelLoader.GetTile(tx, ty);
                        if (t.movingPlatform != null)
                        {
                            t.movingPlatform.Reset();
                        }
                    }
                }
            }
            //Utils.PlayClip2d(frogReset, false);
            Messages.Add(1, 193); // reset activated
        }
        else if (charges > 0)
        {
            if (Magic.sMagic != null && Magic.sMagic.TryBeginMousePrimedSpellFromWand(this))
            {
                // primed — charge deferred until aim confirm
            }
            else if (UseEnchantedScrollOrPotion(itemKept: true))
            {
                ConsumeChargeAfterUse();
            }
        }

        return EEquipAction.Nothing;
    }

    public void ConsumeChargeAfterUse()
    {
        if (--charges <= 0)
        {
            if (type == EObjectType.Sceptre)
            {
                Messages.Add("The sceptre is spent.");
                ClearMagicalState();
            }
            else
            {
                UUObject brokenWand = LevelLoader.CreateObjectOfType(type + 4);
                brokenWand.PostLoadInitialize();
                Inventory.sInv.ReplaceItemInInventory(this, brokenWand);
                Utils.DestroyItem(this);
                Messages.Add(1, 125); // snap
                Utils.PlayClip2d(snap);
            }
        }
    }

    protected override string GetIdentifiedName(string baseName)
    {
        string identifiedName = baseName;
        if (!String.IsNullOrEmpty(enchantmentName) && enchantmentName != "(Linked)")
        {
            identifiedName += " of " + enchantmentName;

            // Whenever it holds a spell, as in the original: "with no full charges" when it has
            // none, and "1 full charge" without the s (UW.EXE 0x7bdbc).
            if (!IsBrokenWand)
            {
                string count = charges > 0 ? charges.ToString() : "no";
                identifiedName += $" with {count} full charge{(charges == 1 ? "" : "s")}";
            }
        }

        return identifiedName;
    }

    /// <summary>
    /// The condition word tells the charges left, on a fixed scale: 0 broken, 1-3 cracked, 4-6 worn, 7-12 slightly
    /// worn, 13 or more new (for the sceptre ruined, marred, scratched, unblemished, flawless). Kweepa's idea, the
    /// word from the charges, made absolute with the user's bands (8 December 2026, mod 2150): the wands placed in
    /// the game hold 2 to 22 charges, 8 in the middle. Kweepa's scale went by the charges first seen, so a
    /// wand found with 12 read cracked at 3 and one found with 3 slightly worn. The original takes the word from the
    /// wand's own quality, 40 on every wand placed, so slightly worn for good (UW.EXE 0x7ba10 (LookAt, LOOK.C)); a
    /// wand with no spell linked, and so no charges, still does.
    /// </summary>
    public override int GetQualityIndex()
    {
        if (BehavesAsBroken)
        {
            return 0;
        }
        if (GetSpellQualityCapacity() <= 0)
        {
            return base.GetQualityIndex();
        }
        if (charges <= 0)
        {
            return 0;
        }
        if (charges <= 3)
        {
            return 1;
        }
        if (charges <= 6)
        {
            return 2;
        }
        return charges <= 12 ? 3 : 4;
    }

    private int GetSpellQualityCapacity()
    {
        if (spellQuality > 0)
        {
            return spellQuality;
        }

        UUObject spell = GetLinkedSpell();
        if (spell != null && spell.type == EObjectType.Spell && spell.quality > 0)
        {
            spellQuality = spell.quality;
            return spellQuality;
        }

        return 0;
    }
    
    protected override void PopulateSaveData(LevelObjectSaveData data)
    {
        base.PopulateSaveData(data);
        
        if (data is WandSaveData wandData)
        {
            wandData.charges = charges;
            wandData.spellQuality = spellQuality;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        
        if (data is WandSaveData wandData)
        {
            charges = wandData.charges;
            spellQuality = wandData.spellQuality;
        }
    }

    public override ObjectSaveData SaveToData()
    {
        WandSaveData data = new WandSaveData();
        PopulateSaveData(data);
        
        return new ObjectSaveData
        {
            objectTypeName = GetType().Name,
            objectType = (int)type,
            objectIndex = objectIndex,
            level = levelIndex,
            jsonData = JsonUtility.ToJson(data)
        };
    }

    public override void LoadFromData(ObjectSaveData objData)
    {
        if (objData == null || string.IsNullOrEmpty(objData.jsonData))
        {
            return;
        }
        
        WandSaveData data = JsonUtility.FromJson<WandSaveData>(objData.jsonData);
        RestoreFromSaveData(data);

        // objectTypeName is the class that wrote the save; non-Wand (e.g. Treasure) has no charges field.
        recoverChargesFromLinkedSpell = objData.objectTypeName != nameof(Wand);
    }
}
