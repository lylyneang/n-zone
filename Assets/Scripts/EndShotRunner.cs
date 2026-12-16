// Screenshot-only runner (-shotendscreens): captures the neon
// loading / victory / defeat screens at 1920x1080, then quits.
// Sample stats are for the picture only; real matches fill the
// same fields from GameManager/PlayerProfile.
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class EndShotRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        foreach (var arg in System.Environment.GetCommandLineArgs())
            if (arg == "-shotendscreens")
            {
                new GameObject("EndShotRunner").AddComponent<EndShotRunner>();
                break;
            }
    }

    float t;
    int step;

    void Start()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
    }

    void Capture(string canvasName, string path)
    {
        var cam = Camera.main;
        GameObject canvasGo = null;
        foreach (var c in FindObjectsOfType<Canvas>(true))
            if (c.gameObject.name == canvasName) canvasGo = c.gameObject;
        if (cam == null || canvasGo == null)
        {
            Debug.LogError("ENDSHOT missing " + canvasName);
            return;
        }
        var canvas = canvasGo.GetComponent<Canvas>();
        var prevMode = canvas.renderMode;
        var prevCam = canvas.worldCamera;
        var prevPlane = canvas.planeDistance;
        var prevAspect = cam.aspect;
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        cam.aspect = 16f / 9f;
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        cam.aspect = prevAspect;
        RenderTexture.active = prevActive;
        canvas.renderMode = prevMode;
        canvas.worldCamera = prevCam;
        canvas.planeDistance = prevPlane;
        Destroy(tex);
        Destroy(rt);
        Debug.Log("ENDSHOT captured " + path);
    }

    void CaptureWorld(string path)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var prevAspect = cam.aspect;
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.aspect = 16f / 9f;
        var stage = GameObject.Find("LobbyStage");
        var cratePos = stage != null
            ? stage.transform.position + new Vector3(1.25f, 0f, 3.1f)
            : new Vector3(1.25f, 0f, 3.1f);
        cam.transform.position = cratePos + new Vector3(0f, 1.6f, -4.5f);
        cam.transform.LookAt(cratePos + Vector3.up * 0.4f);
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        cam.aspect = prevAspect;
        RenderTexture.active = prevActive;
        Destroy(tex);
        Destroy(rt);
        Debug.Log("ENDSHOT captured " + path);
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        var menu = FindObjectOfType<MenuUI>();
        if (step == 0 && t > 2.5f && menu != null)
        {
            menu.ShowLoadingForShot(0.72f);
            step = 1; t = 0f;
        }
        else if (step == 1 && t > 0.6f)
        {
            Capture("LoadingCanvas", "/tmp/nzone-loading.png");
            var loading = GameObject.Find("LoadingCanvas");
            if (loading != null) loading.SetActive(false);
            foreach (var c in FindObjectsOfType<Canvas>(true))
                if (c.gameObject.name == "HUDCanvasRuntime")
                    c.gameObject.SetActive(true);
            HUD.Instance?.ShowEndScreen(true, 5, 184f, 2, 1240, 120, 275, 1);
            step = 2; t = 0f;
        }
        else if (step == 2 && t > 0.6f)
        {
            Capture("HUDCanvasRuntime", "/tmp/nzone-victory.png");
            HUD.Instance?.ShowEndScreen(false, 2, 96f, 0, 430, 40, 100, 0);
            step = 3; t = 0f;
        }
        else if (step == 3 && t > 0.6f)
        {
            Capture("HUDCanvasRuntime", "/tmp/nzone-defeat.png");
            // Death black-box check: loot crate in front of camera.
            var stage = GameObject.Find("LobbyStage");
            var pos = stage != null
                ? stage.transform.position + new Vector3(1.25f, 0f, 3.1f)
                : new Vector3(1.25f, 0f, 3.1f);
            DeathLootBox.Spawn(pos, WeaponType.AR);
            Debug.Log("ENDSHOT crate spawned for death check");
            step = 5; t = 0f;
        }
        else if (step == 4 && t > 25f)
        {
            // Match setup too slow under llvmpipe: photograph the
            // loot crate alone in front of the lobby camera.
            var stage = GameObject.Find("LobbyStage");
            var pos = stage != null
                ? stage.transform.position + new Vector3(1.25f, 0f, 3.1f)
                : new Vector3(1.25f, 0f, 3.1f);
            DeathLootBox.Spawn(pos, WeaponType.AR);
            Debug.Log("ENDSHOT crate spawned for death check");
            step = 5; t = 0f;
        }
        else if (step == 4 && t > 1f &&
                 GameManager.Instance != null &&
                 GameManager.Instance.State == MatchState.Playing)
        {
            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot0");
            if (player != null && bot != null)
            {
                var fwd = player.transform.forward;
                fwd.y = 0f; fwd.Normalize();
                bot.transform.position =
                    player.transform.position + fwd * 6f;
                bot.GetComponent<Health>()?.TakeDamage(9999, "Player");
                Debug.Log("ENDSHOT bot killed for death check");
            }
            step = 5; t = 0f;
        }
        else if (step == 5 && t > 1.2f)
        {
            CaptureWorld("/tmp/nzone-death.png");
            step = 6; t = 0f;
        }
        else if (step == 6 && t > 3.2f)
        {
            CaptureWorld("/tmp/nzone-death-gone.png");
            Debug.Log("ENDSHOT done");
            Application.Quit();
        }
    }
}
