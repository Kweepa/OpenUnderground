using UnityEngine;

/// <summary>
/// Putting an item down instead of throwing it. Ours, not the original's: an item let go with less than
/// <see cref="PutDownBelowThrowForce"/> of a full throw's charge is set down upright where the pointer is, on a
/// piece of furniture within <see cref="Reach"/> (a bench, a table, a chair's seat, a barrel, a chest, a
/// nightstand, a shelf, or the wall up to half a metre above a shelf), else on the floor there, else on the
/// floor just in front of the player. Upright is the pose the item's model rests in when a level places it,
/// turned to face the player; a book shows its spine, and on a shelf it stands with the spine out, as a library
/// keeps it. When there is no room it shifts sideways to the nearest free spot, so books put on a shelf one after
/// another line up. Only when nothing fits is it thrown, softly, as before.
///
/// The original has a put-down of its own: a click in the bottom rows of the view drops the item at the
/// player's feet instead of throwing it (UW.EXE 0x27ab5, 0x2776d), and nothing can be set on furniture.
/// </summary>
public static class ObjectPlacement
{
    /// <summary>A throw charged below this share of the full charge puts the item down instead.</summary>
    public const float PutDownBelowThrowForce = 0.15f;

    /// <summary>How far from the player, across the floor, the pointer can choose the spot.</summary>
    private const float Reach = 2.0f;

    // The aim is followed this far; what lies beyond Reach is left out by the horizontal distance.
    private const float AimLength = 8.0f;

    // Sideways steps along the support when the spot is taken, up to MaxShift either way.
    private const float ShiftStep = 0.03f;
    private const float MaxShift = 0.6f;

    // Steps from the spot toward the middle of the furniture, for an item that overhangs its edge.
    private static readonly float[] PullSteps = { 0.0f, 0.25f, 0.5f, 0.75f, 1.0f };

    // Steps out of the wall (+) and back toward it (-) across a shelf's board, nearest first.
    private static readonly float[] ShelfDepthSteps =
        { 0.0f, 0.05f, -0.05f, 0.1f, -0.1f, 0.15f, -0.15f, 0.2f, 0.25f, 0.3f };

    // The corners of the footprint may differ in height by this much (a sloping floor, a shelf's board).
    private const float SurfaceTolerance = 0.04f;

    // The item is set this far above the surface and falls the rest, so it starts out of contact.
    private const float Gap = 0.003f;

    // A floor or a top: no steeper than about 45 degrees.
    private const float MinUpNormal = 0.7f;

    // The wall above a shelf counts as the shelf up to this height over its board: half a metre above the books
    // standing on it, which are about 0.43 m tall. The board is sought this far out from the wall, about the middle
    // of its depth.
    private const float ShelfWallAbove = 1.0f;
    private const float ShelfOutFromWall = 0.25f;

    // How far a shelf's board reaches out of the wall (361Shelf's collider: 0.59 m).
    private const float ShelfDepth = 0.6f;

    // The volume of the impact sound that tells the item has been put down.
    private const float PutDownVolume = 0.3f;

    private enum ESpot
    {
        Floor,
        Furniture,
    }

    private struct Spot
    {
        public ESpot kind;
        public Vector3 point;        // where the pointer met it
        public UUObject support;     // the furniture, for Furniture
        public bool fromAbove;       // look for the top from above the furniture, not from the pointer
    }

    /// <summary>
    /// Finds where <paramref name="item"/> would be put down for an aim from the player's eye. False when there is
    /// no room for it, and the caller throws it instead.
    /// </summary>
    public static bool TryFindPlacement(UUObject item, Ray aim, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        PlayerObject player = PlayerObject.Player;
        if (item == null || player == null || player.mainCamera == null || !TryGetLocalBounds(item, out Bounds local))
        {
            return false;
        }

        Vector3 eye = aim.origin;
        Vector3 aimFlat = Flat(aim.direction);
        if (aimFlat.sqrMagnitude < 1e-6f)
        {
            aimFlat = Flat(player.mainCamera.transform.forward);
        }

        aimFlat.Normalize();

        if (TryFindSpot(item, aim, eye, out Spot spot)
            && TryPlaceAt(item, local, spot, eye, aimFlat, out position, out rotation))
        {
            return true;
        }

        // nothing under the pointer, or no room there: on the floor just in front of the player
        return TryFindFeetSpot(item, local, eye, aimFlat, out spot)
            && TryPlaceAt(item, local, spot, eye, aimFlat, out position, out rotation);
    }

    /// <summary>
    /// After the item is in the world at its place: still, and with a body, so that it falls if what holds it goes.
    /// </summary>
    public static void Settle(UUObject item)
    {
        if (item.GetComponentInChildren<Rigidbody>() == null)
        {
            Rigidbody added = item.gameObject.AddComponent<Rigidbody>();
            added.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        foreach (Rigidbody rb in item.GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            // It stays upright: many models do not stand flat on their collider (a book's clasp hangs 2 cm below
            // its covers, and a book stood on it leans and falls over). It still falls if what holds it goes, and
            // turns freely again once thrown (Release()).
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        if (DataLoader.sDataLoader != null && DataLoader.sDataLoader.impact != null)
        {
            Utils.PlayClipOccluded(DataLoader.sDataLoader.impact, item.transform.position, PutDownVolume);
        }
    }

    /// <summary>An item leaving the hand or spilled turns freely again, whether or not it was put down before.</summary>
    public static void Release(Rigidbody rb)
    {
        rb.constraints = RigidbodyConstraints.None;
    }

    /// <summary>What the pointer is on, within reach: furniture, the floor, or an item lying on one of them.</summary>
    private static bool TryFindSpot(UUObject item, Ray aim, Vector3 eye, out Spot spot)
    {
        spot = default;
        int mask = AimMask();
        RaycastHit[] hits = Physics.RaycastAll(aim, AimLength, mask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        bool sawItem = false;
        Vector3 itemPoint = Vector3.zero;
        foreach (RaycastHit hit in hits)
        {
            UUObject u = hit.collider.GetComponentInParent<UUObject>();
            if (FlatDistance(eye, hit.point) > Reach)
            {
                // the wall behind a shelf can be out of reach while the shelf's front is not
                if (u == null && FlatDistance(eye, hit.point) <= Reach + ShelfDepth && TryFindShelfBelow(hit, out spot))
                {
                    return true;
                }

                break;
            }

            if (u == item)
            {
                continue;
            }

            if (IsSupport(u))
            {
                spot = new Spot { kind = ESpot.Furniture, point = hit.point, support = u, fromAbove = !IsTopHit(hit) };
                return true;
            }

            if (u != null && IsPortable(u))
            {
                // an item lying there: what it lies on decides, if nothing behind it does
                if (!sawItem)
                {
                    sawItem = true;
                    itemPoint = hit.point;
                }

                continue;
            }

            if (IsFloor(hit, u))
            {
                spot = new Spot { kind = ESpot.Floor, point = hit.point };
                return true;
            }

            // the wall above a shelf: one looks at the room over the board, not at the board's edge
            if (u == null && TryFindShelfBelow(hit, out spot))
            {
                return true;
            }

            break; // a wall, a door, a boulder, the ceiling
        }

        return sawItem && TryFindSpotUnder(item, itemPoint, out spot);
    }

    /// <summary>
    /// A shelf whose board is at most <see cref="ShelfWallAbove"/> below where the pointer meets the wall. The
    /// board is looked for a little way out from the wall, where an item stands on it.
    /// </summary>
    private static bool TryFindShelfBelow(RaycastHit wall, out Spot spot)
    {
        spot = default;
        if (Mathf.Abs(wall.normal.y) > 0.3f)
        {
            return false;
        }

        // past the books already standing on it
        Vector3 start = wall.point + ShelfOutFromWall * Flat(wall.normal).normalized;
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, ShelfWallAbove, AimMask(),
            QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit board in hits)
        {
            UUObject u = board.collider.GetComponentInParent<UUObject>();
            if (u != null && !IsSupport(u) && IsPortable(u))
            {
                continue;
            }

            if (!(u is Shelf shelf) || board.normal.y < MinUpNormal)
            {
                return false;
            }

            spot = new Spot { kind = ESpot.Furniture, point = board.point, support = shelf, fromAbove = false };
            return true;
        }

        return false;
    }

    /// <summary>The furniture or floor under an item the pointer is on.</summary>
    private static bool TryFindSpotUnder(UUObject item, Vector3 point, out Spot spot)
    {
        spot = default;
        RaycastHit[] hits = Physics.RaycastAll(point + 0.01f * Vector3.up, Vector3.down, 3.0f, AimMask(),
            QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            UUObject u = hit.collider.GetComponentInParent<UUObject>();
            if (u == item || (u != null && !IsSupport(u) && IsPortable(u)))
            {
                continue;
            }

            if (IsSupport(u))
            {
                spot = new Spot { kind = ESpot.Furniture, point = hit.point, support = u, fromAbove = false };
                return true;
            }

            if (IsFloor(hit, u))
            {
                spot = new Spot { kind = ESpot.Floor, point = hit.point };
                return true;
            }

            return false;
        }

        return false;
    }

    /// <summary>
    /// The floor in front of the player, as far ahead as his body and the item's half width and a little more: the
    /// original's put-down distance, r_player + r_obj + 1 eighth of a tile (UW.EXE 0x27ab5).
    /// </summary>
    private static bool TryFindFeetSpot(UUObject item, Bounds local, Vector3 eye, Vector3 aimFlat, out Spot spot)
    {
        spot = default;
        PlayerObject player = PlayerObject.Player;
        float bodyRadius = player.cachedCharacterController != null ? player.cachedCharacterController.radius : 0.4f;
        Vector3 scale = item.transform.lossyScale;
        float itemRadius = new Vector2(scale.x * local.extents.x, scale.z * local.extents.z).magnitude;
        float ahead = bodyRadius + itemRadius + 0.15f;

        // not through a wall in front
        if (Physics.Raycast(eye, aimFlat, out RaycastHit wall, ahead + itemRadius, LayerMasks.EnvironmentAndCeiling,
                QueryTriggerInteraction.Ignore))
        {
            ahead = Mathf.Max(0.0f, wall.distance - itemRadius);
        }

        Vector3 above = eye + ahead * aimFlat;
        if (!Physics.Raycast(above, Vector3.down, out RaycastHit floor, 4.0f, LayerMasks.EnvironmentOnly,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        UUObject u = floor.collider.GetComponentInParent<UUObject>();
        if (IsSupport(u))
        {
            spot = new Spot { kind = ESpot.Furniture, point = floor.point, support = u, fromAbove = false };
            return true;
        }

        if (!IsFloor(floor, u))
        {
            return false;
        }

        spot = new Spot { kind = ESpot.Floor, point = floor.point };
        return true;
    }

    /// <summary>Tries the spot, then spots beside it and toward the middle of the furniture, nearest first.</summary>
    private static bool TryPlaceAt(UUObject item, Bounds local, Spot spot, Vector3 eye, Vector3 aimFlat,
        out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        Vector3 toPlayer = Flat(eye - spot.point);
        if (toPlayer.sqrMagnitude < 1e-6f)
        {
            toPlayer = -aimFlat;
        }

        toPlayer.Normalize();
        rotation = UprightRotation(item, local, spot, toPlayer);

        Vector3 lateral = Vector3.Cross(Vector3.up, aimFlat).normalized;
        Vector3 middle = spot.point;
        float top = spot.point.y;
        bool shelf = spot.kind == ESpot.Furniture && spot.support is Shelf;
        if (spot.kind == ESpot.Furniture)
        {
            Bounds furniture = SupportBounds(spot.support);
            middle = furniture.center;
            top = furniture.max.y;
            if (shelf)
            {
                lateral = Flat(spot.support.transform.right).normalized;
            }
        }
        else
        {
            // on the floor an item too near a wall is pulled back toward the player
            middle = eye;
        }

        int shifts = Mathf.RoundToInt(MaxShift / ShiftStep);
        for (int s = 0; s <= 2 * shifts; ++s)
        {
            // 0, +1, -1, +2, -2...
            int n = (s + 1) / 2;
            float shift = ((s & 1) == 1 ? 1 : -1) * n * ShiftStep;
            // a shelf is tried across its whole depth, out of the wall and back; other furniture toward its middle
            int steps = shelf ? ShelfDepthSteps.Length : PullSteps.Length;
            for (int k = 0; k < steps; ++k)
            {
                Vector3 c = shelf
                    ? Flat(spot.point) + ShelfDepthSteps[k] * Flat(spot.support.transform.forward).normalized
                    : Vector3.Lerp(Flat(spot.point), Flat(middle), PullSteps[k]);
                c += shift * lateral;
                if (TryCandidate(item, local, spot, rotation, c, top, eye, out position))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// One candidate centre of the footprint: the surface under it, all four corners on it within the tolerance,
    /// room for the whole item above it, and in the player's sight.
    /// </summary>
    private static bool TryCandidate(UUObject item, Bounds local, Spot spot, Quaternion rotation, Vector3 flatCentre,
        float top, Vector3 eye, out Vector3 position)
    {
        position = Vector3.zero;

        // the surface under the centre
        float startY = spot.kind == ESpot.Furniture && !spot.fromAbove && !LidOnly(spot.support)
            ? spot.point.y + 0.02f
            : (spot.kind == ESpot.Furniture ? top + 0.05f : spot.point.y + 0.3f);
        Vector3 start = new Vector3(flatCentre.x, startY, flatCentre.z);
        int downMask = spot.kind == ESpot.Furniture ? AimMask() : LayerMasks.EnvironmentOnly;
        if (!Physics.Raycast(start, Vector3.down, out RaycastHit under, startY - spot.point.y + 1.0f, downMask,
                QueryTriggerInteraction.Ignore)
            || under.normal.y < MinUpNormal)
        {
            return false;
        }

        UUObject u = under.collider.GetComponentInParent<UUObject>();
        if (spot.kind == ESpot.Furniture)
        {
            if (u != spot.support)
            {
                return false;
            }

            // a barrel or a chest only on its lid, never inside when it stands open
            if (LidOnly(spot.support) && under.point.y < top - 0.12f)
            {
                return false;
            }
        }
        else if (!IsFloor(under, u))
        {
            return false;
        }

        // the footprint's corners, a little inside its edge, must all rest on the same surface
        Vector3 scale = item.transform.lossyScale;
        Vector3 centreOffset = rotation * Vector3.Scale(local.center, scale);
        Vector3 half = Vector3.Scale(local.extents, scale);
        float surface = under.point.y;
        for (int i = 0; i < 4; ++i)
        {
            Vector3 corner = new Vector3(((i & 1) != 0 ? 0.8f : -0.8f) * half.x, 0.0f,
                ((i & 2) != 0 ? 0.8f : -0.8f) * half.z);
            Vector3 p = flatCentre + Flat(rotation * corner);
            if (!Physics.Raycast(new Vector3(p.x, under.point.y + SurfaceTolerance + 0.02f, p.z), Vector3.down,
                    out RaycastHit cornerHit, 2.0f * SurfaceTolerance + 0.02f, downMask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(cornerHit.point.y - under.point.y) > SurfaceTolerance)
            {
                return false;
            }

            surface = Mathf.Max(surface, cornerHit.point.y);
        }

        // the root where the footprint's centre is flatCentre and its bottom just above the surface
        float bottom = scale.y * local.min.y;
        position = new Vector3(flatCentre.x - centreOffset.x, surface + Gap - bottom, flatCentre.z - centreOffset.z);

        // room for it: nothing in the box it will fill, raised a little off the surface
        const float lift = 0.004f;
        Vector3 boxCentre = position + centreOffset + lift * Vector3.up;
        Vector3 boxHalf = new Vector3(Mathf.Max(half.x - 0.003f, 0.001f), Mathf.Max(half.y - 0.003f, 0.001f),
            Mathf.Max(half.z - 0.003f, 0.001f));
        foreach (Collider c in Physics.OverlapBox(boxCentre, boxHalf, rotation, RoomMask(), QueryTriggerInteraction.Ignore))
        {
            if (c.GetComponentInParent<UUObject>() != item)
            {
                return false;
            }
        }

        // and where the player can see it, not past a wall or round a corner
        if (Physics.Linecast(eye, boxCentre, out RaycastHit wall, LayerMasks.EnvironmentAndCeiling,
                QueryTriggerInteraction.Ignore)
            && (spot.kind != ESpot.Furniture || wall.collider.GetComponentInParent<UUObject>() != spot.support))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// The pose the model rests in, turned about the vertical only: a book with its spine toward the player, or out
    /// of the wall on a shelf; anything else on a shelf with its length along it, as a scroll lies there; anything
    /// else facing the player.
    /// </summary>
    private static Quaternion UprightRotation(UUObject item, Bounds local, Spot spot, Vector3 toPlayer)
    {
        bool shelf = spot.kind == ESpot.Furniture && spot.support is Shelf;
        Vector3 outOfWall = shelf ? Flat(spot.support.transform.forward).normalized : Vector3.zero;
        if (TryGetSpine(item, out Vector3 spine))
        {
            Vector3 want = shelf ? outOfWall : toPlayer;
            if (want.sqrMagnitude > 1e-6f)
            {
                return Quaternion.AngleAxis(Vector3.SignedAngle(spine, want, Vector3.up), Vector3.up);
            }
        }

        if (shelf && outOfWall.sqrMagnitude > 1e-6f)
        {
            // the root's x along the shelf when it is the longer side, else its z
            return local.extents.x >= local.extents.z
                ? Quaternion.LookRotation(outOfWall, Vector3.up)
                : Quaternion.LookRotation(Flat(spot.support.transform.right).normalized, Vector3.up);
        }

        return Quaternion.LookRotation(toPlayer, Vector3.up);
    }

    /// <summary>
    /// The direction of a book's spine in its own frame, flat. Every book model has its spine on the +x side of
    /// its mesh (the edge where the boards meet in a curve; the pages show on the -x side), and each prefab turns
    /// the mesh its own way, so it is read from the mesh's transform.
    /// </summary>
    private static bool TryGetSpine(UUObject item, out Vector3 spine)
    {
        spine = Vector3.zero;
        if (!IsBookModel(item))
        {
            return false;
        }

        MeshFilter mesh = item.GetComponentInChildren<MeshFilter>(true);
        if (mesh == null || mesh.GetComponent<RotateToFaceCamera>() != null)
        {
            return false;
        }

        spine = Flat(item.transform.InverseTransformDirection(mesh.transform.TransformDirection(Vector3.right)));
        if (spine.sqrMagnitude < 1e-4f)
        {
            return false;
        }

        spine.Normalize();
        return true;
    }

    private static bool IsBookModel(UUObject item)
    {
        return item.type == EObjectType.ExplodingBook || (item.type >= EObjectType.BookA && item.type <= EObjectType.BookH);
    }

    /// <summary>The furniture an item can be set on: what UW1 has of it, the table of UW2's data, and our shelves.</summary>
    private static bool IsSupport(UUObject u)
    {
        if (u == null)
        {
            return false;
        }

        if (u is Shelf)
        {
            return true;
        }

        switch (u.type)
        {
        case EObjectType.Bench:
        case EObjectType.Table:
        case EObjectType.Barrel:
        case EObjectType.Chair:
        case EObjectType.Chest:
        case EObjectType.Nightstand:
            return true;
        default:
            return false;
        }
    }

    /// <summary>A barrel and a chest hold things inside: an item goes on their lid, not into them.</summary>
    private static bool LidOnly(UUObject support)
    {
        return support != null && (support.type == EObjectType.Barrel || support.type == EObjectType.Chest);
    }

    private static bool IsPortable(UUObject u)
    {
        ComObjProps[] props = DataLoader.sDataLoader != null ? DataLoader.sDataLoader.comObjProps : null;
        int t = (int)u.type;
        return props != null && t >= 0 && t < props.Length && props[t].isPortable;
    }

    /// <summary>The level's floor, or a bridge: upward, and neither water nor lava, which take what falls in.</summary>
    private static bool IsFloor(RaycastHit hit, UUObject u)
    {
        if (hit.normal.y < MinUpNormal || hit.collider.gameObject.layer != LayerMask.NameToLayer("Environment"))
        {
            return false;
        }

        if (u != null && u.type != EObjectType.Bridge)
        {
            return false;
        }

        Tile tile = LevelLoader.GetClosestTile(hit.point);
        if (tile == null)
        {
            return false;
        }

        ETerrainType terrain = tile.GetFloorTerrain();
        return u != null || (terrain != ETerrainType.Water && terrain != ETerrainType.Lava);
    }

    private static bool IsTopHit(RaycastHit hit)
    {
        return hit.normal.y >= MinUpNormal;
    }

    private static Bounds SupportBounds(UUObject support)
    {
        Bounds b = default;
        bool any = false;
        foreach (Collider c in support.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled)
            {
                continue;
            }

            if (!any)
            {
                b = c.bounds;
                any = true;
            }
            else
            {
                b.Encapsulate(c.bounds);
            }
        }

        return any ? b : new Bounds(support.transform.position, Vector3.zero);
    }

    /// <summary>
    /// The box around the item's colliders in its own frame. It is read from the colliders' shapes rather than
    /// their world bounds, which an item in the pack, switched off, does not have.
    /// </summary>
    private static bool TryGetLocalBounds(UUObject item, out Bounds local)
    {
        local = default;
        bool any = false;
        Transform root = item.transform;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (Collider c in item.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger || !c.enabled || !ActiveUnder(c.transform, root))
            {
                continue;
            }

            Bounds b;
            switch (c)
            {
            case BoxCollider box:
                b = new Bounds(box.center, box.size);
                break;
            case SphereCollider sphere:
                b = new Bounds(sphere.center, 2.0f * sphere.radius * Vector3.one);
                break;
            case CapsuleCollider capsule:
            {
                Vector3 size = 2.0f * capsule.radius * Vector3.one;
                size[capsule.direction] = Mathf.Max(capsule.height, 2.0f * capsule.radius);
                b = new Bounds(capsule.center, size);
                break;
            }
            case MeshCollider meshCollider when meshCollider.sharedMesh != null:
                b = meshCollider.sharedMesh.bounds;
                break;
            default:
                continue;
            }

            Matrix4x4 m = toRoot * c.transform.localToWorldMatrix;
            Vector3 e = b.extents;
            for (int i = 0; i < 8; ++i)
            {
                Vector3 corner = b.center + new Vector3((i & 1) != 0 ? e.x : -e.x, (i & 2) != 0 ? e.y : -e.y,
                    (i & 4) != 0 ? e.z : -e.z);
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any)
                {
                    local = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else
                {
                    local.Encapsulate(p);
                }
            }
        }

        return any;
    }

    // Whether every object from t up to the root is switched on in itself: an item in the pack is off at its
    // root, which says nothing about the parts of the model that are meant to show.
    private static bool ActiveUnder(Transform t, Transform root)
    {
        for (Transform x = t; x != null && x != root; x = x.parent)
        {
            if (!x.gameObject.activeSelf)
            {
                return false;
            }
        }

        return true;
    }

    private static int AimMask()
    {
        return LayerMasks.EnvironmentAndCeiling | (1 << LayerMask.NameToLayer("Objects"));
    }

    private static int RoomMask()
    {
        return AimMask() | (1 << LayerMask.NameToLayer("Characters")) | (1 << LayerMask.NameToLayer("Player"));
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0.0f, v.z);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Flat(b - a).magnitude;
    }
}
