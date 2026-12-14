// N Zone — LootItem.cs
// Loot pickups scattered on the Phnom map: weapons, ammo, medkits,
// armour. Spawned per-match by SeededVariation (seeded positions and
// tiers); each item is a small readable 3D prop with a tier-coloured
// ground ring, gently bobbing/rotating so it catches the eye.
// Player-only trigger pickup; bots never consume loot.
using UnityEngine;

public enum LootKind { Weapon, Ammo, Medkit, Armour }

public class LootItem : MonoBehaviour
{
    public LootKind kind = LootKind.Ammo;
    public WeaponType weaponType = WeaponType.AR;
    public int amount = 30;
    public int tier; // 0 common, 1 uncommon, 2 rare, 3 epic

    Transform visual;
    Transform partParent; // gunRoot for weapons (scale/centre), else visual
    float baseY;
    float phase;
    bool claimed;

    // Tier accent colours: grey / green / blue / purple-gold.
    // v1.5.0: slightly desaturated so tier identity reads at
    // distance without the saturated "toy gun" look; large parts
    // (magazine, ammo box) use TierColourSoft, small parts (front
    // sight, turret, brake slots, ring) keep the full accent.
    public static Color TierColour(int tier)
    {
        switch (Mathf.Clamp(tier, 0, 3))
        {
            case 1: return new Color(0.38f, 0.78f, 0.42f);
            case 2: return new Color(0.36f, 0.58f, 0.96f);
            case 3: return new Color(0.72f, 0.42f, 0.92f);
            default: return new Color(0.62f, 0.64f, 0.66f);
        }
    }

    // Accent pulled toward gunmetal: tier-tinted, not painted.
    public static Color TierColourSoft(int tier) =>
        Color.Lerp(TierColour(tier), new Color(0.30f, 0.31f, 0.33f),
                   0.48f);

    // True relative lengths (wave-3 GUN team; Lyly: long guns
    // long, short guns short, like real). Loot models are the
    // held lengths x ~1.08 for ground readability, ordering
    // preserved: Sniper > DMR > LMG > Shotgun > Ranger > AR >
    // Carbine > SMG > Revolver > Pistol.
    public static float LootLengthFor(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sniper: return 1.38f;
            case WeaponType.DMR: return 1.23f;
            case WeaponType.LMG: return 1.21f;
            case WeaponType.Shotgun: return 1.08f;
            case WeaponType.Ranger: return 1.06f;
            case WeaponType.AR: return 1.03f;
            case WeaponType.Carbine: return 0.97f;
            case WeaponType.SMG: return 0.78f;
            case WeaponType.Revolver: return 0.38f;
            default: return 0.30f; // Pistol
        }
    }

    public void Configure(LootKind kind, WeaponType weapon, int amount, int tier)
    {
        this.kind = kind;
        weaponType = weapon;
        this.amount = amount;
        this.tier = Mathf.Clamp(tier, 0, 3);
        baseY = transform.position.y;
        // Deterministic phase from position: neighbours don't bob in
        // sync, and no global RNG is disturbed.
        phase = Mathf.Abs(transform.position.x * 1.7f
                        + transform.position.z * 2.3f) % (Mathf.PI * 2f);
        BuildVisual();
        EnsureTrigger();
    }

    void EnsureTrigger()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null) sphere = gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = 1.15f;
        sphere.center = Vector3.zero;
    }

    void BuildVisual()
    {
        // Rebuild cleanly if Configure is ever called twice.
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in transform) old.Add(child.gameObject);
        foreach (var go in old) DestroyImmediate(go);
        visual = new GameObject("LootVisual").transform;
        visual.SetParent(transform, false);
        partParent = visual;
        Color accent = TierColour(tier);

        // Tier ring on the ground under the item: thin, softened
        // accent; epic gets a second inner ring (readable tier
        // without painting the gun itself).
        Part("TierRing", MeshGen.Torus(0.52f, 0.032f),
            new Vector3(0f, -0.42f, 0f), Quaternion.identity,
            TierColourSoft(tier));
        if (tier >= 3)
            Part("TierRingInner", MeshGen.Torus(0.40f, 0.020f),
                new Vector3(0f, -0.415f, 0f), Quaternion.identity,
                accent);

        switch (kind)
        {
            case LootKind.Weapon: BuildWeapon(accent); break;
            case LootKind.Ammo: BuildAmmo(accent); break;
            case LootKind.Medkit: BuildMedkit(accent); break;
            case LootKind.Armour: BuildArmour(accent); break;
        }
        partParent = visual;
        MergeVisual();
    }

    // Merge detail parts by material: a detailed gun is ~4 draw
    // calls, not 15 (Y21). Originals disabled, names kept for tests.
    void MergeVisual()
    {
        var byMat = new System.Collections.Generic.Dictionary<
            Material, System.Collections.Generic.List<CombineInstance>>();
        foreach (var rend in visual.GetComponentsInChildren<MeshRenderer>())
        {
            if (rend.gameObject.name == "TierRing") continue;
            var filter = rend.GetComponent<MeshFilter>();
            if (filter == null || rend.sharedMaterial == null) continue;
            if (!byMat.TryGetValue(rend.sharedMaterial, out var list))
                byMat[rend.sharedMaterial] = list =
                    new System.Collections.Generic.List<CombineInstance>();
            list.Add(new CombineInstance
            {
                mesh = filter.sharedMesh,
                transform = visual.worldToLocalMatrix *
                            rend.transform.localToWorldMatrix,
            });
            rend.enabled = false;
        }
        int i = 0;
        foreach (var kv in byMat)
        {
            var mesh = new Mesh { name = "LootMerged" };
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            var go = new GameObject("LootMerged_" + (i++));
            go.transform.SetParent(partParent != null ? partParent : visual, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
        }
    }

    void BuildWeapon(Color accent)
    {
        // Detailed original weapon models, one silhouette per type:
        // receiver, handguard + rails, barrel/muzzle, magazine,
        // grip, stock, sights/scope — gun-metal / polymer / wood
        // textures, tier accent. Merged by material afterwards
        // (~4 draw calls per gun on the Vivo Y21).
        var dark = new Color(1.70f, 1.80f, 1.95f);      // blued steel
        var polymer = new Color(1.90f, 1.85f, 1.70f);   // matte polymer
        var wood = new Color(0.88f, 0.74f, 0.60f);      // warm wood
        var brass = new Color(0.95f, 0.72f, 0.30f);
        var lens = new Color(0.35f, 0.75f, 0.95f);
        var redDot = new Color(1.1f, 0.25f, 0.18f);
        // Large surfaces get the softened tier tint; only small
        // details (sights/turret/slots) carry the full accent.
        Color accentSoft = TierColourSoft(tier);
        // Equipped gun skin recolours the loot gun (wave-3):
        // metal/polymer/wood/magazine follow the skin, tiny tier
        // details (sight, turret, tier band) keep the tier colour
        // so rarity still reads at a glance.
        var skin = GunSkins.ForLoot;
        string polyTex = "gunPolymer";
        if (!skin.IsDefault)
        {
            dark = skin.MetalTint;
            polymer = skin.PolymerTint;
            wood = skin.PolymerTint * 0.55f;
            accentSoft = Color.Lerp(skin.AccentTint, dark, 0.20f);
            polyTex = skin.PolymerTex;
        }
        Quaternion X90 = Quaternion.Euler(90f, 0f, 0f);

        // Consistent real-world scale + centred spin: models are
        // authored oversized for readability (~1.4 m rifles);
        // scale each type toward its true length relative to the
        // others and shift so the spin axis passes through the
        // receiver instead of orbiting. Slight roll/pitch tilt
        // shows the silhouette while it turns.
        // Scale = LootLengthFor / authored length, so the ground
        // silhouette ordering matches the held guns exactly.
        float gunScale, centreZ;
        switch (weaponType)
        {
            case WeaponType.Pistol:   gunScale = 0.59f; centreZ = 0.045f; break;
            case WeaponType.Revolver: gunScale = 0.59f; centreZ = 0.09f; break;
            case WeaponType.SMG:      gunScale = 0.63f; centreZ = 0.08f; break;
            case WeaponType.Shotgun:  gunScale = 0.78f; centreZ = 0.06f; break;
            case WeaponType.Ranger:   gunScale = 0.70f; centreZ = 0.17f; break;
            case WeaponType.Carbine:  gunScale = 0.645f; centreZ = 0.10f; break;
            case WeaponType.LMG:      gunScale = 0.725f; centreZ = 0.215f; break;
            case WeaponType.DMR:      gunScale = 0.70f; centreZ = 0.265f; break;
            case WeaponType.Sniper:   gunScale = 0.715f; centreZ = 0.335f; break;
            default:                  gunScale = 0.705f; centreZ = 0.17f; break; // AR
        }
        var gunRoot = new GameObject("LootGunRoot").transform;
        gunRoot.SetParent(visual, false);
        gunRoot.localPosition = new Vector3(0f, 0.02f, -centreZ * gunScale);
        gunRoot.localRotation = Quaternion.Euler(-4f, 0f, 7f);
        gunRoot.localScale = Vector3.one * gunScale;
        partParent = gunRoot;

        void Box(string n, float w, float h, float d, Vector3 pos,
                 Quaternion rot, string tex, Color c) =>
            PartTex(n, MeshGen.Box(w, h, d), pos, rot, tex, c);
        void Cyl(string n, float r0, float r1, float len, Vector3 pos,
                 string tex, Color c) =>
            PartTex(n, MeshGen.TaperedCyl(r0, r1, len, 12), pos, X90, tex, c);
        void Rail(float y, float z0, float z1, int teeth)
        {
            for (int i = 0; i < teeth; i++)
                PartTex("RailTooth", MeshGen.Box(0.07f, 0.035f, 0.045f),
                    new Vector3(0f, y, Mathf.Lerp(z0, z1,
                        teeth == 1 ? 0f : i / (float)(teeth - 1))),
                    Quaternion.identity, "gunMetal", dark);
        }
        void Scope(float y, float z, float len, float r)
        {
            Cyl("Scope", r, r, len, new Vector3(0f, y, z), "gunMetal", dark);
            Cyl("ScopeBell", r * 1.25f, r * 1.25f, 0.07f,
                new Vector3(0f, y, z + len * 0.5f), "gunMetal", dark);
            Cyl("ScopeLens", r * 0.85f, r * 0.85f, 0.02f,
                new Vector3(0f, y, z + len * 0.5f + 0.04f), "glass", lens);
            Box("ScopeMount", 0.05f, 0.09f, 0.06f,
                new Vector3(0f, y - r - 0.03f, z - len * 0.25f),
                Quaternion.identity, "gunMetal", dark);
            Box("ScopeMount", 0.05f, 0.09f, 0.06f,
                new Vector3(0f, y - r - 0.03f, z + len * 0.25f),
                Quaternion.identity, "gunMetal", dark);
            Cyl("ScopeTurret", 0.035f, 0.035f, 0.05f,
                new Vector3(0f, y + r + 0.02f, z), "gunMetal", accent);
        }
        void Grip(float z, string tex, Color c, bool guard = true)
        {
            Box("Grip", 0.08f, 0.23f, 0.10f, new Vector3(0f, -0.17f, z),
                Quaternion.Euler(18f, 0f, 0f), tex, c);
            if (!guard) return;
            Box("TriggerGuard", 0.035f, 0.085f, 0.16f,
                new Vector3(0f, -0.105f, z + 0.13f),
                Quaternion.identity, "gunMetal", dark);
            Box("Trigger", 0.018f, 0.07f, 0.025f,
                new Vector3(0f, -0.10f, z + 0.10f),
                Quaternion.Euler(14f, 0f, 0f), "gunMetal", dark);
        }
        void Stock(float len, float z, string tex, Color c)
        {
            Box("Stock", 0.09f, 0.17f, len, new Vector3(0f, -0.015f, z),
                Quaternion.Euler(-6f, 0f, 0f), tex, c);
            Box("ButtPad", 0.10f, 0.21f, 0.045f,
                new Vector3(0f, -0.045f, z - len * 0.52f),
                Quaternion.Euler(-6f, 0f, 0f), polyTex, polymer);
        }
        void Bipod(float z, float spread)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                PartTex("BipodLeg",
                    MeshGen.TaperedCyl(0.016f, 0.013f, 0.34f, 8),
                    new Vector3(sx * spread, -0.20f, z),
                    Quaternion.Euler(12f, 0f, sx * 24f), "gunMetal", dark);
        }

        switch (weaponType)
        {
            case WeaponType.Pistol:
                Box("Receiver", 0.09f, 0.13f, 0.42f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Slide", 0.085f, 0.07f, 0.40f,
                    new Vector3(0f, 0.095f, 0.01f), Quaternion.identity,
                    "gunMetal", dark);
                Cyl("Barrel", 0.026f, 0.026f, 0.10f,
                    new Vector3(0f, 0.09f, 0.25f), "gunMetal", dark);
                Grip(-0.13f, polyTex, polymer, guard: false);
                Box("TriggerGuard", 0.04f, 0.09f, 0.14f,
                    new Vector3(0f, -0.10f, 0.03f), Quaternion.identity,
                    "gunMetal", dark);
                Box("RearSight", 0.06f, 0.05f, 0.04f,
                    new Vector3(0f, 0.15f, -0.17f), Quaternion.identity,
                    "gunMetal", dark);
                Box("FrontSight", 0.03f, 0.055f, 0.03f,
                    new Vector3(0f, 0.15f, 0.19f), Quaternion.identity,
                    "gunMetal", accent);
                Box("MagBase", 0.085f, 0.05f, 0.11f,
                    new Vector3(0f, -0.30f, -0.17f),
                    Quaternion.Euler(18f, 0f, 0f), polyTex, accent);
                break;

            case WeaponType.Revolver:
                Box("Receiver", 0.09f, 0.14f, 0.30f,
                    new Vector3(0f, 0.01f, -0.05f), Quaternion.identity,
                    "gunMetal", dark);
                // Six-shot cylinder with brass cartridge rims.
                Cyl("Cylinder", 0.075f, 0.075f, 0.13f,
                    new Vector3(0f, 0.02f, -0.02f), "gunMetal", dark);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f;
                    Cyl("Cartridge", 0.016f, 0.016f, 0.02f,
                        new Vector3(Mathf.Cos(a) * 0.045f,
                                    0.02f + Mathf.Sin(a) * 0.045f, -0.095f),
                        "fabric", brass);
                }
                Cyl("Barrel", 0.034f, 0.030f, 0.34f,
                    new Vector3(0f, 0.055f, 0.24f), "gunMetal", dark);
                Box("Underlug", 0.06f, 0.06f, 0.30f,
                    new Vector3(0f, -0.005f, 0.22f), Quaternion.identity,
                    "gunMetal", dark);
                Box("TopRib", 0.035f, 0.03f, 0.34f,
                    new Vector3(0f, 0.10f, 0.24f), Quaternion.identity,
                    "gunMetal", dark);
                Box("FrontSight", 0.025f, 0.06f, 0.03f,
                    new Vector3(0f, 0.14f, 0.39f), Quaternion.identity,
                    "gunMetal", accent);
                Box("Hammer", 0.04f, 0.09f, 0.05f,
                    new Vector3(0f, 0.09f, -0.21f),
                    Quaternion.Euler(-24f, 0f, 0f), "gunMetal", dark);
                Box("Grip", 0.085f, 0.26f, 0.11f,
                    new Vector3(0f, -0.18f, -0.16f),
                    Quaternion.Euler(24f, 0f, 0f), "wood", wood);
                Box("TriggerGuard", 0.035f, 0.09f, 0.15f,
                    new Vector3(0f, -0.11f, -0.03f),
                    Quaternion.identity, "gunMetal", dark);
                break;

            case WeaponType.SMG:
                Box("Receiver", 0.10f, 0.16f, 0.46f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Handguard", 0.11f, 0.12f, 0.26f,
                    new Vector3(0f, 0.01f, 0.32f), Quaternion.identity,
                    polyTex, polymer);
                Rail(0.105f, -0.18f, 0.38f, 6);
                Cyl("Barrel", 0.026f, 0.026f, 0.20f,
                    new Vector3(0f, 0.03f, 0.50f), "gunMetal", dark);
                Cyl("Muzzle", 0.045f, 0.045f, 0.16f,
                    new Vector3(0f, 0.03f, 0.62f), "gunMetal", accentSoft);
                Box("Magazine", 0.075f, 0.32f, 0.10f,
                    new Vector3(0f, -0.21f, 0.06f),
                    Quaternion.Euler(6f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.14f, polyTex, polymer);
                Box("Stock", 0.07f, 0.10f, 0.30f,
                    new Vector3(0f, 0.02f, -0.36f), Quaternion.identity,
                    "gunMetal", dark);
                Box("ButtPad", 0.08f, 0.16f, 0.04f,
                    new Vector3(0f, 0f, -0.52f), Quaternion.identity,
                    polyTex, polymer);
                Cyl("RedDot", 0.04f, 0.04f, 0.09f,
                    new Vector3(0f, 0.17f, 0.02f), "gunMetal", dark);
                Cyl("RedDotLens", 0.032f, 0.032f, 0.015f,
                    new Vector3(0f, 0.17f, -0.03f), "glass", redDot);
                break;

            case WeaponType.Shotgun:
                Box("Receiver", 0.11f, 0.17f, 0.44f,
                    new Vector3(0f, 0f, -0.10f), Quaternion.identity,
                    "gunMetal", dark);
                Cyl("Barrel", 0.036f, 0.034f, 0.62f,
                    new Vector3(0f, 0.045f, 0.38f), "gunMetal", dark);
                Cyl("TubeMag", 0.030f, 0.030f, 0.56f,
                    new Vector3(0f, -0.045f, 0.36f), "gunMetal", dark);
                Cyl("Muzzle", 0.044f, 0.044f, 0.09f,
                    new Vector3(0f, 0.045f, 0.71f), "gunMetal", accentSoft);
                Box("Pump", 0.12f, 0.11f, 0.26f,
                    new Vector3(0f, -0.045f, 0.30f), Quaternion.identity,
                    "wood", wood);
                for (int i = 0; i < 4; i++)
                    PartTex("PumpRib", MeshGen.Box(0.13f, 0.12f, 0.03f),
                        new Vector3(0f, -0.045f, 0.20f + i * 0.07f),
                        Quaternion.identity, "woodDark", wood);
                Grip(-0.22f, "wood", wood);
                Stock(0.34f, -0.46f, "wood", wood);
                Box("FrontSight", 0.03f, 0.06f, 0.03f,
                    new Vector3(0f, 0.11f, 0.66f), Quaternion.identity,
                    "gunMetal", accent);
                Cyl("Shell", 0.022f, 0.022f, 0.09f,
                    new Vector3(0.09f, -0.16f, -0.05f), "fabric", redDot);
                break;

            case WeaponType.AR:
                Box("Receiver", 0.10f, 0.16f, 0.50f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Handguard", 0.11f, 0.13f, 0.34f,
                    new Vector3(0f, 0.01f, 0.38f), Quaternion.identity,
                    polyTex, polymer);
                Rail(0.105f, -0.20f, 0.50f, 7);
                Cyl("Barrel", 0.027f, 0.024f, 0.34f,
                    new Vector3(0f, 0.035f, 0.66f), "gunMetal", dark);
                Cyl("Muzzle", 0.042f, 0.042f, 0.10f,
                    new Vector3(0f, 0.035f, 0.85f), "gunMetal", dark);
                Box("Magazine", 0.08f, 0.26f, 0.12f,
                    new Vector3(0f, -0.18f, 0.08f),
                    Quaternion.Euler(14f, 0f, 0f), polyTex, accentSoft);
                Box("MagazineTip", 0.075f, 0.18f, 0.11f,
                    new Vector3(0f, -0.35f, 0.14f),
                    Quaternion.Euler(30f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.15f, polyTex, polymer);
                Box("ForeGrip", 0.07f, 0.16f, 0.08f,
                    new Vector3(0f, -0.13f, 0.38f),
                    Quaternion.Euler(10f, 0f, 0f), polyTex, polymer);
                Stock(0.32f, -0.40f, polyTex, polymer);
                Cyl("RedDot", 0.045f, 0.045f, 0.11f,
                    new Vector3(0f, 0.18f, 0.04f), "gunMetal", dark);
                Cyl("RedDotLens", 0.036f, 0.036f, 0.015f,
                    new Vector3(0f, 0.18f, -0.025f), "glass", redDot);
                break;

            case WeaponType.Ranger:
                // AK-style: wood furniture, curved magazine, gas tube,
                // tall front post, slant muzzle. Original N Zone design.
                Box("Receiver", 0.10f, 0.15f, 0.48f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("DustCover", 0.09f, 0.06f, 0.44f,
                    new Vector3(0f, 0.10f, -0.01f), Quaternion.identity,
                    "gunMetal", dark);
                Box("Handguard", 0.11f, 0.12f, 0.30f,
                    new Vector3(0f, 0.005f, 0.36f), Quaternion.identity,
                    "wood", wood);
                Cyl("GasTube", 0.030f, 0.030f, 0.30f,
                    new Vector3(0f, 0.095f, 0.36f), "wood", wood);
                Cyl("Barrel", 0.026f, 0.023f, 0.36f,
                    new Vector3(0f, 0.03f, 0.66f), "gunMetal", dark);
                Cyl("Muzzle", 0.040f, 0.034f, 0.11f,
                    new Vector3(0f, 0.03f, 0.87f), "gunMetal", dark);
                Box("FrontPost", 0.035f, 0.14f, 0.045f,
                    new Vector3(0f, 0.10f, 0.78f), Quaternion.identity,
                    "gunMetal", dark);
                Box("RearSight", 0.07f, 0.07f, 0.06f,
                    new Vector3(0f, 0.14f, 0.16f), Quaternion.identity,
                    "gunMetal", dark);
                // Curved magazine: two angled segments.
                Box("Magazine", 0.075f, 0.24f, 0.11f,
                    new Vector3(0f, -0.17f, 0.07f),
                    Quaternion.Euler(16f, 0f, 0f), polyTex, accentSoft);
                Box("MagazineTip", 0.07f, 0.20f, 0.10f,
                    new Vector3(0f, -0.34f, 0.14f),
                    Quaternion.Euler(34f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.14f, "wood", wood);
                Stock(0.34f, -0.41f, "wood", wood);
                Box("Selector", 0.02f, 0.05f, 0.16f,
                    new Vector3(0.06f, 0.03f, -0.08f),
                    Quaternion.Euler(-18f, 0f, 0f), "gunMetal", dark);
                break;

            case WeaponType.Carbine:
                // M4-style: quad-rail handguard, carry handle + red
                // dot, collapsible stock. Original N Zone design.
                Box("Receiver", 0.10f, 0.16f, 0.46f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Handguard", 0.12f, 0.13f, 0.32f,
                    new Vector3(0f, 0.01f, 0.36f), Quaternion.identity,
                    polyTex, polymer);
                Rail(0.105f, -0.18f, 0.50f, 7);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int i = 0; i < 4; i++)
                        PartTex("SideRail",
                            MeshGen.Box(0.03f, 0.07f, 0.05f),
                            new Vector3(sx * 0.075f, 0.01f,
                                        0.24f + i * 0.09f),
                            Quaternion.identity, "gunMetal", dark);
                Cyl("Barrel", 0.026f, 0.023f, 0.30f,
                    new Vector3(0f, 0.035f, 0.64f), "gunMetal", dark);
                Cyl("Muzzle", 0.040f, 0.040f, 0.09f,
                    new Vector3(0f, 0.035f, 0.81f), "gunMetal", dark);
                Box("FrontPost", 0.04f, 0.13f, 0.05f,
                    new Vector3(0f, 0.10f, 0.56f), Quaternion.identity,
                    "gunMetal", dark);
                Box("CarryHandle", 0.06f, 0.05f, 0.30f,
                    new Vector3(0f, 0.175f, -0.02f), Quaternion.identity,
                    "gunMetal", dark);
                Box("HandlePost", 0.06f, 0.07f, 0.05f,
                    new Vector3(0f, 0.13f, -0.14f), Quaternion.identity,
                    "gunMetal", dark);
                Box("HandlePost", 0.06f, 0.07f, 0.05f,
                    new Vector3(0f, 0.13f, 0.10f), Quaternion.identity,
                    "gunMetal", dark);
                Cyl("RedDot", 0.042f, 0.042f, 0.10f,
                    new Vector3(0f, 0.16f, 0.28f), "gunMetal", dark);
                Cyl("RedDotLens", 0.034f, 0.034f, 0.015f,
                    new Vector3(0f, 0.16f, 0.22f), "glass", redDot);
                Box("Magazine", 0.08f, 0.29f, 0.11f,
                    new Vector3(0f, -0.19f, 0.07f),
                    Quaternion.Euler(10f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.14f, polyTex, polymer);
                Box("ForeGrip", 0.07f, 0.15f, 0.08f,
                    new Vector3(0f, -0.12f, 0.36f),
                    Quaternion.Euler(8f, 0f, 0f), polyTex, polymer);
                Cyl("BufferTube", 0.035f, 0.035f, 0.22f,
                    new Vector3(0f, 0.03f, -0.33f), "gunMetal", dark);
                Box("Stock", 0.09f, 0.16f, 0.24f,
                    new Vector3(0f, -0.01f, -0.50f), Quaternion.identity,
                    polyTex, polymer);
                Box("ButtPad", 0.10f, 0.20f, 0.04f,
                    new Vector3(0f, -0.02f, -0.63f), Quaternion.identity,
                    polyTex, polymer);
                break;

            case WeaponType.LMG:
                // Belt-fed light machine gun: wide receiver, ammo box,
                // bipod, carry handle, heavy barrel + muzzle brake.
                Box("Receiver", 0.14f, 0.20f, 0.58f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("FeedCover", 0.13f, 0.07f, 0.44f,
                    new Vector3(0f, 0.13f, 0.02f), Quaternion.identity,
                    "gunMetal", dark);
                Rail(0.19f, -0.16f, 0.20f, 5);
                Box("Handguard", 0.13f, 0.14f, 0.30f,
                    new Vector3(0f, 0.01f, 0.42f), Quaternion.identity,
                    polyTex, polymer);
                Cyl("Barrel", 0.034f, 0.030f, 0.40f,
                    new Vector3(0f, 0.04f, 0.74f), "gunMetal", dark);
                Cyl("MuzzleBrake", 0.052f, 0.052f, 0.14f,
                    new Vector3(0f, 0.04f, 0.98f), "gunMetal", accentSoft);
                for (int i = 0; i < 3; i++)
                    PartTex("BrakeSlot", MeshGen.Box(0.11f, 0.04f, 0.03f),
                        new Vector3(0f, 0.04f, 0.93f + i * 0.05f),
                        Quaternion.identity, "gunMetal", dark);
                Box("AmmoBox", 0.20f, 0.24f, 0.26f,
                    new Vector3(0f, -0.24f, 0.10f), Quaternion.identity,
                    polyTex, accentSoft);
                Box("AmmoBoxLid", 0.22f, 0.05f, 0.28f,
                    new Vector3(0f, -0.11f, 0.10f), Quaternion.identity,
                    "gunMetal", dark);
                for (int i = 0; i < 5; i++) // belt links into the feed
                    PartTex("BeltLink", MeshGen.Box(0.05f, 0.04f, 0.07f),
                        new Vector3(0.10f, -0.06f + i * 0.035f,
                                    0.16f - i * 0.012f),
                        Quaternion.Euler(0f, 0f, -20f), "fabric", brass);
                Grip(-0.18f, polyTex, polymer);
                Stock(0.34f, -0.45f, polyTex, polymer);
                Box("CarryHandle", 0.06f, 0.05f, 0.26f,
                    new Vector3(0f, 0.24f, 0.30f), Quaternion.identity,
                    "gunMetal", dark);
                Box("HandlePost", 0.06f, 0.09f, 0.05f,
                    new Vector3(0f, 0.19f, 0.20f), Quaternion.identity,
                    "gunMetal", dark);
                Box("HandlePost", 0.06f, 0.09f, 0.05f,
                    new Vector3(0f, 0.19f, 0.40f), Quaternion.identity,
                    "gunMetal", dark);
                Cyl("RedDot", 0.045f, 0.045f, 0.11f,
                    new Vector3(0f, 0.26f, -0.02f), "gunMetal", dark);
                Cyl("RedDotLens", 0.036f, 0.036f, 0.015f,
                    new Vector3(0f, 0.26f, -0.085f), "glass", redDot);
                Bipod(0.52f, 0.13f);
                break;

            case WeaponType.DMR:
                // Marksman rifle: long barrel, big scope, cheek stock.
                Box("Receiver", 0.10f, 0.16f, 0.52f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Handguard", 0.11f, 0.12f, 0.40f,
                    new Vector3(0f, 0.01f, 0.42f), Quaternion.identity,
                    polyTex, polymer);
                Rail(0.10f, -0.20f, 0.58f, 8);
                Cyl("Barrel", 0.028f, 0.024f, 0.48f,
                    new Vector3(0f, 0.035f, 0.82f), "gunMetal", dark);
                Cyl("Muzzle", 0.044f, 0.044f, 0.12f,
                    new Vector3(0f, 0.035f, 1.08f), "gunMetal", accentSoft);
                Box("Magazine", 0.08f, 0.22f, 0.12f,
                    new Vector3(0f, -0.16f, 0.08f),
                    Quaternion.Euler(12f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.15f, polyTex, polymer);
                Stock(0.36f, -0.43f, polyTex, polymer);
                Box("CheekRest", 0.10f, 0.07f, 0.24f,
                    new Vector3(0f, 0.09f, -0.42f), Quaternion.identity,
                    polyTex, accentSoft);
                Scope(0.20f, 0.02f, 0.34f, 0.055f);
                Bipod(0.58f, 0.11f);
                break;

            default: // Sniper
                Box("Receiver", 0.10f, 0.16f, 0.52f, Vector3.zero,
                    Quaternion.identity, "gunMetal", dark);
                Box("Handguard", 0.11f, 0.12f, 0.36f,
                    new Vector3(0f, 0.01f, 0.40f), Quaternion.identity,
                    polyTex, polymer);
                Rail(0.10f, -0.20f, 0.54f, 8);
                Cyl("Barrel", 0.030f, 0.025f, 0.62f,
                    new Vector3(0f, 0.035f, 0.86f), "gunMetal", dark);
                Cyl("MuzzleBrake", 0.050f, 0.050f, 0.16f,
                    new Vector3(0f, 0.035f, 1.22f), "gunMetal", dark);
                for (int i = 0; i < 3; i++)
                    PartTex("BrakeSlot", MeshGen.Box(0.105f, 0.04f, 0.03f),
                        new Vector3(0f, 0.035f, 1.16f + i * 0.055f),
                        Quaternion.identity, "gunMetal", accent);
                Box("Magazine", 0.08f, 0.20f, 0.12f,
                    new Vector3(0f, -0.15f, 0.08f),
                    Quaternion.Euler(10f, 0f, 0f), polyTex, accentSoft);
                Grip(-0.15f, polyTex, polymer);
                Stock(0.38f, -0.44f, polyTex, polymer);
                Box("CheekRest", 0.10f, 0.07f, 0.26f,
                    new Vector3(0f, 0.09f, -0.43f), Quaternion.identity,
                    polyTex, polymer);
                PartTex("BoltHandle",
                    MeshGen.TaperedCyl(0.018f, 0.018f, 0.12f, 8),
                    new Vector3(0.09f, 0.06f, -0.16f),
                    Quaternion.Euler(0f, 0f, 90f), "gunMetal", dark);
                PartTex("BoltKnob", MeshGen.Sphere(0.035f, 10, 8),
                    new Vector3(0.15f, 0.06f, -0.16f), Quaternion.identity,
                    polyTex, polymer);
                Scope(0.21f, 0.02f, 0.38f, 0.058f);
                Bipod(0.56f, 0.12f);
                break;
        }
        // Thin tier band around the receiver: the one full-accent
        // element on long guns, readable while spinning.
        if (weaponType != WeaponType.Pistol &&
            weaponType != WeaponType.Revolver)
            Box("TierBand", 0.125f, 0.055f, 0.035f,
                new Vector3(0f, 0.01f, -0.16f), Quaternion.identity,
                polyTex, accent);
    }

    void BuildAmmo(Color accent)
    {
        Part("AmmoBox", MeshGen.Box(0.52f, 0.30f, 0.36f),
            Vector3.zero, Quaternion.identity, new Color(0.30f, 0.38f, 0.22f));
        Part("AmmoLid", MeshGen.Box(0.56f, 0.08f, 0.40f),
            new Vector3(0f, 0.18f, 0f), Quaternion.identity, TierColourSoft(tier));
        // Brass cartridge tips peeking over the lid edge.
        Part("Cartridges", MeshGen.Box(0.40f, 0.10f, 0.08f),
            new Vector3(0f, 0.24f, 0.10f), Quaternion.identity,
            new Color(0.85f, 0.65f, 0.25f));
    }

    void BuildMedkit(Color accent)
    {
        Part("MedkitBox", MeshGen.SoftBox(0.55f, 0.38f, 0.42f),
            Vector3.zero, Quaternion.identity, new Color(0.94f, 0.94f, 0.92f));
        var red = new Color(0.85f, 0.16f, 0.14f);
        Part("CrossV", MeshGen.Box(0.13f, 0.05f, 0.38f),
            new Vector3(0f, 0.20f, 0f), Quaternion.identity, red);
        Part("CrossH", MeshGen.Box(0.38f, 0.05f, 0.13f),
            new Vector3(0f, 0.20f, 0f), Quaternion.identity, red);
        Part("MedkitStrap", MeshGen.Box(0.58f, 0.10f, 0.44f),
            new Vector3(0f, -0.12f, 0f), Quaternion.identity, TierColourSoft(tier));
    }

    void BuildArmour(Color accent)
    {
        // Vest: chest plate + back plate joined by shoulder straps.
        Part("ChestPlate", MeshGen.SoftBox(0.52f, 0.62f, 0.16f),
            new Vector3(0f, 0f, 0.14f), Quaternion.identity,
            new Color(0.24f, 0.28f, 0.34f));
        Part("BackPlate", MeshGen.SoftBox(0.52f, 0.62f, 0.16f),
            new Vector3(0f, 0f, -0.14f), Quaternion.identity,
            new Color(0.20f, 0.23f, 0.29f));
        Part("VestStripe", MeshGen.Box(0.54f, 0.12f, 0.18f),
            new Vector3(0f, 0.10f, 0.14f), Quaternion.identity, TierColourSoft(tier));
        Part("ShoulderStrap", MeshGen.Box(0.44f, 0.08f, 0.36f),
            new Vector3(0f, 0.34f, 0f), Quaternion.identity, accent);
    }

    GameObject PartTex(string name, Mesh mesh, Vector3 pos,
        Quaternion rot, string tex, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(partParent != null ? partParent : visual, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, tex, color, Vector2.one);
        return go;
    }

    GameObject Part(string name, Mesh mesh, Vector3 pos,
        Quaternion rot, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(partParent != null ? partParent : visual, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, color);
        return go;
    }

    void Update()
    {
        if (visual == null) return;
        // Cheap idle motion (~48 items): slow spin + gentle bob.
        // Weapons turn slower so the silhouette/tier band reads.
        float t = Time.time * 1.6f + phase;
        float spin = kind == LootKind.Weapon ? 26f : 40f;
        visual.localRotation = Quaternion.Euler(0f, t * spin, 0f);
        var p = transform.position;
        p.y = baseY + Mathf.Sin(t) * 0.07f;
        transform.position = p;
    }

    void OnTriggerEnter(Collider other)
    {
        if (claimed || !other.CompareTag("Player")) return;
        var player = other.GetComponent<PlayerController>();
        var weapon = other.GetComponent<WeaponSystem>();
        if (player == null) return;
        // Don't waste a medkit/armour at full value (QA sweep).
        var health = other.GetComponent<Health>();
        if (kind == LootKind.Medkit && health != null &&
            health.CurrentHealth >= health.maxHealth) return;
        if (kind == LootKind.Armour && player.armour >= 100)
            return;
        claimed = true;
        switch (kind)
        {
            case LootKind.Weapon:
                weapon?.Equip(weaponType);
                weapon?.AddAmmo(amount);
                break;
            case LootKind.Ammo: weapon?.AddAmmo(amount); break;
            case LootKind.Medkit:
                other.GetComponent<Health>()?.Heal(amount);
                break;
            case LootKind.Armour: player.AddArmour(amount); break;
        }
        NZoneAudio.PlayPickup(transform.position);
        NZoneHaptics.Pickup();
        Destroy(gameObject);
    }
}
