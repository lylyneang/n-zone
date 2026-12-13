// N Zone — MapBuilder.cs
// ORIGINAL Phnom map for N Zone. Cambodian-inspired, NOT a Free Fire map.
// Lyly: "កុំអោយដូច ក្នុង freefire map ពេក កុំអោយគេថាចម្លង"
// Layout (our own): North Phnom hill (NO temple) + stone stairs,
// South Khmer market (Psar), East rice fields, West beach + fishing
// huts, Centre stilt-house village around a pond.
// v1.1.0 realism: original procedural textures everywhere (grass,
// dirt paths, wood, thatch, tile, plaster, stone, water), detailed
// houses (pitched roofs, windows, doors, stilts, stairs), palm and
// broadleaf trees, rocks, bushes, grass tufts, sky dome + sun,
// blob shadows. Static geometry is merged per material at the end
// of the build so draw calls stay low on the Vivo Y21.
// The map is built deferred behind the loading screen (BuildRoutine),
// spread across frames — never before the first frame.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MapBuilder : MonoBehaviour
{
    public float mapSize = 400f;
    public bool Built { get; private set; }

    readonly List<(Mesh mesh, Matrix4x4 matrix, Material mat, Renderer rend)> mergeable =
        new List<(Mesh, Matrix4x4, Material, Renderer)>();
    readonly List<Material> waterMats = new List<Material>();
    float waterScroll;

    void Update()
    {
        // Gentle water movement: scroll the shared water texture.
        if (waterMats.Count > 0)
        {
            waterScroll += Time.deltaTime * 0.015f;
            foreach (var m in waterMats)
                m.mainTextureOffset = new Vector2(waterScroll, waterScroll * 0.6f);
        }
    }

    public void Build()
    {
        if (Built) return;
        Built = true;
        UnityEngine.Random.InitState(20261213);
        BuildSky(); BuildGround(); BuildPaths(); BuildPhnomHill();
        BuildMarket(); BuildRiceFields(); BuildBeach();
        BuildVillage(0, 8); BuildVegetation(0, 4); MergeStatic();
    }

    public IEnumerator BuildRoutine(Action<float> progress = null)
    {
        if (Built) { progress?.Invoke(1f); yield break; }
        Built = true;
        UnityEngine.Random.InitState(20261213);
        const int units = 16;
        int done = 0;
        void Report() => progress?.Invoke(++done / (float)units);

        BuildSky(); BuildGround(); Report(); yield return null;
        BuildPaths(); Report(); yield return null;
        BuildPhnomHill(); Report(); yield return null;
        BuildMarket(); Report(); yield return null;
        BuildRiceFields(); Report(); yield return null;
        BuildBeach(); Report(); yield return null;
        BuildVillage(0, 4); Report(); yield return null;
        BuildVillage(4, 4); Report(); yield return null;
        for (int b = 0; b < 4; b++)
        {
            BuildVegetation(b, 4);
            Report(); yield return null;
        }
        MergeStatic(); Report(); yield return null;
        Report();
    }

    // ---------- helpers ----------

    static void EnsureCollider<T>(GameObject go) where T : Collider
    {
        if (go.GetComponent<Collider>() != null) return;
        var col = go.AddComponent<T>();
        if (col is MeshCollider mesh)
        {
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) mesh.sharedMesh = filter.sharedMesh;
        }
    }

    GameObject Part(string name, Mesh mesh, Vector3 pos, Vector3 scale,
                    string tex, Color c, Vector2 tiling,
                    NZMatKind kind = NZMatKind.Diffuse, Transform parent = null,
                    bool merge = true, Quaternion? rot = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent ? parent : transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, tex, c, tiling, kind);
        if (merge && rend.sharedMaterial != null)
            mergeable.Add((mesh, go.transform.localToWorldMatrix, rend.sharedMaterial, rend));
        return go;
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, string tex, Color c,
                   float tile = 1f, Transform parent = null, bool collider = true,
                   Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent ? parent : transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        var tiling = new Vector2(Mathf.Max(1f, size.x * tile), Mathf.Max(1f, size.y * tile));
        NZoneMaterials.Apply(go, tex, c, tiling);
        if (collider) EnsureCollider<BoxCollider>(go);
        else { var col = go.GetComponent<Collider>(); if (col) Destroy(col); }
        var rend = go.GetComponent<MeshRenderer>();
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        if (rend.sharedMaterial != null)
            mergeable.Add((mesh, go.transform.localToWorldMatrix, rend.sharedMaterial, rend));
        return go;
    }

    void RefreshMerge(GameObject go)
    {
        if (mergeable.Count == 0) return;
        mergeable[mergeable.Count - 1] =
            (go.GetComponent<MeshFilter>().sharedMesh,
             go.transform.localToWorldMatrix,
             go.GetComponent<Renderer>().sharedMaterial,
             go.GetComponent<Renderer>());
    }

    void Blob(Vector3 pos, float size, float alpha = 0.35f, Transform parent = null)
    {
        Part("BlobShadow", MeshGen.Quad(size, size), pos + Vector3.up * 0.03f,
             Vector3.one, "blobShadow", new Color(0, 0, 0, alpha), Vector2.one,
             NZMatKind.Transparent, parent, true, Quaternion.Euler(90f, 0, 0));
    }

    // Merge all static parts sharing a material into one mesh each.
    // Original renderers are disabled; colliders stay where they are.
    void MergeStatic()
    {
        var byMat = new Dictionary<Material, List<CombineInstance>>();
        foreach (var (mesh, matrix, mat, rend) in mergeable)
        {
            if (!byMat.TryGetValue(mat, out var list))
                byMat[mat] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = mesh, transform = matrix });
            rend.enabled = false;
        }
        int i = 0;
        foreach (var kv in byMat)
        {
            var go = new GameObject("MergedStatic_" + (i++));
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            var combined = new Mesh { name = "MergedStatic" };
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(kv.Value.ToArray(), true, true);
            mf.sharedMesh = combined;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = kv.Key;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        mergeable.Clear();
        Debug.Log($"[Map] merged static geometry into {i} draw calls");
    }

    // ---------- sections ----------

    void BuildSky()
    {
        var sky = Part("SkyDome", MeshGen.Sphere(480f, 24, 12), Vector3.zero,
             Vector3.one, "sky", Color.white, Vector2.one, NZMatKind.Sky,
             null, false);
        sky.GetComponent<Renderer>().enabled = true;
        // Sun glow billboard-ish quad high in the sun direction.
        var sun = Part("SunGlow", MeshGen.Quad(90f, 90f),
             new Vector3(190f, 330f, 150f), Vector3.one, "sunGlow",
             new Color(1f, 0.95f, 0.8f, 0.95f), Vector2.one,
             NZMatKind.Transparent, null, false);
        sun.transform.LookAt(Vector3.zero);
    }

    void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(transform, false);
        ground.transform.localScale = new Vector3(mapSize / 10f, 1f, mapSize / 10f);
        // Grass texture tiled every ~4 m.
        NZoneMaterials.Apply(ground, "grass", Color.white, new Vector2(100f, 100f));
        EnsureCollider<MeshCollider>(ground);
    }

    void BuildPaths()
    {
        // Dirt paths: spawn -> village -> market, village -> hill.
        Path(new Vector3(-80, 0.02f, -60), new Vector3(-10, 0.02f, -12), 3.2f);
        Path(new Vector3(0, 0.02f, -14), new Vector3(0, 0.02f, -112), 3.6f);
        Path(new Vector3(0, 0.02f, 14), new Vector3(0, 0.02f, 86), 3.6f);
        Path(new Vector3(14, 0.02f, 0), new Vector3(104, 0.02f, 0), 3f);
        Path(new Vector3(-14, 0.02f, 0), new Vector3(-108, 0.02f, 0), 3f);
        // Village plaza around the pond.
        Part("Plaza", MeshGen.TaperedCyl(20f, 20f, 0.05f, 28),
             new Vector3(0, 0.025f, 0), Vector3.one, "dirt", Color.white,
             new Vector2(10f, 10f));
    }

    void Path(Vector3 a, Vector3 b, float width)
    {
        Vector3 mid = (a + b) / 2f;
        float len = Vector3.Distance(a, b);
        float ang = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
        var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
        go.name = "DirtPath";
        go.transform.SetParent(transform, false);
        go.transform.localPosition = mid;
        go.transform.localRotation = Quaternion.Euler(0, ang, 0);
        go.transform.localScale = new Vector3(width / 10f, 1f, len / 10f);
        NZoneMaterials.Apply(go, "dirt", Color.white, new Vector2(1f, len / 3f));
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        var rend = go.GetComponent<MeshRenderer>();
        if (rend.sharedMaterial != null)
            mergeable.Add((go.GetComponent<MeshFilter>().sharedMesh,
                           go.transform.localToWorldMatrix, rend.sharedMaterial, rend));
    }

    void BuildPhnomHill()
    {
        // Stepped, textured hill north (0,0,120). NO temple (Lyly).
        var baseHill = Part("PhnomHillBase", MeshGen.TaperedCyl(38f, 26f, 9f, 24),
             new Vector3(0, 4.5f, 120), Vector3.one, "grass",
             new Color(0.92f, 0.98f, 0.88f), new Vector2(18f, 3f), NZMatKind.Diffuse, null, false);
        EnsureCollider<MeshCollider>(baseHill);
        var topHill = Part("PhnomHillTop", MeshGen.TaperedCyl(24f, 15f, 7f, 24),
             new Vector3(0, 12f, 120), Vector3.one, "grass",
             new Color(0.95f, 1f, 0.9f), new Vector2(12f, 3f), NZMatKind.Diffuse, null, false);
        EnsureCollider<MeshCollider>(topHill);
        // Rocky band + summit lookout platform (stone).
        Part("HillRockBand", MeshGen.TaperedCyl(27f, 24.5f, 2.2f, 24),
             new Vector3(0, 8.6f, 120), Vector3.one, "rock", Color.white,
             new Vector2(16f, 1f));
        Box("SummitLookout", new Vector3(0, 15.7f, 120), new Vector3(11, 0.5f, 9),
            "stone", Color.white, 0.5f);
        for (int i = 0; i < 16; i++)
            Box($"Stair{i}", new Vector3(0, 0.45f + i * 0.92f, 84f + i * 2.2f),
                new Vector3(4.5f, 0.5f, 1.6f), "stone", Color.white, 0.5f);
        // Trees + rocks on the hill.
        for (int i = 0; i < 14; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(20f, 33f);
            float y = Mathf.Lerp(9f, 1f, (r - 20f) / 13f);
            Broadleaf(new Vector3(Mathf.Cos(a) * r, y, 120 + Mathf.Sin(a) * r),
                      UnityEngine.Random.Range(0.8f, 1.2f));
        }
        for (int i = 0; i < 10; i++)
            Rock(new Vector3(UnityEngine.Random.Range(-34f, 34f), 0.4f,
                             120 + UnityEngine.Random.Range(-34f, 34f)),
                 UnityEngine.Random.Range(0.8f, 2.2f));
    }

    void BuildMarket()
    {
        string[] stalls = { "Psar_BanhChao", "Psar_Fruit", "Psar_Fish",
                            "Psar_Clothes", "Psar_Drinks", "Psar_Tools" };
        Color[] canopy = { new Color(0.85f, 0.3f, 0.25f), new Color(0.2f, 0.5f, 0.75f),
                           new Color(0.25f, 0.65f, 0.35f), new Color(0.9f, 0.6f, 0.15f),
                           new Color(0.6f, 0.3f, 0.7f), new Color(0.85f, 0.45f, 0.2f) };
        for (int i = 0; i < stalls.Length; i++)
        {
            float x = -27.5f + i * 11f;
            var stall = new GameObject(stalls[i]);
            stall.transform.SetParent(transform, false);
            stall.transform.localPosition = new Vector3(x, 0, -120);
            Box("Counter", new Vector3(0, 0.55f, 0), new Vector3(4.4f, 1.1f, 2f),
                "wood", Color.white, 0.5f, stall.transform);
            for (int px = -1; px <= 1; px += 2)
                for (int pz = -1; pz <= 1; pz += 2)
                    Box("Post", new Vector3(px * 2.4f, 1.5f, pz * 1.5f),
                        new Vector3(0.14f, 3f, 0.14f), "woodDark", Color.white, 1f,
                        stall.transform, false);
            var roof = Part("Canopy", MeshGen.Prism(5.6f, 1.1f, 3.8f),
                 new Vector3(0, 2.9f, 0), Vector3.one, "stripes", canopy[i],
                 new Vector2(3f, 1f), NZMatKind.Diffuse, stall.transform);
            EnsureCollider<BoxCollider>(roof);
            // Goods: crates + colourful produce piles.
            Box("Crate", new Vector3(-1.4f, 1.35f, 0.3f), new Vector3(0.9f, 0.5f, 0.9f),
                "crate", Color.white, 1f, stall.transform, false);
            Box("Crate", new Vector3(1.5f, 0.35f, 1.6f), new Vector3(0.8f, 0.7f, 0.8f),
                "crate", Color.white, 1f, stall.transform);
            for (int g = 0; g < 5; g++)
                Part("Goods", MeshGen.Sphere(0.16f, 10, 8),
                     new Vector3(0.4f + (g % 3) * 0.34f, 1.28f + (g / 3) * 0.22f, -0.2f),
                     Vector3.one, "fabric",
                     new Color(UnityEngine.Random.Range(0.6f, 1f),
                               UnityEngine.Random.Range(0.3f, 0.8f), 0.2f),
                     Vector2.one, NZMatKind.Diffuse, stall.transform);
            Blob(new Vector3(0, 0, 0), 7f, 0.3f, stall.transform);
        }
        // Market sign posts + barrels.
        for (int i = 0; i < 6; i++)
            Part("Barrel", MeshGen.TaperedCyl(0.42f, 0.38f, 0.95f, 12),
                 new Vector3(-32f + i * 13f, 0.48f, -113f), Vector3.one,
                 "woodDark", Color.white, new Vector2(3f, 1f));
    }

    void BuildRiceFields()
    {
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                var plot = Box($"RiceField_{r}_{c}",
                    new Vector3(112 + c * 23f, 0.12f, -42 + r * 26f),
                    new Vector3(19, 0.24f, 22), "rice", Color.white, 0.35f,
                    null, false);
                plot.GetComponent<Renderer>().enabled = true;
            }
        // Irrigation channels (water) between plots.
        Water(new Vector3(135, 0.06f, 0), new Vector3(4f, 0.1f, 108f));
        Water(new Vector3(112, 0.06f, 0), new Vector3(3f, 0.1f, 108f));
        // Scarecrow + hay bales.
        Box("ScarecrowPost", new Vector3(124, 1f, 6), new Vector3(0.12f, 2f, 0.12f),
            "woodDark", Color.white, 1f, null, false);
        Box("ScarecrowArms", new Vector3(124, 1.6f, 6), new Vector3(1.4f, 0.1f, 0.1f),
            "woodDark", Color.white, 1f, null, false);
        Part("ScarecrowHat", MeshGen.Cone(0.42f, 0.3f, 12),
             new Vector3(124, 2.15f, 6), Vector3.one, "thatch", Color.white, Vector2.one);
        for (int i = 0; i < 5; i++)
        {
            var bale = Part("HayBale", MeshGen.TaperedCyl(0.7f, 0.7f, 1.1f, 14),
                 new Vector3(104 + i * 14f, 0.7f, 58f), Vector3.one,
                 "thatch", new Color(1.05f, 0.95f, 0.7f), new Vector2(4f, 1f));
            bale.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            RefreshMerge(bale);
        }
    }

    void Water(Vector3 pos, Vector3 size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Water";
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        // Own material instance so the offset can scroll (not merged).
        var mat = new Material(NZoneMaterials.For("water", Color.white,
                        new Vector2(size.x / 4f, size.z / 4f)));
        go.GetComponent<Renderer>().sharedMaterial = mat;
        waterMats.Add(mat);
    }

    void BuildBeach()
    {
        var sand = Box("BeachSand", new Vector3(-142, 0.08f, 0),
            new Vector3(64, 0.16f, 210), "sand", Color.white, 0.25f, null, false);
        sand.GetComponent<Renderer>().enabled = true;
        Water(new Vector3(-188, 0.05f, 0), new Vector3(28f, 0.1f, 220f));
        for (int i = 0; i < 3; i++)
        {
            var hut = new GameObject($"FishingHut{i}");
            hut.transform.SetParent(transform, false);
            hut.transform.localPosition = new Vector3(-138, 0, -55 + i * 55f);
            hut.transform.localRotation = Quaternion.Euler(0, 90f, 0);
            House(hut.transform, 5f, 4f, "wallPlaster",
                  new Color(0.95f, 0.9f, 0.8f), "thatch", Color.white, false);
        }
        // Fishing boats on the sand.
        for (int i = 0; i < 3; i++)
        {
            var boat = new GameObject($"Boat{i}");
            boat.transform.SetParent(transform, false);
            boat.transform.localPosition = new Vector3(-160, 0.3f, -40 + i * 42f);
            boat.transform.localRotation = Quaternion.Euler(0, 20f + i * 35f, 4f);
            var hull = Part("Hull", MeshGen.Prism(1.6f, 0.8f, 5.5f),
                 new Vector3(0, 0.75f, 0), Vector3.one, "wood",
                 new Color(0.7f, 0.55f, 0.45f), new Vector2(2f, 1f),
                 NZMatKind.Diffuse, boat.transform);
            hull.transform.localRotation = Quaternion.Euler(180f, 0, 0);
            RefreshMerge(hull);
            Box("BoatBench", new Vector3(0, 0.55f, 0), new Vector3(1.3f, 0.1f, 0.4f),
                "woodDark", Color.white, 1f, boat.transform, false);
            Blob(new Vector3(0, -0.25f, 0), 6f, 0.3f, boat.transform);
        }
        for (int i = 0; i < 8; i++)
            Palm(new Vector3(UnityEngine.Random.Range(-165f, -118f), 0,
                             UnityEngine.Random.Range(-95f, 95f)),
                 UnityEngine.Random.Range(0.9f, 1.25f));
    }

    void BuildVillage(int startHouse, int houseCount)
    {
        Color[] walls = { new Color(1f, 0.95f, 0.85f), new Color(0.95f, 0.85f, 0.75f),
                          new Color(0.85f, 0.9f, 0.95f), new Color(1f, 0.9f, 0.8f) };
        for (int i = startHouse; i < startHouse + houseCount; i++)
        {
            float a = i * Mathf.PI * 2f / 8f + 0.39f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 46f, 0, Mathf.Sin(a) * 46f);
            var house = new GameObject($"StiltHouse{i}");
            house.transform.SetParent(transform, false);
            house.transform.localPosition = p;
            house.transform.localRotation =
                Quaternion.Euler(0, Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg, 0);
            bool tile = i % 2 == 0;
            House(house.transform, 6.5f, 5.5f,
                  i % 3 == 0 ? "wallPlaster" : "wood", walls[i % walls.Length],
                  tile ? "roofTile" : "thatch", Color.white, true);
        }
        if (startHouse + houseCount >= 8)
        {
            // Village pond with animated water + reeds.
            var pond = Part("VillagePond", MeshGen.TaperedCyl(11f, 11f, 0.14f, 28),
                 new Vector3(0, 0.07f, 0), Vector3.one, "water", Color.white,
                 new Vector2(6f, 6f), NZMatKind.Diffuse, null, false);
            var pondMat = new Material(pond.GetComponent<Renderer>().sharedMaterial);
            pond.GetComponent<Renderer>().sharedMaterial = pondMat;
            waterMats.Add(pondMat);
            for (int i = 0; i < 26; i++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                GrassTuft(new Vector3(Mathf.Cos(a) * 11.8f, 0, Mathf.Sin(a) * 11.8f), 1.3f);
            }
            // Well + fence ring segments.
            Part("Well", MeshGen.TaperedCyl(0.8f, 0.85f, 0.9f, 14),
                 new Vector3(16, 0.45f, -14), Vector3.one, "stone", Color.white,
                 new Vector2(4f, 1f));
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f;
                if (i % 5 == 4) continue; // gaps = gates
                var fence = Box("Fence", new Vector3(Mathf.Cos(a) * 34f, 0.5f,
                                Mathf.Sin(a) * 34f), new Vector3(3.4f, 1f, 0.12f),
                                "wood", Color.white, 0.8f, null, false);
                fence.transform.localRotation =
                    Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
                // Re-register with corrected rotation.
                RefreshMerge(fence);
            }
        }
    }

    // Khmer stilt house: stilts, walls, pitched roof, door, windows,
    // front stairs, blob shadow. Front faces +Z of the parent.
    void House(Transform parent, float w, float d, string wallTex, Color wallTint,
               string roofTex, Color roofTint, bool stilts)
    {
        float floorY = stilts ? 1.6f : 0.25f;
        if (stilts)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box("Stilt", new Vector3(sx * (w / 2f - 0.4f), floorY / 2f,
                        sz * (d / 2f - 0.4f)), new Vector3(0.28f, floorY, 0.28f),
                        "woodDark", Color.white, 1f, parent);
        Box("HouseBody", new Vector3(0, floorY + 1.35f, 0),
            new Vector3(w, 2.7f, d), wallTex, wallTint, 0.45f, parent);
        var roof = Part("HouseRoof", MeshGen.Prism(w + 1.4f, 1.9f, d + 1.4f),
             new Vector3(0, floorY + 2.7f, 0), Vector3.one, roofTex, roofTint,
             new Vector2(4f, 2f), NZMatKind.Diffuse, parent);
        EnsureCollider<BoxCollider>(roof);
        // Door + windows on the front face.
        Box("Door", new Vector3(0, floorY + 1.05f, d / 2f + 0.04f),
            new Vector3(0.95f, 2.1f, 0.08f), "woodDark", Color.white, 1f, parent, false);
        for (int s = -1; s <= 1; s += 2)
        {
            Box("WindowFrame", new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.03f),
                new Vector3(1.05f, 1.15f, 0.07f), "woodDark", Color.white, 1f, parent, false);
            Box("Window", new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.07f),
                new Vector3(0.9f, 1f, 0.05f), "glass", Color.white, 1f, parent, false);
            Box("SideWindow", new Vector3(s * (w / 2f + 0.04f), floorY + 1.7f, 0),
                new Vector3(0.07f, 1f, 0.95f), "glass", Color.white, 1f, parent, false);
        }
        if (stilts)
            for (int i = 0; i < 5; i++)
                Box("HouseStair", new Vector3(0, floorY - 0.16f - i * 0.32f,
                    d / 2f + 0.5f + i * 0.42f), new Vector3(1.3f, 0.12f, 0.45f),
                    "wood", Color.white, 1f, parent, i == 4);
        Blob(Vector3.zero, Mathf.Max(w, d) + 3.5f, 0.32f, parent);
    }

    // ---------- vegetation / props ----------

    void BuildVegetation(int batch, int batches)
    {
        // Deterministic scatter; avoid village plaza, market, rice,
        // beach water, hill footprint and the player spawn.
        int placed = 0, guard = 0;
        while (placed < 16 && guard++ < 300)
        {
            float x = UnityEngine.Random.Range(-175f, 175f);
            float z = UnityEngine.Random.Range(-175f, 175f);
            if (!ScatterOk(x, z)) continue;
            float pick = UnityEngine.Random.value;
            if (pick < 0.42f) Palm(new Vector3(x, 0, z), UnityEngine.Random.Range(0.85f, 1.3f));
            else if (pick < 0.75f) Broadleaf(new Vector3(x, 0, z), UnityEngine.Random.Range(0.8f, 1.35f));
            else if (pick < 0.88f) Rock(new Vector3(x, 0.3f, z), UnityEngine.Random.Range(0.7f, 2f));
            else Bush(new Vector3(x, 0, z), UnityEngine.Random.Range(0.9f, 1.6f));
            placed++;
        }
        for (int i = 0; i < 55; i++)
        {
            float x = UnityEngine.Random.Range(-175f, 175f);
            float z = UnityEngine.Random.Range(-175f, 175f);
            if (ScatterOk(x, z)) GrassTuft(new Vector3(x, 0, z),
                                           UnityEngine.Random.Range(0.8f, 1.5f));
        }
    }

    static bool ScatterOk(float x, float z)
    {
        if (Mathf.Sqrt(x * x + z * z) < 38f) return false;          // village
        if (Mathf.Abs(z + 120f) < 16f && Mathf.Abs(x) < 45f) return false; // market
        if (x > 96f && Mathf.Abs(z) < 62f) return false;            // rice
        if (x < -108f) return false;                                // beach/sea
        if (Mathf.Abs(z - 120f) < 42f && Mathf.Abs(x) < 42f) return false; // hill
        if (Vector2.Distance(new Vector2(x, z), new Vector2(-80, -60)) < 13f)
            return false;                                           // spawn
        return true;
    }

    void Palm(Vector3 pos, float s)
    {
        var palm = new GameObject("Palm");
        palm.transform.SetParent(transform, false);
        palm.transform.localPosition = pos;
        palm.transform.localRotation =
            Quaternion.Euler(UnityEngine.Random.Range(-4f, 4f),
                             UnityEngine.Random.Range(0f, 360f), 0);
        float lean = UnityEngine.Random.Range(-0.06f, 0.06f);
        Vector3 top = Vector3.zero;
        for (int i = 0; i < 3; i++)
        {
            top = new Vector3(lean * i * i, 2.1f + i * 2f, 0);
            var seg = Part("Trunk", MeshGen.TaperedCyl(0.24f - i * 0.04f,
                 0.20f - i * 0.04f, 2.2f, 9), top, Vector3.one * s,
                 "woodDark", new Color(0.85f, 0.78f, 0.7f), new Vector2(2f, 2f),
                 NZMatKind.Diffuse, palm.transform);
            seg.transform.localRotation = Quaternion.Euler(0, 0, lean * -40f);
            RefreshMerge(seg);
        }
        Vector3 crown = new Vector3(lean * 6f, 7.3f * s, 0);
        Part("Coconuts", MeshGen.Sphere(0.34f, 10, 8), crown + Vector3.down * 0.25f,
             Vector3.one, "fabric", new Color(0.45f, 0.55f, 0.25f), Vector2.one,
             NZMatKind.Diffuse, palm.transform);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * 360f + UnityEngine.Random.Range(-12f, 12f);
            float droop = UnityEngine.Random.Range(12f, 30f);
            // Two angled quads per frond (V cross-section) so the
            // crown reads as foliage from every angle, not a disc.
            for (int side = -1; side <= 1; side += 2)
            {
                var frond = Part("Frond", MeshGen.Quad(3.6f, 1.5f),
                     crown, Vector3.one * s, "frond", Color.white, Vector2.one,
                     NZMatKind.Cutout, palm.transform);
                frond.transform.localPosition = crown +
                    Quaternion.Euler(0, a, 0) * new Vector3(1.55f * s, 0.3f, 0);
                frond.transform.localRotation = Quaternion.Euler(0, a, 0) *
                    Quaternion.Euler(0, 0, -droop) *
                    Quaternion.Euler(side * 42f, 0, 0);
                RefreshMerge(frond);
            }
        }
        Blob(Vector3.zero, 4.5f * s, 0.3f, palm.transform);
        var trunkCol = Box("PalmCollider", new Vector3(0, 2f, 0),
            new Vector3(0.55f, 4f, 0.55f), "woodDark", Color.white, 1f,
            palm.transform);
        trunkCol.GetComponent<Renderer>().enabled = false;
        mergeable.RemoveAt(mergeable.Count - 1);
    }

    void Broadleaf(Vector3 pos, float s)
    {
        var tree = new GameObject("Tree");
        tree.transform.SetParent(transform, false);
        tree.transform.localPosition = pos;
        tree.transform.localRotation =
            Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
        Part("Trunk", MeshGen.TaperedCyl(0.30f, 0.18f, 3.2f, 10),
             new Vector3(0, 1.6f * s, 0), Vector3.one * s, "woodDark",
             Color.white, new Vector2(2f, 2f), NZMatKind.Diffuse, tree.transform);
        Color leafTint = new Color(UnityEngine.Random.Range(0.8f, 1.05f),
                                   UnityEngine.Random.Range(0.95f, 1.1f), 0.85f);
        Part("Canopy", MeshGen.Sphere(1.9f, 14, 10), new Vector3(0, 4.3f * s, 0),
             new Vector3(s, s * 0.85f, s), "leaf", leafTint, new Vector2(3f, 2f),
             NZMatKind.Diffuse, tree.transform);
        Part("Canopy2", MeshGen.Sphere(1.3f, 12, 9),
             new Vector3(1.1f * s, 3.6f * s, 0.4f * s), Vector3.one * s,
             "leaf", leafTint, new Vector2(2f, 2f), NZMatKind.Diffuse, tree.transform);
        Part("Canopy3", MeshGen.Sphere(1.15f, 12, 9),
             new Vector3(-1.05f * s, 3.8f * s, -0.3f * s), Vector3.one * s,
             "leaf", leafTint, new Vector2(2f, 2f), NZMatKind.Diffuse, tree.transform);
        Blob(Vector3.zero, 5.5f * s, 0.32f, tree.transform);
        var col = Box("TreeCollider", new Vector3(0, 1.8f, 0),
            new Vector3(0.7f, 3.6f, 0.7f), "woodDark", Color.white, 1f, tree.transform);
        col.GetComponent<Renderer>().enabled = false;
        mergeable.RemoveAt(mergeable.Count - 1);
    }

    void Rock(Vector3 pos, float s)
    {
        var rock = Part("Rock", MeshGen.Sphere(0.8f, 10, 8), pos,
             new Vector3(s, s * UnityEngine.Random.Range(0.55f, 0.8f), s * 0.85f),
             "rock", Color.white, new Vector2(2f, 1f));
        rock.transform.localRotation =
            Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
        RefreshMerge(rock);
        EnsureCollider<SphereCollider>(rock);
        Blob(pos, 2.2f * s, 0.3f);
    }

    void Bush(Vector3 pos, float s)
    {
        for (int i = 0; i < 2; i++)
        {
            var quad = Part("Bush", MeshGen.Quad(1.7f, 1.15f),
                 pos + Vector3.up * 0.55f * s, Vector3.one * s, "bush",
                 Color.white, Vector2.one, NZMatKind.Cutout);
            quad.transform.localRotation = Quaternion.Euler(0, i * 90f +
                UnityEngine.Random.Range(0f, 40f), 0);
            RefreshMerge(quad);
        }
        Blob(pos, 2f * s, 0.28f);
    }

    void GrassTuft(Vector3 pos, float s)
    {
        for (int i = 0; i < 2; i++)
        {
            var quad = Part("GrassTuft", MeshGen.Quad(0.85f, 0.6f),
                 pos + Vector3.up * 0.28f * s, Vector3.one * s, "grassTuft",
                 Color.white, Vector2.one, NZMatKind.Cutout);
            quad.transform.localRotation = Quaternion.Euler(0, i * 90f +
                UnityEngine.Random.Range(0f, 40f), 0);
            RefreshMerge(quad);
        }
    }
}
