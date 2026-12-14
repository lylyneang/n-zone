// N Zone — PartsShotRunner.cs
// Offline parts/guns photo studio ONLY (wave-3). Never runs in a
// shipped build: self-adds only when the standalone test player
// is launched with "-partsshots <outdir>" (same pattern as
// BeautyShotRunner). Renders, with true in-game materials:
//   lobby + shop tabs (clothes p1/p5, shoes, guns) UI captures,
 //   in-game HUD (upper row profile+alive/kills, minimap under),
//   gun variety sheet (10 guns long->short), gun-skin sheet,
//   held sniper/pistol, loot guns on the ground, faces row,
//   hair colours, hats, shirts, pants, shoes rows, 5-hero lineup.
// Bilingual labels are written to labels.json in the outdir and
// composited by Tools/label_parts_sheets.py (Pillow+raqm shapes
// Khmer correctly; Unity text cannot).
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class PartsShotRunner : MonoBehaviour
{
    static string outDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-partsshots")
            {
                outDir = args[i + 1];
                new GameObject("PartsShotRunner")
                    .AddComponent<PartsShotRunner>();
                break;
            }
    }

    static readonly Vector3 Studio = new Vector3(0f, 400f, 0f);
    Camera cam;
    CharacterSelect roster;
    readonly List<string> labelEntries = new List<string>();

    void Label(string file, string en, string km, float x, float y,
               int size, string align = "center")
    {
        labelEntries.Add(
            "{\"file\":\"" + file + "\",\"en\":\"" + en +
            "\",\"km\":\"" + km + "\",\"x\":" +
            x.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
            ",\"y\":" +
            y.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
            ",\"size\":" + size + ",\"align\":\"" + align + "\"}");
    }

    string Km(string key)
    {
        var prev = Localization.Current;
        Localization.Current = Language.Khmer;
        string v = Localization.Get(key);
        Localization.Current = prev;
        return v;
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Directory.CreateDirectory(outDir);

        // Save + clear equipped cosmetics for deterministic shots.
        string[] slots = { "outfit", "jacket", "krama", "shoes",
            "hat", "hair", "pants", "gun" };
        var saved = new Dictionary<string, string>();
        foreach (var slot in slots)
        {
            saved[slot] = PlayerProfile.Equipped(slot);
            PlayerProfile.SetEquipped(slot, "");
        }
        var savedLang = Localization.Current;

        yield return UiShots();

        // Studio setup.
        foreach (var c in FindObjectsOfType<Canvas>())
            c.enabled = false;
        foreach (var c in FindObjectsOfType<Camera>())
            c.enabled = false;
        var camGO = new GameObject("PartsCamera");
        cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
        cam.orthographic = true;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 80f;
        cam.enabled = false;

        roster = FindObjectOfType<CharacterSelect>();
        if (roster == null)
            roster = new GameObject("Roster")
                .AddComponent<CharacterSelect>();
        roster.EnsureInitialized();

        // Ground slab for hero/loot sheets.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = Studio + new Vector3(0f, -0.26f, 0f);
        ground.transform.localScale = new Vector3(40f, 0.5f, 40f);
        var gm = NZoneMaterials.For("grass", Color.white);
        if (gm != null)
            ground.GetComponent<Renderer>().sharedMaterial = gm;
        var groundCol = ground.GetComponent<Collider>();
        if (groundCol != null) Destroy(groundCol);

        yield return GunSheet();
        yield return GunSkinSheet();
        yield return HeldShot(WeaponType.Sniper, "held-sniper");
        yield return HeldShot(WeaponType.Pistol, "held-pistol");
        yield return LootSheet();
        yield return FacesRow();
        yield return HairRow();
        yield return HatsRow();
        yield return ShirtsRow();
        yield return PantsRow();
        yield return ShoesRow();
        yield return OutfitSetsRow();
        yield return Lineup();

        File.WriteAllText(Path.Combine(outDir, "labels.json"),
            "[" + string.Join(",\n", labelEntries) + "]");

        foreach (var slot in slots)
            PlayerProfile.SetEquipped(slot, saved[slot]);
        Localization.Current = savedLang;
        Debug.Log("PARTSSHOTS DONE " + outDir);
        Application.Quit(0);
    }

    IEnumerator UiShots()
    {
        var menu = FindObjectOfType<MenuUI>();
        float waited = 0f;
        while (menu != null && !menu.LobbyReady && waited < 15f)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (menu == null) yield break;
        Localization.Current = Language.Khmer;
        menu.RefreshAllLabels();
        menu.ApplyEquippedCosmetics(true);
        menu.CloseLobbyPanels();
        yield return CaptureUi("lobby.png");
        // Lobby with each hero selected (background picture +
        // hero picture cards proof for Lyly).
        string[] heroShots = { "lobby-hero-lyfa.png",
            "lobby-hero-roby.png", "lobby-hero-tongfa.png" };
        for (int hi = 0; hi < 3; hi++)
        {
            menu.SelectHero(hi);
            for (int f = 0; f < 45; f++) yield return null;
            yield return CaptureUi(heroShots[hi]);
        }
        menu.OpenLobbyPanel("shop");
        menu.ShopSelectTab("clothes");
        yield return CaptureUi("shop-clothes.png");
        menu.ShopSetPage(4);
        yield return CaptureUi("shop-clothes-p5.png");
        menu.ShopSelectTab("shoes");
        yield return CaptureUi("shop-shoes.png");
        menu.ShopSelectTab("guns");
        menu.ShopSelectItem("gun_neon");
        yield return CaptureUi("shop-guns.png");
        menu.CloseLobbyPanels();
        // In-game HUD: enter a real match so the upper row
        // (profile + alive/kills, minimap under), settings gear
        // top-right and gun panel up-right show in context.
        menu.PressPlay();
        float hudWait = 0f;
        while ((!menu.HudVisible || menu.LoadingCanvasVisible) &&
               hudWait < 40f)
        {
            hudWait += Time.deltaTime;
            yield return null;
        }
        for (int i = 0; i < 60; i++) yield return null;
        yield return CaptureUi("hud-layout.png");
    }

    IEnumerator CaptureUi(string file)
    {
        for (int i = 0; i < 20; i++) yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, file));
        float t = 0f;
        while (t < 0.8f) { t += Time.deltaTime; yield return null; }
        Debug.Log("PARTSSHOTS " + file);
    }

    // ---- gun sheets ----

    static readonly WeaponType[] GunsLongToShort =
    {
        WeaponType.Sniper, WeaponType.DMR, WeaponType.LMG,
        WeaponType.Shotgun, WeaponType.Ranger, WeaponType.AR,
        WeaponType.Carbine, WeaponType.SMG, WeaponType.Revolver,
        WeaponType.Pistol,
    };

    static float MuzzleZ(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Pistol: return 0.20f;
            case WeaponType.Revolver: return 0.27f;
            case WeaponType.SMG: return 0.44f;
            case WeaponType.Shotgun: return 0.62f;
            case WeaponType.Carbine: return 0.56f;
            case WeaponType.Ranger: return 0.62f;
            case WeaponType.LMG: return 0.72f;
            case WeaponType.DMR: return 0.78f;
            case WeaponType.Sniper: return 0.90f;
            default: return 0.60f;
        }
    }

    GameObject Backdrop(float w, float h, Color colour,
                        float centreY = 0f)
    {
        var go = new GameObject("Backdrop");
        go.transform.position =
            Studio + new Vector3(0f, centreY, -1.4f);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.transform.SetParent(go.transform, false);
        quad.transform.localScale = new Vector3(w, h, 1f);
        var col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);
        var mat = NZoneMaterials.For("fabric", colour);
        if (mat != null)
            quad.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    IEnumerator GunSheet()
    {
        var root = new GameObject("GunSheet");
        root.transform.position = Studio;
        var backdrop = Backdrop(4f, 4.6f, new Color(0.88f, 0.92f, 0.97f));
        var skin = GunSkins.ById("gun_default");
        float ortho = 1.95f, aspect = 1600f / 2400f;
        float visW = ortho * 2f * aspect;
        for (int i = 0; i < GunsLongToShort.Length; i++)
        {
            var type = GunsLongToShort[i];
            float y = 1.71f - i * 0.38f;
            var gun = HeldWeaponBuilder.Build(type, skin);
            gun.transform.SetParent(root.transform, false);
            float rear = HeldWeaponBuilder.LengthFor(type) - MuzzleZ(type);
            // Barrel +Z rotated -90 about Y points screen-right;
            // stocks left-aligned so lengths compare directly.
            gun.transform.localPosition =
                new Vector3(-0.28f + rear, y, 0f);
            gun.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            // Row divider.
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.transform.SetParent(root.transform, false);
            line.transform.localPosition = new Vector3(0f, y - 0.19f, -0.5f);
            line.transform.localScale = new Vector3(visW, 0.006f, 0.01f);
            var lc = line.GetComponent<Collider>();
            if (lc != null) Destroy(lc);
            var lm = NZoneMaterials.For("fabric",
                new Color(0.55f, 0.65f, 0.78f));
            if (lm != null)
                line.GetComponent<Renderer>().sharedMaterial = lm;

            string key = "weapon_" + type.ToString().ToLowerInvariant();
            float yNorm = 0.5f - y / (ortho * 2f);
            Label("guns-variety.png",
                Localization.GetEnglish(key) + "  " +
                HeldWeaponBuilder.LengthFor(type).ToString("0.00") + "m",
                Km(key), 0.015f, yNorm - 0.018f, 40, "left");
        }
        yield return Shoot("guns-variety", Studio, ortho, 1600, 2400);
        Destroy(root);
        Destroy(backdrop);
    }

    IEnumerator GunSkinSheet()
    {
        var root = new GameObject("GunSkinSheet");
        root.transform.position = Studio;
        var backdrop = Backdrop(4f, 4f, new Color(0.16f, 0.20f, 0.28f));
        float ortho = 1.55f;
        for (int i = 0; i < GunSkins.All.Length; i++)
        {
            var skin = GunSkins.All[i];
            float y = 1.33f - i * 0.38f;
            var gun = HeldWeaponBuilder.Build(WeaponType.AR, skin);
            gun.transform.SetParent(root.transform, false);
            float rear = HeldWeaponBuilder.LengthFor(WeaponType.AR) -
                         MuzzleZ(WeaponType.AR);
            gun.transform.localPosition =
                new Vector3(-0.25f + rear, y, 0f);
            gun.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            float yNorm = 0.5f - y / (ortho * 2f);
            Label("guns-skins.png", Localization.GetEnglish(skin.Key),
                Km(skin.Key), 0.015f, yNorm - 0.02f, 40, "left");
        }
        yield return Shoot("guns-skins", Studio, ortho, 1600, 2000);
        Destroy(root);
        Destroy(backdrop);
    }

    IEnumerator HeldShot(WeaponType type, string name)
    {
        var data = Clone(roster.characters[1]); // Vannak
        var hero = HeroFactory.Build(data, "HeldHero", true);
        var root = new GameObject("HeldRoot");
        hero.transform.SetParent(root.transform, false);
        root.transform.position = Studio;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var driver = hero.GetComponentInChildren<HeroAnimatorDriver>();
        driver?.SetWeapon(type);
        driver?.SetFiringHeld(true);
        for (int i = 0; i < 90; i++) yield return null;
        var backdrop = Backdrop(5f, 3.4f,
            new Color(0.82f, 0.88f, 0.96f), 1.0f);
        yield return Shoot(name, Studio + new Vector3(0.15f, 0.95f, 0f),
            0.95f, 1280, 960, new Vector3(0.30f, 0.10f, 1f));
        Destroy(backdrop);
        Destroy(root);
    }

    IEnumerator LootSheet()
    {
        // Single column long->short (2-row grid overlapped: loot
        // guns are ~1.4 m). Tier rings hidden for the sheet; they
        // still show in game under each loot gun.
        var root = new GameObject("LootSheet");
        root.transform.position = Studio;
        var backdrop = Backdrop(4f, 4.6f,
            new Color(0.86f, 0.90f, 0.94f));
        float ortho = 1.95f;
        for (int i = 0; i < GunsLongToShort.Length; i++)
        {
            var type = GunsLongToShort[i];
            float y = 1.71f - i * 0.38f;
            var go = new GameObject("Loot_" + type);
            go.transform.SetParent(root.transform, false);
            float len = LootItem.LootLengthFor(type);
            go.transform.localPosition =
                new Vector3(-0.28f + len * 0.5f, y, 0f);
            var loot = go.AddComponent<LootItem>();
            loot.Configure(LootKind.Weapon, type, 30, 2);
            loot.enabled = false; // freeze spin for the photo
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Ring") ||
                    t.name.Contains("Blob"))
                    t.gameObject.SetActive(false);
            go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            string key = "weapon_" + type.ToString().ToLowerInvariant();
            float yNorm = 0.5f - y / (ortho * 2f);
            Label("loot-guns.png",
                Localization.GetEnglish(key) + "  " +
                len.ToString("0.00") + "m",
                Km(key), 0.015f, yNorm - 0.018f, 40, "left");
        }
        yield return Shoot("loot-guns", Studio, ortho, 1600, 2400);
        Destroy(backdrop);
        Destroy(root);
    }

    // ---- people part sheets ----

    CharacterData Clone(CharacterData src)
    {
        var d = Instantiate(src);
        d.useCosmeticColors = false;
        d.useCosmeticShoes = false;
        d.useCosmeticHair = false;
        d.useCosmeticHat = false;
        d.cosmeticHat = CosmeticHat.None;
        d.useCosmeticPants = false;
        d.cosmeticShirtStyle = CosmeticShirtStyle.Default;
        d.cosmeticPrimaryCamo = false;
        d.cosmeticPantsCamo = false;
        d.cosmeticShorts = false;
        d.cosmeticCargo = false;
        d.cosmeticShoeGlow = false;
        d.cosmeticOutfitStyle = d.defaultOutfitStyle;
        d.cosmeticHighPonytail =
            d.defaultOutfitStyle == "denim_jacket";
        if (!string.IsNullOrEmpty(d.defaultOutfitStyle))
        {
            d.useCosmeticColors = true;
            d.cosmeticPrimary = d.jacketColor;
            d.cosmeticAccent = new Color(0.08f, 0.08f, 0.10f);
            d.cosmeticShirtStyle =
                d.defaultOutfitStyle == "orange_hoodie"
                    ? CosmeticShirtStyle.Hoodie
                    : CosmeticShirtStyle.Default;
            d.useCosmeticPants = true;
            d.cosmeticPantsColor = d.defaultPantsColor;
            d.cosmeticPantsAccent = d.cosmeticAccent;
            d.cosmeticCargo = true;
            d.useCosmeticShoes = true;
            d.cosmeticShoeColor = d.defaultShoeColor;
            d.cosmeticShoeSole = new Color(0.12f,0.12f,0.14f);
            d.cosmeticShoeStripe = d.jacketColor;
            if (d.defaultOutfitStyle == "olive_military")
            {
                d.useCosmeticHat = true;
                d.cosmeticHat = CosmeticHat.CapForward;
                d.cosmeticHatColor = d.jacketColor;
                d.cosmeticHatAccent = d.cosmeticAccent;
            }
        }
        return d;
    }

    // Row of heroes; frameCentreY/ortho chosen per part.
    IEnumerator HeroRow(string file, List<CharacterData> datas,
                        List<string> labelKeys, float spacing,
                        float centreY, float ortho, int w, int h,
                        bool labelTop = false)
    {
        var root = new GameObject(file);
        root.transform.position = Studio;
        float visW = ortho * 2f * ((float)w / h);
        for (int i = 0; i < datas.Count; i++)
        {
            float x = (i - (datas.Count - 1) / 2f) * spacing;
            var hero = HeroFactory.Build(datas[i], "PartHero", true);
            hero.transform.SetParent(root.transform, false);
            hero.transform.localPosition = new Vector3(x, 0f, 0f);
            hero.transform.localRotation = Quaternion.Euler(0f, 10f, 0f);
            foreach (var t in hero.GetComponentsInChildren<Transform>(true))
                if (t.name == "BlobShadow") t.gameObject.SetActive(false);
            if (labelKeys != null && i < labelKeys.Count &&
                labelKeys[i].Length > 0)
            {
                float xNorm = 0.5f + x / visW;
                float yNorm = labelTop ? 0.045f : 0.885f;
                string en, km;
                int bar = labelKeys[i].IndexOf('|');
                if (bar >= 0) // raw "English|Khmer" name label
                {
                    en = labelKeys[i].Substring(0, bar);
                    km = labelKeys[i].Substring(bar + 1);
                }
                else
                {
                    en = Localization.GetEnglish(labelKeys[i]);
                    km = Km(labelKeys[i]);
                }
                Label(file + ".png", en, km, xNorm, yNorm, 36);
            }
        }
        for (int i = 0; i < 25; i++) yield return null;
        yield return Shoot(file, Studio + new Vector3(0f, centreY, 0f),
            ortho, w, h, new Vector3(0.06f, 0.04f, 1f));
        Destroy(root);
    }

    static string CharLabel(string name)
    {
        switch (name)
        {
            case "Lyfa": return "Lyfa|លីហ្វា";
            case "Roby": return "Roby|រ៉ូប៊ី";
            case "Tongfa": return "Tongfa|តុងហ្វា";
            case "Sokha": return "Sokha|សុខា";
            case "Vannak": return "Vannak|វណ្ណៈ";
            case "Dara": return "Dara|ដារា";
            case "Rith": return "Rith|រិទ្ធ";
            case "Kosal": return "Kosal|កុសល";
            case "Maly": return "Maly|ម៉ាលី";
            case "Piseth": return "Piseth|ពិសិដ្ឋ";
            default: return name + "|" + name;
        }
    }

    IEnumerator FacesRow()
    {
        var all = new List<CharacterData>(roster.characters);
        all.AddRange(roster.botCharacters);
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var d in all)
        {
            datas.Add(Clone(d));
            keys.Add(CharLabel(d.characterName));
        }
        yield return HeroRow("faces-row", datas, keys, 0.58f,
            1.42f, 0.52f, 2800, 820, true);
    }

    IEnumerator HairRow()
    {
        // Shop hair colours on Sokha (styles differ per hero —
        // see faces-row).
        var defs = new[]
        {
            ("item_hair_black", new Color(0.06f,0.05f,0.05f), new Color(0.22f,0.18f,0.16f), 0.96f),
            ("item_hair_brown", new Color(0.32f,0.20f,0.12f), new Color(0.52f,0.36f,0.22f), 1.0f),
            ("item_hair_auburn", new Color(0.48f,0.20f,0.10f), new Color(0.72f,0.38f,0.18f), 1.04f),
            ("item_hair_blonde", new Color(0.82f,0.64f,0.34f), new Color(0.95f,0.82f,0.52f), 1.06f),
            ("item_hair_violet", new Color(0.42f,0.20f,0.72f), new Color(0.72f,0.42f,0.98f), 1.08f),
            ("item_hair_teal", new Color(0.08f,0.10f,0.14f), new Color(0.05f,0.85f,0.78f), 1.05f),
            ("item_hair_silver", new Color(0.78f,0.80f,0.84f), new Color(0.95f,0.96f,0.98f), 0.94f),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[0]);
            d.useCosmeticHair = true;
            d.cosmeticHairColor = def.Item2;
            d.cosmeticHairStreak = def.Item3;
            d.cosmeticHairScale = def.Item4;
            d.hairColor = def.Item2;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("hairstyles", datas, keys, 0.58f,
            1.42f, 0.52f, 2800, 820, true);
    }

    IEnumerator HatsRow()
    {
        var defs = new[]
        {
            ("item_hat_cap_red", CosmeticHat.CapForward, new Color(0.82f,0.20f,0.16f), new Color(0.98f,0.95f,0.90f)),
            ("item_hat_cap_back", CosmeticHat.CapBackward, new Color(0.12f,0.13f,0.16f), new Color(0.82f,0.24f,0.20f)),
            ("item_hat_bucket_khaki", CosmeticHat.Bucket, new Color(0.62f,0.55f,0.40f), new Color(0.40f,0.32f,0.20f)),
            ("item_hat_band_teal", CosmeticHat.Headband, new Color(0.08f,0.58f,0.56f), new Color(0.98f,0.90f,0.78f)),
            ("item_hat_krama_red", CosmeticHat.KramaWrap, new Color(0.78f,0.20f,0.16f), new Color(0.98f,0.92f,0.82f)),
            ("item_hat_boonie", CosmeticHat.Boonie, new Color(0.36f,0.42f,0.26f), new Color(0.78f,0.52f,0.20f)),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[1]); // Vannak
            d.useCosmeticHat = true;
            d.cosmeticHat = def.Item2;
            d.cosmeticHatColor = def.Item3;
            d.cosmeticHatAccent = def.Item4;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("hats-row", datas, keys, 0.62f,
            1.42f, 0.52f, 2600, 820, true);
    }

    IEnumerator ShirtsRow()
    {
        var defs = new[]
        {
            ("item_shirt_denim", new Color(0.16f,0.30f,0.52f), new Color(0.85f,0.55f,0.20f), CosmeticShirtStyle.Default, false),
            ("item_shirt_crimson", new Color(0.58f,0.14f,0.20f), new Color(0.92f,0.72f,0.30f), CosmeticShirtStyle.Hoodie, false),
            ("item_shirt_white_tee", new Color(0.93f,0.93f,0.90f), new Color(0.82f,0.24f,0.20f), CosmeticShirtStyle.Tee, false),
            ("item_shirt_black_tech", new Color(0.07f,0.08f,0.10f), new Color(0f,0.82f,0.95f), CosmeticShirtStyle.Techwear, false),
            ("item_shirt_pink_tee", new Color(0.92f,0.52f,0.66f), new Color(0.98f,0.95f,0.92f), CosmeticShirtStyle.Tee, false),
            ("item_shirt_camo", new Color(0.32f,0.40f,0.26f), new Color(0.55f,0.48f,0.32f), CosmeticShirtStyle.Default, true),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[1]);
            d.useCosmeticColors = true;
            d.cosmeticPrimary = def.Item2;
            d.cosmeticAccent = def.Item3;
            d.cosmeticShirtStyle = def.Item4;
            d.cosmeticPrimaryCamo = def.Item5;
            d.jacketColor = def.Item2;
            d.scarfColor = def.Item3;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("shirts-row", datas, keys, 0.66f,
            1.18f, 0.62f, 2600, 950);
    }

    IEnumerator PantsRow()
    {
        var defs = new[]
        {
            ("item_pants_indigo", new Color(0.14f,0.24f,0.48f), new Color(0.85f,0.55f,0.20f), false, false, false),
            ("item_pants_khaki", new Color(0.66f,0.58f,0.42f), new Color(0.40f,0.32f,0.20f), false, false, false),
            ("item_pants_cargo", new Color(0.34f,0.40f,0.24f), new Color(0.90f,0.82f,0.60f), false, true, false),
            ("item_pants_white", new Color(0.92f,0.92f,0.90f), new Color(0.82f,0.24f,0.20f), false, false, false),
            ("item_pants_camo", new Color(0.32f,0.40f,0.26f), new Color(0.55f,0.48f,0.32f), true, false, false),
            ("item_pants_shorts", new Color(0.18f,0.38f,0.66f), new Color(0.95f,0.72f,0.25f), false, false, true),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[1]);
            d.useCosmeticPants = true;
            d.cosmeticPantsColor = def.Item2;
            d.cosmeticPantsAccent = def.Item3;
            d.cosmeticPantsCamo = def.Item4;
            d.cosmeticCargo = def.Item5;
            d.cosmeticShorts = def.Item6;
            d.pantsColor = def.Item2;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("pants-row", datas, keys, 0.62f,
            0.52f, 0.52f, 2600, 860);
    }

    IEnumerator ShoesRow()
    {
        var defs = new[]
        {
            ("item_shoes_red", new Color(0.85f,0.20f,0.16f), new Color(0.95f,0.95f,0.93f), new Color(0.98f,0.80f,0.30f), false),
            ("item_shoes_teal", new Color(0.08f,0.62f,0.62f), new Color(0.95f,0.95f,0.93f), new Color(0.88f,0.22f,0.18f), false),
            ("item_shoes_gold", new Color(0.92f,0.68f,0.20f), new Color(0.98f,0.95f,0.88f), new Color(0.62f,0.16f,0.14f), false),
            ("item_shoes_violet", new Color(0.52f,0.30f,0.85f), new Color(0.14f,0.12f,0.20f), new Color(0.10f,0.85f,0.80f), false),
            ("item_shoes_white", new Color(0.94f,0.94f,0.92f), new Color(0.82f,0.24f,0.20f), new Color(0.16f,0.38f,0.72f), false),
            ("item_shoes_glow", new Color(0.07f,0.09f,0.12f), new Color(0f,0.82f,0.98f), new Color(0f,0.88f,1f), true),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[1]);
            d.useCosmeticShoes = true;
            d.cosmeticShoeColor = def.Item2;
            d.cosmeticShoeSole = def.Item3;
            d.cosmeticShoeStripe = def.Item4;
            d.cosmeticShoeGlow = def.Item5;
            d.shoeColor = def.Item2;
            d.bootColor = def.Item2;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("shoes-row", datas, keys, 0.50f,
            0.30f, 0.38f, 2600, 760);
    }

    IEnumerator OutfitSetsRow()
    {
        // Lyly style-reference sets on original heroes.
        var defs = new[]
        {
            ("item_orange_hoodie_set", 1, "orange_hoodie",
             new Color(0.92f,0.42f,0.08f), new Color(0.42f,0.44f,0.47f)),
            ("item_olive_military_set", 2, "olive_military",
             new Color(0.32f,0.38f,0.22f), new Color(0.10f,0.11f,0.12f)),
            ("item_denim_jacket_set", 0, "denim_jacket",
             new Color(0.18f,0.38f,0.62f), new Color(0.10f,0.10f,0.12f)),
        };
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var def in defs)
        {
            var d = Clone(roster.characters[def.Item2]);
            d.useCosmeticColors = true;
            d.cosmeticPrimary = def.Item4;
            d.cosmeticAccent = new Color(0.08f,0.08f,0.10f);
            d.cosmeticOutfitStyle = def.Item3;
            d.cosmeticShirtStyle = def.Item3 == "orange_hoodie"
                ? CosmeticShirtStyle.Hoodie
                : CosmeticShirtStyle.Default;
            d.jacketColor = def.Item4;
            d.scarfColor = d.cosmeticAccent;
            d.useCosmeticPants = true;
            d.cosmeticPantsColor = def.Item5;
            d.cosmeticPantsAccent = d.cosmeticAccent;
            d.cosmeticCargo = true;
            d.pantsColor = def.Item5;
            d.useCosmeticShoes = true;
            d.cosmeticShoeColor = new Color(0.09f,0.09f,0.11f);
            d.cosmeticShoeSole = new Color(0.14f,0.14f,0.16f);
            d.cosmeticShoeStripe = def.Item4;
            d.shoeColor = d.cosmeticShoeColor;
            d.bootColor = d.cosmeticShoeColor;
            if (def.Item3 == "olive_military")
            {
                d.useCosmeticHat = true;
                d.cosmeticHat = CosmeticHat.CapForward;
                d.cosmeticHatColor = def.Item4;
                d.cosmeticHatAccent = d.cosmeticAccent;
            }
            if (def.Item3 == "denim_jacket")
                d.cosmeticHighPonytail = true;
            datas.Add(d);
            keys.Add(def.Item1);
        }
        yield return HeroRow("outfit-sets", datas, keys, 0.78f,
            0.92f, 1.02f, 1600, 1080);
    }

    IEnumerator Lineup()
    {
        var datas = new List<CharacterData>();
        var keys = new List<string>();
        foreach (var d in roster.characters)
        {
            datas.Add(Clone(d));
            keys.Add(CharLabel(d.characterName));
        }
        yield return HeroRow("heroes-lineup", datas, keys, 0.78f,
            0.92f, 1.02f, 1920, 1080);
    }

    IEnumerator Shoot(string name, Vector3 centre, float ortho,
                      int w, int h, Vector3 dir = default)
    {
        if (dir == default) dir = new Vector3(0f, 0f, 1f);
        for (int i = 0; i < 10; i++) yield return null;
        cam.orthographicSize = ortho;
        cam.aspect = (float)w / h;
        cam.transform.position = centre + dir.normalized * 12f;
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
        Debug.Log("PARTSSHOTS " + name);
        yield return null;
    }
}
