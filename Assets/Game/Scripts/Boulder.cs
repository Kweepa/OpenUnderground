using UnityEngine;

public class Boulder : UUObject
{
    public AudioClip breakSound;

    /// <summary>
    /// Breaks the boulder as the original's rock hammer does (UW.EXE 0x3797e (UseRockHammerOn, USEITEMS.C)):
    /// into 0x155 - type + 1 + rand() % 2 pieces - 3-4 from a large boulder of type 339, 2-3 from one of 340,
    /// 1-2 from a boulder, 0-1 from a small one - each one or two sizes smaller, and below the small boulder a
    /// pile of 3 to 8 sling stones.
    /// </summary>
    public void Break()
    {
        Utils.PlayClip(breakSound, transform.position);

        // out of the way of its own pieces at once; destroyed below, when they are placed around it
        this.gameObject.SetActive(false);
        ParticleSpawner.SpawnParticle(EParticleType.RockBreak, cachedRenderer.bounds.center);

        float radius = type is EObjectType.LargeBoulder or EObjectType.MediumBoulder ? 0.5f : 0.2f;
        int count = (int)EObjectType.Boulder - (int)type + 1 + Random.Range(0, 2);
        for (int i = 0; i < count; ++i)
        {
            int piece = (int)type + 1 + Random.Range(0, 2);
            EObjectType pieceType = piece > (int)EObjectType.SmallBoulder ? EObjectType.SlingStone : (EObjectType)piece;
            UUObject obj = LevelLoader.CreateObjectOfType(pieceType);
            if (obj == null)
            {
                continue;
            }

            if (pieceType == EObjectType.SlingStone)
            {
                obj.quantity = Random.Range(3, 9);
            }

            PositionPossessedObject(obj, radius);
        }

        // gone for good: switched off alone it stayed in the scene, out of every list, and one of the level's
        // data kept its place in the level's index
        Utils.DestroyItem(this);
    }
}
