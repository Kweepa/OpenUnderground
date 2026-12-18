using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pace of the world's moving things against the player's, for Time Warp (the original's Speed) and Freeze Time.
/// In the original both act in one place: under Hasted, UW.EXE 0x30fc6 (check_physics, PLAYMOVE.C) hands
/// UW.EXE 0x1c518 (move_mobile, AI.C) half the frames, and under TimeStop UW.EXE 0x310d8 (move_physics, PLAYMOVE.C)
/// does not call it at all; move_mobile moves every active mobile object - the creatures, the missiles, anything
/// falling or thrown, the player's own missiles too - while the player's own motion is apart. Here the creatures
/// take their time from <see cref="DeltaTime"/> and <see cref="Now"/>, and the bodies in flight are slowed or held
/// by <see cref="StepBodies"/>. Freeze Time holds a creature in Critter.Update(), as it always did.
/// </summary>
public static class WorldTime
{
    /// <summary>The pace of the world under Time Warp: half, the original's halved frames.</summary>
    public const float TimeWarpScale = 0.5f;

    /// <summary>How fast the creatures' time runs against the player's: <see cref="TimeWarpScale"/> under Time Warp, else 1.</summary>
    public static float CreatureScale { get; private set; } = 1.0f;

    /// <summary>A creature's frame time: Time.deltaTime at the creatures' pace.</summary>
    public static float DeltaTime => Time.deltaTime * CreatureScale;

    /// <summary>The creatures' clock, their seconds since the game started: what Time.time was to them.</summary>
    public static float Now { get; private set; }

    /// <summary>Once a frame, from Magic.Update(): the creatures' pace for the frame, and their clock moved on.</summary>
    public static void Tick(bool timeWarp)
    {
        CreatureScale = timeWarp ? TimeWarpScale : 1.0f;
        Now += Time.deltaTime * CreatureScale;
    }

    /// <summary>A body slowed or held: the pace its velocity was last set for, and while held what it was moving at.</summary>
    private sealed class Held
    {
        public float scale = 1.0f;
        public bool frozen;
        public Vector3 velocity;
        public Vector3 angularVelocity;
        public CollisionDetectionMode detection;
    }

    private static readonly Dictionary<Rigidbody, Held> held = new();
    private static readonly List<Rigidbody> released = new();

    /// <summary>
    /// Once a physics step, from Magic.FixedUpdate(), with the world's pace: 1, <see cref="TimeWarpScale"/>, or 0 under
    /// Freeze Time. Every moving body but the player's own goes at that pace: its velocity scaled and its gravity by the
    /// square, so that it follows the path it would have, slower; at 0 it is made kinematic where it hangs, and given
    /// its motion back when time runs again. A body at rest is left alone until something sets it moving.
    /// </summary>
    public static void StepBodies(float scale)
    {
        if (scale >= 1.0f && held.Count == 0)
        {
            return;
        }

        if (scale < 1.0f)
        {
            Transform player = PlayerObject.Player != null ? PlayerObject.Player.transform.root : null;
            foreach (Rigidbody rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (!rb.isKinematic && !rb.IsSleeping() && !held.ContainsKey(rb) && rb.transform.root != player)
                {
                    held.Add(rb, new Held());
                }
            }
        }

        released.Clear();
        foreach (KeyValuePair<Rigidbody, Held> pair in held)
        {
            Rigidbody rb = pair.Key;
            Held h = pair.Value;
            if (rb == null)
            {
                released.Add(rb);
                continue;
            }

            if (h.frozen && !rb.isKinematic)
            {
                // taken over while it hung - picked up, or thrown again - so it is a new body now
                released.Add(rb);
                continue;
            }

            if (scale >= 1.0f)
            {
                Restore(rb, h, 1.0f);
                released.Add(rb);
            }
            else if (scale <= 0.0f)
            {
                if (!h.frozen)
                {
                    h.velocity = rb.linearVelocity / h.scale;
                    h.angularVelocity = rb.angularVelocity / h.scale;
                    h.frozen = true;
                    // a kinematic body takes only the speculative mode; its own comes back with its motion
                    h.detection = rb.collisionDetectionMode;
                    if (h.detection is CollisionDetectionMode.Continuous or CollisionDetectionMode.ContinuousDynamic)
                    {
                        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    }
                    rb.isKinematic = true;
                }
            }
            else
            {
                if (h.frozen)
                {
                    Restore(rb, h, scale);
                }
                else if (!Mathf.Approximately(h.scale, scale))
                {
                    rb.linearVelocity *= scale / h.scale;
                    rb.angularVelocity *= scale / h.scale;
                }
                h.scale = scale;
                if (rb.useGravity)
                {
                    rb.AddForce((scale * scale - 1.0f) * Physics.gravity, ForceMode.Acceleration);
                }
            }
        }

        foreach (Rigidbody rb in released)
        {
            held.Remove(rb);
        }
    }

    /// <summary>A held or slowed body set moving at <paramref name="scale"/> of its own pace.</summary>
    private static void Restore(Rigidbody rb, Held h, float scale)
    {
        if (h.frozen)
        {
            rb.isKinematic = false;
            rb.collisionDetectionMode = h.detection;
            rb.linearVelocity = h.velocity * scale;
            rb.angularVelocity = h.angularVelocity * scale;
            h.frozen = false;
        }
        else
        {
            rb.linearVelocity *= scale / h.scale;
            rb.angularVelocity *= scale / h.scale;
        }
        h.scale = scale;
    }

    /// <summary>
    /// The motion a body has at its own pace, for a save: what it would move at with no Time Warp or Freeze Time, so a
    /// game saved during one loads with its missiles and falling things moving as they should.
    /// </summary>
    public static void OwnMotion(Rigidbody rb, out Vector3 velocity, out Vector3 angularVelocity)
    {
        if (held.TryGetValue(rb, out Held h))
        {
            velocity = h.frozen ? h.velocity : rb.linearVelocity / h.scale;
            angularVelocity = h.frozen ? h.angularVelocity : rb.angularVelocity / h.scale;
            return;
        }
        velocity = rb.linearVelocity;
        angularVelocity = rb.angularVelocity;
    }
}
