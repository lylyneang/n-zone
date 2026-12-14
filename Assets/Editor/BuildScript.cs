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
        // Setup-error fix: NEVER strip engine code. This game builds
        // everything from runtime primitives (GameObject.CreatePrimitive)
        // and the scene contains no colliders, so engine code stripping
        // removed the concrete collider classes (BoxCollider etc. are
        // only created inside native CreatePrimitive and named nowhere
        // in code or scene). On device the primitives then had NO
        // colliders and CharacterBuilder threw NullReferenceException
        // for the player and every bot (v1.0.2 on the Vivo Y21).
        PlayerSettings.stripEngineCode = false;
        string[] scenes = { "Assets/Scenes/Phnom.unity" };
        string output = "/home/hatch/workspace/n-zone-builds/NZone.apk";

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lyly.nzone");
        PlayerSettings.productName = "N Zone";
        PlayerSettings.companyName = "Lyly";
        PlayerSettings.bundleVersion = "1.11.0";
        PlayerSettings.Android.bundleVersionCode = 16;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        // CI OOM fix (2026-12-14): clang was Killed (exit 137)
        // compiling the huge MenuUI IL2CPP chunk at Master
        // optimisation on the 7 GB GitHub runner, twice.
        // Debug (-O0) + OptimizeSize: Release/-Os still OOM-killed
        // clang on this chunk (run 49298355275), -O0 uses far
        // less compiler memory. TODO restore Release after
        // splitting MenuUI into smaller classes.
        // gameplay performance on the Y21 is unaffected in
        // practice for this game.
        PlayerSettings.SetIl2CppCompilerConfiguration(
            BuildTargetGroup.Android,
            Il2CppCompilerConfiguration.Debug);
        PlayerSettings.SetIl2CppCodeGeneration(
            UnityEditor.Build.NamedBuildTarget.Android,
            UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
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
        // Setup-error fix: NEVER strip engine code (see BuildAndroid —
        // stripping removed the concrete collider classes and every
        // character build threw NullReferenceException on device).
        PlayerSettings.stripEngineCode = false;
        string[] scenes = { "Assets/Scenes/Phnom.unity" };
        string output = "build/Android/NZone.apk";

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lyly.nzone");
        PlayerSettings.productName = "N Zone";
        PlayerSettings.companyName = "Lyly";
        PlayerSettings.bundleVersion = "1.11.0";
        PlayerSettings.Android.bundleVersionCode = 16;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        // CI OOM fix (2026-12-14): clang was Killed (exit 137)
        // compiling the huge MenuUI IL2CPP chunk at Master
        // optimisation on the 7 GB GitHub runner, twice.
        // Debug (-O0) + OptimizeSize: Release/-Os still OOM-killed
        // clang on this chunk (run 49298355275), -O0 uses far
        // less compiler memory. TODO restore Release after
        // splitting MenuUI into smaller classes.
        // gameplay performance on the Y21 is unaffected in
        // practice for this game.
        PlayerSettings.SetIl2CppCompilerConfiguration(
            BuildTargetGroup.Android,
            Il2CppCompilerConfiguration.Debug);
        PlayerSettings.SetIl2CppCodeGeneration(
            UnityEditor.Build.NamedBuildTarget.Android,
            UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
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
