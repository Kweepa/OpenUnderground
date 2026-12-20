using System;
using UnityEngine;

[System.Serializable]
public class WandSaveData : UUObjectSaveData
{
    public int charges;
    public int spellQuality;
    public bool spellFreed;
}

/// <summary>
/// An object that carries a spell with charges: the wands, the two sceptres and the ruby of level 6 (fix 355), all
/// of them in the original an object with a spell object in its contents, cast from the pack (UW.EXE 0x365e2 (UseObj,
/// USEITEMS.C), UW.EXE 0x37401 (UseWand, USEITEMS.C)). A plain ruby or sceptre, with no spell, has no use.
/// </summary>
public class Wand : UUObject
{
    public AudioClip snap;
    public AudioClip frogReset;
    private int charges;
    /// <summary>Charge capacity from the linked spell's quality. Wand quality is item condition.</summary>
    private int spellQuality;
    /// <summary>True when loading a pre-Wand save (e.g. sceptre as Treasure) that omitted charges.</summary>
    private bool recoverChargesFromLinkedSpell;
    /// <summary>
    /// The spell has left a sceptre or the ruby after its charges ran out (ConsumeChargeAfterUse()): a plain object
    /// from then on. A wand snaps instead.
    /// </summary>
    private bool spellFreed;

    private bool IsWandType => type is >= EObjectType.WandA and <= EObjectType.WandD;

    private bool IsBrokenWand => type is >= EObjectType.BrokenWandA and <= EObjectType.BrokenWandD;

    private bool BehavesAsBroken => IsBrokenWand || spellFreed;

    /// <summary>
    /// Whether it still holds a spell to cast, its charges spent or not. Not a ruby or a sceptre whose link holds a
    /// trigger rather than a spell (two rubies and a sceptre of level 7), which PostLoadInitialize() names
    /// LinkedWithoutSpell.
    /// </summary>
    public bool HoldsSpell => !BehavesAsBroken && !String.IsNullOrEmpty(enchantmentName)
                              && enchantmentName != LinkedWithoutSpell;

    private const string LinkedWithoutSpell = "(Linked)";

    /// <summary>
    /// Whether a use finds the spell. With its charges spent it does six times in ten: the original's decode does not
    /// recognise a spell object of quality 0 four times in ten, and the use then does nothing and says nothing (UW.EXE
    /// 0x38b5c (decode_obj_spell, USEITEMS.C), fix 332).
    /// </summary>
    public bool SpellAnswers()
    {
        return charges > 0 || UnityEngine.Random.Range(0, 10) >= 4;
    }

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
                enchantmentName = LinkedWithoutSpell;
            }
        }

        if (spellFreed)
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

        if (spellFreed)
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
        return HoldsSpell ? "Use" : null;
    }

    public override EEquipAction Equip()
    {
        if (!HoldsSpell)
        {
            return EEquipAction.Nothing;
        }

        if (enchantmentNumber == Magic.StringIndexTheFrog)
        {
            UseFrog();
        }
        else if (Magic.sMagic != null && Magic.sMagic.TryBeginMousePrimedSpellFromWand(this))
        {
            // readied: the spell is looked for and the charge spent at the click (Magic.FinalizeMousePrimedSpell())
        }
        else if (SpellAnswers() && UseEnchantedScrollOrPotion(itemKept: true))
        {
            ConsumeChargeAfterUse();
        }

        return EEquipAction.Nothing;
    }

    /// <summary>
    /// The wand of the Frog, kind 13 parameter 3, whose spell is the wand's own and never runs out: through the items'
    /// wait, and refused where magic is forbidden like any item's spell; on level 4 the machine's tiles 48-55 go back to
    /// where they started and a voice says 193, on any other level there is only 191 (UW.EXE 0x34418 (do_spell,
    /// SPELLS.C), UW.EXE 0x74011 (work_bullfrog_tiles, WORLDEV.C); fix 356).
    /// </summary>
    private void UseFrog()
    {
        if (Magic.sMagic.BeginItemSpell(true) != Magic.EItemSpell.Cast)
        {
            return;
        }

        if (LevelLoader.sLevelLoader.loadedLevel != 4)
        {
            Messages.Add(1, 191); // "There is a pained whining sound."
            return;
        }

        for (int tx = 48; tx <= 55; ++tx)
        {
            for (int ty = 48; ty <= 55; ++ty)
            {
                Tile t = LevelLoader.GetTile(tx, ty);
                if (t.movingPlatform != null)
                {
                    t.movingPlatform.Reset();
                }
            }
        }
        //Utils.PlayClip2d(frogReset, false);
        Messages.Add(1, 193); // "A voice utters the words "Reset Activated.""
    }

    /// <summary>
    /// A cast spends a charge. With none left the spell stays, and each cast then frees it four times in ten: a wand
    /// snaps with message 125, a sceptre or the ruby becomes a plain one, with no message. So a wand of N charges casts
    /// N times, then about two and a half more on average. UW.EXE 0x38d03 (useNSpellCharges, USEITEMS.C) frees the
    /// spell object, and UW.EXE 0x37401 (UseWand, USEITEMS.C) breaks a wand left without one (fix 332).
    /// </summary>
    public void ConsumeChargeAfterUse()
    {
        if (charges > 0)
        {
            --charges;
            return;
        }

        if (UnityEngine.Random.Range(0, 10) >= 4)
        {
            return;
        }

        // set on a wand too, so that it holds no spell for the rest of this frame, before it is destroyed
        spellFreed = true;
        ClearMagicalState();
        if (IsWandType)
        {
            UUObject brokenWand = LevelLoader.CreateObjectOfType(type + 4);
            brokenWand.PostLoadInitialize();
            Inventory.sInv.ReplaceItemInInventory(this, brokenWand);
            Utils.DestroyItem(this);
            Messages.Add(1, 125); // snap
            Utils.PlayClip2d(snap);
        }
    }

    protected override string GetIdentifiedName(string baseName)
    {
        string identifiedName = baseName;
        if (!String.IsNullOrEmpty(enchantmentName) && enchantmentName != LinkedWithoutSpell)
        {
            identifiedName += " of " + enchantmentName;

            // Whenever it holds a spell object, as in the original: "with no full charges" when it
            // has none, and "1 full charge" without the s (UW.EXE 0x7bdbc). The wand of the Frog
            // carries its spell itself, which has no charges to tell (do_of, LOOK.C).
            if (!IsBrokenWand && isLinked)
            {
                string count = charges > 0 ? charges.ToString() : "no";
                identifiedName += $" with {count} full charge{(charges == 1 ? "" : "s")}";
            }
        }

        return identifiedName;
    }

    /// <summary>
    /// The condition word of a wand or a sceptre tells the charges left, on a fixed scale: 1-3 cracked, 4-6 worn, 7-12
    /// slightly worn, 13 or more new (for the sceptre marred, scratched, unblemished, flawless), and a broken wand is
    /// broken. Kweepa's idea, the word from the charges, made absolute with the user's bands (8 December 2026, mod
    /// 2150): the wands placed in the game hold 2 to 22 charges, 8 in the middle. Kweepa's scale went by the charges
    /// first seen, so a wand found with 12 read cracked at 3 and one found with 3 slightly worn. The original takes
    /// the word from the wand's own quality, 40 on every wand placed, so slightly worn for good (UW.EXE 0x7ba10
    /// (LookAt, LOOK.C)); a wand with no spell linked, and so no charges, still does. With its charges spent a wand
    /// still holds its spell (ConsumeChargeAfterUse()), so it reads cracked, not broken; a sceptre whose spell has
    /// left, and the ruby, read their own quality as any object.
    /// </summary>
    public override int GetQualityIndex()
    {
        if (IsBrokenWand)
        {
            return 0;
        }
        if (spellFreed || !(IsWandType || type == EObjectType.Sceptre) || GetSpellQualityCapacity() <= 0)
        {
            return base.GetQualityIndex();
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
            wandData.spellFreed = spellFreed;
        }
    }

    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        
        if (data is WandSaveData wandData)
        {
            charges = wandData.charges;
            spellQuality = wandData.spellQuality;
            spellFreed = wandData.spellFreed;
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
