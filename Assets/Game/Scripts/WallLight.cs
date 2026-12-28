using UnityEngine;

/// <summary>
/// A torch or an orb on the wall of a hall (DynamicLights.CreateWallLights()), as a thing the player can look at
/// and fail to take: Kweepa's suggestion of 26 December 2026. The original hangs no lights on its walls; the names
/// and the refusal are its own words.
/// It is not one of the level's objects: it has no index, is on no list and is not saved, and it goes with its light.
/// </summary>
public class WallLight : UUObject
{
    /// <summary>
    /// Fixed to the wall, though the original lets the player take a lit torch lying about: a use answers
    /// "You cannot pick that up."
    /// </summary>
    public override bool isPortable => false;

    /// <summary>
    /// No condition word, "a lit torch" and not "a half burned lit torch": it never burns down (the user's choice,
    /// 28 December 2026).
    /// </summary>
    protected override int GetQualityOffset() => -1;

    /// <summary>
    /// Makes <paramref name="holder"/>, the root of a wall light, an object of <paramref name="type"/> that the
    /// pointer meets in the box from <paramref name="min"/> to <paramref name="max"/>, in the holder's space.
    /// </summary>
    public static void Attach(GameObject holder, EObjectType type, Vector3 min, Vector3 max)
    {
        // On this layer and as a trigger it stops nothing: only the pointer and the spells' aim look for it.
        holder.layer = LayerMask.NameToLayer("NonBlockingObject");
        BoxCollider box = holder.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = 0.5f * (min + max);
        box.size = max - min;

        WallLight light = holder.AddComponent<WallLight>();
        light.type = type;
        light.typeNum = (int)type;
        light.levelIndex = LevelLoader.sLevelLoader.loadedLevel;
        // anything else under the pointer comes first
        light.isIncidental = true;
        light.PostLoadInitialize();
    }
}
