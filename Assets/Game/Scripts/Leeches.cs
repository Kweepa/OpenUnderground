using UnityEngine;

public class Leeches : UUObject
{
    public AudioClip fleshRipClip;

    /// <summary>
    /// Applying the leeches, as the original does whether or not the player is poisoned (UW.EXE 0x37ca4, UseMagic,
    /// USEITEMS.C): the poison goes, message 224, they are used up, and they take 2d8 hit points. The original never
    /// takes the player below 3 that way (UW.EXE 0x34813, backfire, SPELLS.C); here the bite is taken in full and can
    /// kill, a rule of ours kept by the user's choice (7 December 2026): what takes hit points can kill, as every other
    /// damage can.
    /// </summary>
    public override EEquipAction Equip()
    {
        PlayerData.sData.poison = 0;
        Messages.Add(1, 224);
        Utils.PlayClip2d(fleshRipClip);
        PlayerObject.Player.Damage(Skills.ESkillTestResult.Success, Random.Range(1, 9) + Random.Range(1, 9), EDamageType.Direct);
        return EEquipAction.Consume;
    }

    public override string GetUseText()
    {
        return "Use";
    }
}
