using UnityEngine;

public class RockHammer : UUObject
{
    // large boulders are environment so they block sight and movement; smaller bouleder are objects.
    private static int BoulderLayerMask =>
        LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Objects"));

    protected override bool TryUseAtAim()
    {
        return TryBreak(atCentre: false);
    }

    /// <summary>
    /// Breaks the boulder at the aim: the pointer's with the mouse when the hammer is let go on the view, or
    /// the middle of the view for the pad and for a right click on the hammer in the pack, where the pointer
    /// is on the panel and its ray finds no boulder.
    /// </summary>
    private static bool TryBreak(bool atCentre)
    {
        if (!TryFindBoulder(atCentre, out Boulder boulder))
        {
            return false;
        }

        boulder.Break();
        Messages.Add(1, 135); // The rock breaks into smaller pieces.
        return true;
    }

    private static bool TryFindBoulder(bool atCentre, out Boulder boulder)
    {
        boulder = null;
        float maxDist = Interaction.sInt != null ? Interaction.sInt.GetInteractionDistance() : 4f;
        if (!atCentre)
        {
            return TryRaycastFromPlayerAim(out boulder, maxDist, BoulderLayerMask);
        }

        Camera cam = PlayerObject.Player != null ? PlayerObject.Player.mainCamera : null;
        if (cam == null || !Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, maxDist, BoulderLayerMask))
        {
            return false;
        }

        boulder = hit.collider.transform.root.GetComponent<Boulder>();
        return boulder != null;
    }

    /// <summary>
    /// The pad's Y, and a right click on the hammer in the pack, break the boulder in the middle of the view:
    /// the original's use is a click on the hammer, then on the boulder (UW.EXE 0x36b9a (UseThing,
    /// USEITEMS.C)), and with the right click off two players never found how to break one.
    /// </summary>
    public override EEquipAction Equip()
    {
        return TryBreak(atCentre: true) || TryBreak(atCentre: false) ? EEquipAction.Use : EEquipAction.Nothing;
    }

    public override string GetUseText()
    {
        return TryFindBoulder(atCentre: true, out Boulder _) || TryFindBoulder(atCentre: false, out Boulder _) ? "Break" : null;
    }

    /// <summary>Cursor release uses <see cref="UUObject.Throw"/> before physics — break the boulder under the pointer first.</summary>
    public override bool Throw()
    {
        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
        {
            return TryUseAtAim();
        }

        return false;
    }
}
