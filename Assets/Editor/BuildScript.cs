using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Headless Android build for N Zone (com.lyly.nzone).
/// Run from the command line:
///   Unity -batchmode -nographics -quit -projectPath <project> -executeMethod BuildScript.BuildAndroid -logFile <log>
/// Produces a debug APK at /home/hatch/workspace/n-zone-builds/NZone.apk
/// </summary>
public static class BuildScript
{
    public static void BuildAndroid()
    {
        SetupAndroidPaths.Apply();
        // Black-screen fix: force OpenGLES3 only. With no graphics API set,
        // Unity 2022.3 defaults to Vulkan first on Android and budget phones
        // with weak Vulkan drivers hang after the splash screen.
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        string[] scenes = { "Assets/Scenes/Phnom.unity" };
        string output = "/home/hatch/workspace/n-zone-builds/NZone.apk";

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lyly.nzone");
        PlayerSettings.productName = "N Zone";
        PlayerSettings.companyName = "Lyly";
        PlayerSettings.bundleVersion = "1.0.2";
        PlayerSettings.Android.bundleVersionCode = 3;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false; // APK (not AAB) for direct install

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("N Zone Android build FAILED: " + report.summary.result);
            EditorApplication.Exit(1);
        }
        Debug.Log("N Zone Android build SUCCEEDED: " + output);
    }

    /// <summary>
    /// CI build for GitHub Actions (game-ci/unity-builder).
    /// Same game as BuildAndroid, but output goes to the relative
    /// build/Android folder the workflow uploads as an artifact.
    /// IMPORTANT: does NOT call SetupAndroidPaths.Apply() — that sets
    /// SDK/NDK/JDK paths for this local machine (/home/hatch/...),
    /// which do not exist on a GitHub runner. GameCI provides its own
    /// Android SDK/NDK on the runner.
    /// Run from the workflow via buildMethod: BuildScript.BuildAndroidCI
    /// </summary>
    public static void BuildAndroidCI()
    {
        // Black-screen fix: force OpenGLES3 only (see BuildAndroid).
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        string[] scenes = { "Assets/Scenes/Phnom.unity" };
        string output = "build/Android/NZone.apk";

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lyly.nzone");
        PlayerSettings.productName = "N Zone";
        PlayerSettings.companyName = "Lyly";
        PlayerSettings.bundleVersion = "1.0.2";
        PlayerSettings.Android.bundleVersionCode = 3;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false; // APK (not AAB) for direct install

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("N Zone Android build FAILED: " + report.summary.result);
            EditorApplication.Exit(1);
        }
        Debug.Log("N Zone Android build SUCCEEDED: " + output);
    }
}
