using UnityEngine;

public class DeadRotworm : Food
{
    // Outside the food table: the original writes it in the eating code, 4 (UW.EXE 0x374ee, UseFood, USEITEMS.C).
    // A constant, not a serialized field, so that no prefab can hold another number (its prefab held 20).
    private const int FoodValue = 4;

    public override EEquipAction Equip()
    {
        return EatSolidWithMessage(234, FoodValue);
    }

    public override string GetUseText()
    {
        return "Eat";
    }
}
