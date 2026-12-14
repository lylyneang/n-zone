// N Zone — BeautyShotRunner.cs
// Offline people-beauty photo studio ONLY. Never runs in a
// shipped build: self-adds only when the standalone test player
// is launched with "-beautyshots <outdir>" (same pattern as
// PlayTestRunner / IconRenderRunner). Renders every selectable
// hero (+ Maly/Piseth bots) face close-up and full body, plus a
// five-hero lineup, on a plain sky backdrop with true in-game
// materials (no brightening) so before/after beauty rounds can
// be compared honestly.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class BeautyShotRunner : MonoBehaviour
{
    static string outDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-beautyshots")
            {
                outDir = args[i + 1];
                new GameObject("BeautyShotRunner")
                    .AddComponent<BeautyShotRunner>();
                break;
            }
        }
    }

    static readonly Vector3 Studio = new Vector3(0f, 400f, 0f);
    Camera cam;
    CharacterSelect roster;

    IEnumerator Start()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Directory.CreateDirectory(outDir);
        foreach (var c in FindObjectsOfType<Canvas>())
            c.enabled = false;
        foreach (var c in FindObjectsOfType<Camera>())
            c.enabled = false;
        var camGO = new GameObject("BeautyCamera");
        cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 80f;
        cam.enabled = false; // manual Render() only

        roster = FindObjectOfType<CharacterSelect>();
        if (roster == null)
            roster = new GameObject("Roster")
                .AddComponent<CharacterSelect>();
        roster.EnsureInitialized();

        var all = new List<CharacterData>(roster.characters);
        all.AddRange(roster.botCharacters);
        foreach (var data in all)
        {
            string n = data.characterName.ToLowerInvariant();
            yield return Shoot(n + "-face", BuildHero(data),
                new Vector3(0.18f, 0.04f, 1f),
                new Vector3(0f, data.height - 0.16f, 0f), 0.155f,
                640, 640);
            yield return Shoot(n + "-full", BuildHero(data),
                new Vector3(0.22f, 0.06f, 1f),
                new Vector3(0f, data.height * 0.52f, 0f),
                data.height * 0.56f, 640, 800);
        }

        // Five selectable heroes in a row.
        var line = new GameObject("Lineup");
        for (int i = 0; i < roster.characters.Count; i++)
        {
            var h = HeroFactory.Build(roster.characters[i],
                "LineHero", true);
            h.transform.SetParent(line.transform, false);
            h.transform.localPosition =
                new Vector3((i - 2) * 0.62f, 0f, 0f);
            h.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
        }
        yield return Shoot("lineup-5", line,
            new Vector3(0f, 0.05f, 1f),
            new Vector3(0f, 0.92f, 0f), 1.55f, 1280, 720);

        Debug.Log("BEAUTYSHOTS DONE " + outDir);
        Application.Quit(0);
    }

    GameObject BuildHero(CharacterData data)
    {
        var hero = HeroFactory.Build(data, "BeautyHero", true);
        var root = new GameObject("BeautyRoot");
        hero.transform.SetParent(root.transform, false);
        hero.transform.localRotation = Quaternion.Euler(0f, 6f, 0f);
        return root;
    }

    IEnumerator Shoot(string name, GameObject subject, Vector3 dir,
                      Vector3 frameCentre, float frameRadius,
                      int w, int h)
    {
        subject.transform.position = Studio;
        foreach (var t in subject.GetComponentsInChildren<Transform>(true))
            if (t.name == "BlobShadow") t.gameObject.SetActive(false);
        for (int i = 0; i < 30; i++) yield return null;
        Vector3 centre = Studio + frameCentre;
        float dist = frameRadius / Mathf.Tan(cam.fieldOfView * 0.5f
            * Mathf.Deg2Rad);
        cam.aspect = (float)w / h;
        cam.transform.position = centre + dir.normalized * dist;
        cam.transform.LookAt(centre);
        var rt = new RenderTexture(w, h, 24,
            RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"),
            tex.EncodeToPNG());
        RenderTexture.active = prev;
        cam.targetTexture = null;
        Destroy(tex);
        Destroy(rt);
        Destroy(subject);
        Debug.Log("BEAUTYSHOTS " + name);
        yield return null;
    }
}
