// N Zone — IconRenderRunner.cs
// Offline button-icon renderer ONLY. Never runs in a shipped
// build: it self-adds only when the standalone test player is
// launched with "-rendericons <outdir>" (same pattern as
// PlayTestRunner). It builds a small studio far above the map,
// poses the REAL game subjects (Rocketbox heroes in prone/crouch
// stance, the detailed loot rifle, built 3D props for scope /
// magazine / wall / gear / lobby items), and renders each one
// with transparency to a PNG. Tools/finish_button_icons.py then
// trims, adds drop shadow + gloss, and writes the final sprites
// to Assets/Resources/ButtonIcons/.
//
// Why: Lyly rejected flat drawn pictograms ("ប៊ូតុង មិនដូចពិតសោះ"
// — buttons don't look real at all). Button pictures must be
// real rendered objects/people, Free Fire quality level,
// original N Zone designs.
using System.Collections;
using System.IO;
using UnityEngine;

public class IconRenderRunner : MonoBehaviour
{
    static string outDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-rendericons")
            {
                outDir = args[i + 1];
                new GameObject("IconRenderRunner")
                    .AddComponent<IconRenderRunner>();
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
        // Hide lobby/HUD canvases and every other camera so only
        // the studio subject can reach the render texture.
        foreach (var c in FindObjectsOfType<Canvas>())
            c.enabled = false;
        foreach (var c in FindObjectsOfType<Camera>())
            c.enabled = false;
        var camGO = new GameObject("IconCamera");
        cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.fieldOfView = 28f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        cam.enabled = false; // manual Render() only

        roster = FindObjectOfType<CharacterSelect>();
        if (roster == null)
            roster = new GameObject("Roster")
                .AddComponent<CharacterSelect>();
        roster.EnsureInitialized();

        yield return Shoot("fire", BuildFire(),
            new Vector3(0.25f, 0.35f, 1f), 1.06f);
        yield return Shoot("prone", BuildHeroStance(1, 0f, 1f),
            new Vector3(1f, 0.42f, 0.55f), 1.0f, 0f,
            new Vector3(0f, 0.32f, 0.15f), 1.02f);
        yield return Shoot("crouch", BuildHeroStance(0, 1f, 0f),
            new Vector3(1f, 0.30f, 0.45f), 1.0f, 0f,
            new Vector3(0f, 0.48f, 0f), 0.80f);
        yield return Shoot("snap", BuildSnap(),
            new Vector3(0.30f, 0.22f, 1f), 1.05f);
        yield return Shoot("reload", BuildReload(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("wall", BuildWall(),
            new Vector3(0.45f, 0.35f, 1f), 1.05f);
        yield return Shoot("settings", BuildGear(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("shop", BuildShop(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("mail", BuildMail(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("wardrobe", BuildWardrobe(),
            new Vector3(0.35f, 0.18f, 1f), 1.0f, 0f,
            new Vector3(0f, 1.22f, 0f), 0.58f);
        yield return Shoot("preset", BuildPreset(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("friends", BuildFriends(false),
            new Vector3(0.30f, 0.22f, 1f), 1.0f, 0f,
            new Vector3(0f, 1.15f, 0f), 0.72f);
        yield return Shoot("invite", BuildFriends(true),
            new Vector3(0.30f, 0.22f, 1f), 1.0f, 0f,
            new Vector3(0f, 1.15f, 0f), 0.72f);
        // v1.9.0 shop previews (Lyly: coins, diamonds, clothes,
        // shoes, watch ads for coins/diamonds).
        yield return Shoot("coins", BuildCoins(),
            new Vector3(0.35f, 0.38f, 1f), 1.05f);
        yield return Shoot("gems", BuildGems(),
            new Vector3(0.35f, 0.30f, 1f), 1.05f);
        yield return Shoot("clothes", BuildClothes(),
            new Vector3(0.35f, 0.20f, 1f), 1.02f);
        yield return Shoot("shoes", BuildShoes(),
            new Vector3(1f, 0.32f, 0.45f), 1.05f);
        yield return Shoot("ad", BuildAd(),
            new Vector3(0.30f, 0.25f, 1f), 1.05f);

        Debug.Log("ICONRENDER DONE " + outDir);
        Application.Quit(0);
    }

    // Frame the subject bounds from a direction, wait for the
    // animator/stance to settle, render 640x640 RGBA, save PNG.
    // fit<1 crops tighter (wardrobe torso); lift shifts the
    // frame centre up by that fraction of the bounds height.
    IEnumerator Shoot(string name, GameObject subject, Vector3 dir,
                      float fit, float lift = 0f,
                      Vector3 frameCentre = default,
                      float frameRadius = 0f)
    {
        subject.transform.position = Studio;
        // No blob shadows in icons; brighten cloned materials
        // so subjects pop on the coloured buttons.
        foreach (var t in subject.GetComponentsInChildren<Transform>(true))
            if (t.name == "BlobShadow") t.gameObject.SetActive(false);
        foreach (var r in subject.GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial == null) continue;
            var m = new Material(r.sharedMaterial);
            if (m.HasProperty("_Color"))
            {
                var c = m.GetColor("_Color");
                m.SetColor("_Color", new Color(
                    c.r * 1.45f, c.g * 1.45f, c.b * 1.45f, c.a));
            }
            r.sharedMaterial = m;
        }
        for (int i = 0; i < 24; i++) yield return null;
        var bounds = new Bounds(Studio, Vector3.zero);
        bool first = true;
        foreach (var r in subject.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
        }
        Vector3 centre = bounds.center
            + Vector3.up * bounds.size.y * lift;
        float radius = bounds.extents.magnitude;
        if (frameRadius > 0f)
        {
            // Skinned-hero renderer bounds are bind-pose huge;
            // frame heroes by hand instead.
            centre = Studio + frameCentre;
            radius = frameRadius;
        }
        float dist = radius / Mathf.Tan(cam.fieldOfView * 0.5f
            * Mathf.Deg2Rad) * fit;
        cam.transform.position = centre + dir.normalized * dist;
        cam.transform.LookAt(centre);
        var rt = new RenderTexture(640, 640, 24,
            RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(640, 640, TextureFormat.RGBA32,
            false);
        tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"),
            tex.EncodeToPNG());
        RenderTexture.active = prev;
        cam.targetTexture = null;
        Destroy(tex);
        Destroy(rt);
        Destroy(subject);
        Debug.Log("ICONRENDER " + name + " bounds " + bounds.size);
        yield return null;
    }

    // ---------- part helper ----------
    static GameObject Part(Transform parent, Mesh mesh, string tex,
        Color color, Vector3 pos, Quaternion rot,
        Vector3 scale = default)
    {
        var go = new GameObject("Part");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale == default
            ? Vector3.one : scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial =
            NZoneMaterials.For(tex, color);
        return go;
    }

    static readonly Color Steel = new Color(1.85f, 1.95f, 2.15f);
    static readonly Color DarkSteel = new Color(0.55f, 0.58f, 0.66f);
    static readonly Color Gold = new Color(1.45f, 0.98f, 0.30f);
    static readonly Color Brass = new Color(1.35f, 0.92f, 0.38f);

    // ---------- subjects ----------
    GameObject BuildFire()
    {
        var root = new GameObject("IconFire");
        var loot = new GameObject("Rifle");
        loot.transform.SetParent(root.transform, false);
        var item = loot.AddComponent<LootItem>();
        item.Configure(LootKind.Weapon, WeaponType.AR, 30, 2);
        foreach (var t in loot.GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("TierRing"))
                t.gameObject.SetActive(false);
        Destroy(item);
        // Gun is authored along +Z; turn it side-on, muzzle
        // right, slight diagonal for energy.
        loot.transform.localRotation =
            Quaternion.Euler(0f, -90f, -8f);
        loot.transform.localScale = Vector3.one * 2.2f;
        // Muzzle flash + flying bullet (real shaded shapes).
        var flash = Part(root.transform, MeshGen.Cone(0.16f, 0.42f, 10),
            null, new Color(1.3f, 0.75f, 0.20f),
            new Vector3(-1.28f, 0.22f, 0f),
            Quaternion.Euler(0f, 0f, 90f));
        Part(root.transform, MeshGen.Sphere(0.11f),
            null, new Color(1.4f, 1.05f, 0.45f),
            new Vector3(-1.12f, 0.20f, 0f), Quaternion.identity);
        Part(root.transform, MeshGen.TaperedCyl(0.045f, 0.045f, 0.22f, 10),
            "gunMetal", Brass, new Vector3(-1.62f, 0.27f, 0f),
            Quaternion.Euler(0f, 0f, 90f));
        Part(root.transform, MeshGen.Cone(0.045f, 0.14f, 10),
            "gunMetal", Brass, new Vector3(-1.80f, 0.27f, 0f),
            Quaternion.Euler(0f, 0f, 90f));
        return root;
    }

    GameObject BuildHeroStance(int heroIndex, float crouch,
                               float prone)
    {
        var data = roster.characters[heroIndex];
        var hero = HeroFactory.Build(data, "IconHero", true);
        var root = new GameObject("IconStance");
        hero.transform.SetParent(root.transform, false);
        var driver = hero.GetComponent<HeroAnimatorDriver>();
        if (driver != null) driver.SetStance(crouch, prone);
        if (crouch > 0.1f)
        {
            // Partial prone pitch + squash reads as a deep
            // crouch at button size (in-game crouch alone is a
            // subtle squash that reads as standing).
            root.transform.localScale = new Vector3(1.08f, 0.60f, 1f);
            root.transform.localRotation =
                Quaternion.Euler(20f, -40f, 0f);
        }
        return root;
    }

    GameObject BuildSnap()
    {
        var root = new GameObject("IconSnap");
        var t = root.transform;
        // Zoom/scope icon (Lyly: change the Snap icon): a real
        // rendered scope lens with crosshair inside a gold
        // magnifier ring + handle and a bold zoom-in plus —
        // readable at phone size, distinct from the FIRE rifle.
        var lensC = new Vector3(-0.10f, 0.12f, 0f);
        // Scope tube behind the lens.
        Part(t, MeshGen.TaperedCyl(0.30f, 0.30f, 0.50f, 28),
            "gunMetal", Steel, lensC + new Vector3(0f, 0f, -0.16f),
            Quaternion.Euler(90f, 0f, 0f));
        // Magnifier ring (gold) around the lens.
        Part(t, MeshGen.Torus(0.34f, 0.065f),
            "gunMetal", Gold, lensC + new Vector3(0f, 0f, 0.10f),
            Quaternion.Euler(90f, 0f, 0f));
        // Glass lens + highlight.
        Part(t, MeshGen.Disc(0.32f, 36), "glass",
            new Color(0.45f, 0.85f, 1.30f),
            lensC + new Vector3(0f, 0f, 0.09f), Quaternion.identity);
        Part(t, MeshGen.Disc(0.19f, 36), "glass",
            new Color(0.85f, 1.15f, 1.45f),
            lensC + new Vector3(-0.07f, 0.08f, 0.105f),
            Quaternion.identity);
        // Crosshair with centre dot + mil ticks.
        var cross = new Color(0.06f, 0.07f, 0.09f);
        Part(t, MeshGen.Box(0.60f, 0.035f, 0.01f), null, cross,
            lensC + new Vector3(0f, 0f, 0.12f), Quaternion.identity);
        Part(t, MeshGen.Box(0.035f, 0.60f, 0.01f), null, cross,
            lensC + new Vector3(0f, 0f, 0.12f), Quaternion.identity);
        foreach (float d in new[] { -0.20f, 0.20f })
        {
            Part(t, MeshGen.Box(0.025f, 0.09f, 0.01f), null, cross,
                lensC + new Vector3(d, 0f, 0.12f),
                Quaternion.identity);
            Part(t, MeshGen.Box(0.09f, 0.025f, 0.01f), null, cross,
                lensC + new Vector3(0f, d, 0.12f),
                Quaternion.identity);
        }
        Part(t, MeshGen.Sphere(0.045f), null,
            new Color(1.1f, 0.16f, 0.10f),
            lensC + new Vector3(0f, 0f, 0.13f), Quaternion.identity);
        // Magnifier handle to the bottom-right.
        Part(t, MeshGen.TaperedCyl(0.075f, 0.09f, 0.52f, 16),
            "gunPolymer", DarkSteel,
            new Vector3(0.30f, -0.30f, 0.06f),
            Quaternion.Euler(0f, 0f, -45f));
        Part(t, MeshGen.Sphere(0.10f), "gunMetal", Gold,
            new Vector3(0.47f, -0.47f, 0.06f), Quaternion.identity);
        // Zoom-in plus, top-right, bold gold.
        var plusC = new Vector3(0.38f, 0.42f, 0.14f);
        Part(t, MeshGen.Box(0.26f, 0.085f, 0.05f), "gunMetal", Gold,
            plusC, Quaternion.identity);
        Part(t, MeshGen.Box(0.085f, 0.26f, 0.05f), "gunMetal", Gold,
            plusC, Quaternion.identity);
        return root;
    }

    GameObject BuildReload()
    {
        var root = new GameObject("IconReload");
        var t = root.transform;
        // Curved magazine, tilted, with brass cartridges and a
        // gold circular arrow behind it.
        Part(t, MeshGen.Torus(0.46f, 0.055f), "gunMetal", Gold,
            new Vector3(0.05f, 0.02f, -0.16f),
            Quaternion.Euler(90f, 0f, 35f));
        Part(t, MeshGen.Cone(0.13f, 0.26f, 4), "gunMetal", Gold,
            new Vector3(0.48f, 0.30f, -0.16f),
            Quaternion.Euler(0f, 0f, -125f));
        var mag = Part(t, MeshGen.CurvedMag(0.44f, 0.20f, 0.95f, 0.35f),
            "gunPolymer", new Color(1.35f, 1.20f, 0.95f),
            new Vector3(-0.08f, -0.05f, 0f),
            Quaternion.Euler(0f, -70f, 14f));
        for (int i = 0; i < 3; i++)
        {
            float x = -0.28f + i * 0.17f;
            Part(t, MeshGen.TaperedCyl(0.05f, 0.05f, 0.24f, 10),
                "gunMetal", Brass, new Vector3(x, 0.52f, 0.02f),
                Quaternion.Euler(0f, 0f, 10f));
            Part(t, MeshGen.Cone(0.05f, 0.13f, 10),
                "gunMetal", new Color(0.75f, 0.45f, 0.22f),
                new Vector3(x + 0.035f, 0.70f, 0.02f),
                Quaternion.Euler(0f, 0f, 10f));
        }
        return root;
    }

    GameObject BuildWall()
    {
        var root = new GameObject("IconWall");
        var t = root.transform;
        // Staggered brick courses with mortar backing + cap.
        Part(t, MeshGen.Box(1.24f, 1.02f, 0.10f), "fabric",
            new Color(0.82f, 0.78f, 0.70f),
            new Vector3(0f, 0f, -0.10f), Quaternion.identity);
        var brickCols = new[]
        {
            new Color(0.72f, 0.34f, 0.24f),
            new Color(0.78f, 0.40f, 0.27f),
            new Color(0.66f, 0.30f, 0.22f),
        };
        for (int row = 0; row < 4; row++)
        {
            float y = -0.38f + row * 0.255f;
            float off = row % 2 == 0 ? 0f : 0.31f;
            for (int col = -1; col <= 1; col++)
            {
                float x = col * 0.62f + off;
                if (Mathf.Abs(x) > 0.45f) continue;
                Part(t, MeshGen.Box(0.58f, 0.22f, 0.20f),
                    "fabric", brickCols[(row + col + 3) % 3],
                    new Vector3(x, y, 0f), Quaternion.identity);
            }
        }
        Part(t, MeshGen.Box(1.34f, 0.14f, 0.30f), "fabric",
            new Color(0.55f, 0.42f, 0.30f),
            new Vector3(0f, 0.58f, 0f), Quaternion.identity);
        return root;
    }

    GameObject BuildGear()
    {
        var root = new GameObject("IconGear");
        var t = root.transform;
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            Part(t, MeshGen.SoftBox(0.24f, 0.36f, 0.22f, 0.25f),
                "gunMetal", Steel,
                new Vector3(Mathf.Cos(a) * 0.46f,
                            Mathf.Sin(a) * 0.46f, 0f),
                Quaternion.Euler(0f, 0f, i * 45f - 90f));
        }
        Part(t, MeshGen.Torus(0.36f, 0.13f), "gunMetal", Steel,
            Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.TaperedCyl(0.17f, 0.17f, 0.24f, 20),
            "gunMetal", Gold, Vector3.zero,
            Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.TaperedCyl(0.075f, 0.075f, 0.28f, 14),
            null, new Color(0.10f, 0.12f, 0.15f), Vector3.zero,
            Quaternion.Euler(90f, 0f, 0f));
        return root;
    }

    GameObject BuildShop()
    {
        var root = new GameObject("IconShop");
        var t = root.transform;
        // Shopping bag with handles, gold coin emblem, coins
        // spilling at the base.
        Part(t, MeshGen.Box(0.92f, 0.95f, 0.42f), "fabric",
            new Color(0.85f, 0.30f, 0.22f),
            new Vector3(0f, -0.10f, 0f), Quaternion.identity);
        Part(t, MeshGen.Box(0.94f, 0.20f, 0.44f), "fabric",
            new Color(0.95f, 0.62f, 0.16f),
            new Vector3(0f, 0.30f, 0f), Quaternion.identity);
        foreach (float sx in new[] { -0.24f, 0.24f })
            Part(t, MeshGen.Torus(0.17f, 0.035f), "gunMetal",
                DarkSteel, new Vector3(sx, 0.48f, 0f),
                Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.TaperedCyl(0.24f, 0.24f, 0.07f, 26),
            "gunMetal", Gold, new Vector3(0f, -0.12f, 0.24f),
            Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.TaperedCyl(0.17f, 0.17f, 0.08f, 26),
            "gunMetal", new Color(1.55f, 1.10f, 0.42f),
            new Vector3(0f, -0.12f, 0.25f),
            Quaternion.Euler(90f, 0f, 0f));
        foreach (var p in new[]
                 { new Vector3(-0.52f, -0.58f, 0.10f),
                   new Vector3(0.50f, -0.60f, 0.06f),
                   new Vector3(0.34f, -0.52f, 0.18f) })
            Part(t, MeshGen.TaperedCyl(0.13f, 0.13f, 0.05f, 20),
                "gunMetal", Gold, p,
                Quaternion.Euler(75f, 0f, 15f));
        return root;
    }

    GameObject BuildMail()
    {
        var root = new GameObject("IconMail");
        var t = root.transform;
        Part(t, MeshGen.Box(1.15f, 0.80f, 0.14f), "fabric",
            new Color(0.96f, 0.92f, 0.82f), Vector3.zero,
            Quaternion.identity);
        // Flap: prism folded down the front.
        Part(t, MeshGen.Prism(1.10f, 0.46f, 0.05f), "fabric",
            new Color(0.90f, 0.82f, 0.66f),
            new Vector3(0f, 0.17f, 0.09f),
            Quaternion.Euler(0f, 0f, 180f));
        Part(t, MeshGen.TaperedCyl(0.13f, 0.13f, 0.06f, 20),
            "fabric", new Color(0.80f, 0.16f, 0.14f),
            new Vector3(0f, -0.05f, 0.12f),
            Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.Sphere(0.055f), null, Gold,
            new Vector3(0f, -0.05f, 0.16f), Quaternion.identity);
        Part(t, MeshGen.Box(0.20f, 0.24f, 0.02f), "krama",
            Color.white, new Vector3(0.42f, 0.24f, 0.08f),
            Quaternion.identity);
        return root;
    }

    GameObject BuildWardrobe()
    {
        // Real hero torso (jacket + krama) cropped by framing.
        var data = roster.characters[0];
        var hero = HeroFactory.Build(data, "IconWardrobe", true);
        var root = new GameObject("IconWardrobeRoot");
        hero.transform.SetParent(root.transform, false);
        hero.transform.localRotation = Quaternion.Euler(0f, -18f, 0f);
        return root;
    }

    GameObject BuildPreset()
    {
        var root = new GameObject("IconPreset");
        var t = root.transform;
        Part(t, MeshGen.Box(1.15f, 0.92f, 0.16f), "fabric",
            new Color(0.42f, 0.54f, 0.78f), Vector3.zero,
            Quaternion.identity);
        float[] knobX = { -0.28f, 0.30f, -0.05f };
        for (int i = 0; i < 3; i++)
        {
            float y = 0.28f - i * 0.28f;
            Part(t, MeshGen.TaperedCyl(0.035f, 0.035f, 0.88f, 10),
                "gunMetal", Steel, new Vector3(0f, y, 0.12f),
                Quaternion.Euler(0f, 0f, 90f));
            Part(t, MeshGen.TaperedCyl(0.11f, 0.11f, 0.10f, 18),
                "gunMetal", Gold, new Vector3(knobX[i], y, 0.14f),
                Quaternion.Euler(90f, 0f, 0f));
        }
        return root;
    }

    GameObject BuildFriends(bool invite)
    {
        var root = new GameObject("IconFriends");
        var a = HeroFactory.Build(roster.characters[1],
            "IconFriendA", true);
        a.transform.SetParent(root.transform, false);
        a.transform.localPosition = new Vector3(-0.42f, 0f, 0.10f);
        a.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
        var b = HeroFactory.Build(roster.characters[0],
            "IconFriendB", true);
        b.transform.SetParent(root.transform, false);
        b.transform.localPosition = new Vector3(0.42f, 0f, -0.05f);
        b.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
        if (invite)
        {
            var plus = new GameObject("Plus");
            plus.transform.SetParent(root.transform, false);
            plus.transform.localPosition =
                new Vector3(0f, 1.68f, 0.30f);
            Part(plus.transform, MeshGen.SoftBox(0.10f, 0.32f, 0.10f),
                "gunMetal", Gold, Vector3.zero, Quaternion.identity);
            Part(plus.transform, MeshGen.SoftBox(0.32f, 0.10f, 0.10f),
                "gunMetal", Gold, Vector3.zero, Quaternion.identity);
            Part(root.transform, MeshGen.Sphere(0.17f), "glass",
                new Color(0.25f, 0.95f, 0.50f),
                new Vector3(0f, 1.68f, 0.20f),
                Quaternion.identity, new Vector3(1f, 1f, 0.35f));
        }
        return root;
    }

    GameObject BuildCoins()
    {
        var root = new GameObject("IconCoins");
        var t = root.transform;
        // Stacked + spilled gold coins with raised rims/centres.
        void Coin(Vector3 pos, Quaternion rot, float r = 0.30f)
        {
            Part(t, MeshGen.TaperedCyl(r, r, 0.07f, 30),
                "gunMetal", Gold, pos, rot);
            Part(t, MeshGen.TaperedCyl(r * 0.72f, r * 0.72f, 0.085f, 30),
                "gunMetal", new Color(1.60f, 1.16f, 0.42f), pos, rot);
            Part(t, MeshGen.Sphere(r * 0.22f), "gunMetal",
                new Color(1.25f, 0.82f, 0.25f),
                pos + rot * new Vector3(0f, 0.045f, 0f), rot,
                new Vector3(1f, 0.45f, 1f));
        }
        for (int i = 0; i < 4; i++)
            Coin(new Vector3(-0.28f, -0.38f + i * 0.085f, 0f),
                Quaternion.Euler(0f, i * 18f, 0f));
        Coin(new Vector3(0.30f, 0.18f, 0.10f),
            Quaternion.Euler(72f, 0f, -18f), 0.36f);
        Coin(new Vector3(0.38f, -0.42f, 0.16f),
            Quaternion.Euler(8f, 0f, 12f), 0.26f);
        Coin(new Vector3(0.05f, -0.48f, 0.24f),
            Quaternion.Euler(-6f, 0f, -10f), 0.23f);
        return root;
    }

    GameObject BuildGems()
    {
        var root = new GameObject("IconGems");
        var t = root.transform;
        // Faceted diamond: crown cone + pavilion + table + sparkle.
        var cyan = new Color(0.35f, 1.15f, 1.45f);
        var deep = new Color(0.10f, 0.55f, 1.05f);
        Part(t, MeshGen.Cone(0.52f, 0.34f, 8), "glass", cyan,
            new Vector3(0f, 0.28f, 0f), Quaternion.Euler(180f, 22f, 0f));
        Part(t, MeshGen.Cone(0.52f, 0.72f, 8), "glass", deep,
            new Vector3(0f, -0.18f, 0f), Quaternion.Euler(180f, 22f, 0f));
        Part(t, MeshGen.TaperedCyl(0.34f, 0.34f, 0.07f, 8),
            "glass", new Color(0.85f, 1.45f, 1.65f),
            new Vector3(0f, 0.47f, 0f), Quaternion.Euler(0f, 22f, 0f));
        foreach (var p in new[] { new Vector3(-0.58f, 0.42f, 0.10f),
                                  new Vector3(0.60f, 0.10f, 0.10f),
                                  new Vector3(0.42f, -0.48f, 0.10f) })
        {
            Part(t, MeshGen.Cone(0.16f, 0.30f, 6), "glass", cyan,
                p, Quaternion.Euler(180f, 15f, 0f));
            Part(t, MeshGen.Sphere(0.045f), null,
                new Color(1.6f, 1.6f, 1.5f),
                p + new Vector3(0.10f, 0.22f, 0.08f),
                Quaternion.identity);
        }
        return root;
    }

    GameObject BuildClothes()
    {
        var root = new GameObject("IconClothes");
        var t = root.transform;
        // Jacket on a hanger: body, sleeves, collar, zip, pockets,
        // krama draped over one shoulder.
        var jacket = new Color(0.16f, 0.48f, 0.62f);
        var dark = new Color(0.08f, 0.28f, 0.38f);
        Part(t, MeshGen.Torus(0.16f, 0.028f), "gunMetal", Steel,
            new Vector3(0f, 0.62f, 0f), Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.TaperedCyl(0.025f, 0.025f, 0.95f, 10),
            "gunMetal", Steel, new Vector3(0f, 0.42f, 0f),
            Quaternion.Euler(0f, 0f, 90f));
        Part(t, MeshGen.SoftBox(0.78f, 0.95f, 0.24f, 0.35f),
            "fabric", jacket, new Vector3(0f, -0.10f, 0f),
            Quaternion.identity);
        foreach (float sx in new[] { -1f, 1f })
        {
            Part(t, MeshGen.SoftBox(0.24f, 0.78f, 0.22f, 0.45f),
                "fabric", dark,
                new Vector3(sx * 0.50f, -0.08f, 0f),
                Quaternion.Euler(0f, 0f, sx * 14f));
            Part(t, MeshGen.Box(0.20f, 0.16f, 0.03f), "fabric",
                new Color(0.95f, 0.62f, 0.16f),
                new Vector3(sx * 0.22f, -0.34f, 0.14f),
                Quaternion.identity);
        }
        Part(t, MeshGen.Torus(0.13f, 0.045f), "fabric", dark,
            new Vector3(0f, 0.36f, 0.10f), Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.Box(0.045f, 0.82f, 0.03f), "gunMetal", Steel,
            new Vector3(0f, -0.12f, 0.14f), Quaternion.identity);
        Part(t, MeshGen.Box(0.20f, 0.72f, 0.035f), "krama",
            Color.white, new Vector3(0.30f, 0.02f, 0.16f),
            Quaternion.Euler(0f, 0f, -8f));
        return root;
    }

    GameObject BuildShoes()
    {
        var root = new GameObject("IconShoes");
        // Pair of chunky sneakers, angled like a product shot.
        void Shoe(Vector3 pos, float yaw, Color main)
        {
            var shoe = new GameObject("Shoe");
            shoe.transform.SetParent(root.transform, false);
            shoe.transform.localPosition = pos;
            shoe.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = shoe.transform;
            Color dark = Color.Lerp(main, Color.black, 0.35f);
            Part(t, MeshGen.SoftBox(0.34f, 0.11f, 0.92f, 0.35f),
                "fabric", new Color(0.96f, 0.96f, 0.94f),
                new Vector3(0f, -0.20f, 0f), Quaternion.identity);
            Part(t, MeshGen.SoftBox(0.32f, 0.27f, 0.82f, 0.45f),
                "fabric", main, new Vector3(0f, -0.03f, -0.02f),
                Quaternion.identity);
            Part(t, MeshGen.SoftBox(0.30f, 0.34f, 0.30f, 0.45f),
                "fabric", dark, new Vector3(0f, 0.04f, -0.30f),
                Quaternion.identity);
            Part(t, MeshGen.Sphere(0.17f), "fabric", Color.white,
                new Vector3(0f, -0.08f, 0.38f), Quaternion.identity,
                new Vector3(0.95f, 0.62f, 1.15f));
            Part(t, MeshGen.Box(0.335f, 0.09f, 0.48f), "fabric",
                Color.Lerp(main, Color.white, 0.55f),
                new Vector3(0f, 0.015f, 0.03f),
                Quaternion.Euler(-18f, 0f, 0f));
            for (int i = 0; i < 4; i++)
                Part(t, MeshGen.Box(0.20f, 0.035f, 0.055f), "fabric",
                    Color.white,
                    new Vector3(0f, 0.115f - i * 0.025f,
                                0.17f - i * 0.13f),
                    Quaternion.Euler(-24f, 0f, 0f));
        }
        Shoe(new Vector3(-0.34f, -0.05f, 0.05f), -28f,
            new Color(0.88f, 0.20f, 0.16f));
        Shoe(new Vector3(0.36f, 0.10f, -0.12f), -18f,
            new Color(0.08f, 0.62f, 0.62f));
        return root;
    }

    GameObject BuildAd()
    {
        var root = new GameObject("IconAd");
        var t = root.transform;
        // Rewarded-ad screen: phone/TV frame, play button, coin +
        // diamond rewards bursting from the corner.
        Part(t, MeshGen.SoftBox(1.20f, 0.86f, 0.14f, 0.30f),
            "fabric", new Color(0.10f, 0.16f, 0.30f),
            Vector3.zero, Quaternion.identity);
        Part(t, MeshGen.Box(1.04f, 0.70f, 0.03f), "glass",
            new Color(0.25f, 0.62f, 0.95f),
            new Vector3(0f, 0f, 0.085f), Quaternion.identity);
        Part(t, MeshGen.TaperedCyl(0.27f, 0.27f, 0.06f, 30),
            "fabric", new Color(0.92f, 0.30f, 0.18f),
            new Vector3(-0.08f, 0f, 0.12f),
            Quaternion.Euler(90f, 0f, 0f));
        Part(t, MeshGen.Prism(0.30f, 0.34f, 0.05f), null,
            Color.white, new Vector3(-0.08f, 0f, 0.17f),
            Quaternion.Euler(0f, 0f, 90f));
        Part(t, MeshGen.TaperedCyl(0.20f, 0.20f, 0.06f, 26),
            "gunMetal", Gold, new Vector3(0.52f, 0.38f, 0.14f),
            Quaternion.Euler(75f, 0f, -15f));
        Part(t, MeshGen.Cone(0.20f, 0.34f, 8), "glass",
            new Color(0.35f, 1.15f, 1.45f),
            new Vector3(0.58f, -0.34f, 0.14f),
            Quaternion.Euler(180f, 22f, 0f));
        return root;
    }
}
