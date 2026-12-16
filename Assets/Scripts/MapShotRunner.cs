// Screenshot-only runner (-shotmap): builds the map, captures the
// 2-story building + new cars at 1920x1080, then quits.
using System.IO;
using UnityEngine;

public class MapShotRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        foreach (var arg in System.Environment.GetCommandLineArgs())
            if (arg == "-shotmap")
            {
                new GameObject("MapShotRunner").AddComponent<MapShotRunner>();
                break;
            }
    }

    float t;
    int step;
    bool built;
    float[] botDistBefore;

    void Start()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
    }

    void Capture(Vector3 camPos, Vector3 look, string path)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("MAPSHOT no camera"); return; }
        foreach (var c in FindObjectsOfType<Canvas>(true))
            c.gameObject.SetActive(false);
        cam.aspect = 16f / 9f;
        cam.farClipPlane = 900f;
        cam.transform.position = camPos;
        cam.transform.LookAt(look);
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Destroy(tex);
        Destroy(rt);
        Debug.Log("MAPSHOT captured " + path);
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        if (!built && t > 1.5f)
        {
            var map = FindObjectOfType<MapBuilder>();
            if (map != null && !map.Built) map.Build();
            built = true;
            step = 1; t = 0f;
        }
        else if (step == 1 && t > 1f)
        {
            // Overview: building front (faces -X) + teal SUV.
            Capture(new Vector3(36f, 13f, -16f),
                    new Vector3(62f, 3f, -40f), "/tmp/nzone-building.png");
            step = 2; t = 0f;
        }
        else if (step == 2 && t > 0.5f)
        {
            // Inside ground floor looking at door + stairs.
            Capture(new Vector3(61.5f, 1.9f, -36.2f),
                    new Vector3(66.5f, 1.6f, -42.5f), "/tmp/nzone-inside.png");
            step = 3; t = 0f;
        }
        else if (step == 3 && t > 0.5f)
        {
            // Upper floor.
            Capture(new Vector3(60.8f, 5.3f, -44.2f),
                    new Vector3(66.5f, 4.6f, -37.5f), "/tmp/nzone-upper.png");
            step = 4; t = 0f;
        }
        else if (step == 5 && GameManager.Instance != null &&
                 GameManager.Instance.State == MatchState.Playing && t > 1f)
        {
            var zone = FindObjectOfType<ZoneManager>();
            if (zone != null)
            {
                zone.ResetForMatch(Vector3.zero);
                zone.ForcePhase(3, 70f);
            }
            var bots = FindObjectsOfType<BotAI>();
            botDistBefore = new float[bots.Length];
            for (int i = 0; i < bots.Length; i++)
            {
                float a = i * 1.15f + 0.4f;
                bots[i].transform.position = new Vector3(
                    Mathf.Cos(a) * 95f, 0f, Mathf.Sin(a) * 95f);
                botDistBefore[i] = 95f;
            }
            Debug.Log($"MAPSHOT zone forced r=70, {bots.Length} bots outside at r=95");
            step = 6; t = 0f;
        }
        else if (step == 6 && t > 6f)
        {
            var bots = FindObjectsOfType<BotAI>();
            for (int i = 0; i < bots.Length; i++)
            {
                float d = Vector2.Distance(
                    new Vector2(bots[i].transform.position.x,
                                bots[i].transform.position.z),
                    Vector2.zero);
                Debug.Log($"MAPSHOT bot{i} dist 95 -> {d:0.0} state={bots[i].CurrentState}");
            }
            Capture(new Vector3(0f, 95f, -125f),
                    new Vector3(0f, 0f, 10f), "/tmp/nzone-zone.png");
            Debug.Log("MAPSHOT done");
            Application.Quit();
        }
        else if (step == 5 && t > 240f)
        {
            Debug.LogError("MAPSHOT match setup timeout");
            Application.Quit();
        }
        else if (step == 4 && t > 0.5f)
        {
            // Market road: green van + existing cars.
            Capture(new Vector3(-46f, 7f, -92f),
                    new Vector3(-30f, 1f, -106f), "/tmp/nzone-cars.png");
            // Zone + Pro Plus bots: real match, force a shrink,
            // bots start outside and must run inside.
            var boot = FindObjectOfType<GameBootstrap>();
            if (boot != null)
                boot.BeginMatch(Difficulty.ProPlus, null,
                    _ => GameManager.Instance?.StartMatch(Difficulty.ProPlus));
            step = 5; t = 0f;
        }
    }
}
