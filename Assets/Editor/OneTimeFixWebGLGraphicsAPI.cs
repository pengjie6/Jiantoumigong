using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One-time fix: WebGL builds must use WebGL 2.0 (OpenGLES3) when the project is in
/// Linear color space. URP also requires WebGL 2.0, so WebGL 1.0 is not an option.
/// Runs once after the next script compile, then does nothing while the setting is right.
/// Safe to delete this file once the build succeeds.
/// </summary>
[InitializeOnLoad]
internal static class OneTimeFixWebGLGraphicsAPI
{
    private static readonly GraphicsDeviceType[] WebGL2Only = { GraphicsDeviceType.OpenGLES3 };

    static OneTimeFixWebGLGraphicsAPI()
    {
        EditorApplication.delayCall += Apply;
    }

    private static void Apply()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Linear)
            return;

        ForceWebGL2(BuildTarget.WebGL, "WebGL");

        // TTSDK's DouYin mini-game target is a separate BuildTarget on the customized
        // editor build. Resolve it by name so this file also compiles on stock editors.
        var miniGame = FindBuildTarget("MiniGame");
        if (miniGame.HasValue)
            ForceWebGL2(miniGame.Value, "MiniGame");
    }

    private static void ForceWebGL2(BuildTarget target, string label)
    {
        try
        {
            var current = PlayerSettings.GetGraphicsAPIs(target);
            if (!PlayerSettings.GetUseDefaultGraphicsAPIs(target) &&
                current.Length == 1 && current[0] == GraphicsDeviceType.OpenGLES3)
                return;

            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, WebGL2Only);
            Debug.Log("[OneTimeFixWebGLGraphicsAPI] " + label +
                      " graphics API set to OpenGLES3 (WebGL 2.0); color space stays Linear.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[OneTimeFixWebGLGraphicsAPI] " + label + ": " + e.Message);
        }
    }

    private static BuildTarget? FindBuildTarget(string name)
    {
        if (!Enum.IsDefined(typeof(BuildTarget), name))
            return null;
        return (BuildTarget)Enum.Parse(typeof(BuildTarget), name);
    }
}
