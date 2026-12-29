using UnityEngine;

/// <summary>
/// The spell effect (type 455) placed in a level as an object: only level 8 has one, object 508. The original draws its
/// five pictures (ANIMO.GR, 40-44) in turn for as long as it is there: the level's list of running animations names it
/// with no end (Anim_Load, do_animobj, UW.EXE 0x3a7ac, EFFECT.C), until a trap of the level deletes it. Here it is the
/// small coloured lights a spell shows on a creature (ParticleSpawner.SpawnSpellEffect()), a choice of the user's of 29
/// December 2026: it was a still, flat picture that fell to the floor.
/// </summary>
public class PlacedSpellEffect : UUObject
{
    // The original's picture, 20 by 27 pixels, at the scale of its creatures here (Critter.kXScale and kYScale), as deep as wide.
    private static readonly Vector3 Box = new(0.8f, 1.3f, 0.8f);

    public static UUObject Create()
    {
        GameObject place = new("SpellEffect");
        PlacedSpellEffect effect = place.AddComponent<PlacedSpellEffect>();
        effect.isStatic = true; // it hangs where the level puts it
        return effect;
    }

    protected void Start()
    {
        ParticleSpawner.AddLastingSpellEffect(gameObject, Box);
    }

    public override string GetUnderCursorName()
    {
        return null;
    }
}
