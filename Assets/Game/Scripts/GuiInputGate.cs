using UnityEngine;

/// <summary>
/// Hands <see cref="GuiInput"/> the modal rects the last frame's OnGUI registered, once per frame before gameplay/UI
/// <see cref="Update"/> runs.
/// </summary>
[DefaultExecutionOrder(-500)]
public sealed class GuiInputGate : MonoBehaviour
{
    private static bool s_bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (s_bootstrapped)
        {
            return;
        }

        s_bootstrapped = true;
        var go = new GameObject(nameof(GuiInputGate));
        DontDestroyOnLoad(go);
        go.AddComponent<GuiInputGate>();
    }

    private void Update()
    {
        GuiInput.BeginFrame();
    }
}
