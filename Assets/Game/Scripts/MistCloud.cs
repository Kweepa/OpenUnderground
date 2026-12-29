using UnityEngine;

/// <summary>
/// Lights a cloud of the level 3 mist by hand, a colour for each of its particles, in place of a lit shader.
/// </summary>
/// <remarks>
/// A cloud is some fifty see-through squares three to four metres wide, one over the other. On the lit particle shader
/// every one of their pixels was shaded in full: from inside a cloud the frames fell from 62 to 35 a second on an
/// Intel HD 530, and to 55 on the unlit one (29 December 2026). Unlit, the mist would shine in the dark, so each
/// particle takes the colour Unity's light would have given its middle. The player's light is the only one near a
/// cloud in the game's levels.
/// </remarks>
[RequireComponent(typeof(ParticleSystem))]
public class MistCloud : MonoBehaviour
{
    private static ParticleSystem.Particle[] particles = new ParticleSystem.Particle[128];

    private ParticleSystem mist;
    private ParticleSystemRenderer mistRenderer;

    private void Awake()
    {
        mist = GetComponent<ParticleSystem>();
        mistRenderer = GetComponent<ParticleSystemRenderer>();
    }

    private void LateUpdate()
    {
        if (!mistRenderer.isVisible)
        {
            return;
        }

        if (particles.Length < mist.particleCount)
        {
            particles = new ParticleSystem.Particle[2 * mist.particleCount];
        }

        int count = mist.GetParticles(particles);
        Light lamp = FlickerLight.LightInUse;
        bool lit = lamp != null && lamp.isActiveAndEnabled;
        Vector3 lampPosition = lit ? lamp.transform.position : Vector3.zero;
        Vector3 towardsEye = Camera.main != null ? -Camera.main.transform.forward : Vector3.zero;
        bool local = mist.main.simulationSpace == ParticleSystemSimulationSpace.Local;
        for (int i = 0; i < count; ++i)
        {
            Color colour = Color.black;
            if (lit)
            {
                Vector3 position = local ? transform.TransformPoint(particles[i].position) : particles[i].position;
                colour = lamp.color * (lamp.intensity * Falloff(lamp, lampPosition - position, towardsEye));
            }
            colour.a = particles[i].startColor.a / 255.0f;
            particles[i].startColor = colour;
        }
        mist.SetParticles(particles, count);
    }

    /// <summary>
    /// How much of a light reaches a surface that faces the eye: Unity's fall-off of a point light, which ends at its
    /// range, and the angle it comes from.
    /// </summary>
    private static float Falloff(Light lamp, Vector3 toLamp, Vector3 facing)
    {
        float distance = toLamp.magnitude;
        float share = distance / lamp.range;
        if (share >= 1.0f || distance < 1e-3f)
        {
            return share >= 1.0f ? 0.0f : 1.0f;
        }

        float angle = Mathf.Max(0.0f, Vector3.Dot(toLamp / distance, facing));
        return angle * Mathf.Clamp01(5.0f * (1.0f - share)) / (1.0f + 25.0f * share * share);
    }
}
