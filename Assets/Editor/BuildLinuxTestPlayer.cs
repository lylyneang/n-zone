// N Zone — BuildLinuxTestPlayer.cs (editor only)
// Builds a Linux standalone test player with PlayTestRunner added to the
// Phnom scene (in memory only — the scene file is NOT saved), so the game
// can be play-tested outside the editor. The editor's own play mode
// crashes natively in this VM (SIGSEGV shortly after entering play
// mode), so the standalone player is the test vehicle instead.
// Run headless:
//   Unity -batchmode -nographics -quit -projectPath <project>
//         -executeMethod BuildLinuxTestPlayer.Build -logFile /tmp/linux-build.log
// Then run the player:
//   /home/hatch/workspace/nzone-test/NZoneTest -batchmode -nographics -logFile /tmp/player-test.log
// and grep the log for "PLAYTEST PASS" / "PLAYTEST FAIL".
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildLinuxTestPlayer
{
    public static void Build()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Phnom.unity");
        // The test runner self-adds at runtime when the player is
        // launched with -playtest (see PlayTestRunner.AutoAdd); the
        // scene file itself is built unchanged.
        string outPath = System.Environment.GetEnvironmentVariable(
            "NZONE_TEST_PLAYER");
        if (string.IsNullOrEmpty(outPath))
            outPath = System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(),
                "build-test", "NZoneTest");
        System.IO.Directory.CreateDirectory(
            System.IO.Path.GetDirectoryName(outPath));
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Phnom.unity" },
            locationPathName = outPath,
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Linux test player build FAILED: " + report.summary.result);
            EditorApplication.Exit(1);
        }
        Debug.Log("Linux test player build SUCCEEDED");
        EditorApplication.Exit(0);
    }
}
