using UnityEngine;

// zanium
public class GlowingRock : UUObject
{
    public AudioClip pickupClip;
    public GameObject rockA;
    public GameObject rockB;
    public GameObject rockC;

    public override void PostLoadInitialize(bool restoredFromSave = false)
    {
        base.PostLoadInitialize(restoredFromSave);

        // from the object's own index, so a load keeps the shape it had (an index out of the level's
        // list, as a carried object may have, still gives one of the three)
        int which = ((objectIndex % 3) + 3) % 3;
        rockA.SetActive(which == 0);
        rockB.SetActive(which == 1);
        rockC.SetActive(which == 2);

        // it glows, as its name says (mod 2310)
        DynamicLights.AddZaniumGlow(gameObject);
    }

    public override void Update()
    {
        base.Update();

        Vector3 playerOff = PlayerObject.Player.transform.position + Vector3.down - transform.position;
        if (playerOff.sqrMagnitude < 1.0f)
        {
            if (Inventory.sInv.FindObjectInInventory(type))
            {
                Utils.PlayClip(pickupClip, this.transform.position);
                gameObject.SetActive(false);
                LevelLoader.worldObj.Remove(this);
                Inventory.Add(this);
            }
        }
    }
}
