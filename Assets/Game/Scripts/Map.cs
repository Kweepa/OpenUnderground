
public class Map : UUObject
{
    public bool popUpMap;

    public override EEquipAction Equip()
    {
        popUpMap = true;
        return EEquipAction.Nothing;
    }

    public override string GetUseText()
    {
        return "Open";
    }
}
