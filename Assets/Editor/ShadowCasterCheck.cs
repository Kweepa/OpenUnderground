using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Stops a build that would draw no shadow.
/// </summary>
/// <remarks>
/// Shader Graph's stripper for the built-in pipeline (UnityEditor.Rendering.BuiltIn.ShaderPreprocessor,
/// StripUnusedFeatures(), in com.unity.shadergraph) reads QualitySettings.shadows when a build starts. If the
/// quality level current in the Editor has shadows disabled, it takes out of the build every ShadowCaster variant
/// that is not a Shader Graph's for a point or spot light: the Standard shader's, which draws the walls, the floors
/// and most models. The lights then cast shadows of nothing, and nothing says so: the Editor strips no variant, so
/// it is seen only in a build. That is how the game's builds were from the first shadows, in December 2026, until the
/// level Fantastic was given shadows in ProjectSettings/QualitySettings.asset; this is for the day another level is
/// the current one.
/// </remarks>
public class ShadowCasterCheck : IPreprocessBuildWithReport
{
    // before Shader Graph's own, which reads the setting at 0
    public int callbackOrder => -100;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (QualitySettings.shadows == ShadowQuality.Disable)
        {
            throw new BuildFailedException("The quality level \"" + QualitySettings.names[QualitySettings.GetQualityLevel()]
                + "\" has shadows disabled: the build would hold no shadow caster and draw no shadow. In Project Settings, "
                + "Quality, make Fantastic the current level, or set this level's Shadows to Hard and Soft Shadows.");
        }
    }
}
