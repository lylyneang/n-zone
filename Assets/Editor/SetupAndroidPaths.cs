using UnityEditor;
using UnityEngine;

/// <summary>
/// Sets the Android SDK / NDK / JDK paths for the N Zone build machine.
/// Run once, headless:
///   Unity -batchmode -nographics -quit -projectPath ~/workspace/n-zone-unity
///         -executeMethod SetupAndroidPaths.Apply -logFile setup-android.log
/// Unity 2022.3.62f1 needs: SDK with API 34 + build-tools 34.0.0,
/// NDK r23b (23.2.8568313), JDK 11.
/// </summary>
public static class SetupAndroidPaths
{
    public static void Apply()
    {
        EditorPrefs.SetString("AndroidSdkRoot", "/home/hatch/Android/Sdk");
        EditorPrefs.SetString("AndroidNdkRoot", "/home/hatch/Android/Sdk/ndk/23.1.7779620");
        EditorPrefs.SetString("JdkPath", "/home/hatch/Android/jdk-11");
        EditorPrefs.SetBool("AndroidSdkRootIsEmbedded", false);
        EditorPrefs.SetBool("AndroidNdkRootIsEmbedded", false);
        EditorPrefs.SetBool("JdkPathIsEmbedded", false);
        Debug.Log("N Zone Android paths set: SDK=/home/hatch/Android/Sdk NDK=23.1.7779620 JDK=11");
    }
}
