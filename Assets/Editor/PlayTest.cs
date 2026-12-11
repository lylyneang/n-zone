// N Zone — PlayTest.cs (editor only)
// Automated in-Editor play test. Run headless:
//   Unity -batchmode -nographics -projectPath <project>
//         -executeMethod PlayTest.Run -logFile /tmp/playtest.log
// (NO -quit: the test quits the editor itself with exit code 0 on PASS,
// 1 on FAIL, so the batch process ends when the test finishes.)
// Opens the Phnom scene, enters play mode, adds PlayTestRunner, polls
// until it reports, then exits. Times out after 150 s.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayTest
{
    static double startTime;
    static bool polling;

    [MenuItem("N Zone/Run Play Test")]
    public static void Run()
    {
        PlayTestRunner.Done = false;
        PlayTestRunner.Passed = false;
        PlayTestRunner.Report = "";
        EditorSceneManager.OpenScene("Assets/Scenes/Phnom.unity");
        EditorApplication.EnterPlaymode();
        startTime = EditorApplication.timeSinceStartup;
        if (!polling)
        {
            EditorApplication.update += Poll;
            polling = true;
        }
    }

    static void Poll()
    {
        double elapsed = EditorApplication.timeSinceStartup - startTime;
        if (!EditorApplication.isPlaying)
        {
            if (elapsed > 30)
                Finish(false, "PLAYTEST FAIL | play mode did not start within 30 s");
            return;
        }
        if (Object.FindObjectOfType<PlayTestRunner>() == null)
            new GameObject("PlayTestRunner").AddComponent<PlayTestRunner>();
        if (PlayTestRunner.Done)
        {
            Finish(PlayTestRunner.Passed, PlayTestRunner.Report);
            return;
        }
        if (elapsed > 150)
            Finish(false, "PLAYTEST FAIL | timed out after 150 s (runner never finished)");
    }

    static void Finish(bool passed, string report)
    {
        EditorApplication.update -= Poll;
        polling = false;
        Debug.Log(report);
        EditorApplication.Exit(passed ? 0 : 1);
    }
}
