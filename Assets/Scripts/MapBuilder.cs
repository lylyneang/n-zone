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
// blob shadows. v1.2.0: ground patches/path edges, foliage cards,
// house porches/props, distant hills + clouds, richer market/beach/
// rice/pond detail. v1.5.0 beauty: Box() top-face tiling fix (rice
// fields), single sky-shader sun (SunGlow quad removed), layered
// soft clouds, triangular bunting pennants, dedicated vehicle
// glass, desaturated harmonious palettes, layered tree line.
// v1.10.0 MAP BEAUTY (Lyly: not visibly more beautiful): richer
// palette, denser vegetation, stronger grounding shadows, turquoise
// water, fuller canopies — same merged-draw-call structure.
// Static geometry is merged per material at the end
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
    Transform ambientMotes;
    float moteTime;
    int houseCounter;
    Mesh unitCube;
    // Small fixed palettes: material cache keys on colour+tiling, so
    // reusing a few tints keeps merged draw calls low.
    // v1.3.0 beauty pass: richer tropical greens, harmonious fabric
    // colours, warmer ground patches (still small fixed palettes so
    // merged draw calls stay low).
    // v1.5.0: pulled down/desaturated — v1.4 foliage read neon.
    static readonly Color[] LeafTints = { new Color(0.55f, 0.95f, 0.48f),
        new Color(0.78f, 1.02f, 0.52f), new Color(0.36f, 0.86f, 0.42f),
        new Color(0.62f, 0.98f, 0.44f), new Color(0.42f, 0.92f, 0.58f) };
    static readonly Color[] FabricTints = { new Color(0.88f, 0.32f, 0.26f),
        new Color(0.16f, 0.52f, 0.78f), new Color(0.98f, 0.72f, 0.20f),
        new Color(0.22f, 0.70f, 0.42f), new Color(0.96f, 0.90f, 0.80f) };
    static readonly Color[] PatchTints = { new Color(1.05f, 0.88f, 0.52f, 0.40f),
        new Color(0.82f, 0.60f, 0.36f, 0.36f), new Color(0.26f, 0.72f, 0.26f, 0.38f) };

    void Update()
    {
        // Gentle water movement: scroll the shared water texture.
        if (waterMats.Count > 0)
        {
            waterScroll += Time.deltaTime * 0.015f;
            foreach (var m in waterMats)
                m.mainTextureOffset = new Vector2(waterScroll, waterScroll * 0.6f);
        }
        // Drifting golden dust motes over the village/market: one
        // combined mesh, slow bob + rotation, no particles.
        if (ambientMotes != null)
        {
            moteTime += Time.deltaTime;
            ambientMotes.localPosition = new Vector3(
                Mathf.Sin(moteTime * 0.11f) * 1.6f,
                Mathf.Sin(moteTime * 0.23f) * 0.35f,
                Mathf.Cos(moteTime * 0.09f) * 1.6f);
            ambientMotes.localRotation =
                Quaternion.Euler(0f, moteTime * 0.55f, 0f);
        }
    }

    public void Build()
    {
        if (Built) return;
        Built = true;
        UnityEngine.Random.InitState(20261213);
        BuildSky(); BuildHorizon(); BuildGround(); BuildPaths();
        BuildGroundDetail(); BuildPhnomHill();
        BuildMarket(); BuildRiceFields(); BuildBeach();
        BuildVillage(0, 8); BuildVegetation(0, 4); BuildVehicles();
        BuildTwoStoryBuildings(); MergeStatic();
    }

    public IEnumerator BuildRoutine(Action<float> progress = null)
    {
        if (Built) { progress?.Invoke(1f); yield break; }
        Built = true;
        UnityEngine.Random.InitState(20261213);
        const int units = 18; // = number of Report() calls below
        int done = 0;
        void Report() => progress?.Invoke(++done / (float)units);

        BuildSky(); Report(); yield return null;
        BuildHorizon(); Report(); yield return null;
        BuildGround(); BuildPaths(); Report(); yield return null;
        BuildGroundDetail(); Report(); yield return null;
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
        BuildVehicles(); Report(); yield return null;
        BuildTwoStoryBuildings(); Report(); yield return null;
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
        // Tiling (v1.5.0 fix): a flat slab's visible face is its
        // TOP (x by z) — the old size.x/size.y tiling stretched
        // rice-field rows into corduroy stripes because size.y is
        // the 0.24 m slab thickness. Walls keep horizontal-extent
        // by height. One material tiling serves every face of the
        // cube, so this picks the dominant visible face.
        bool flatSlab = size.y <= size.x && size.y <= size.z;
        var tiling = flatSlab
            ? new Vector2(Mathf.Max(0.5f, size.x * tile),
                          Mathf.Max(0.5f, size.z * tile))
            : new Vector2(Mathf.Max(0.5f, Mathf.Max(size.x, size.z) * tile),
                          Mathf.Max(0.5f, size.y * tile));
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
        // Alpha boosted ~1.25x: the transparent shader's feather
        // curve (v1.5.0) softens mid-alpha, grounding must not fade.
        Part("BlobShadow", MeshGen.Quad(size, size), pos + Vector3.up * 0.03f,
             Vector3.one, "blobShadow",
             new Color(0, 0, 0, Mathf.Min(0.70f, alpha * 1.65f)), Vector2.one,
             NZMatKind.Transparent, parent, true, Quaternion.Euler(90f, 0, 0));
    }

    // New v1.2 textures with safe fallbacks if one is missing.
    static string TexOr(string name, string fallback) =>
        NZoneMaterials.Tex(name) != null ? name : fallback;

    Mesh UnitCube()
    {
        if (unitCube == null)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            unitCube = t.GetComponent<MeshFilter>().sharedMesh;
            Destroy(t);
        }
        return unitCube;
    }

    // Decorative box with FIXED tiling so props share materials
    // (Box() tiles by size, which would explode the material count).
    GameObject PropBox(string name, Vector3 pos, Vector3 size, string tex,
                       Color c, Transform parent = null, Quaternion? rot = null,
                       bool collider = false)
    {
        var go = Part(name, UnitCube(), pos, size, tex, c, Vector2.one,
                      NZMatKind.Diffuse, parent, true, rot);
        if (collider) EnsureCollider<BoxCollider>(go);
        return go;
    }

    // Flat ground decal quad (alpha patch / path edge / foam).
    GameObject Flat(string name, Vector3 pos, float w, float d, string tex,
                    Color c, float yaw = 0f,
                    NZMatKind kind = NZMatKind.Transparent,
                    Transform parent = null)
    {
        w = Mathf.Max(0.5f, Mathf.Round(w * 2f) / 2f);
        d = Mathf.Max(0.5f, Mathf.Round(d * 2f) / 2f);
        return Part(name, MeshGen.Quad(w, d), pos, Vector3.one, tex, c,
                    Vector2.one, kind, parent, true,
                    Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90f, 0, 0));
    }

    // Tapered beam between two points (branches, rails, braces, lines).
    void Beam(Vector3 a, Vector3 b, float r, string tex, Color c,
              Transform parent = null)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) return;
        float q = Mathf.Max(0.25f, Mathf.Round(len * 4f) / 4f);
        Part("Beam", MeshGen.TaperedCyl(r, r * 0.82f, q, 7), (a + b) / 2f,
             new Vector3(1f, len / q, 1f), tex, c, new Vector2(1f, 2f),
             NZMatKind.Diffuse, parent, true,
             Quaternion.FromToRotation(Vector3.up, d.normalized));
    }

    void Jar(Vector3 pos, float s, Transform parent = null)
    {
        Color clay = new Color(0.72f, 0.45f, 0.32f);
        Part("ClayJar", MeshGen.Sphere(0.32f, 10, 8), pos + Vector3.up * 0.3f * s,
             new Vector3(s, s * 1.05f, s), "fabric", clay, Vector2.one,
             NZMatKind.Diffuse, parent);
        Part("JarNeck", MeshGen.TaperedCyl(0.15f, 0.19f, 0.22f, 10),
             pos + Vector3.up * 0.66f * s, Vector3.one * s, "fabric", clay,
             Vector2.one, NZMatKind.Diffuse, parent);
    }

    void Basket(Vector3 pos, float s, Transform parent = null)
    {
        Part("Basket", MeshGen.TaperedCyl(0.3f, 0.42f, 0.45f, 11),
             pos + Vector3.up * 0.22f * s, Vector3.one * s, "thatch",
             new Color(0.95f, 0.85f, 0.65f), new Vector2(3f, 1f),
             NZMatKind.Diffuse, parent);
    }

    void Lantern(Vector3 pos, float s, Transform parent = null)
    {
        Part("LanternCap", MeshGen.Cone(0.2f, 0.16f, 10),
             pos + Vector3.up * 0.24f * s, Vector3.one * s, "woodDark",
             Color.white, Vector2.one, NZMatKind.Diffuse, parent);
        Part("LanternGlow", MeshGen.Sphere(0.19f, 10, 8), pos,
             new Vector3(s, s * 1.15f, s), "fabric",
             new Color(1f, 0.78f, 0.4f), Vector2.one,
             NZMatKind.Diffuse, parent);
    }

    void SignPost(Vector3 pos, float yaw, Transform parent = null)
    {
        var g = new GameObject("SignPost");
        g.transform.SetParent(parent ? parent : transform, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        PropBox("SignPole", new Vector3(0, 0.9f, 0), new Vector3(0.12f, 1.8f, 0.12f),
                "woodDark", Color.white, g.transform);
        PropBox("SignBoard", new Vector3(0.45f, 1.55f, 0), new Vector3(1.15f, 0.42f, 0.07f),
                "wood", new Color(0.9f, 0.8f, 0.65f), g.transform);
        PropBox("SignStripe", new Vector3(0.45f, 1.55f, 0.05f), new Vector3(0.95f, 0.14f, 0.03f),
                "fabric", FabricTints[1], g.transform);
    }

    // Alpha foliage cards clustered on a canopy surface, tilted
    // outward so the crown silhouette breaks up like real leaves.
    void FoliageCards(Vector3 centre, float radius, int count, float s,
                      Transform parent = null)
    {
        string tex = TexOr("foliageCard", "bush");
        for (int i = 0; i < count; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float e = UnityEngine.Random.Range(-0.45f, 0.85f);
            Vector3 off = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e),
                                      Mathf.Sin(a) * Mathf.Cos(e)) * radius;
            float cs = s * UnityEngine.Random.Range(0.75f, 1.2f);
            // Varied aspect per card so clusters do not stamp the
            // same rectangle silhouette around every crown.
            var card = Part("FoliageCard", MeshGen.Quad(2.3f, 1.7f),
                 centre + off,
                 new Vector3(cs, cs * UnityEngine.Random.Range(0.68f, 1.05f), cs),
                 tex,
                 LeafTints[UnityEngine.Random.Range(0, LeafTints.Length)],
                 Vector2.one, NZMatKind.Cutout, parent);
            card.transform.localRotation = Quaternion.Euler(
                UnityEngine.Random.Range(-38f, 38f),
                UnityEngine.Random.Range(0f, 360f),
                UnityEngine.Random.Range(-30f, 30f));
            RefreshMerge(card);
        }
    }

    void BananaPlant(Vector3 pos, float s, Transform parent = null)
    {
        var g = new GameObject("BananaPlant");
        g.transform.SetParent(parent ? parent : transform, false);
        g.transform.localPosition = pos;
        g.transform.localRotation =
            Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
        // Layered pseudostem: overlapping leaf sheaths, green-cream.
        for (int i = 0; i < 3; i++)
            Part("BananaTrunk", MeshGen.TaperedCyl(0.24f - i * 0.04f,
                 0.19f - i * 0.04f, 0.75f, 9),
                 new Vector3(0.03f * i, (0.36f + i * 0.62f) * s, 0),
                 Vector3.one * s, "fabric",
                 new Color(0.52f + i * 0.07f, 0.68f, 0.38f),
                 new Vector2(2f, 2f), NZMatKind.Diffuse, g.transform);
        Vector3 crown = new Vector3(0.08f, 2.05f * s, 0);
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * 360f + UnityEngine.Random.Range(-16f, 16f);
            float lift = i % 3 == 0 ? UnityEngine.Random.Range(28f, 44f)
                                     : UnityEngine.Random.Range(4f, 24f);
            var leaf = Part("BananaLeaf",
                 MeshGen.FrondStrip(3.1f, 1.15f, 0.30f), crown,
                 Vector3.one * s * UnityEngine.Random.Range(0.85f, 1.15f),
                 "frond", new Color(0.72f, 0.90f, 0.66f),
                 Vector2.one, NZMatKind.Cutout, g.transform);
            leaf.transform.localRotation = Quaternion.Euler(0, a, 0) *
                Quaternion.Euler(0, 0, lift);
            RefreshMerge(leaf);
        }
        // Hanging banana bunch.
        Part("BananaBunch", MeshGen.Cone(0.24f, 0.62f, 9),
             crown + new Vector3(0.34f * s, -0.55f * s, 0.12f * s),
             Vector3.one * s, "fabric", new Color(0.62f, 0.72f, 0.3f),
             Vector2.one, NZMatKind.Diffuse, g.transform, true,
             Quaternion.Euler(180f, 0, 0));
        Blob(Vector3.zero, 3.4f * s, 0.26f, g.transform);
    }

    void FlowerPatch(Vector3 pos, float s)
    {
        GrassTuft(pos, s, true);
        for (int i = 0; i < 5; i++)
            Part("Flower", MeshGen.Sphere(0.09f, 8, 6),
                 pos + new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f),
                                   0.42f * s,
                                   UnityEngine.Random.Range(-0.45f, 0.45f)),
                 Vector3.one, "fabric",
                 FabricTints[UnityEngine.Random.Range(0, 4)], Vector2.one);
    }

    void ReedCluster(Vector3 pos, float s)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector3 baseP = pos + new Vector3(
                UnityEngine.Random.Range(-0.35f, 0.35f), 0,
                UnityEngine.Random.Range(-0.35f, 0.35f));
            Vector3 tip = baseP + new Vector3(
                UnityEngine.Random.Range(-0.22f, 0.22f),
                UnityEngine.Random.Range(1.1f, 1.6f) * s,
                UnityEngine.Random.Range(-0.22f, 0.22f));
            Beam(baseP, tip, 0.035f, "fabric", new Color(0.4f, 0.65f, 0.35f));
            Part("ReedTip", MeshGen.TaperedCyl(0.06f, 0.045f, 0.34f, 7),
                 tip, Vector3.one, "fabric", new Color(0.5f, 0.38f, 0.25f),
                 Vector2.one);
        }
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    static bool NearPath(float x, float z, float clearance)
    {
        var p = new Vector2(x, z);
        return SegDist(p, new Vector2(-80, -60), new Vector2(-10, -12)) < clearance
            || SegDist(p, new Vector2(0, -14), new Vector2(0, -112)) < clearance
            || SegDist(p, new Vector2(0, 14), new Vector2(0, 86)) < clearance
            || SegDist(p, new Vector2(14, 0), new Vector2(104, 0)) < clearance
            || SegDist(p, new Vector2(-14, 0), new Vector2(-108, 0)) < clearance;
    }

    static bool NearHouse(float x, float z)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f + 0.39f;
            if (Vector2.Distance(new Vector2(x, z),
                    new Vector2(Mathf.Cos(a) * 46f, Mathf.Sin(a) * 46f)) < 7f)
                return true;
        }
        return false;
    }

    // Merge all static parts sharing a material into one mesh each.
    // Original renderers are disabled; colliders stay where they are.
    void MergeStatic()
    {
        var byMat = new Dictionary<Material, List<CombineInstance>>();
        // Vehicles MOVE (drivable): merging them into the static
        // world mesh left the car picture parked while the
        // invisible collider drove away (found 2027-01-01 car
        // video). Merge per vehicle instead, as a child of the
        // vehicle root, so the picture drives with it. Wheels
        // stay unmerged so they can spin.
        // One renderer per vehicle (submesh per material, wheels
        // included: separate wheel renderers blew the draw-call
        // budget, and a dark tyre's spin is barely visible).
        var byVehicle = new Dictionary<Transform,
            Dictionary<Material, List<CombineInstance>>>();
        foreach (var (mesh, matrix, mat, rend) in mergeable)
        {
            var parent = rend.transform.parent;
            bool vehiclePart = parent != null &&
                parent.name.StartsWith("Vehicle_");
            if (vehiclePart)
            {
                if (!byVehicle.TryGetValue(parent, out var byMatV))
                    byVehicle[parent] = byMatV =
                        new Dictionary<Material, List<CombineInstance>>();
                if (!byMatV.TryGetValue(mat, out var vlist))
                    byMatV[mat] = vlist = new List<CombineInstance>();
                vlist.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = parent.worldToLocalMatrix * matrix
                });
                rend.enabled = false;
                continue;
            }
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
        int vi = 0;
        foreach (var kv in byVehicle)
        {
            var go = new GameObject("MergedVehicle_" + (vi++));
            go.transform.SetParent(kv.Key, false);
            var mf = go.AddComponent<MeshFilter>();
            var subMeshes = new List<CombineInstance>();
            var mats = new List<Material>();
            foreach (var mkv in kv.Value)
            {
                var sub = new Mesh { name = "VehicleSub" };
                sub.indexFormat =
                    UnityEngine.Rendering.IndexFormat.UInt32;
                sub.CombineMeshes(mkv.Value.ToArray(), true, true);
                subMeshes.Add(new CombineInstance
                    { mesh = sub, transform = Matrix4x4.identity });
                mats.Add(mkv.Key);
            }
            var combined = new Mesh { name = "MergedVehicle" };
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(subMeshes.ToArray(), false, false);
            mf.sharedMesh = combined;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterials = mats.ToArray();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        mergeable.Clear();
        Debug.Log($"[Map] merged static geometry into {i} draw calls" +
                  $" + {vi} vehicle meshes");
    }

    // ---------- sections ----------

    void BuildSky()
    {
        var sky = Part("SkyDome", MeshGen.Sphere(480f, 24, 12), Vector3.zero,
             Vector3.one, "sky", Color.white, Vector2.one, NZMatKind.Sky,
             null, false);
        sky.GetComponent<Renderer>().enabled = true;
        // v1.5.0: NO SunGlow quad here. The sky shader already
        // draws the sun disc+halo in the same direction; the quad
        // doubled it into two overlapping suns. One coherent sun
        // now lives in NZoneSky.shader only. (sunGlow texture is
        // still used for motes/weapon FX/lobby by other systems.)
        // Cloud billboards inside the dome (merged, 3 shared
        // tints). Layered: a main puff plus a smaller offset wisp
        // for most clouds, varied aspect + slight roll, lower
        // alpha — v1.4 clouds read as flat-bottom rectangles.
        string cloudTex = TexOr("cloud", "blobShadow");
        Color[] cloudTints = { new Color(1.06f, 1.02f, 0.98f, 0.42f),
            new Color(1.05f, 0.98f, 0.92f, 0.55f), new Color(0.98f, 1.0f, 1.05f, 0.66f) };
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f + UnityEngine.Random.Range(-0.12f, 0.12f);
            float rad = UnityEngine.Random.Range(300f, 430f);
            float y = UnityEngine.Random.Range(140f, 240f);
            float w = Mathf.Round(UnityEngine.Random.Range(70f, 145f) / 5f) * 5f;
            var pos = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
            var cloud = Part("Cloud", MeshGen.Quad(w, w * 0.32f), pos,
                 new Vector3(1f, UnityEngine.Random.Range(0.78f, 1.3f), 1f),
                 cloudTex, cloudTints[i % 3], Vector2.one,
                 NZMatKind.Transparent);
            cloud.transform.LookAt(new Vector3(0, y * 0.62f, 0));
            cloud.transform.Rotate(0f, 0f,
                UnityEngine.Random.Range(-5f, 5f), Space.Self);
            RefreshMerge(cloud);
            if (i % 5 != 4) // offset wisp layer (same 3 materials)
            {
                float w2 = w * 0.55f;
                var wispPos = pos + new Vector3(
                    UnityEngine.Random.Range(-w * 0.34f, w * 0.34f),
                    UnityEngine.Random.Range(4f, 15f),
                    UnityEngine.Random.Range(-w * 0.2f, w * 0.2f));
                var wisp = Part("CloudWisp", MeshGen.Quad(w2, w2 * 0.32f),
                     wispPos,
                     new Vector3(1f, UnityEngine.Random.Range(0.65f, 1.0f), 1f),
                     cloudTex, cloudTints[(i + 1) % 3], Vector2.one,
                     NZMatKind.Transparent);
                wisp.transform.LookAt(new Vector3(0, y * 0.62f, 0));
                wisp.transform.Rotate(0f, 0f,
                    UnityEngine.Random.Range(-7f, 7f), Space.Self);
                RefreshMerge(wisp);
            }
        }
        // Distant birds: tiny dark V wings.
        for (int i = 0; i < 9; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float rad = UnityEngine.Random.Range(120f, 230f);
            var bp = new Vector3(Mathf.Cos(a) * rad,
                                 UnityEngine.Random.Range(58f, 92f),
                                 Mathf.Sin(a) * rad);
            float yaw = UnityEngine.Random.Range(0f, 360f);
            for (int side = -1; side <= 1; side += 2)
                PropBox("BirdWing", bp + Quaternion.Euler(0, yaw, 0) *
                        new Vector3(side * 0.85f, 0.18f, 0),
                        new Vector3(1.8f, 0.07f, 0.42f), "fabric",
                        new Color(0.16f, 0.16f, 0.2f), null,
                        Quaternion.Euler(0, yaw, side * 26f));
        }
    }

    // Distant tree-covered hills + tree line beyond the play area.
    // Decorative only: no colliders, merged into a few draw calls.
    void BuildHorizon()
    {
        string hillTex = TexOr("distantHill", "leaf");
        Color[] haze = { new Color(0.26f, 0.62f, 0.52f),
            new Color(0.18f, 0.54f, 0.50f), new Color(0.36f, 0.68f, 0.55f) };
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * Mathf.PI * 2f + 0.18f;
            if (Mathf.Cos(a) < -0.55f) continue; // open sea horizon west
            float rad = 335f + (i % 3) * 38f;
            float h = 30f + (i * 37) % 34;
            float r = 82f + (i * 53) % 62;
            // Flattened irregular dome, not a perfect cone: two
            // overlapping squashed spheres read as a hazy ridge.
            Part("DistantHill", MeshGen.Sphere(1f, 18, 10),
                 new Vector3(Mathf.Cos(a) * rad, -h * 0.28f, Mathf.Sin(a) * rad),
                 new Vector3(r, h, r * (0.62f + (i % 4) * 0.09f)),
                 hillTex, haze[i % 3], new Vector2(6f, 2f),
                 NZMatKind.Diffuse, null, true,
                 Quaternion.Euler(0, i * 37f, 0));
            Part("DistantHill", MeshGen.Sphere(1f, 16, 9),
                 new Vector3(Mathf.Cos(a) * rad - Mathf.Sin(a) * r * 0.45f,
                             -h * 0.34f,
                             Mathf.Sin(a) * rad + Mathf.Cos(a) * r * 0.45f),
                 new Vector3(r * 0.62f, h * 0.72f, r * 0.5f),
                 hillTex, haze[(i + 1) % 3], new Vector2(5f, 2f),
                 NZMatKind.Diffuse, null, true,
                 Quaternion.Euler(0, i * 53f + 20f, 0));
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f + 0.42f;
            if (Mathf.Cos(a) < -0.62f) continue; // keep the sea horizon open
            float h = 24f + (i * 29) % 16;
            Part("DistantRidge", MeshGen.Sphere(1f, 18, 10),
                 new Vector3(Mathf.Cos(a) * 288f, -h * 0.30f, Mathf.Sin(a) * 288f),
                 new Vector3(96f, h, 52f), hillTex, haze[(i + 1) % 3],
                 new Vector2(8f, 2f), NZMatKind.Diffuse, null, true,
                 Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
        }
        // Near tree line just outside the ground edge (not over the sea).
        for (int i = 0; i < 46; i++)
        {
            float a = i / 46f * Mathf.PI * 2f + UnityEngine.Random.Range(-0.04f, 0.04f);
            if (Mathf.Cos(a) < -0.52f) continue;
            float rad = UnityEngine.Random.Range(216f, 240f);
            float h = UnityEngine.Random.Range(9f, 15f);
            var tp = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
            Part("TreeLineTrunk", MeshGen.TaperedCyl(0.35f, 0.55f, h * 0.45f, 7),
                 tp + Vector3.up * (h * 0.22f - 2f), Vector3.one, "woodDark",
                 new Color(0.8f, 0.75f, 0.7f), Vector2.one);
            // Two overlapping offset masses (same shared material):
            // a single blob per tree read as a lollipop row.
            float cw = UnityEngine.Random.Range(4.5f, 7f);
            Part("TreeLine", MeshGen.CanopyBlob(i % 6),
                 tp + Vector3.up * (h * 0.62f - 2f),
                 new Vector3(cw, h * 0.40f, cw * 0.9f),
                 "leaf", new Color(0.34f, 0.78f, 0.40f),
                 new Vector2(3f, 2f));
            Part("TreeLine", MeshGen.CanopyBlob((i + 3) % 6),
                 tp + new Vector3(cw * 0.42f, h * 0.72f - 2f, cw * 0.2f),
                 new Vector3(cw * 0.68f, h * 0.32f, cw * 0.62f),
                 "leaf", new Color(0.34f, 0.78f, 0.40f),
                 new Vector2(3f, 2f));
        }
    }

    void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(transform, false);
        ground.transform.localScale = new Vector3(mapSize / 10f, 1f, mapSize / 10f);
        // Grass texture tiled every ~4 m.
        NZoneMaterials.Apply(ground, "grass", new Color(0.74f, 0.98f, 0.58f), new Vector2(100f, 100f));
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
             new Vector3(0, 0.025f, 0), Vector3.one, "dirt",
             new Color(1.0f, 0.88f, 0.70f),
             new Vector2(18f, 18f));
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
        // v1.2: worn centre, soft irregular edges, stones + tufts.
        Vector3 dir = (b - a).normalized;
        Vector3 perp = new Vector3(-dir.z, 0, dir.x);
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        string edgeTex = TexOr("pathEdge", "blobShadow");
        string patchTex = TexOr("groundPatch", "blobShadow");
        int segs = Mathf.Max(2, (int)(len / 7f));
        for (int i = 0; i < segs; i++)
        {
            Vector3 c = Vector3.Lerp(a, b, (i + 0.5f) / segs)
                        + perp * (Mathf.Sin(i * 2.7f + len) * 0.32f);
            Flat("PathWorn", c + Vector3.up * 0.05f, width * 1.15f, 7.6f,
                 TexOr("cloudShadow", patchTex),
                 new Color(0.62f, 0.48f, 0.32f, 0.30f), yaw);
            // Twin tyre/motorbike ruts worn into the dirt road.
            for (int rut = -1; rut <= 1; rut += 2)
                Flat("TyreTrack",
                     c + perp * (rut * width * 0.24f) + Vector3.up * 0.065f,
                     0.55f, 7.6f, patchTex,
                     new Color(0.36f, 0.27f, 0.19f, 0.32f), yaw);
            for (int side = -1; side <= 1; side += 2)
                // pathEdge tiles along u: length along u, dirt at v=0
                // toward the path, feathered grass at v=1 outward.
                Flat("PathEdge", c + perp * (side * (width / 2f + 0.55f))
                     + Vector3.up * 0.04f, 7.6f, 1.8f, edgeTex,
                     new Color(1f, 0.95f, 0.85f, 0.62f),
                     yaw + (side > 0 ? -90f : 90f));
            if (i % 2 == 0)
            {
                int side = i % 4 == 0 ? 1 : -1;
                Vector3 sp = c + perp * (side * (width / 2f + 1.05f));
                Part("PathStone", MeshGen.Sphere(0.3f, 8, 6),
                     sp + Vector3.up * 0.1f, new Vector3(1f, 0.55f, 0.8f),
                     "rock", Color.white, Vector2.one);
                Part("PathPebble", MeshGen.Sphere(0.17f, 8, 6),
                     sp + dir * 0.55f + Vector3.up * 0.06f,
                     new Vector3(1f, 0.55f, 0.85f), "rock",
                     new Color(0.9f, 0.88f, 0.85f), Vector2.one);
            }
            if (i % 3 == 1)
                GrassTuft(c + perp * ((i % 2 == 0 ? 1 : -1) * (width / 2f + 1.25f)),
                          UnityEngine.Random.Range(0.85f, 1.25f), true);
        }
    }

    // Scattered ground variation + plaza ring + spawn dressing.
    void BuildGroundDetail()
    {
        string patchTex = TexOr("groundPatch", "blobShadow");
        float[] heights = { 0.06f, 0.075f, 0.09f };
        int n = 0;
        void Patch(Vector3 p, float size)
        {
            Flat("GroundPatch", p + Vector3.up * heights[n % 3], size,
                 size * UnityEngine.Random.Range(0.65f, 1f), patchTex,
                 PatchTints[n % 3], UnityEngine.Random.Range(0f, 360f));
            n++;
        }
        // Along the paths (offset to the verges).
        Vector3[][] routes =
        {
            new[] { new Vector3(-80, 0, -60), new Vector3(-10, 0, -12) },
            new[] { new Vector3(0, 0, -14), new Vector3(0, 0, -112) },
            new[] { new Vector3(0, 0, 14), new Vector3(0, 0, 86) },
            new[] { new Vector3(14, 0, 0), new Vector3(104, 0, 0) },
            new[] { new Vector3(-14, 0, 0), new Vector3(-108, 0, 0) },
        };
        foreach (var route in routes)
            for (int i = 0; i < 11; i++)
            {
                Vector3 c = Vector3.Lerp(route[0], route[1],
                                         UnityEngine.Random.value);
                Vector3 d = (route[1] - route[0]).normalized;
                Vector3 perp = new Vector3(-d.z, 0, d.x);
                Patch(c + perp * UnityEngine.Random.Range(3.2f, 9f)
                      * (UnityEngine.Random.value < 0.5f ? 1 : -1),
                      UnityEngine.Random.Range(4.5f, 10f));
            }
        for (int i = 0; i < 38; i++) // village ring
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(23f, 64f);
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            if (!NearPath(x, z, 4f))
                Patch(new Vector3(x, 0, z), UnityEngine.Random.Range(4f, 9f));
        }
        for (int i = 0; i < 14; i++) // spawn clearing
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(4f, 17f);
            Patch(new Vector3(-80 + Mathf.Cos(a) * r, 0, -60 + Mathf.Sin(a) * r),
                  UnityEngine.Random.Range(3.5f, 8f));
        }
        for (int i = 0; i < 12; i++) // market front
            Patch(new Vector3(UnityEngine.Random.Range(-42f, 42f), 0,
                              UnityEngine.Random.Range(-106f, -94f)),
                  UnityEngine.Random.Range(4f, 9f));
        for (int i = 0; i < 42; i++) // general meadow
        {
            float x = UnityEngine.Random.Range(-108f, 100f);
            float z = UnityEngine.Random.Range(-170f, 170f);
            if (Mathf.Sqrt(x * x + z * z) < 24f || NearPath(x, z, 4f)) continue;
            if (Mathf.Abs(z - 120f) < 44f && Mathf.Abs(x) < 44f) continue;
            Patch(new Vector3(x, 0, z), UnityEngine.Random.Range(5f, 11f));
        }
        // Soft cloud shadows drifting over the meadow (static, subtle).
        if (NZoneMaterials.Tex("cloudShadow") != null)
            for (int i = 0; i < 6; i++)
                Flat("CloudShadow",
                     new Vector3(UnityEngine.Random.Range(-110f, 110f), 0.1f,
                                 UnityEngine.Random.Range(-140f, 140f)),
                     UnityEngine.Random.Range(42f, 68f),
                     UnityEngine.Random.Range(26f, 40f), "cloudShadow",
                     new Color(0.20f, 0.32f, 0.42f, 0.22f),
                     UnityEngine.Random.Range(0f, 360f));
        // Plaza edge ring of flat stones + inner worn ring.
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f;
            PropBox("PlazaStone",
                    new Vector3(Mathf.Cos(a) * 20.6f, 0.07f, Mathf.Sin(a) * 20.6f),
                    new Vector3(2.3f, 0.14f, 0.95f), "stone",
                    i % 2 == 0 ? Color.white : new Color(0.88f, 0.86f, 0.82f),
                    null, Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0));
        }
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            Flat("PlazaWear", new Vector3(Mathf.Cos(a) * 15.2f, 0.065f,
                                          Mathf.Sin(a) * 15.2f),
                 4.5f, 3f, patchTex, PatchTints[1], -a * Mathf.Rad2Deg);
        }
        // Spawn dressing at the clearing edge (centre stays clear).
        SignPost(new Vector3(-72.5f, 0, -52.5f), 35f);
        PropBox("SpawnCrate", new Vector3(-71.5f, 0.4f, -55f),
                new Vector3(0.85f, 0.8f, 0.85f), "crate", Color.white, null,
                Quaternion.Euler(0, 18f, 0), true);
        Jar(new Vector3(-70.6f, 0, -54.2f), 1.1f);
        Basket(new Vector3(-72.3f, 0, -53.6f), 1.1f);
        BuildFestivalDressing();
        BuildAmbientMotes();
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f + 0.3f;
            GrassTuft(new Vector3(-80 + Mathf.Cos(a) * 8.5f, 0,
                                  -60 + Mathf.Sin(a) * 8.5f), 1.2f, true);
        }
    }

    // Warm lanterns + colourful bunting (merged, shared fabric
    // tints): the village plaza and market path read as a living
    // Cambodian festival space, and the warm points of colour give
    // the eye somewhere to land in third-person view.
    void Lantern(Vector3 pos, Color glow)
    {
        PropBox("LanternPole", pos + Vector3.up * 1.5f,
                new Vector3(0.09f, 3f, 0.09f), "woodDark", Color.white);
        Part("Lantern", MeshGen.Sphere(0.24f, 10, 8),
             pos + Vector3.up * 3.05f, new Vector3(1f, 1.25f, 1f),
             "fabric", glow, Vector2.one);
        Part("LanternCap", MeshGen.Cone(0.30f, 0.22f, 10),
             pos + Vector3.up * 3.42f, Vector3.one, "thatch",
             new Color(1.05f, 0.9f, 0.65f), Vector2.one);
        Blob(pos, 1.1f, 0.22f);
    }

    void Bunting(Vector3 a, Vector3 b)
    {
        int flags = 9;
        for (int i = 0; i < flags; i++)
        {
            float t = (i + 0.5f) / flags;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.55f; // catenary sag
            float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            // Triangular cloth pennants (v1.5.0) instead of
            // rectangular slabs; same shared fabric materials.
            var flag = Part("BuntingFlag", MeshGen.Pennant(0.42f, 0.52f),
                    p + Vector3.up * 0.24f, Vector3.one, "fabric",
                    FabricTints[i % FabricTints.Length], Vector2.one,
                    NZMatKind.Diffuse, null, true,
                    Quaternion.Euler(0, yaw, (i % 2 == 0 ? 6f : -6f)));
            RefreshMerge(flag);
        }
        Beam(a, (a + b) / 2f + Vector3.down * 0.5f, 0.015f, "fabric",
             new Color(0.3f, 0.26f, 0.22f));
        Beam((a + b) / 2f + Vector3.down * 0.5f, b, 0.015f, "fabric",
             new Color(0.3f, 0.26f, 0.22f));
    }

    void BuildFestivalDressing()
    {
        Color[] glow = { new Color(1.15f, 0.72f, 0.30f),
                         new Color(1.10f, 0.42f, 0.30f),
                         new Color(1.12f, 0.88f, 0.42f) };
        var tops = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f + 0.39f;
            var pos = new Vector3(Mathf.Cos(a) * 17.5f, 0,
                                  Mathf.Sin(a) * 17.5f);
            Lantern(pos, glow[i % 3]);
            tops.Add(pos + Vector3.up * 3.3f);
        }
        for (int i = 0; i < tops.Count; i += 2)
            Bunting(tops[i], tops[(i + 1) % tops.Count]);
        // Lantern pairs + bunting down the market path.
        for (int i = 0; i < 4; i++)
        {
            float z = -34f - i * 20f;
            Lantern(new Vector3(-3.4f, 0, z), glow[i % 3]);
            Lantern(new Vector3(3.4f, 0, z), glow[(i + 1) % 3]);
            Bunting(new Vector3(-3.4f, 3.3f, z), new Vector3(3.4f, 3.3f, z));
        }
        // Market front bunting between stalls.
        for (int i = 0; i < 5; i++)
            Bunting(new Vector3(-27.5f + i * 11f + 2.4f, 3.6f, -116.5f),
                    new Vector3(-27.5f + (i + 1) * 11f - 2.4f, 3.6f, -116.5f));
    }


    void BuildAmbientMotes()
    {
        var parts = new List<CombineInstance>();
        var rng = new System.Random(20261214);
        for (int i = 0; i < 110; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float rad = 4f + (float)rng.NextDouble() * 42f;
            float y = 0.6f + (float)rng.NextDouble() * 3.4f;
            float sc = 0.035f + (float)rng.NextDouble() * 0.05f;
            parts.Add(new CombineInstance
            {
                mesh = MeshGen.Sphere(1f, 6, 5),
                transform = Matrix4x4.TRS(
                    new Vector3(Mathf.Cos(a) * rad, y,
                                Mathf.Sin(a) * rad - 18f),
                    Quaternion.identity, Vector3.one * sc),
            });
        }
        var mesh = new Mesh { name = "AmbientMotes" };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        var go = new GameObject("AmbientMotes");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        var mat = NZoneMaterials.For("sunGlow",
            new Color(1f, 0.80f, 0.46f, 0.55f), Vector2.one,
            NZMatKind.Transparent);
        if (mat != null) rend.sharedMaterial = mat;
        rend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ambientMotes = go.transform;
    }

    void BuildPhnomHill()
    {
        // Stepped, textured hill north (0,0,120). NO temple (Lyly).
        var baseHill = Part("PhnomHillBase", MeshGen.TaperedCyl(38f, 26f, 9f, 24),
             new Vector3(0, 4.5f, 120), Vector3.one, "grass",
             new Color(0.92f, 1.00f, 0.84f), new Vector2(18f, 3f), NZMatKind.Diffuse, null, false);
        EnsureCollider<MeshCollider>(baseHill);
        var topHill = Part("PhnomHillTop", MeshGen.TaperedCyl(24f, 15f, 7f, 24),
             new Vector3(0, 12f, 120), Vector3.one, "grass",
             new Color(0.95f, 1.02f, 0.86f), new Vector2(12f, 3f), NZMatKind.Diffuse, null, false);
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
        // v1.2 hill detail: switchback worn path, stair edging,
        // lookout railing + flag, pines, slope bushes/tufts/outcrops.
        string patchTex = TexOr("groundPatch", "blobShadow");
        for (int i = 0; i < 7; i++)
        {
            float x = (i % 2 == 0 ? -13f : 13f) * (1f - i * 0.07f);
            float z = 92f + i * 4.4f;
            Flat("HillSwitchback", new Vector3(x, HillY(x, z) + 0.22f, z),
                 17f, 2.4f, patchTex, new Color(0.78f, 0.66f, 0.5f, 0.65f),
                 i % 2 == 0 ? 68f : -68f);
        }
        for (int i = 0; i < 16; i++)
            for (int side = -1; side <= 1; side += 2)
                PropBox("StairEdge",
                        new Vector3(side * 2.55f, 0.55f + i * 0.92f, 84f + i * 2.2f),
                        new Vector3(0.5f, 0.55f, 1.5f), "stone",
                        new Color(0.9f, 0.88f, 0.84f));
        // Lookout railing (gap at the stair entry, south centre).
        Vector3[] railPts = { new Vector3(-5.2f, 0, -4.2f), new Vector3(-5.2f, 0, 4.2f),
            new Vector3(5.2f, 0, 4.2f), new Vector3(5.2f, 0, -4.2f),
            new Vector3(1.6f, 0, -4.2f) };
        for (int i = 0; i < railPts.Length; i++)
        {
            Vector3 a = railPts[i] + new Vector3(0, 15.95f, 120);
            Vector3 b = railPts[(i + 1) % railPts.Length] + new Vector3(0, 15.95f, 120);
            if (i == railPts.Length - 1) b = new Vector3(-1.6f, 15.95f, 115.8f);
            Beam(a + Vector3.up * 0.95f, b + Vector3.up * 0.95f, 0.06f,
                 "woodDark", Color.white);
            Beam(a + Vector3.up * 0.5f, b + Vector3.up * 0.5f, 0.045f,
                 "woodDark", Color.white);
            PropBox("RailPost", a + Vector3.up * 0.48f,
                    new Vector3(0.13f, 0.96f, 0.13f), "woodDark", Color.white);
        }
        PropBox("FlagPole", new Vector3(3.8f, 18.4f, 123.5f),
                new Vector3(0.12f, 5f, 0.12f), "woodDark", Color.white);
        PropBox("Flag", new Vector3(4.75f, 20.35f, 123.5f),
                new Vector3(1.8f, 1.05f, 0.05f), "fabric", FabricTints[1], null,
                Quaternion.Euler(0, 0, -4f));
        Lantern(new Vector3(-4.6f, 16.9f, 116.2f), 1.15f);
        Lantern(new Vector3(4.6f, 16.9f, 116.2f), 1.15f);
        SignPost(new Vector3(4.2f, 0, 81.5f), -25f);
        for (int i = 0; i < 7; i++) // pines for silhouette variety
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(21f, 32f);
            float x = Mathf.Cos(a) * r, z = 120 + Mathf.Sin(a) * r;
            if (Mathf.Abs(x) < 5f && z < 120f) continue;
            float y = HillY(x, z);
            Part("PineTrunk", MeshGen.TaperedCyl(0.2f, 0.13f, 1.6f, 8),
                 new Vector3(x, y + 0.8f, z), Vector3.one, "woodDark",
                 Color.white, new Vector2(2f, 1f));
            for (int tier = 0; tier < 3; tier++)
            {
                float tr = 1.85f - tier * 0.48f;
                var cone = Part("PineTier", MeshGen.CanopyBlob((i + tier) % 6),
                     new Vector3(x, y + 2.1f + tier * 1.25f, z),
                     new Vector3(tr, 1.15f, tr), "leaf",
                     LeafTints[2], new Vector2(3f, 2f));
                cone.transform.localRotation =
                    Quaternion.Euler(0, i * 47f + tier * 30f, 0);
                RefreshMerge(cone);
            }
            Blob(new Vector3(x, y + 0.05f, z), 4f, 0.3f);
        }
        for (int i = 0; i < 22; i++) // slope vegetation / exposed earth
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(18f, 36f);
            float x = Mathf.Cos(a) * r, z = 120 + Mathf.Sin(a) * r;
            if (Mathf.Abs(x) < 5f && z < 122f) continue;
            Flat("HillPatch", new Vector3(x, HillY(x, z) + 0.16f, z),
                 UnityEngine.Random.Range(4f, 8f),
                 UnityEngine.Random.Range(3f, 6f), patchTex,
                 i % 3 == 0 ? new Color(0.55f, 0.44f, 0.30f, 0.45f)
                            : new Color(0.30f, 0.58f, 0.28f, 0.42f),
                 UnityEngine.Random.Range(0f, 360f));
        }
        for (int i = 0; i < 34; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(17f, 36f);
            float x = Mathf.Cos(a) * r, z = 120 + Mathf.Sin(a) * r;
            if (Mathf.Abs(x) < 4.5f && z < 122f) continue; // keep stairs clear
            float y = HillY(x, z);
            if (i % 3 == 0) Bush(new Vector3(x, y, z),
                                 UnityEngine.Random.Range(0.9f, 1.4f));
            else GrassTuft(new Vector3(x, y, z),
                           UnityEngine.Random.Range(0.9f, 1.4f), true);
        }
        for (int i = 0; i < 18; i++) // embedded rock outcrops
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(24f, 35f);
            float x = Mathf.Cos(a) * r, z = 120 + Mathf.Sin(a) * r;
            var outcrop = Part("Outcrop", MeshGen.Sphere(1.5f, 10, 8),
                 new Vector3(x, HillY(x, z) + 0.25f, z),
                 new Vector3(1.35f, 0.48f, 0.95f), "rock",
                 new Color(0.78f, 0.72f, 0.66f),
                 new Vector2(2f, 1f));
            outcrop.transform.localRotation =
                Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
            RefreshMerge(outcrop);
        }
    }

    // Approximate hill surface height for decorative placement.
    static float HillY(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + (z - 120f) * (z - 120f));
        if (r >= 38f) return 0f;
        if (r > 26f) return (38f - r) / 12f * 9f;
        if (r > 15f) return 9f + (26f - r) / 11f * 6.5f;
        return 15.5f;
    }

    void BuildMarket()
    {
        string[] stalls = { "Psar_BanhChao", "Psar_Fruit", "Psar_Fish",
                            "Psar_Clothes", "Psar_Drinks", "Psar_Tools" };
        Color[] canopy = { new Color(0.98f, 0.26f, 0.20f), new Color(0.10f, 0.52f, 0.92f),
                           new Color(0.12f, 0.74f, 0.38f), new Color(1.05f, 0.68f, 0.12f),
                           new Color(0.58f, 0.30f, 0.86f), new Color(1.02f, 0.44f, 0.16f) };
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
                     Vector3.one, "fabric", FabricTints[(i + g) % 4],
                     Vector2.one, NZMatKind.Diffuse, stall.transform);
            // v1.2 stall dressing: awning flap, blank sign, baskets,
            // sacks, stool, hanging lanterns, stall-specific goods.
            PropBox("AwningFlap", new Vector3(0, 2.52f, 2.02f),
                    new Vector3(5.6f, 0.07f, 1.25f), "stripes", canopy[i],
                    stall.transform, Quaternion.Euler(34f, 0, 0));
            PropBox("StallSign", new Vector3(0, 2.32f, 1.66f),
                    new Vector3(2.3f, 0.55f, 0.08f), "wood",
                    new Color(0.92f, 0.82f, 0.66f), stall.transform);
            PropBox("StallSignStripe", new Vector3(0, 2.32f, 1.71f),
                    new Vector3(2f, 0.16f, 0.03f), "fabric", canopy[i],
                    stall.transform);
            Basket(new Vector3(-2.1f, 0, 1.7f), 1.25f, stall.transform);
            Basket(new Vector3(2.2f, 0, 1.55f), 1f, stall.transform);
            Jar(new Vector3(-2.75f, 0, 0.9f), 1.15f, stall.transform);
            for (int sk = 0; sk < 2; sk++)
                Part("Sack", MeshGen.Sphere(0.42f, 10, 8),
                     new Vector3(2.65f, 0.34f, -0.5f + sk * 0.85f),
                     new Vector3(1f, 0.82f, 1f), "fabric",
                     new Color(0.82f, 0.74f, 0.6f), Vector2.one,
                     NZMatKind.Diffuse, stall.transform);
            PropBox("Stool", new Vector3(-1.7f, 0.24f, 2.15f),
                    new Vector3(0.55f, 0.48f, 0.55f), "wood", Color.white,
                    stall.transform);
            for (int side = -1; side <= 1; side += 2)
            {
                Beam(new Vector3(side * 2.4f, 2.85f, 1.5f),
                     new Vector3(side * 2.4f, 2.45f, 1.62f), 0.025f,
                     "woodDark", Color.white, stall.transform);
                Lantern(new Vector3(side * 2.4f, 2.28f, 1.64f), 0.95f,
                        stall.transform);
            }
            if (i == 3) // clothes stall: hanging garments
                for (int cl = 0; cl < 4; cl++)
                    PropBox("Garment", new Vector3(-1.65f + cl * 1.1f, 1.72f, 1.28f),
                            new Vector3(0.72f, 1.05f, 0.05f), "fabric",
                            FabricTints[cl % 5], stall.transform,
                            Quaternion.Euler(0, cl * 7f - 10f, cl % 2 == 0 ? 3f : -3f));
            if (i == 2) // fish stall: wet sheen tray
                PropBox("FishTray", new Vector3(-0.9f, 1.16f, 0.25f),
                        new Vector3(1.7f, 0.09f, 1.1f), "vehicleGlass",
                        new Color(0.90f, 1f, 1.05f), stall.transform);
            if (i == 1) // fruit stall: extra baskets of produce
                for (int fb = 0; fb < 3; fb++)
                {
                    Basket(new Vector3(-1.5f + fb * 1.45f, 1.1f, 0.55f), 0.85f,
                           stall.transform);
                    Part("FruitPile", MeshGen.Sphere(0.3f, 10, 8),
                         new Vector3(-1.5f + fb * 1.45f, 1.52f, 0.55f),
                         new Vector3(1f, 0.62f, 1f), "fabric",
                         FabricTints[(fb + 2) % 4], Vector2.one,
                         NZMatKind.Diffuse, stall.transform);
                }
            Blob(new Vector3(0, 0, 0), 7f, 0.3f, stall.transform);
        }
        // Market sign posts + barrels.
        for (int i = 0; i < 6; i++)
            Part("Barrel", MeshGen.TaperedCyl(0.42f, 0.38f, 0.95f, 12),
                 new Vector3(-32f + i * 13f, 0.48f, -113f), Vector3.one,
                 "woodDark", Color.white, new Vector2(3f, 1f));
        // Lantern string across the market front + carts + bananas.
        PropBox("LanternPoleL", new Vector3(-35f, 2.1f, -108f),
                new Vector3(0.16f, 4.2f, 0.16f), "woodDark", Color.white);
        PropBox("LanternPoleR", new Vector3(35f, 2.1f, -108f),
                new Vector3(0.16f, 4.2f, 0.16f), "woodDark", Color.white);
        Vector3 prev = new Vector3(-35f, 4.15f, -108f);
        for (int i = 1; i <= 14; i++)
        {
            float t = i / 14f;
            var pt = new Vector3(Mathf.Lerp(-35f, 35f, t),
                                 4.15f - Mathf.Sin(t * Mathf.PI) * 0.85f, -108f);
            Beam(prev, pt, 0.028f, "woodDark", Color.white);
            if (i < 14)
                Lantern(pt + Vector3.down * 0.34f, 1f);
            prev = pt;
        }
        Cart(new Vector3(-39f, 0, -106f), 24f);
        Cart(new Vector3(39.5f, 0, -111f), -38f);
        SignPost(new Vector3(6.5f, 0, -104f), 180f);
        for (int i = 0; i < 4; i++)
            BananaPlant(new Vector3(-30f + i * 20f, 0, -128f), 1.15f);
        for (int i = 0; i < 5; i++)
            PropBox("MarketCrateStack",
                    new Vector3(-36f + i * 18f, 0.42f, -116.5f),
                    new Vector3(0.9f, 0.84f, 0.9f), "crate", Color.white, null,
                    Quaternion.Euler(0, i * 23f, 0), true);
    }

    void Cart(Vector3 pos, float yaw)
    {
        var g = new GameObject("Cart");
        g.transform.SetParent(transform, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        PropBox("CartBed", new Vector3(0, 0.85f, 0), new Vector3(1.7f, 0.14f, 2.5f),
                "wood", Color.white, g.transform, null, true);
        for (int side = -1; side <= 1; side += 2)
        {
            PropBox("CartRail", new Vector3(side * 0.82f, 1.18f, 0),
                    new Vector3(0.08f, 0.55f, 2.5f), "wood", Color.white,
                    g.transform);
            var wheel = Part("CartWheel", MeshGen.TaperedCyl(0.52f, 0.52f, 0.12f, 14),
                 new Vector3(side * 0.95f, 0.52f, -0.35f), Vector3.one,
                 "woodDark", Color.white, new Vector2(3f, 1f),
                 NZMatKind.Diffuse, g.transform);
            wheel.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            RefreshMerge(wheel);
            Beam(new Vector3(side * 0.55f, 0.8f, 1.2f),
                 new Vector3(side * 0.55f, 0.25f, 2.5f), 0.055f,
                 "woodDark", Color.white, g.transform);
        }
        PropBox("CartCrate", new Vector3(-0.35f, 1.3f, -0.5f),
                new Vector3(0.85f, 0.75f, 0.85f), "crate", Color.white,
                g.transform, Quaternion.Euler(0, 12f, 0));
        Basket(new Vector3(0.45f, 0.92f, 0.55f), 1.1f, g.transform);
        Part("CartSack", MeshGen.Sphere(0.45f, 10, 8),
             new Vector3(0.3f, 1.25f, -0.75f), new Vector3(1f, 0.8f, 1f),
             "fabric", new Color(0.82f, 0.74f, 0.6f), Vector2.one,
             NZMatKind.Diffuse, g.transform);
        Blob(Vector3.zero, 4.2f, 0.28f, g.transform);
    }

    void BuildRiceFields()
    {
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                // Two alternating plot tints (young vs mature
                // paddy) + the Box() top-face tiling fix: rows now
                // tile in x AND z instead of stretching in z.
                var plot = Box($"RiceField_{r}_{c}",
                    new Vector3(112 + c * 23f, 0.12f, -42 + r * 26f),
                    new Vector3(19, 0.24f, 22), "rice",
                    (r + c) % 2 == 0 ? new Color(0.42f, 0.92f, 0.40f)
                                     : new Color(0.62f, 1.0f, 0.44f), 0.35f,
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
        // v1.2: raised bunds around every plot + water sheen.
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                float cx = 112 + c * 23f, cz = -42 + r * 26f;
                Color bund = new Color(0.38f, 0.80f, 0.36f);
                Box("Bund", new Vector3(cx, 0.2f, cz - 11.2f),
                        new Vector3(19.8f, 0.42f, 0.85f), "grass", bund, 0.5f, null, false);
                Box("Bund", new Vector3(cx, 0.2f, cz + 11.2f),
                        new Vector3(19.8f, 0.42f, 0.85f), "grass", bund, 0.5f, null, false);
                Box("Bund", new Vector3(cx - 9.7f, 0.2f, cz),
                        new Vector3(0.85f, 0.42f, 22.4f), "grass", bund, 0.5f, null, false);
                Box("Bund", new Vector3(cx + 9.7f, 0.2f, cz),
                        new Vector3(0.85f, 0.42f, 22.4f), "grass", bund, 0.5f, null, false);
                if ((r + c) % 2 == 0)
                    Flat("RiceSheen", new Vector3(cx, 0.28f, cz), 13f, 7f,
                         TexOr("groundPatch", "blobShadow"),
                         new Color(0.80f, 0.95f, 1.05f, 0.34f),
                         UnityEngine.Random.Range(0f, 360f));
                GrassTuft(new Vector3(cx - 9.7f, 0.35f, cz - 11.2f), 1.05f, true);
                GrassTuft(new Vector3(cx + 9.7f, 0.35f, cz + 11.2f), 1.05f, true);
            }
        for (int i = 0; i < 9; i++)
        {
            ReedCluster(new Vector3(109.2f, 0, -48f + i * 12f), 0.95f);
            ReedCluster(new Vector3(138.2f, 0, -42f + i * 12f), 0.95f);
        }
        PropBox("ScarecrowShirt", new Vector3(124, 1.42f, 6),
                new Vector3(0.62f, 0.78f, 0.34f), "fabric", FabricTints[0]);
        for (int i = 0; i < 3; i++) // ducks on the channel
        {
            Vector3 dp = new Vector3(135 + (i - 1) * 0.9f, 0.24f, -18 + i * 15f);
            Part("Duck", MeshGen.Sphere(0.3f, 10, 8), dp,
                 new Vector3(0.85f, 0.7f, 1.15f), "fabric",
                 new Color(0.96f, 0.95f, 0.9f), Vector2.one);
            Part("DuckHead", MeshGen.Sphere(0.16f, 8, 6),
                 dp + new Vector3(0, 0.3f, 0.3f), Vector3.one, "fabric",
                 new Color(0.96f, 0.95f, 0.9f), Vector2.one);
        }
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
        var mat = new Material(NZoneMaterials.For("water",
                        new Color(0.10f, 0.62f, 0.82f),
                        new Vector2(size.x / 4f, size.z / 4f)));
        go.GetComponent<Renderer>().sharedMaterial = mat;
        waterMats.Add(mat);
    }

    void BuildBeach()
    {
        // Flat quad with true planar tiling (a scaled cube's top
        // face stretched the sand into corduroy stripes).
        Part("BeachSand", MeshGen.Quad(64f, 210f),
             new Vector3(-142f, 0.14f, 0f), Vector3.one, "sand",
             new Color(1.08f, 0.94f, 0.70f), new Vector2(14f, 46f),
             NZMatKind.Diffuse, null, true, Quaternion.Euler(-90f, 0f, 0f));
        Part("BeachWetBand", MeshGen.Quad(9f, 210f),
             new Vector3(-171f, 0.16f, 0f), Vector3.one, "sand",
             new Color(0.74f, 0.65f, 0.52f), new Vector2(3f, 46f),
             NZMatKind.Diffuse, null, true, Quaternion.Euler(-90f, 0f, 0f));
        Part("BeachFoam", MeshGen.Quad(2.2f, 210f),
             new Vector3(-175.2f, 0.18f, 0f), Vector3.one, "fabric",
             new Color(0.96f, 0.99f, 0.98f), new Vector2(1f, 60f),
             NZMatKind.Diffuse, null, true, Quaternion.Euler(-90f, 0f, 0f));
        Water(new Vector3(-188, 0.05f, 0), new Vector3(28f, 0.1f, 220f));
        for (int i = 0; i < 3; i++)
        {
            var hut = new GameObject($"FishingHut{i}");
            hut.transform.SetParent(transform, false);
            hut.transform.localPosition = new Vector3(-138, 0, -55 + i * 55f);
            hut.transform.localRotation = Quaternion.Euler(0, 90f, 0);
            House(hut.transform, 5f, 4f, "wallPlaster",
                  new Color(0.95f, 0.9f, 0.8f), "thatch",
                  new Color(1.04f, 0.94f, 0.76f), false);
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
            Beam(new Vector3(0, 0.8f, 0.6f), new Vector3(0, 3.4f, 0.6f),
                 0.07f, "woodDark", Color.white, boat.transform);
            PropBox("FurledSail", new Vector3(0, 2.5f, 0.72f),
                    new Vector3(0.16f, 1.7f, 0.3f), "fabric",
                    new Color(0.92f, 0.88f, 0.78f), boat.transform);
            PropBox("BoatStripe", new Vector3(0, 0.92f, 0),
                    new Vector3(1.68f, 0.16f, 5.0f), "fabric",
                    i % 2 == 0 ? new Color(0.16f, 0.52f, 0.78f)
                               : new Color(0.85f, 0.32f, 0.20f),
                    boat.transform);
            Beam(new Vector3(0, 3.35f, 0.6f), new Vector3(0, 0.95f, 2.55f),
                 0.025f, "fabric", new Color(0.72f, 0.66f, 0.55f),
                 boat.transform);
            Beam(new Vector3(0, 3.35f, 0.6f), new Vector3(0, 0.95f, -2.55f),
                 0.025f, "fabric", new Color(0.72f, 0.66f, 0.55f),
                 boat.transform);
            Basket(new Vector3(0.2f, 0.62f, -1.5f), 1f, boat.transform);
            Lantern(new Vector3(0, 1.25f, 2.45f), 0.9f, boat.transform);
            Blob(new Vector3(0, -0.25f, 0), 6f, 0.3f, boat.transform);
        }
        for (int i = 0; i < 14; i++)
            Palm(new Vector3(UnityEngine.Random.Range(-165f, -118f), 0,
                             UnityEngine.Random.Range(-95f, 95f)),
                 UnityEngine.Random.Range(0.9f, 1.25f));
        // v1.2: wet-sand band, foam edges, shells, driftwood, dune
        // grass, drying-net frames. Water itself stays unmerged.
        Box("WetSand", new Vector3(-167, 0.17f, 0), new Vector3(15, 0.06f, 210),
            "sand", new Color(0.8f, 0.7f, 0.56f), 0.25f, null, false);
        string foamTex = TexOr("groundPatch", "blobShadow");
        for (int i = 0; i < 15; i++)
        {
            float z = -98f + i * 14f;
            Flat("FoamEdge", new Vector3(-173.5f, 0.22f, z), 3.5f, 13.5f,
                 foamTex, new Color(1.05f, 1.05f, 1.02f, 0.72f), 0f);
            Flat("FoamLine", new Vector3(-180.5f, 0.14f, z + 7f), 2.5f, 13.5f,
                 foamTex, new Color(1.02f, 1.04f, 1.02f, 0.52f), 0f);
        }
        for (int i = 0; i < 30; i++)
            Part("Shell", MeshGen.Sphere(0.14f, 8, 6),
                 new Vector3(UnityEngine.Random.Range(-168f, -122f), 0.2f,
                             UnityEngine.Random.Range(-98f, 98f)),
                 new Vector3(1f, 0.45f, 0.8f), "fabric",
                 i % 3 == 0 ? new Color(0.95f, 0.85f, 0.8f)
                            : new Color(0.9f, 0.88f, 0.84f), Vector2.one);
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = new Vector3(UnityEngine.Random.Range(-158f, -130f), 0.28f,
                                    UnityEngine.Random.Range(-85f, 85f));
            Beam(a, a + new Vector3(UnityEngine.Random.Range(-1f, 1f), 0.12f,
                                    UnityEngine.Random.Range(2.2f, 3.6f)),
                 0.17f, "wood", new Color(0.78f, 0.72f, 0.64f));
        }
        for (int i = 0; i < 24; i++)
            GrassTuft(new Vector3(UnityEngine.Random.Range(-121f, -112f), 0.1f,
                                  UnityEngine.Random.Range(-100f, 100f)),
                      UnityEngine.Random.Range(0.9f, 1.35f), true);
        for (int i = 0; i < 3; i++) // net-drying frames near the huts
        {
            float z = -42f + i * 55f;
            PropBox("NetPost", new Vector3(-128f, 1f, z - 1.8f),
                    new Vector3(0.13f, 2f, 0.13f), "woodDark", Color.white);
            PropBox("NetPost", new Vector3(-128f, 1f, z + 1.8f),
                    new Vector3(0.13f, 2f, 0.13f), "woodDark", Color.white);
            PropBox("DryingNet", new Vector3(-128f, 1.25f, z),
                    new Vector3(0.05f, 1.35f, 3.5f), "fabric",
                    new Color(0.72f, 0.78f, 0.72f));
        }
    }

    void BuildVillage(int startHouse, int houseCount)
    {
        Color[] walls = { new Color(1.10f, 0.94f, 0.74f), new Color(1.06f, 0.82f, 0.62f),
                          new Color(0.78f, 0.90f, 1.04f), new Color(1.10f, 0.86f, 0.66f) };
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
                  tile ? "roofTile" : "thatch",
                  tile ? new Color(1.12f, 0.72f, 0.54f)
                       : new Color(1.10f, 0.92f, 0.62f), true);
        }
        if (startHouse + houseCount >= 8)
        {
            // Village pond with animated water + reeds.
            var pond = Part("VillagePond", MeshGen.TaperedCyl(11f, 11f, 0.14f, 28),
                 new Vector3(0, 0.07f, 0), Vector3.one, "water",
                 new Color(0.10f, 0.62f, 0.82f),
                 new Vector2(6f, 6f), NZMatKind.Diffuse, null, false);
            var pondMat = new Material(pond.GetComponent<Renderer>().sharedMaterial);
            pond.GetComponent<Renderer>().sharedMaterial = pondMat;
            waterMats.Add(pondMat);
            for (int i = 0; i < 26; i++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                GrassTuft(new Vector3(Mathf.Cos(a) * 11.8f, 0, Mathf.Sin(a) * 11.8f), 1.3f, true);
            }
            // v1.2 pond: foam rim, bank rocks, reeds, lily pads, dock.
            string foamTex = TexOr("groundPatch", "blobShadow");
            for (int i = 0; i < 20; i++)
            {
                float a = i / 20f * Mathf.PI * 2f;
                Flat("PondFoam", new Vector3(Mathf.Cos(a) * 10.55f, 0.17f,
                                             Mathf.Sin(a) * 10.55f),
                     3.4f, 1.1f, foamTex, new Color(1.04f, 1.04f, 1f, 0.55f),
                     -a * Mathf.Rad2Deg + 90f);
            }
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f + 0.17f;
                if (Mathf.Abs(Mathf.Sin(a)) < 0.14f && Mathf.Cos(a) > 0) continue; // dock gap
                Part("PondRock", MeshGen.Sphere(0.42f, 9, 7),
                     new Vector3(Mathf.Cos(a) * 11.55f, 0.14f,
                                 Mathf.Sin(a) * 11.55f),
                     new Vector3(1.15f, 0.6f, 0.9f), "rock", Color.white,
                     Vector2.one);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.45f;
                ReedCluster(new Vector3(Mathf.Cos(a) * 11.1f, 0.05f,
                                        Mathf.Sin(a) * 11.1f), 1.05f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float r = UnityEngine.Random.Range(2.5f, 8.5f);
                var padPos = new Vector3(Mathf.Cos(a) * r, 0.16f,
                                         Mathf.Sin(a) * r);
                Part("LilyPad", MeshGen.TaperedCyl(0.55f, 0.55f, 0.05f, 12),
                     padPos, Vector3.one, "leaf", LeafTints[2], Vector2.one);
                if (i % 3 == 0)
                    Part("LilyFlower", MeshGen.Sphere(0.17f, 8, 6),
                         padPos + Vector3.up * 0.14f, Vector3.one, "fabric",
                         new Color(0.95f, 0.62f, 0.78f), Vector2.one);
            }
            for (int i = 0; i < 6; i++) // east dock planks + posts
                PropBox("DockPlank", new Vector3(8.6f + i * 1.05f, 0.34f, 0),
                        new Vector3(0.95f, 0.11f, 2.1f), "wood", Color.white);
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                    PropBox("DockPost",
                            new Vector3(9f + i * 2.2f, 0.15f, side * 0.95f),
                            new Vector3(0.16f, 0.65f, 0.16f), "woodDark",
                            Color.white);
            Jar(new Vector3(14.6f, 0, 1.6f), 1.1f);
            Basket(new Vector3(14.6f, 0, -1.7f), 1.1f);
            // Well + fence ring segments.
            Part("Well", MeshGen.TaperedCyl(0.8f, 0.85f, 0.9f, 14),
                 new Vector3(16, 0.45f, -14), Vector3.one, "stone", Color.white,
                 new Vector2(4f, 1f));
            for (int side = -1; side <= 1; side += 2)
                PropBox("WellPost", new Vector3(16 + side * 0.95f, 1.05f, -14),
                        new Vector3(0.14f, 2.1f, 0.14f), "woodDark", Color.white);
            Part("WellRoof", MeshGen.Prism(2.7f, 0.75f, 2.1f),
                 new Vector3(16, 2.1f, -14), Vector3.one, "thatch", Color.white,
                 new Vector2(3f, 1f));
            Beam(new Vector3(16, 2.05f, -14), new Vector3(16, 1.25f, -14),
                 0.03f, "woodDark", Color.white);
            Part("WellBucket", MeshGen.TaperedCyl(0.2f, 0.26f, 0.36f, 10),
                 new Vector3(16, 1.05f, -14), Vector3.one, "woodDark",
                 Color.white, new Vector2(2f, 1f));
            Jar(new Vector3(17.4f, 0, -13.2f), 1.15f);
            // Lantern poles at plaza diagonals (off the paths).
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                var lp = new Vector3(Mathf.Cos(a) * 24.5f, 0, Mathf.Sin(a) * 24.5f);
                PropBox("LanternPole", lp + Vector3.up * 1.7f,
                        new Vector3(0.15f, 3.4f, 0.15f), "woodDark", Color.white,
                        null, null, true);
                Beam(lp + Vector3.up * 3.35f,
                     lp + new Vector3(-Mathf.Cos(a) * 1.1f, 3.35f,
                                      -Mathf.Sin(a) * 1.1f),
                     0.06f, "woodDark", Color.white);
                Lantern(lp + new Vector3(-Mathf.Cos(a) * 1.1f, 2.95f,
                                         -Mathf.Sin(a) * 1.1f), 1.2f);
                Blob(lp, 2.6f, 0.26f);
            }
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f;
                if (i % 5 == 4) continue; // gaps = gates
                if (i == 16) continue; // inside 2-story building (26,-18)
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
        int idx = houseCounter++;
        float floorY = stilts ? 1.6f : 0.25f;
        if (stilts)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box("Stilt", new Vector3(sx * (w / 2f - 0.4f), floorY / 2f,
                        sz * (d / 2f - 0.4f)), new Vector3(0.28f, floorY, 0.28f),
                        "woodDark", Color.white, 1f, parent);
        if (stilts) // diagonal braces between the stilts
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Beam(new Vector3(-w / 2f + 0.4f, 0.15f, sz * (d / 2f - 0.4f)),
                     new Vector3(w / 2f - 0.4f, floorY - 0.1f, sz * (d / 2f - 0.4f)),
                     0.07f, "woodDark", Color.white, parent);
                Beam(new Vector3(w / 2f - 0.4f, 0.15f, sz * (d / 2f - 0.4f)),
                     new Vector3(-w / 2f + 0.4f, floorY - 0.1f, sz * (d / 2f - 0.4f)),
                     0.07f, "woodDark", Color.white, parent);
            }
        Box("HouseBody", new Vector3(0, floorY + 1.35f, 0),
            new Vector3(w, 2.7f, d), wallTex, wallTint, 0.45f, parent);
        var roof = Part("HouseRoof", MeshGen.Prism(w + 1.4f, 1.9f, d + 1.4f),
             new Vector3(0, floorY + 2.7f, 0), Vector3.one, roofTex, roofTint,
             new Vector2(4f, 2f), NZMatKind.Diffuse, parent);
        EnsureCollider<BoxCollider>(roof);
        // Door + windows on the front face.
        Box("Door", new Vector3(0, floorY + 1.05f, d / 2f + 0.04f),
            new Vector3(0.95f, 2.1f, 0.08f), "woodDark", Color.white, 1f, parent, false);
        Color glassTint = idx % 3 == 0 ? new Color(1.15f, 0.88f, 0.50f) : new Color(0.72f, 0.88f, 1.05f);
        for (int s = -1; s <= 1; s += 2)
        {
            Box("WindowFrame", new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.03f),
                new Vector3(1.05f, 1.15f, 0.07f), "woodDark", Color.white, 1f, parent, false);
            Box("Window", new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.07f),
                new Vector3(0.9f, 1f, 0.05f), "glass", glassTint, 1f, parent, false);
            // Curtain half + open shutters.
            PropBox("Curtain", new Vector3(s * w * 0.3f - 0.22f, floorY + 1.72f,
                    d / 2f + 0.11f), new Vector3(0.42f, 0.96f, 0.03f),
                    "fabric", FabricTints[idx % 5], parent);
            for (int sh = -1; sh <= 1; sh += 2)
                PropBox("Shutter", new Vector3(s * w * 0.3f + sh * 0.72f,
                        floorY + 1.7f, d / 2f + 0.16f),
                        new Vector3(0.42f, 1.08f, 0.05f), "wood",
                        FabricTints[(idx + 2) % 5], parent,
                        Quaternion.Euler(0, sh * 28f, 0));
            Box("SideWindow", new Vector3(s * (w / 2f + 0.04f), floorY + 1.7f, 0),
                new Vector3(0.07f, 1f, 0.95f), "glass", glassTint, 1f, parent, false);
        }
        // Window cross-bars, door frame + handle, flower pots.
        for (int s = -1; s <= 1; s += 2)
        {
            PropBox("WindowMullionV",
                    new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.11f),
                    new Vector3(0.07f, 1.02f, 0.04f), "woodDark",
                    Color.white, parent);
            PropBox("WindowMullionH",
                    new Vector3(s * w * 0.3f, floorY + 1.7f, d / 2f + 0.11f),
                    new Vector3(0.92f, 0.07f, 0.04f), "woodDark",
                    Color.white, parent);
            Jar(new Vector3(s * w * 0.3f, floorY + 0.98f, d / 2f + 0.28f),
                0.55f, parent);
        }
        PropBox("DoorFrameTop", new Vector3(0, floorY + 2.14f, d / 2f + 0.09f),
                new Vector3(1.12f, 0.12f, 0.07f), "woodDark", Color.white,
                parent);
        var knob = Part("DoorKnob", MeshGen.Sphere(0.055f, 10, 8),
            new Vector3(0.34f, floorY + 1.05f, d / 2f + 0.14f),
            Vector3.one, "metal", new Color(0.85f, 0.72f, 0.35f),
            Vector2.one, NZMatKind.Diffuse, parent);
        // v1.2 house detail: gable infill, ridge/eave trim, wall-base
        // and under-eave shadow strips, porch with railing + lanterns.
        for (int gz = -1; gz <= 1; gz += 2)
            Part("Gable", MeshGen.Prism(w - 0.1f, 1.78f, 0.16f),
                 new Vector3(0, floorY + 2.68f, gz * (d / 2f + 0.72f)), // inset panel on roof gable end
                 Vector3.one, wallTex, wallTint, new Vector2(3f, 1f),
                 NZMatKind.Diffuse, parent);
        PropBox("RidgeBeam", new Vector3(0, floorY + 4.62f, 0),
                new Vector3(0.2f, 0.2f, d + 1.65f), "woodDark", Color.white, parent);
        for (int s = -1; s <= 1; s += 2)
            PropBox("EaveTrim", new Vector3(s * (w / 2f + 0.68f), floorY + 2.66f, 0),
                    new Vector3(0.13f, 0.26f, d + 1.45f), "woodDark",
                    Color.white, parent);
        PropBox("WallBaseAO", new Vector3(0, floorY + 0.2f, 0),
                new Vector3(w + 0.08f, 0.4f, d + 0.08f), "woodDark",
                new Color(0.42f, 0.36f, 0.3f), parent);
        PropBox("EaveShadow", new Vector3(0, floorY + 2.52f, 0),
                new Vector3(w + 0.08f, 0.3f, d + 0.08f), "woodDark",
                new Color(0.5f, 0.44f, 0.38f), parent);
        // Porch deck, posts, sloped porch roof, railing (gap at stairs).
        PropBox("PorchDeck", new Vector3(0, floorY - 0.04f, d / 2f + 0.85f),
                new Vector3(w * 0.86f, 0.16f, 1.8f), "wood", Color.white,
                parent, null, true);
        for (int s = -1; s <= 1; s += 2)
        {
            PropBox("PorchPost", new Vector3(s * (w * 0.4f), floorY / 2f + 1.21f,
                    d / 2f + 1.62f), new Vector3(0.16f, floorY + 2.42f, 0.16f),
                    "woodDark", Color.white, parent);
            Beam(new Vector3(s * 0.85f, floorY + 0.92f, d / 2f + 1.68f),
                 new Vector3(s * w * 0.4f, floorY + 0.92f, d / 2f + 1.68f),
                 0.055f, "woodDark", Color.white, parent);
            for (int bal = 0; bal < 3; bal++)
                PropBox("Baluster",
                        new Vector3(s * (1.25f + bal * 0.75f), floorY + 0.48f,
                                    d / 2f + 1.68f),
                        new Vector3(0.08f, 0.88f, 0.08f), "wood", Color.white,
                        parent);
            Beam(new Vector3(s * w * 0.4f, floorY + 2.32f, d / 2f + 1.62f),
                 new Vector3(s * w * 0.4f, floorY + 2.02f, d / 2f + 1.62f),
                 0.025f, "woodDark", Color.white, parent);
            Lantern(new Vector3(s * w * 0.4f, floorY + 1.88f, d / 2f + 1.62f),
                    0.95f, parent);
        }
        var porchRoof = Part("PorchRoof", MeshGen.Prism(w * 0.94f, 0.55f, 2.15f),
             new Vector3(0, floorY + 2.42f, d / 2f + 0.82f), Vector3.one,
             roofTex, roofTint, new Vector2(4f, 1f), NZMatKind.Diffuse, parent);
        EnsureCollider<BoxCollider>(porchRoof);
        if (stilts)
        {
            for (int i = 0; i < 5; i++)
                Box("HouseStair", new Vector3(0, floorY - 0.16f - i * 0.32f,
                    d / 2f + 0.5f + i * 0.42f), new Vector3(1.3f, 0.12f, 0.45f),
                    "wood", Color.white, 1f, parent, i == 4);
            for (int s = -1; s <= 1; s += 2)
            {
                Beam(new Vector3(s * 0.68f, floorY + 0.05f, d / 2f + 0.35f),
                     new Vector3(s * 0.68f, 0.12f, d / 2f + 2.45f),
                     0.07f, "woodDark", Color.white, parent); // stringer
                Beam(new Vector3(s * 0.72f, floorY + 0.95f, d / 2f + 0.4f),
                     new Vector3(s * 0.72f, 0.95f, d / 2f + 2.4f),
                     0.05f, "woodDark", Color.white, parent); // handrail
            }
        }
        else
            PropBox("DoorStep", new Vector3(0, 0.14f, d / 2f + 0.55f),
                    new Vector3(1.4f, 0.28f, 0.8f), "stone", Color.white,
                    parent, null, true);
        // Yard props (varied by house): jars, baskets, crates,
        // firewood, banana plant, fence with gate, clothesline.
        Jar(new Vector3(-w / 2f + 0.7f, 0, d / 2f + 2.3f), 1.2f, parent);
        Jar(new Vector3(-w / 2f + 1.45f, 0, d / 2f + 2.55f), 0.9f, parent);
        Basket(new Vector3(w / 2f - 0.8f, 0, d / 2f + 2.4f), 1.2f, parent);
        PropBox("YardCrate", new Vector3(w / 2f + 0.75f, 0.42f, d / 2f + 1.1f),
                new Vector3(0.88f, 0.84f, 0.88f), "crate", Color.white, parent,
                Quaternion.Euler(0, idx * 19f, 0), true);
        if (idx % 2 == 0) // firewood stack
            for (int log = 0; log < 6; log++)
            {
                var logGo = Part("Firewood",
                     MeshGen.TaperedCyl(0.13f, 0.13f, 1.05f, 8),
                     new Vector3(-w / 2f - 0.85f, 0.16f + (log / 3) * 0.27f,
                                 -0.7f + (log % 3) * 0.3f),
                     Vector3.one, "woodDark", Color.white, new Vector2(2f, 1f),
                     NZMatKind.Diffuse, parent);
                logGo.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                RefreshMerge(logGo);
            }
        BananaPlant(new Vector3(-w / 2f - 2.3f, 0, d / 2f - 0.8f), 1.1f, parent);
        if (stilts) // front fence with a gate gap at the stairs
        {
            for (int s = -1; s <= 1; s += 2)
            {
                PropBox("YardFence", new Vector3(s * (w / 4f + 1.05f), 0.48f,
                        d / 2f + 4.3f), new Vector3(w / 2f - 0.4f, 0.72f, 0.09f),
                        "wood", new Color(0.92f, 0.86f, 0.76f), parent);
                PropBox("GatePost", new Vector3(s * 0.95f, 0.62f, d / 2f + 4.3f),
                        new Vector3(0.16f, 1.24f, 0.16f), "woodDark",
                        Color.white, parent);
                Lantern(new Vector3(s * 0.95f, 1.42f, d / 2f + 4.3f), 0.85f,
                        parent);
            }
        }
        if (idx % 2 == 1) // clothesline to a yard pole
        {
            Vector3 poleTop = new Vector3(w / 2f + 3.1f, 2.25f, d / 2f + 3.2f);
            PropBox("ClothesPole", new Vector3(poleTop.x, 1.12f, poleTop.z),
                    new Vector3(0.13f, 2.25f, 0.13f), "woodDark", Color.white,
                    parent);
            Vector3 anchor = new Vector3(w * 0.4f, floorY + 2.25f, d / 2f + 1.62f);
            Beam(anchor, poleTop, 0.025f, "woodDark", Color.white, parent);
            for (int cl = 0; cl < 3; cl++)
            {
                Vector3 cp = Vector3.Lerp(anchor, poleTop, 0.3f + cl * 0.22f);
                PropBox("Cloth", cp + Vector3.down * 0.48f,
                        new Vector3(0.74f, 0.92f, 0.045f), "fabric",
                        FabricTints[(idx + cl) % 5], parent,
                        Quaternion.Euler(0, -32f, cl % 2 == 0 ? 3f : -3f));
            }
        }
        SignPost(new Vector3(1.9f, 0, d / 2f + 3.4f), idx * 13f, parent);
        Blob(Vector3.zero, Mathf.Max(w, d) + 3.5f, 0.32f, parent);
    }

    // ---------- vehicles (parked scenery / cover, original) ----------
    // Detailed original pickup / sedan / motorbike / tuk-tuk models
    // built from merged primitives with shared materials; one box
    // collider each so they work as cover. Not drivable this pass.
    void BuildVehicles()
    {
        Pickup(new Vector3(9f, 0f, -34f), 8f,
               new Color(0.22f, 0.44f, 0.68f));
        Sedan(new Vector3(-11f, 0f, -96f), -14f,
              new Color(0.68f, 0.26f, 0.21f));
        Pickup(new Vector3(38f, 0f, 7f), 96f,
               new Color(0.88f, 0.86f, 0.82f));
        Sedan(new Vector3(-52f, 0f, -7f), 84f,
              new Color(0.22f, 0.44f, 0.68f));
        TukTuk(new Vector3(14f, 0f, -108f), 22f,
               new Color(0.68f, 0.26f, 0.21f));
        Motorbike(new Vector3(-8f, 0f, 30f), 40f,
                  new Color(0.22f, 0.44f, 0.68f));
        Motorbike(new Vector3(24f, 0f, -118f), -30f,
                  new Color(0.68f, 0.26f, 0.21f));
        TukTuk(new Vector3(-118f, 0f, 16f), 105f,
               new Color(0.22f, 0.44f, 0.68f));
        // v1.11.0 more cars (Neang): new SUV + van shapes, new
        // colours, parked as cover near the 2-story building,
        // market road and north path — clear of spawns/paths.
        Suv(new Vector3(52f, 0f, -31f), -72f,
            new Color(0.10f, 0.55f, 0.55f));          // teal
        Sedan(new Vector3(73f, 0f, -50f), 18f,
              new Color(0.92f, 0.72f, 0.14f));        // yellow
        Van(new Vector3(-34f, 0f, -104f), 88f,
            new Color(0.30f, 0.62f, 0.30f));          // green
        Suv(new Vector3(16f, 0f, 58f), -8f,
            new Color(0.48f, 0.30f, 0.72f));          // purple
        Pickup(new Vector3(-64f, 0f, 34f), 122f,
               new Color(0.85f, 0.45f, 0.12f));       // orange
        // More motorbikes (Neang: drivable, bots ride too).
        Motorbike(new Vector3(-72f, 0f, -52f), 65f,
                  new Color(0.85f, 0.45f, 0.12f));
        Motorbike(new Vector3(30f, 0f, -88f), -95f,
                  new Color(0.16f, 0.62f, 0.42f));
        Motorbike(new Vector3(58f, 0f, 22f), 140f,
                  new Color(0.48f, 0.30f, 0.72f));
        Motorbike(new Vector3(-28f, 0f, 66f), 10f,
                  new Color(0.92f, 0.72f, 0.14f));
        // 2027-01-01 more cars (Neang: add cars to the game):
        // 8 extra drivable cars incl. new low Sports shape,
        // spread over plaza/market/hill/beach roads, clear of
        // spawns. Total 25 vehicles (19 cars + 6 motorbikes).
        Sports(new Vector3(-7f, 0f, -20f), -6f,
               new Color(0.82f, 0.12f, 0.16f));       // red
        Suv(new Vector3(88f, 0f, -18f), 78f,
            new Color(0.13f, 0.14f, 0.17f));          // black
        Sedan(new Vector3(-88f, 0f, 42f), -35f,
              new Color(0.92f, 0.92f, 0.90f));        // white
        Van(new Vector3(44f, 0f, 86f), 160f,
            new Color(0.16f, 0.34f, 0.78f));          // blue
        Pickup(new Vector3(-44f, 0f, -72f), 55f,
               new Color(0.18f, 0.52f, 0.26f));       // green
        Sports(new Vector3(96f, 0f, 48f), -115f,
               new Color(0.10f, 0.72f, 0.82f));       // cyan
        Sedan(new Vector3(-102f, 0f, -38f), 96f,
              new Color(0.85f, 0.30f, 0.62f));        // pink
        Suv(new Vector3(22f, 0f, -138f), 12f,
            new Color(0.90f, 0.48f, 0.10f));          // orange
    }

    // Low wide sports car: sloped nose, glass canopy, rear
    // spoiler, side skirts, big wheels. Drivable like the rest.
    void Sports(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Sports", pos, yaw,
            new Vector3(2.05f, 1.25f, 4.7f), new Vector3(0f, 0.63f, 0f));
        var t = v.transform;
        PropBox("SportsBody", new Vector3(0f, 0.52f, 0f),
                new Vector3(1.94f, 0.52f, 4.55f), "fabric", paint, t);
        PropBox("SportsNose", new Vector3(0f, 0.62f, 1.85f),
                new Vector3(1.82f, 0.34f, 1.15f), "fabric", paint, t,
                Quaternion.Euler(7f, 0f, 0f));
        PropBox("SportsCanopy", new Vector3(0f, 0.98f, -0.25f),
                new Vector3(1.52f, 0.46f, 2.05f), "vehicleGlass",
                new Color(0.16f, 0.22f, 0.30f), t);
        PropBox("SportsStripe", new Vector3(0f, 0.80f, 0.55f),
                new Vector3(0.42f, 0.05f, 3.4f), "fabric",
                new Color(0.08f, 0.09f, 0.11f), t);
        for (int s = -1; s <= 1; s += 2)
        {
            PropBox("SportsSkirt", new Vector3(s * 0.99f, 0.30f, 0f),
                    new Vector3(0.10f, 0.22f, 3.1f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            PropBox("SportsMirror", new Vector3(s * 1.04f, 0.96f, 0.72f),
                    new Vector3(0.08f, 0.18f, 0.26f), "fabric", paint, t);
            PropBox("SportsSpoilerPost",
                    new Vector3(s * 0.68f, 0.92f, -2.18f),
                    new Vector3(0.09f, 0.34f, 0.12f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            Wheel(t, new Vector3(s * 0.92f, 0.42f, 1.52f), 0.42f, 0.36f);
            Wheel(t, new Vector3(s * 0.92f, 0.44f, -1.52f), 0.44f, 0.40f);
            PropBox("Headlight", new Vector3(s * 0.62f, 0.66f, 2.30f),
                    new Vector3(0.50f, 0.16f, 0.07f), "vehicleGlass",
                    new Color(1.05f, 0.95f, 0.70f), t);
            PropBox("TailLight", new Vector3(s * 0.60f, 0.72f, -2.30f),
                    new Vector3(0.56f, 0.14f, 0.07f), "fabric",
                    new Color(0.90f, 0.10f, 0.12f), t);
        }
        PropBox("SportsSpoiler", new Vector3(0f, 1.12f, -2.22f),
                new Vector3(1.86f, 0.07f, 0.42f), "fabric",
                new Color(0.08f, 0.09f, 0.11f), t,
                Quaternion.Euler(-8f, 0f, 0f));
        PropBox("SportsGrille", new Vector3(0f, 0.44f, 2.30f),
                new Vector3(1.05f, 0.26f, 0.07f), "metal",
                new Color(0.10f, 0.11f, 0.13f), t);
    }

    void Suv(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Suv", pos, yaw,
            new Vector3(2.0f, 1.85f, 4.9f), new Vector3(0f, 0.93f, 0f));
        var t = v.transform;
        PropBox("SuvBody", new Vector3(0f, 0.78f, 0f),
                new Vector3(1.9f, 0.78f, 4.7f), "fabric", paint, t);
        PropBox("SuvCabin", new Vector3(0f, 1.42f, -0.25f),
                new Vector3(1.78f, 0.72f, 2.9f), "fabric", paint, t);
        VehicleGlass(t, new Vector3(0f, 1.48f, 1.22f),
                     new Vector3(1.58f, 0.58f, 0.06f),
                     Quaternion.Euler(-16f, 0f, 0f));
        VehicleGlass(t, new Vector3(0f, 1.48f, -1.72f),
                     new Vector3(1.58f, 0.54f, 0.06f),
                     Quaternion.Euler(10f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            VehicleGlass(t, new Vector3(s * 0.91f, 1.48f, -0.25f),
                         new Vector3(0.05f, 0.52f, 2.6f));
            PropBox("SuvMirror", new Vector3(s * 1.05f, 1.36f, 1.05f),
                    new Vector3(0.08f, 0.24f, 0.16f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            PropBox("SuvRoofRail", new Vector3(s * 0.72f, 1.84f, -0.25f),
                    new Vector3(0.07f, 0.07f, 2.7f), "metal",
                    new Color(0.58f, 0.61f, 0.65f), t);
            Wheel(t, new Vector3(s * 0.9f, 0.46f, 1.62f), 0.46f, 0.32f);
            Wheel(t, new Vector3(s * 0.9f, 0.46f, -1.62f), 0.46f, 0.32f);
            PropBox("Headlight", new Vector3(s * 0.64f, 0.92f, 2.37f),
                    new Vector3(0.44f, 0.22f, 0.07f), "vehicleGlass",
                    new Color(1.05f, 0.95f, 0.70f), t);
            PropBox("TailLight", new Vector3(s * 0.68f, 0.98f, -2.37f),
                    new Vector3(0.34f, 0.30f, 0.07f), "fabric",
                    new Color(0.85f, 0.14f, 0.10f), t);
        }
        PropBox("SuvGrille", new Vector3(0f, 0.82f, 2.37f),
                new Vector3(0.84f, 0.36f, 0.07f), "metal",
                new Color(0.16f, 0.17f, 0.19f), t);
        PropBox("SuvBumperF", new Vector3(0f, 0.46f, 2.42f),
                new Vector3(1.96f, 0.24f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("SuvBumperR", new Vector3(0f, 0.46f, -2.42f),
                new Vector3(1.96f, 0.24f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        // Spare wheel on the back door.
        var spare = Part("SuvSpare", MeshGen.TaperedCyl(0.42f, 0.42f, 0.22f, 16),
            new Vector3(0f, 1.05f, -2.52f), Vector3.one, "fabric",
            new Color(0.08f, 0.08f, 0.09f), Vector2.one,
            NZMatKind.Diffuse, t);
        spare.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        RefreshMerge(spare);
    }

    void Van(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Van", pos, yaw,
            new Vector3(2.0f, 2.15f, 5.3f), new Vector3(0f, 1.08f, 0f));
        var t = v.transform;
        PropBox("VanBody", new Vector3(0f, 1.22f, -0.35f),
                new Vector3(1.92f, 1.72f, 4.1f), "fabric", paint, t);
        PropBox("VanNose", new Vector3(0f, 0.82f, 2.05f),
                new Vector3(1.86f, 0.92f, 1.05f), "fabric", paint, t,
                Quaternion.Euler(-6f, 0f, 0f));
        VehicleGlass(t, new Vector3(0f, 1.62f, 1.78f),
                     new Vector3(1.64f, 0.72f, 0.06f),
                     Quaternion.Euler(-20f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            VehicleGlass(t, new Vector3(s * 0.98f, 1.58f, 1.15f),
                         new Vector3(0.05f, 0.58f, 1.0f));
            VehicleGlass(t, new Vector3(s * 0.98f, 1.58f, -0.55f),
                         new Vector3(0.05f, 0.58f, 1.5f));
            VehicleGlass(t, new Vector3(s * 0.98f, 1.58f, -1.95f),
                         new Vector3(0.05f, 0.58f, 0.9f));
            PropBox("VanMirror", new Vector3(s * 1.08f, 1.44f, 1.68f),
                    new Vector3(0.08f, 0.28f, 0.16f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            PropBox("VanStripe", new Vector3(s * 0.97f, 0.92f, -0.35f),
                    new Vector3(0.03f, 0.30f, 4.05f), "fabric",
                    new Color(0.96f, 0.90f, 0.80f), t);
            Wheel(t, new Vector3(s * 0.9f, 0.42f, 1.85f), 0.42f, 0.30f);
            Wheel(t, new Vector3(s * 0.9f, 0.42f, -1.85f), 0.42f, 0.30f);
            PropBox("Headlight", new Vector3(s * 0.64f, 0.88f, 2.60f),
                    new Vector3(0.44f, 0.24f, 0.07f), "vehicleGlass",
                    new Color(1.05f, 0.95f, 0.70f), t);
            PropBox("TailLight", new Vector3(s * 0.76f, 1.05f, -2.42f),
                    new Vector3(0.26f, 0.52f, 0.07f), "fabric",
                    new Color(0.85f, 0.14f, 0.10f), t);
        }
        PropBox("VanGrille", new Vector3(0f, 0.78f, 2.60f),
                new Vector3(0.80f, 0.32f, 0.07f), "metal",
                new Color(0.16f, 0.17f, 0.19f), t);
        PropBox("VanBumperF", new Vector3(0f, 0.44f, 2.64f),
                new Vector3(1.96f, 0.24f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("VanBumperR", new Vector3(0f, 0.44f, -2.48f),
                new Vector3(1.96f, 0.24f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
    }

    // ---------- 2-story building (enterable) ----------

    // Neang: "អគារ ២ជាន់" — real enterable 2-story buildings.
    // Ground + upper floor, interior stairs (riser 0.27 < stepOffset
    // 0.35), door + window openings on both floors, front balcony.
    // All walls/floors/stairs are Box() with colliders. Bots keep to
    // the open map (no navmesh).
    // 2026-12-27 Neang: "ដូចមិនឃើញអគារ ២ជាន់" — the only building
    // was at (64,-40), 145 m from spawn and off every path, so it
    // was never in frame. Keep it (bot cover/climb waypoints use
    // its coordinates) and add the SAME building beside the two
    // routes he walks: spawn->village path and market path view.
    void BuildTwoStoryBuildings()
    {
        BuildTwoStory("TwoStoryBuilding",
            new Vector3(64f, 0f, -40f), -90f);   // original, SE
        BuildTwoStory("TwoStoryBuildingSpawn",
            new Vector3(-38f, 0f, -46f), -34.4f); // by spawn path
        BuildTwoStory("TwoStoryBuildingMarket",
            new Vector3(26f, 0f, -18f), -90f);   // market-path view
    }

    void BuildTwoStory(string objName, Vector3 pos, float yaw)
    {
        var b = new GameObject(objName);
        b.transform.SetParent(transform, false);
        b.transform.localPosition = pos;
        b.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var t = b.transform;
        const float W = 12f, D = 9f, H = 3.2f, T = 0.3f; // width/depth/floor h/wall
        Color wall = new Color(1.08f, 0.92f, 0.72f);
        Color trim = new Color(0.62f, 0.30f, 0.20f);
        Blob(Vector3.zero, 17f, 0.30f, t);

        // Foundation + ground floor slab.
        Box("BldFoundation", new Vector3(0, 0.12f, 0),
            new Vector3(W + 1.2f, 0.24f, D + 1.2f), "stone", Color.white,
            0.5f, t);
        Box("BldFloor1", new Vector3(0, 0.27f, 0),
            new Vector3(W, 0.08f, D), "wood", Color.white, 0.5f, t);

        // Wall segment helper: solid box with collider.
        void Wall(Vector3 pos, Vector3 size) =>
            Box("BldWall", pos, size, "wallPlaster", wall, 0.45f, t);
        // Window: sill + lintel + glass + frame, opening w x 1.3.
        void Window(Vector3 c, bool alongX)
        {
            float w = 1.5f, sillY = c.y - 0.65f, topY = c.y + 0.65f;
            if (alongX)
            {
                Wall(new Vector3(c.x, sillY - 0.6f, c.z),
                     new Vector3(w, 1.2f, T));
                Wall(new Vector3(c.x, topY + 0.35f, c.z),
                     new Vector3(w, 0.7f, T));
                PropBox("BldGlass", c, new Vector3(w - 0.1f, 1.3f, 0.06f),
                        "vehicleGlass", new Color(0.90f, 1f, 1.05f), t);
                PropBox("BldWinFrame", new Vector3(c.x, c.y, c.z),
                        new Vector3(0.08f, 1.3f, 0.1f), "woodDark",
                        Color.white, t);
            }
            else
            {
                Wall(new Vector3(c.x, sillY - 0.6f, c.z),
                     new Vector3(T, 1.2f, w));
                Wall(new Vector3(c.x, topY + 0.35f, c.z),
                     new Vector3(T, 0.7f, w));
                PropBox("BldGlass", c, new Vector3(0.06f, 1.3f, w - 0.1f),
                        "vehicleGlass", new Color(0.90f, 1f, 1.05f), t);
                PropBox("BldWinFrame", new Vector3(c.x, c.y, c.z),
                        new Vector3(0.1f, 1.3f, 0.08f), "woodDark",
                        Color.white, t);
            }
        }

        for (int floor = 0; floor < 2; floor++)
        {
            float y0 = 0.3f + floor * H;         // floor base
            float yc = y0 + H / 2f;              // wall centre
            float winY = y0 + 1.85f;
            float fz = D / 2f - T / 2f, bz = -D / 2f + T / 2f;
            float lx = -W / 2f + T / 2f, rx = W / 2f - T / 2f;
            if (floor == 0)
            {
                // Front: door opening (x -3.4..-1.8) + 2 windows.
                Wall(new Vector3(-4.7f, yc, fz), new Vector3(2.6f, H, T));
                Wall(new Vector3(-2.6f, y0 + 2.85f, fz),
                     new Vector3(1.6f, 0.7f, T)); // door lintel
                Wall(new Vector3(-0.475f, yc, fz), new Vector3(2.65f, H, T));
                Window(new Vector3(1.6f, winY, fz), true);
                Wall(new Vector3(3.3f, yc, fz), new Vector3(1.9f, H, T));
                Window(new Vector3(5.0f, winY, fz), true);
                Wall(new Vector3(5.875f, yc, fz), new Vector3(0.25f, H, T));
            }
            else
            {
                // Front upper: balcony door (x -3.4..-1.8) + 2 windows.
                Wall(new Vector3(-4.7f, yc, fz), new Vector3(2.6f, H, T));
                Wall(new Vector3(-2.6f, y0 + 2.85f, fz),
                     new Vector3(1.6f, 0.7f, T));
                Wall(new Vector3(-0.475f, yc, fz), new Vector3(2.65f, H, T));
                Window(new Vector3(1.6f, winY, fz), true);
                Wall(new Vector3(3.3f, yc, fz), new Vector3(1.9f, H, T));
                Window(new Vector3(5.0f, winY, fz), true);
                Wall(new Vector3(5.875f, yc, fz), new Vector3(0.25f, H, T));
            }
            // Back: 3 windows.
            Wall(new Vector3(-4.575f, yc, bz), new Vector3(2.85f, H, T));
            Window(new Vector3(-2.4f, winY, bz), true);
            Wall(new Vector3(0f, yc, bz), new Vector3(3.3f, H, T));
            Window(new Vector3(2.4f, winY, bz), true);
            Wall(new Vector3(4.575f, yc, bz), new Vector3(2.85f, H, T));
            // Sides: 2 windows each.
            foreach (float sx in new[] { lx, rx })
            {
                Wall(new Vector3(sx, yc, -3.425f), new Vector3(T, H, 2.15f));
                Window(new Vector3(sx, winY, -1.6f), false);
                Wall(new Vector3(sx, yc, 0f), new Vector3(T, H, 1.7f));
                Window(new Vector3(sx, winY, 1.6f), false);
                Wall(new Vector3(sx, yc, 3.425f), new Vector3(T, H, 2.15f));
            }
            // Corner pillars + floor band trim.
            foreach (float px in new[] { -W / 2f, W / 2f })
                foreach (float pz in new[] { -D / 2f, D / 2f })
                    PropBox("BldPillar", new Vector3(px, yc, pz),
                            new Vector3(0.55f, H, 0.55f), "wallPlaster",
                            trim, t, null, true);
            PropBox("BldBand", new Vector3(0, y0 + H - 0.12f, fz + 0.06f),
                    new Vector3(W + 0.3f, 0.24f, 0.12f), "wallPlaster",
                    trim, t);
        }

        // Upper floor slab with stairwell opening along back wall
        // (stairs run x 4.6 -> 0.8 at z -3.4..-2.2).
        float fy = 0.3f + H;
        Box("BldFloor2", new Vector3(0, fy - 0.09f, 1.15f),
            new Vector3(W, 0.18f, D - 2.3f), "wood", Color.white, 0.5f, t);
        Box("BldFloor2Back", new Vector3(-2.9f, fy - 0.09f, -3.35f),
            new Vector3(6.2f, 0.18f, 2.3f), "wood", Color.white, 0.5f, t);
        // Stairs: 12 steps, riser 0.267, tread 0.34, width 1.2.
        for (int i = 0; i < 12; i++)
        {
            float sy = 0.3f + (i + 1) * (H / 12f);
            Box("BldStair", new Vector3(4.45f - i * 0.34f, sy - 0.09f, -2.85f),
                new Vector3(0.36f, 0.18f, 1.25f), "woodDark",
                Color.white, 1f, t);
        }
        // Stair railing (open side) + stairwell guard upstairs.
        for (int i = 0; i < 5; i++)
            PropBox("BldRailPost",
                    new Vector3(4.45f - i * 0.85f,
                                0.3f + (i * 2.5f + 1f) * (H / 12f) + 0.45f,
                                -2.18f),
                    new Vector3(0.07f, 0.95f, 0.07f), "woodDark",
                    Color.white, t);
        Beam(new Vector3(4.6f, 1.35f, -2.18f),
             new Vector3(0.9f, fy + 0.95f, -2.18f), 0.045f,
             "woodDark", Color.white, t);
        for (int i = 0; i < 6; i++)
            PropBox("BldGuardPost",
                    new Vector3(0.85f + i * 0.78f, fy + 0.48f, -2.18f),
                    new Vector3(0.07f, 0.96f, 0.07f), "woodDark",
                    Color.white, t, null, true);
        PropBox("BldGuardRail", new Vector3(2.8f, fy + 0.96f, -2.18f),
                new Vector3(4.1f, 0.08f, 0.08f), "woodDark",
                Color.white, t);

        // Front balcony (upper): slab, posts, railing.
        Box("BldBalcony", new Vector3(-2.6f, fy - 0.09f, D / 2f + 0.85f),
            new Vector3(4.4f, 0.18f, 1.7f), "wood", Color.white, 0.5f, t);
        foreach (float px in new[] { -4.6f, -0.6f })
            PropBox("BldBalconyPost",
                    new Vector3(px, fy / 2f, D / 2f + 1.55f),
                    new Vector3(0.18f, fy, 0.18f), "woodDark",
                    Color.white, t, null, true);
        PropBox("BldBalconyRail",
                new Vector3(-2.6f, fy + 0.95f, D / 2f + 1.62f),
                new Vector3(4.4f, 0.08f, 0.08f), "woodDark",
                Color.white, t, null, true);
        for (int i = 0; i < 9; i++)
            PropBox("BldBalconyBar",
                    new Vector3(-4.7f + i * 0.53f, fy + 0.48f,
                                D / 2f + 1.62f),
                    new Vector3(0.06f, 0.95f, 0.06f), "woodDark",
                    Color.white, t);
        foreach (float px in new[] { -4.78f, -0.42f })
            PropBox("BldBalconySideRail",
                    new Vector3(px, fy + 0.95f, D / 2f + 0.85f),
                    new Vector3(0.08f, 0.08f, 1.7f), "woodDark",
                    Color.white, t, null, true);

        // Roof: tile prism + ridge + gable infill.
        float ry = 0.3f + 2f * H;
        var roof = Part("BldRoof", MeshGen.Prism(W + 1.6f, 2.0f, D + 1.6f),
            new Vector3(0, ry, 0), Vector3.one, "roofTile",
            new Color(1.12f, 0.72f, 0.54f), new Vector2(6f, 2f),
            NZMatKind.Diffuse, t);
        EnsureCollider<BoxCollider>(roof);
        PropBox("BldRidge", new Vector3(0, ry + 2.02f, 0),
                new Vector3(0.3f, 0.14f, D + 1.7f), "roofTile",
                trim, t);
        foreach (float gz in new[] { D / 2f - 0.15f, -D / 2f + 0.15f })
        {
            var gable = Part("BldGable", MeshGen.Prism(W - 0.2f, 1.95f, 0.25f),
                new Vector3(0, ry, gz), Vector3.one, "wallPlaster", wall,
                new Vector2(4f, 1f), NZMatKind.Diffuse, t);
            EnsureCollider<BoxCollider>(gable);
        }

        // Door frame + open door leaf + porch step + lanterns.
        PropBox("BldDoorFrame", new Vector3(-3.45f, 1.5f, FrontZ()),
                new Vector3(0.14f, 2.5f, 0.4f), "woodDark", Color.white, t);
        PropBox("BldDoorFrame", new Vector3(-1.75f, 1.5f, FrontZ()),
                new Vector3(0.14f, 2.5f, 0.4f), "woodDark", Color.white, t);
        PropBox("BldDoorLeaf", new Vector3(-3.3f, 1.45f, D / 2f - 0.75f),
                new Vector3(0.07f, 2.35f, 1.45f), "wood",
                new Color(0.72f, 0.5f, 0.34f), t);
        Box("BldPorchStep", new Vector3(-2.6f, 0.09f, D / 2f + 0.55f),
            new Vector3(2.4f, 0.18f, 1.1f), "stone", Color.white, 0.5f, t);
        Lantern(new Vector3(-4.1f, 2.5f, D / 2f + 0.35f), 1.1f, t);
        Lantern(new Vector3(-1.1f, 2.5f, D / 2f + 0.35f), 1.1f, t);

        // Interior props: crates/table downstairs, bed/crate upstairs.
        PropBox("BldCrate", new Vector3(4.6f, 0.75f, 3.2f),
                new Vector3(0.95f, 0.9f, 0.95f), "crate", Color.white,
                t, Quaternion.Euler(0f, 10f, 0f), true);
        PropBox("BldCrate", new Vector3(3.6f, 0.65f, 3.5f),
                new Vector3(0.75f, 0.7f, 0.75f), "crate", Color.white,
                t, Quaternion.Euler(0f, -8f, 0f), true);
        PropBox("BldTable", new Vector3(0.5f, 1.02f, 0.5f),
                new Vector3(2.2f, 0.1f, 1.1f), "wood", Color.white,
                t, null, true);
        foreach (float px in new[] { -0.45f, 1.45f })
            foreach (float pz in new[] { 0.08f, 0.92f })
                PropBox("BldTableLeg", new Vector3(px, 0.65f, pz),
                        new Vector3(0.1f, 0.72f, 0.1f), "woodDark",
                        Color.white, t);
        Jar(new Vector3(-5.2f, 0.3f, 3.6f), 1.2f, t);
        Basket(new Vector3(-4.4f, 0.3f, 3.7f), 1.1f, t);
        PropBox("BldBed", new Vector3(4.2f, fy + 0.32f, 2.8f),
                new Vector3(1.5f, 0.5f, 2.6f), "fabric",
                new Color(0.22f, 0.52f, 0.78f), t, null, true);
        PropBox("BldPillow", new Vector3(4.2f, fy + 0.62f, 1.85f),
                new Vector3(1.1f, 0.18f, 0.55f), "fabric",
                new Color(0.96f, 0.90f, 0.80f), t);
        PropBox("BldCrateUp", new Vector3(-4.8f, fy + 0.45f, -3.4f),
                new Vector3(0.9f, 0.9f, 0.9f), "crate", Color.white,
                t, Quaternion.Euler(0f, 14f, 0f), true);
        Lantern(new Vector3(0f, fy + 2.6f, 0f), 1.2f, t);
        Lantern(new Vector3(0f, 2.9f, 0f), 1.2f, t);

        float FrontZ() => D / 2f - T / 2f;
    }

    GameObject VehicleRoot(string name, Vector3 pos, float yaw,
                           Vector3 colliderSize, Vector3 colliderCentre)
    {
        var root = new GameObject(name);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = pos;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var col = root.AddComponent<BoxCollider>();
        col.size = colliderSize;
        col.center = colliderCentre;
        Blob(Vector3.zero, Mathf.Max(colliderSize.x, colliderSize.z) + 1.6f,
             0.34f, root.transform);
        root.AddComponent<VehicleController>(); // drivable (Neang)
        return root;
    }

    void Wheel(Transform parent, Vector3 pos, float radius, float width)
    {
        var tyre = Part("VehicleWheel",
            MeshGen.TaperedCyl(radius, radius, width, 18), pos,
            Vector3.one, "fabric", new Color(0.08f, 0.08f, 0.09f),
            Vector2.one, NZMatKind.Diffuse, parent);
        tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        RefreshMerge(tyre);
        var hub = Part("VehicleHub",
            MeshGen.TaperedCyl(radius * 0.52f, radius * 0.52f,
                               width + 0.04f, 12), pos,
            Vector3.one, "metal", new Color(0.82f, 0.84f, 0.86f),
            Vector2.one, NZMatKind.Diffuse, parent);
        hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        RefreshMerge(hub);
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f;
            PropBox("WheelSpoke",
                pos + new Vector3(Mathf.Sign(pos.x) * (width / 2f + 0.03f),
                    Mathf.Cos(a) * radius * 0.30f,
                    Mathf.Sin(a) * radius * 0.30f),
                new Vector3(0.035f, radius * 0.62f, 0.09f), "metal",
                new Color(0.58f, 0.61f, 0.65f), parent,
                Quaternion.Euler(a * Mathf.Rad2Deg, 0f, 0f));
        }
    }

    void VehicleGlass(Transform parent, Vector3 pos, Vector3 size,
                      Quaternion? rot = null)
    {
        // Dedicated vehicle-glass texture/material (v1.5.0):
        // reflective blue-grey, no window-cross mullions, one
        // shared merged material across every vehicle.
        PropBox("VehicleGlass", pos, size, "vehicleGlass",
                new Color(0.90f, 1f, 1.05f), parent, rot);
    }

    void Pickup(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Pickup", pos, yaw,
            new Vector3(2.0f, 1.9f, 5.2f), new Vector3(0f, 0.95f, 0f));
        var t = v.transform;
        // Chassis, hood, cab, open bed with walls + tailgate.
        PropBox("PickupBody", new Vector3(0f, 0.72f, 0.25f),
                new Vector3(1.86f, 0.62f, 4.7f), "fabric", paint, t);
        PropBox("PickupHood", new Vector3(0f, 1.06f, 1.78f),
                new Vector3(1.78f, 0.16f, 1.25f), "fabric",
                paint, t, Quaternion.Euler(-4f, 0f, 0f));
        PropBox("PickupCab", new Vector3(0f, 1.38f, 0.72f),
                new Vector3(1.78f, 0.78f, 1.55f), "fabric", paint, t);
        VehicleGlass(t, new Vector3(0f, 1.48f, 1.52f),
                     new Vector3(1.58f, 0.58f, 0.06f),
                     Quaternion.Euler(-12f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            VehicleGlass(t, new Vector3(s * 0.91f, 1.48f, 0.72f),
                         new Vector3(0.05f, 0.52f, 1.28f));
            PropBox("PickupMirror", new Vector3(s * 1.04f, 1.42f, 1.38f),
                    new Vector3(0.08f, 0.24f, 0.16f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            PropBox("PickupBedWall", new Vector3(s * 0.88f, 1.18f, -1.28f),
                    new Vector3(0.10f, 0.58f, 2.15f), "fabric", paint, t);
            // Thin door seams in darkened paint (was a full black
            // door panel that read as a hole in the bodywork).
            Color seam = new Color(0.16f, 0.20f, 0.24f); // shared fabric mat
            PropBox("PickupDoorLine", new Vector3(s * 0.94f, 1.02f, 1.36f),
                    new Vector3(0.025f, 0.72f, 0.05f), "fabric", seam, t);
            PropBox("PickupDoorLine", new Vector3(s * 0.94f, 1.02f, 0.10f),
                    new Vector3(0.025f, 0.72f, 0.05f), "fabric", seam, t);
            PropBox("PickupDoorLine", new Vector3(s * 0.94f, 0.68f, 0.72f),
                    new Vector3(0.025f, 0.05f, 1.30f), "fabric", seam, t);
            PropBox("PickupHandle", new Vector3(s * 0.96f, 1.18f, 0.28f),
                    new Vector3(0.04f, 0.06f, 0.28f), "metal",
                    new Color(0.75f, 0.77f, 0.80f), t);
            Wheel(t, new Vector3(s * 0.88f, 0.42f, 1.62f), 0.42f, 0.30f);
            Wheel(t, new Vector3(s * 0.88f, 0.42f, -1.62f), 0.42f, 0.30f);
            PropBox("Headlight", new Vector3(s * 0.62f, 0.88f, 2.62f),
                    new Vector3(0.42f, 0.22f, 0.07f), "vehicleGlass",
                    new Color(1.05f, 0.95f, 0.70f), t);
            PropBox("TailLight", new Vector3(s * 0.72f, 0.92f, -2.38f),
                    new Vector3(0.30f, 0.24f, 0.07f), "fabric",
                    new Color(0.85f, 0.14f, 0.10f), t);
        }
        PropBox("PickupBedFloor", new Vector3(0f, 0.92f, -1.28f),
                new Vector3(1.66f, 0.10f, 2.15f), "woodDark",
                Color.white, t);
        PropBox("PickupTailgate", new Vector3(0f, 1.18f, -2.36f),
                new Vector3(1.86f, 0.58f, 0.10f), "fabric", paint, t);
        PropBox("PickupGrille", new Vector3(0f, 0.82f, 2.62f),
                new Vector3(0.78f, 0.34f, 0.07f), "metal",
                new Color(0.16f, 0.17f, 0.19f), t);
        PropBox("PickupBumperF", new Vector3(0f, 0.48f, 2.66f),
                new Vector3(1.92f, 0.22f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("PickupBumperR", new Vector3(0f, 0.48f, -2.48f),
                new Vector3(1.92f, 0.22f, 0.16f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("PickupCrate", new Vector3(-0.38f, 1.28f, -1.55f),
                new Vector3(0.78f, 0.62f, 0.78f), "crate", Color.white, t,
                Quaternion.Euler(0f, 12f, 0f));
        Basket(new Vector3(0.45f, 0.98f, -1.05f), 1.15f, t);
    }

    void Sedan(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Sedan", pos, yaw,
            new Vector3(1.9f, 1.55f, 4.6f), new Vector3(0f, 0.78f, 0f));
        var t = v.transform;
        PropBox("SedanBody", new Vector3(0f, 0.62f, 0f),
                new Vector3(1.82f, 0.58f, 4.45f), "fabric", paint, t);
        PropBox("SedanHood", new Vector3(0f, 0.94f, 1.55f),
                new Vector3(1.70f, 0.14f, 1.35f), "fabric", paint, t,
                Quaternion.Euler(-5f, 0f, 0f));
        PropBox("SedanTrunk", new Vector3(0f, 0.94f, -1.72f),
                new Vector3(1.70f, 0.14f, 0.95f), "fabric", paint, t,
                Quaternion.Euler(4f, 0f, 0f));
        PropBox("SedanCabin", new Vector3(0f, 1.18f, -0.12f),
                new Vector3(1.62f, 0.62f, 2.05f), "fabric", paint, t);
        VehicleGlass(t, new Vector3(0f, 1.24f, 0.94f),
                     new Vector3(1.42f, 0.52f, 0.06f),
                     Quaternion.Euler(-18f, 0f, 0f));
        VehicleGlass(t, new Vector3(0f, 1.24f, -1.18f),
                     new Vector3(1.42f, 0.48f, 0.06f),
                     Quaternion.Euler(16f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            VehicleGlass(t, new Vector3(s * 0.83f, 1.24f, -0.12f),
                         new Vector3(0.05f, 0.46f, 1.78f));
            PropBox("SedanMirror", new Vector3(s * 1.0f, 1.16f, 0.82f),
                    new Vector3(0.08f, 0.20f, 0.14f), "metal",
                    new Color(0.12f, 0.13f, 0.15f), t);
            Wheel(t, new Vector3(s * 0.84f, 0.38f, 1.48f), 0.38f, 0.28f);
            Wheel(t, new Vector3(s * 0.84f, 0.38f, -1.48f), 0.38f, 0.28f);
            Color seam = new Color(0.16f, 0.20f, 0.24f); // shared fabric mat
            PropBox("SedanDoorLine", new Vector3(s * 0.92f, 0.72f, 0.78f),
                    new Vector3(0.025f, 0.52f, 0.05f), "fabric", seam, t);
            PropBox("SedanDoorLine", new Vector3(s * 0.92f, 0.72f, -0.55f),
                    new Vector3(0.025f, 0.52f, 0.05f), "fabric", seam, t);
            PropBox("Headlight", new Vector3(s * 0.60f, 0.76f, 2.25f),
                    new Vector3(0.44f, 0.20f, 0.07f), "vehicleGlass",
                    new Color(1.05f, 0.95f, 0.70f), t);
            PropBox("TailLight", new Vector3(s * 0.62f, 0.80f, -2.25f),
                    new Vector3(0.46f, 0.18f, 0.07f), "fabric",
                    new Color(0.85f, 0.14f, 0.10f), t);
        }
        PropBox("SedanGrille", new Vector3(0f, 0.68f, 2.25f),
                new Vector3(0.70f, 0.26f, 0.07f), "metal",
                new Color(0.16f, 0.17f, 0.19f), t);
        PropBox("SedanBumperF", new Vector3(0f, 0.42f, 2.30f),
                new Vector3(1.88f, 0.20f, 0.15f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("SedanBumperR", new Vector3(0f, 0.42f, -2.30f),
                new Vector3(1.88f, 0.20f, 0.15f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
    }

    void Motorbike(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_Motorbike", pos, yaw,
            new Vector3(0.7f, 1.25f, 2.1f), new Vector3(0f, 0.62f, 0f));
        var t = v.transform;
        Wheel(t, new Vector3(0f, 0.34f, 0.78f), 0.34f, 0.13f);
        Wheel(t, new Vector3(0f, 0.34f, -0.78f), 0.34f, 0.15f);
        Beam(new Vector3(0f, 0.38f, -0.72f), new Vector3(0f, 0.72f, -0.05f),
             0.055f, "fabric", paint, t);
        Beam(new Vector3(0f, 0.72f, -0.05f), new Vector3(0f, 0.98f, 0.58f),
             0.055f, "fabric", paint, t);
        Beam(new Vector3(0f, 0.98f, 0.58f), new Vector3(0f, 0.36f, 0.78f),
             0.045f, "metal", new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("BikeTank", new Vector3(0f, 0.84f, 0.22f),
                new Vector3(0.34f, 0.28f, 0.62f), "fabric", paint, t,
                Quaternion.Euler(-8f, 0f, 0f));
        PropBox("BikeSeat", new Vector3(0f, 0.86f, -0.42f),
                new Vector3(0.36f, 0.14f, 0.72f), "fabric",
                new Color(0.10f, 0.10f, 0.11f), t);
        PropBox("BikeEngine", new Vector3(0f, 0.42f, 0.02f),
                new Vector3(0.38f, 0.34f, 0.52f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        Beam(new Vector3(-0.34f, 1.08f, 0.52f),
             new Vector3(0.34f, 1.08f, 0.52f), 0.035f, "metal",
             new Color(0.58f, 0.61f, 0.65f), t);
        var lamp = Part("BikeHeadlight", MeshGen.Sphere(0.13f, 12, 9),
            new Vector3(0f, 0.96f, 0.72f), Vector3.one, "vehicleGlass",
            new Color(1.05f, 0.95f, 0.70f), Vector2.one,
            NZMatKind.Diffuse, t);
        PropBox("BikeExhaust", new Vector3(0.24f, 0.38f, -0.42f),
                new Vector3(0.11f, 0.11f, 0.82f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("BikeRearRack", new Vector3(0f, 0.96f, -0.86f),
                new Vector3(0.44f, 0.05f, 0.36f), "metal",
                new Color(0.58f, 0.61f, 0.65f), t);
    }

    void TukTuk(Vector3 pos, float yaw, Color paint)
    {
        paint *= 1.12f; paint.a = 1f;
        var v = VehicleRoot("Vehicle_TukTuk", pos, yaw,
            new Vector3(1.7f, 1.95f, 3.1f), new Vector3(0f, 0.98f, 0f));
        var t = v.transform;
        Wheel(t, new Vector3(0f, 0.32f, 1.18f), 0.32f, 0.14f);
        Wheel(t, new Vector3(-0.72f, 0.34f, -0.92f), 0.34f, 0.18f);
        Wheel(t, new Vector3(0.72f, 0.34f, -0.92f), 0.34f, 0.18f);
        PropBox("TukBody", new Vector3(0f, 0.62f, -0.55f),
                new Vector3(1.58f, 0.62f, 1.85f), "fabric", paint, t);
        PropBox("TukNose", new Vector3(0f, 0.78f, 0.82f),
                new Vector3(0.72f, 0.72f, 0.78f), "fabric", paint, t,
                Quaternion.Euler(-10f, 0f, 0f));
        VehicleGlass(t, new Vector3(0f, 1.42f, 0.62f),
                     new Vector3(1.18f, 0.72f, 0.06f),
                     Quaternion.Euler(-14f, 0f, 0f));
        PropBox("TukCanopy", new Vector3(0f, 1.92f, -0.42f),
                new Vector3(1.68f, 0.12f, 2.05f), "fabric",
                new Color(0.16f, 0.20f, 0.24f), t);
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            PropBox("TukPost",
                    new Vector3(sx * 0.76f, 1.42f, -0.42f + sz * 0.92f),
                    new Vector3(0.08f, 1.05f, 0.08f), "metal",
                    new Color(0.58f, 0.61f, 0.65f), t);
        PropBox("TukBench", new Vector3(0f, 0.98f, -0.95f),
                new Vector3(1.34f, 0.18f, 0.52f), "fabric",
                new Color(0.45f, 0.20f, 0.16f), t);
        PropBox("TukBackrest", new Vector3(0f, 1.28f, -1.28f),
                new Vector3(1.34f, 0.62f, 0.14f), "fabric",
                new Color(0.45f, 0.20f, 0.16f), t);
        PropBox("TukDriverSeat", new Vector3(0f, 0.92f, 0.18f),
                new Vector3(0.52f, 0.16f, 0.48f), "fabric",
                new Color(0.10f, 0.10f, 0.11f), t);
        Beam(new Vector3(-0.32f, 1.12f, 0.62f),
             new Vector3(0.32f, 1.12f, 0.62f), 0.035f, "metal",
             new Color(0.58f, 0.61f, 0.65f), t);
        var lamp = Part("TukHeadlight", MeshGen.Sphere(0.15f, 12, 9),
            new Vector3(0f, 0.96f, 1.24f), Vector3.one, "vehicleGlass",
            new Color(1.05f, 0.95f, 0.70f), Vector2.one,
            NZMatKind.Diffuse, t);
        for (int s = -1; s <= 1; s += 2)
            PropBox("TukTailLight", new Vector3(s * 0.58f, 0.78f, -1.50f),
                    new Vector3(0.28f, 0.18f, 0.07f), "fabric",
                    new Color(0.85f, 0.14f, 0.10f), t);
    }

    // ---------- vegetation / props ----------

    void BuildVegetation(int batch, int batches)
    {
        // Deterministic scatter; avoid village plaza, market, rice,
        // beach water, hill footprint and the player spawn.
        int placed = 0, guard = 0;
        while (placed < 30 && guard++ < 520)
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
        for (int i = 0; i < 120; i++)
        {
            float x = UnityEngine.Random.Range(-175f, 175f);
            float z = UnityEngine.Random.Range(-175f, 175f);
            if (ScatterOk(x, z)) GrassTuft(new Vector3(x, 0, z),
                                           UnityEngine.Random.Range(0.8f, 1.5f));
        }
        // v1.2 density where the camera actually is: village ring,
        // spawn clearing and market front (off paths/houses/plaza).
        for (int i = 0; i < 64; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(23f, 62f);
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            if (NearPath(x, z, 3.4f) || NearHouse(x, z) ||
                Vector2.Distance(new Vector2(x, z),
                    new Vector2(26f, -18f)) < 10f) continue;
            if (i % 3 == 2) FlowerPatch(new Vector3(x, 0, z), 1.45f);
            else if (i % 7 == 6) Bush(new Vector3(x, 0, z),
                                      UnityEngine.Random.Range(0.9f, 1.4f));
            else GrassTuft(new Vector3(x, 0, z),
                           UnityEngine.Random.Range(0.95f, 1.5f), true);
        }
        for (int i = 0; i < 18; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = UnityEngine.Random.Range(6.5f, 16f);
            float x = -80 + Mathf.Cos(a) * r, z = -60 + Mathf.Sin(a) * r;
            if (NearPath(x, z, 3.2f)) continue;
            if (i % 4 == 3) FlowerPatch(new Vector3(x, 0, z), 1.1f);
            else GrassTuft(new Vector3(x, 0, z), 1.2f, true);
        }
        for (int i = 0; i < 16; i++)
        {
            float x = UnityEngine.Random.Range(-42f, 42f);
            float z = UnityEngine.Random.Range(-106f, -95f);
            if (NearPath(x, z, 3.2f)) continue;
            if (i % 3 == 2) Bush(new Vector3(x, 0, z), 1.1f);
            else GrassTuft(new Vector3(x, 0, z), 1.15f, true);
        }
        if (batch % 2 == 0) // banana clump on the village outskirts
        {
            float a = batch * 1.7f + 0.8f;
            BananaPlant(new Vector3(Mathf.Cos(a) * 60f, 0, Mathf.Sin(a) * 60f),
                        1.25f);
            BananaPlant(new Vector3(Mathf.Cos(a) * 62.5f, 0,
                                    Mathf.Sin(a) * 62.5f + 1.5f), 1f);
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
        // 2-story buildings: no tree/rock inside a footprint.
        if (Vector2.Distance(new Vector2(x, z), new Vector2(64, -40)) < 11f)
            return false;
        if (Vector2.Distance(new Vector2(x, z), new Vector2(-38, -46)) < 11f)
            return false;
        if (Vector2.Distance(new Vector2(x, z), new Vector2(26, -18)) < 11f)
            return false;
        return true;
    }

    void Palm(Vector3 pos, float s)
    {
        var palm = new GameObject("Palm");
        palm.transform.SetParent(transform, false);
        palm.transform.localPosition = pos;
        palm.transform.localRotation =
            Quaternion.Euler(UnityEngine.Random.Range(-3f, 3f),
                             UnityEngine.Random.Range(0f, 360f), 0);
        string barkTex = TexOr("palmBark", "woodDark");
        // Curved segmented trunk: 6 tapering sections following a
        // gentle arc, ring scar at every joint, flared root base.
        float lean = UnityEngine.Random.Range(0.10f, 0.30f) *
                     (UnityEngine.Random.value < 0.5f ? -1f : 1f);
        float height = UnityEngine.Random.Range(6.4f, 8.2f) * s;
        Vector3 prev = Vector3.zero;
        for (int i = 0; i < 6; i++)
        {
            float t0 = i / 6f, t1 = (i + 1) / 6f;
            Vector3 a = new Vector3(lean * t0 * t0 * height, t0 * height, 0);
            Vector3 b = new Vector3(lean * t1 * t1 * height, t1 * height, 0);
            float r0 = Mathf.Lerp(0.30f, 0.155f, t0) * s;
            float r1 = Mathf.Lerp(0.30f, 0.155f, t1) * s;
            Vector3 d = b - a;
            var seg = Part("Trunk", MeshGen.TaperedCyl(r0, r1, d.magnitude * 1.12f, 10),
                 (a + b) / 2f, Vector3.one, barkTex,
                 new Color(0.9f, 0.83f, 0.74f), new Vector2(2f, 2f),
                 NZMatKind.Diffuse, palm.transform);
            seg.transform.localRotation =
                Quaternion.FromToRotation(Vector3.up, d.normalized);
            RefreshMerge(seg);
            if (i > 0)
            {
                var ring = Part("TrunkRing",
                     MeshGen.TaperedCyl(r0 * 1.09f, r0 * 1.09f, 0.08f * s, 10),
                     a, Vector3.one, barkTex, new Color(0.8f, 0.73f, 0.64f),
                     new Vector2(2f, 1f), NZMatKind.Diffuse, palm.transform);
                ring.transform.localRotation =
                    Quaternion.FromToRotation(Vector3.up, d.normalized);
                RefreshMerge(ring);
            }
            prev = b;
        }
        Part("PalmBase", MeshGen.TaperedCyl(0.48f, 0.30f, 0.6f, 11),
             new Vector3(0, 0.27f * s, 0), Vector3.one * s, barkTex,
             new Color(0.8f, 0.72f, 0.64f), new Vector2(2f, 1f),
             NZMatKind.Diffuse, palm.transform);
        for (int i = 0; i < 5; i++) // root toes
        {
            float ra = i / 5f * Mathf.PI * 2f + 0.4f;
            Beam(new Vector3(Mathf.Cos(ra) * 0.16f * s, 0.42f * s,
                             Mathf.Sin(ra) * 0.16f * s),
                 new Vector3(Mathf.Cos(ra) * 0.62f * s, 0.02f,
                             Mathf.Sin(ra) * 0.62f * s),
                 0.09f * s, barkTex, new Color(0.78f, 0.7f, 0.62f),
                 palm.transform);
        }
        Vector3 crown = prev + Vector3.up * 0.18f * s;
        // Crownshaft bulge where fronds emerge.
        Part("CrownShaft", MeshGen.Sphere(0.34f, 10, 8), crown,
             new Vector3(s, s * 1.25f, s), "fabric",
             new Color(0.55f, 0.66f, 0.4f), Vector2.one,
             NZMatKind.Diffuse, palm.transform);
        for (int i = 0; i < 7; i++) // coconut cluster, varied ripeness
        {
            float ca = i / 7f * Mathf.PI * 2f + UnityEngine.Random.Range(0f, 0.6f);
            float cr = UnityEngine.Random.Range(0.125f, 0.175f);
            Part("Coconut", MeshGen.Sphere(cr, 9, 7),
                 crown + new Vector3(Mathf.Cos(ca) * 0.36f * s,
                                     (-0.34f - (i % 3) * 0.13f) * s,
                                     Mathf.Sin(ca) * 0.36f * s),
                 Vector3.one * s, "fabric",
                 i % 3 == 0 ? new Color(0.52f, 0.48f, 0.26f)
                            : new Color(0.34f, 0.46f, 0.2f),
                 Vector2.one, NZMatKind.Diffuse, palm.transform);
        }
        // Dry hanging skirt: brown dead fronds under the crown.
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * 360f + UnityEngine.Random.Range(-14f, 14f);
            var dry = Part("DryFrond", MeshGen.FrondStrip(1.9f, 0.85f, 0.85f),
                 crown + Vector3.down * 0.22f * s, Vector3.one * s,
                 "frond", new Color(0.78f, 0.66f, 0.4f), Vector2.one,
                 NZMatKind.Cutout, palm.transform);
            dry.transform.localRotation = Quaternion.Euler(0, a, 0) *
                Quaternion.Euler(0, 0, -52f);
            RefreshMerge(dry);
        }
        // Living crown: 15 curved fronds in three tiers — upright
        // spear leaves, mid arc, old drooping — varied length/tint.
        for (int i = 0; i < 25; i++)
        {
            float a = i / 25f * 360f + UnityEngine.Random.Range(-11f, 11f);
            int tier = i % 3;
            float lift = tier == 0 ? UnityEngine.Random.Range(30f, 48f)
                       : tier == 1 ? UnityEngine.Random.Range(10f, 26f)
                                   : UnityEngine.Random.Range(-14f, 4f);
            float len = UnityEngine.Random.Range(3.4f, 4.3f);
            Color tint = tier == 0 ? new Color(0.58f, 0.98f, 0.52f)
                       : tier == 1 ? new Color(0.66f, 0.98f, 0.58f)
                                   : new Color(0.68f, 0.92f, 0.48f);
            var frond = Part("Frond",
                 MeshGen.FrondStrip(len, 1.85f, tier == 2 ? 0.42f : 0.26f),
                 crown + Vector3.up * 0.16f * s,
                 Vector3.one * s, "frond", tint, Vector2.one,
                 NZMatKind.Cutout, palm.transform);
            frond.transform.localRotation = Quaternion.Euler(0, a, 0) *
                Quaternion.Euler(0, 0, lift) *
                Quaternion.Euler(UnityEngine.Random.Range(-16f, 16f), 0, 0);
            RefreshMerge(frond);
        }
        Blob(Vector3.zero, 5.2f * s, 0.3f, palm.transform);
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
        string barkTex = TexOr("treeBark", "woodDark");
        Color leafTint = LeafTints[UnityEngine.Random.Range(0, LeafTints.Length)];
        Color darkTint = leafTint * 0.62f; darkTint.a = 1f;
        // Slightly bent, fissured trunk in two sections + root flare.
        float bend = UnityEngine.Random.Range(-0.35f, 0.35f);
        Vector3 mid = new Vector3(bend * 0.4f * s, 1.7f * s, 0);
        Vector3 top = new Vector3(bend * s, 3.15f * s, 0);
        Beam(new Vector3(0, -0.1f, 0), mid, 0.34f * s, barkTex,
             Color.white, tree.transform);
        Beam(mid, top, 0.24f * s, barkTex, Color.white, tree.transform);
        Part("RootFlare", MeshGen.TaperedCyl(0.58f, 0.34f, 0.65f, 11),
             new Vector3(0, 0.3f * s, 0), Vector3.one * s, barkTex,
             new Color(0.88f, 0.84f, 0.8f), new Vector2(2f, 1f),
             NZMatKind.Diffuse, tree.transform);
        for (int i = 0; i < 4; i++) // surface roots
        {
            float ra = i / 4f * Mathf.PI * 2f + UnityEngine.Random.Range(0f, 0.8f);
            Beam(new Vector3(Mathf.Cos(ra) * 0.2f * s, 0.5f * s,
                             Mathf.Sin(ra) * 0.2f * s),
                 new Vector3(Mathf.Cos(ra) * 0.95f * s, 0.02f,
                             Mathf.Sin(ra) * 0.95f * s),
                 0.11f * s, barkTex, new Color(0.9f, 0.86f, 0.82f),
                 tree.transform);
        }
        // Branch skeleton: 5 main limbs, each splitting to two
        // foliage cluster centres (10 clusters + crown top).
        var clusters = new List<(Vector3 c, float r)>();
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f + UnityEngine.Random.Range(-0.35f, 0.35f);
            float reach = UnityEngine.Random.Range(1.5f, 2.2f) * s;
            Vector3 elbow = top + new Vector3(Mathf.Cos(a) * reach * 0.55f,
                UnityEngine.Random.Range(0.55f, 1.0f) * s,
                Mathf.Sin(a) * reach * 0.55f);
            Beam(top, elbow, 0.15f * s, barkTex, Color.white, tree.transform);
            for (int k = 0; k < 2; k++)
            {
                float a2 = a + (k == 0 ? -0.5f : 0.5f) +
                           UnityEngine.Random.Range(-0.2f, 0.2f);
                Vector3 end = elbow + new Vector3(
                    Mathf.Cos(a2) * reach * 0.62f,
                    UnityEngine.Random.Range(0.35f, 0.95f) * s,
                    Mathf.Sin(a2) * reach * 0.62f);
                Beam(elbow, end, 0.085f * s, barkTex, Color.white,
                     tree.transform);
                clusters.Add((end + Vector3.up * UnityEngine.Random.Range(0.25f, 0.7f) * s,
                              UnityEngine.Random.Range(0.9f, 1.3f) * s));
            }
        }
        clusters.Add((top + Vector3.up * 1.95f * s, 1.35f * s));
        // Dark inner mass first (depth), then irregular lit clusters
        // with alpha foliage cards breaking the silhouette.
        Part("CanopyCore", MeshGen.CanopyBlob(UnityEngine.Random.Range(0, 6)),
             top + Vector3.up * 1.1f * s, new Vector3(1.55f, 1.35f, 1.55f) * s,
             "leaf", darkTint, new Vector2(3f, 2f),
             NZMatKind.Diffuse, tree.transform);
        foreach (var (c, r) in clusters)
        {
            var blob = Part("Canopy",
                 MeshGen.CanopyBlob(UnityEngine.Random.Range(0, 6)), c,
                 new Vector3(r * 1.18f, r * UnityEngine.Random.Range(0.95f, 1.12f), r * 1.18f),
                 "leaf", leafTint, new Vector2(2f, 2f),
                 NZMatKind.Diffuse, tree.transform);
            blob.transform.localRotation =
                Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
            RefreshMerge(blob);
            // Visible twig tips poking past the leaf mass break
            // the blobby silhouette (merged bark, no new draws).
            Vector3 outDir = (c - (top + Vector3.up * 1.1f * s)).normalized;
            Beam(c, c + outDir * r * 0.85f + Vector3.up * 0.22f * s,
                 0.045f * s, barkTex, Color.white, tree.transform);
            FoliageCards(c, r * 1.05f, 7, s * 0.78f, tree.transform);
        }
        if (UnityEngine.Random.value < 0.45f) // fruit dots (mango-like)
            for (int i = 0; i < 7; i++)
            {
                float fa = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Part("Fruit", MeshGen.Sphere(0.13f, 8, 6),
                     top + new Vector3(Mathf.Cos(fa) * 2.1f * s,
                                 UnityEngine.Random.Range(0.7f, 2.0f) * s,
                                 Mathf.Sin(fa) * 2.1f * s),
                     Vector3.one, "fabric", new Color(0.95f, 0.65f, 0.2f),
                     Vector2.one, NZMatKind.Diffuse, tree.transform);
            }
        Blob(Vector3.zero, 6.4f * s, 0.32f, tree.transform);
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
        Part("RockSatellite", MeshGen.Sphere(0.42f, 9, 7),
             pos + new Vector3(0.75f * s, -0.12f, 0.35f * s),
             new Vector3(s, s * 0.55f, s * 0.8f), "rock",
             new Color(0.92f, 0.9f, 0.88f), new Vector2(2f, 1f));
        Blob(pos, 2.2f * s, 0.3f);
    }

    void Bush(Vector3 pos, float s)
    {
        Color tint = LeafTints[UnityEngine.Random.Range(0, LeafTints.Length)];
        for (int i = 0; i < 3; i++)
        {
            float a = i / 3f * Mathf.PI * 2f + UnityEngine.Random.Range(0f, 1f);
            float r = (i == 0 ? 0.60f : 0.43f) * s;
            Vector3 c = pos + new Vector3(Mathf.Cos(a) * 0.38f * s,
                        (i == 0 ? 0.62f : 0.45f) * s, Mathf.Sin(a) * 0.38f * s);
            var blob = Part("BushCore",
                 MeshGen.CanopyBlob(UnityEngine.Random.Range(0, 6)), c,
                 new Vector3(r, r * 0.78f, r), "leaf",
                 i == 0 ? tint : tint * 0.8f, new Vector2(2f, 1f));
            blob.transform.localRotation =
                Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);
            RefreshMerge(blob);
        }
        FoliageCards(pos + Vector3.up * 0.66f * s, 0.95f * s, 9, s * 0.60f);
        for (int i = 0; i < 2; i++)
        {
            var quad = Part("Bush", MeshGen.Quad(1.7f, 1.15f),
                 pos + Vector3.up * 0.55f * s,
                 new Vector3(s * 0.92f, s, s), "bush",
                 new Color(0.72f, 1.02f, 0.66f), Vector2.one,
                 NZMatKind.Cutout);
            quad.transform.localRotation = Quaternion.Euler(0, i * 90f +
                UnityEngine.Random.Range(0f, 40f), 0);
            RefreshMerge(quad);
        }
        Blob(pos, 2.3f * s, 0.28f);
    }

    void GrassTuft(Vector3 pos, float s, bool lush = false)
    {
        Color tint = UnityEngine.Random.value < 0.5f
            ? new Color(0.72f, 1.04f, 0.60f) : new Color(0.58f, 0.98f, 0.52f);
        for (int i = 0; i < (lush ? 5 : 3); i++)
        {
            var quad = Part("GrassTuft", MeshGen.Quad(1.25f, 0.85f),
                 pos + Vector3.up * 0.38f * s, Vector3.one * s, "grassTuft",
                 tint, Vector2.one, NZMatKind.Cutout);
            quad.transform.localRotation = Quaternion.Euler(0, i * 60f +
                UnityEngine.Random.Range(0f, 40f), 0);
            RefreshMerge(quad);
        }
    }
}
