// N Zone — NeonHeroKit.cs
// Original black/cyan neon techwear limb kit for Kosal only:
// arm piping, forearm guards, fingerless gloves, thigh straps /
// pouches, knee pads, shin guards and glowing-sole sneakers.
// Each limb segment is one merged renderer parented to its bone
// (10 draw calls, player hero only; bots unchanged). Cyan parts
// carry vertex-colour blue = 1, the shader emission mask, so the
// piping/soles genuinely glow without bloom/post-processing.
using System.Collections.Generic;
using UnityEngine;

public static class NeonHeroKit
{
    public static readonly Color NeonCyan = new Color(0f, 0.86f, 1f);

    // Atlas tiles: 0 black cloth, 1 charcoal polymer, 2 cyan neon,
    // 3 dark teal krama accent.
    const int TileBlack = 0, TileCharcoal = 1, TileNeon = 2,
              TileTeal = 3, TileCount = 4;
    static Material sharedMaterial;

    sealed class Bag
    {
        public int Tile;
        public readonly List<CombineInstance> Parts =
            new List<CombineInstance>();
        public readonly List<int> Tiles = new List<int>();

        public void Add(Mesh mesh, Vector3 pos, Vector3 euler,
                        Vector3 scale, float ao = 0.94f)
        {
            float emission = Tile == TileNeon ? 1f : 0f;
            Parts.Add(new CombineInstance
            {
                mesh = MeshGen.WithAO(mesh, ao, 1f, emission),
                transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler),
                                          scale),
            });
            Tiles.Add(Tile);
        }

        public static Bag Merge(params Bag[] bags)
        {
            var merged = new Bag();
            foreach (var bag in bags)
            {
                merged.Parts.AddRange(bag.Parts);
                merged.Tiles.AddRange(bag.Tiles);
            }
            return merged;
        }

        public Mesh Combine(string meshName)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i < Parts.Count; i++)
            {
                Mesh src = Parts[i].mesh;
                Matrix4x4 m = Parts[i].transform;
                Matrix4x4 normalMatrix = m.inverse.transpose;
                int offset = verts.Count;
                Vector3[] sv = src.vertices;
                Vector3[] sn = src.normals;
                Vector2[] suv = src.uv;
                Color[] scol = src.colors;
                for (int v = 0; v < sv.Length; v++)
                {
                    verts.Add(m.MultiplyPoint3x4(sv[v]));
                    normals.Add(sn != null && v < sn.Length
                        ? normalMatrix.MultiplyVector(sn[v]).normalized
                        : Vector3.up);
                    Vector2 uv = suv != null && v < suv.Length
                        ? suv[v] : Vector2.zero;
                    float u = uv.x - Mathf.Floor(uv.x);
                    float w = uv.y - Mathf.Floor(uv.y);
                    uvs.Add(new Vector2(
                        (Tiles[i] + 0.04f + 0.92f * u) / TileCount,
                        0.04f + 0.92f * w));
                    colours.Add(scol != null && v < scol.Length
                        ? scol[v] : new Color(1f, 1f, 0f, 1f));
                }
                foreach (int t in src.triangles) tris.Add(offset + t);
            }
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static Material KitMaterial()
    {
        if (sharedMaterial != null) return sharedMaterial;
        var tiles = new[]
        {
            new Color(0.055f, 0.065f, 0.085f),
            new Color(0.13f, 0.16f, 0.20f),
            NeonCyan,
            new Color(0.07f, 0.36f, 0.40f),
        };
        var tex = new Texture2D(TileCount * 64, 64,
                                TextureFormat.RGB24, true)
        {
            name = "NeonHeroKitAtlas",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4,
        };
        var pixels = new Color[TileCount * 64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < TileCount * 64; x++)
        {
            int tile = x / 64;
            Color c = tiles[tile];
            float weave = tile == TileNeon ? 1f
                : 0.95f + 0.05f * (((x / 2 + y / 2) % 2 == 0) ? 1f : -1f);
            pixels[y * TileCount * 64 + x] = new Color(
                Mathf.Clamp01(c.r * weave), Mathf.Clamp01(c.g * weave),
                Mathf.Clamp01(c.b * weave), 1f);
        }
        tex.SetPixels(pixels);
        tex.Apply(true, true);
        sharedMaterial = NZoneMaterials.ForTexture(
            tex, Color.white, "Kosal_neon_gear", 0f, 0.04f,
            NeonCyan, 1.35f);
        return sharedMaterial;
    }

    static Transform FindBone(Transform root, string contains,
                              string side)
    {
        Transform best = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant()
                .Replace(" ", "").Replace("_", "").Replace(".", "");
            if (!n.Contains(contains)) continue;
            if (side != null && !n.Contains("bip01" + side)) continue;
            if (best == null || n.Length < best.name.Length) best = t;
        }
        return best;
    }

    // One merged group on a limb bone. Local +Y runs from the joint
    // toward the next joint, +Z faces the character's front.
    static Renderer Finish(string name, Transform bone, Transform next,
                           Vector3 forward, Bag bag)
    {
        if (bone == null || bag.Parts.Count == 0) return null;
        Vector3 dir = next != null ? next.position - bone.position
                                   : Vector3.down;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.down;
        dir.Normalize();
        Vector3 fwd = forward - dir * Vector3.Dot(forward, dir);
        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
        fwd.Normalize();
        var go = new GameObject(name);
        go.transform.position = bone.position;
        go.transform.rotation = Quaternion.LookRotation(fwd, dir);
        go.transform.SetParent(bone, true);
        Vector3 ls = bone.lossyScale;
        go.transform.localScale = new Vector3(
            1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
        go.AddComponent<MeshFilter>().sharedMesh =
            bag.Combine(name + "Mesh");
        var renderer = go.AddComponent<MeshRenderer>();
        var mat = KitMaterial();
        if (mat != null) renderer.sharedMaterial = mat;
        renderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    public static Renderer[] Build(GameObject root, CharacterData data,
                                   Transform instance)
    {
        var renderers = new List<Renderer>();
        if (root == null || data == null || !data.neonTechwear ||
            instance == null)
            return renderers.ToArray();
        Vector3 forward = root.transform.forward;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

        foreach (string side in new[] { "l", "r" })
        {
            Transform upper = FindBone(instance, "upperarm", side);
            Transform fore = FindBone(instance, "forearm", side);
            Transform hand = FindBone(instance, "hand", side);
            Transform thigh = FindBone(instance, "thigh", side);
            Transform calf = FindBone(instance, "calf", side);
            Transform foot = FindBone(instance, "foot", side);
            Transform toe = FindBone(instance, "toe", side);
            float outer = 1f;
            if (upper != null)
                outer = root.transform.InverseTransformPoint(
                    upper.position).x >= 0f ? 1f : -1f;

            // Upper arm: black sleeve cap + cyan piping lines.
            {
                var black = new Bag { Tile = TileBlack };
                var neon = new Bag { Tile = TileNeon };
                black.Add(MeshGen.Sphere(0.078f, 14, 10),
                    new Vector3(0f, 0.035f, 0f), Vector3.zero,
                    new Vector3(1f, 1.25f, 1f), 0.92f);
                neon.Add(MeshGen.SoftBox(0.014f, 0.23f, 0.014f, 0.35f),
                    new Vector3(outer * 0.068f, 0.14f, 0.018f),
                    Vector3.zero, Vector3.one, 1f);
                neon.Add(MeshGen.SoftBox(0.012f, 0.20f, 0.012f, 0.35f),
                    new Vector3(outer * 0.030f, 0.15f, 0.062f),
                    Vector3.zero, Vector3.one, 1f);
                neon.Add(MeshGen.Torus(0.066f, 0.008f),
                    new Vector3(0f, 0.255f, 0f), Vector3.zero,
                    new Vector3(1f, 1f, 0.92f), 1f);
                var r = Finish("NeonUpperArm_" + side, upper, fore,
                               forward, Bag.Merge(black, neon));
                if (r != null) renderers.Add(r);
            }
            // Forearm guard + fingerless glove (fingers stay skin).
            {
                var black = new Bag { Tile = TileBlack };
                var charcoal = new Bag { Tile = TileCharcoal };
                var neon = new Bag { Tile = TileNeon };
                charcoal.Add(MeshGen.SoftBox(0.095f, 0.23f, 0.040f, 0.42f),
                    new Vector3(0f, 0.125f, 0.052f), Vector3.zero,
                    Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.016f, 0.21f, 0.014f, 0.35f),
                    new Vector3(outer * 0.032f, 0.125f, 0.078f),
                    Vector3.zero, Vector3.one, 1f);
                neon.Add(MeshGen.Torus(0.058f, 0.008f),
                    new Vector3(0f, 0.245f, 0f), Vector3.zero,
                    new Vector3(1f, 1f, 0.92f), 1f);
                // Glove back + knuckle strip just past the wrist;
                // the hand/fingers themselves remain visible.
                black.Add(MeshGen.SoftBox(0.085f, 0.105f, 0.038f, 0.42f),
                    new Vector3(0f, 0.315f, 0.030f), Vector3.zero,
                    Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.070f, 0.016f, 0.014f, 0.35f),
                    new Vector3(0f, 0.355f, 0.052f), Vector3.zero,
                    Vector3.one, 1f);
                var r = Finish("NeonForearmGlove_" + side, fore, hand,
                               forward,
                               Bag.Merge(black, charcoal, neon));
                if (r != null) renderers.Add(r);
            }
            // Thigh: strap, side pouch, vertical cyan seam.
            {
                var black = new Bag { Tile = TileBlack };
                var charcoal = new Bag { Tile = TileCharcoal };
                var neon = new Bag { Tile = TileNeon };
                var teal = new Bag { Tile = TileTeal };
                black.Add(MeshGen.Torus(0.096f, 0.020f),
                    new Vector3(0f, 0.17f, 0f), Vector3.zero,
                    new Vector3(1f, 1f, 0.90f), 0.90f);
                charcoal.Add(MeshGen.SoftBox(0.075f, 0.16f, 0.11f, 0.42f),
                    new Vector3(outer * 0.105f, 0.24f, 0.005f),
                    Vector3.zero, Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.014f, 0.34f, 0.014f, 0.35f),
                    new Vector3(outer * 0.055f, 0.22f, 0.082f),
                    Vector3.zero, Vector3.one, 1f);
                // Subtle krama-check identity tab on the pouch.
                teal.Add(MeshGen.SoftBox(0.018f, 0.055f, 0.070f, 0.35f),
                    new Vector3(outer * 0.146f, 0.24f, 0.005f),
                    Vector3.zero, Vector3.one, 0.96f);
                var r = Finish("NeonThigh_" + side, thigh, calf,
                               forward,
                               Bag.Merge(black, charcoal, neon, teal));
                if (r != null) renderers.Add(r);
            }
            // Calf: knee pad with cyan outline + shin guard.
            {
                var black = new Bag { Tile = TileBlack };
                var charcoal = new Bag { Tile = TileCharcoal };
                var neon = new Bag { Tile = TileNeon };
                charcoal.Add(MeshGen.SoftBox(0.125f, 0.155f, 0.055f, 0.45f),
                    new Vector3(0f, 0.035f, 0.082f), Vector3.zero,
                    Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.105f, 0.016f, 0.016f, 0.35f),
                    new Vector3(0f, -0.035f, 0.112f), Vector3.zero,
                    Vector3.one, 1f);
                neon.Add(MeshGen.SoftBox(0.105f, 0.016f, 0.016f, 0.35f),
                    new Vector3(0f, 0.105f, 0.112f), Vector3.zero,
                    Vector3.one, 1f);
                for (int sx = -1; sx <= 1; sx += 2)
                    neon.Add(MeshGen.SoftBox(0.014f, 0.13f, 0.014f, 0.35f),
                        new Vector3(sx * 0.058f, 0.035f, 0.110f),
                        Vector3.zero, Vector3.one, 1f);
                black.Add(MeshGen.SoftBox(0.105f, 0.25f, 0.038f, 0.42f),
                    new Vector3(0f, 0.25f, 0.062f), Vector3.zero,
                    Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.015f, 0.23f, 0.014f, 0.35f),
                    new Vector3(0f, 0.25f, 0.088f), Vector3.zero,
                    Vector3.one, 1f);
                var r = Finish("NeonKneeShin_" + side, calf, foot,
                               forward,
                               Bag.Merge(black, charcoal, neon));
                if (r != null) renderers.Add(r);
            }
            // Sneaker: black upper, glowing cyan sole + side stripe.
            if (foot != null)
            {
                Vector3 fwd = toe != null ? toe.position - foot.position
                                          : forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.0001f) fwd = forward;
                fwd.Normalize();
                var black = new Bag { Tile = TileBlack };
                var charcoal = new Bag { Tile = TileCharcoal };
                var neon = new Bag { Tile = TileNeon };
                // Local +Y toward toe, +Z up for the shoe group:
                // Finish orients +Y along foot->toe and +Z toward
                // world up via the forward argument below.
                neon.Add(MeshGen.SoftBox(0.118f, 0.315f, 0.034f, 0.38f),
                    new Vector3(0f, 0.055f, -0.052f), Vector3.zero,
                    Vector3.one, 1f);
                black.Add(MeshGen.SoftBox(0.108f, 0.285f, 0.085f, 0.45f),
                    new Vector3(0f, 0.045f, 0.005f), Vector3.zero,
                    Vector3.one, 0.92f);
                charcoal.Add(MeshGen.SoftBox(0.102f, 0.115f, 0.105f, 0.45f),
                    new Vector3(0f, -0.055f, 0.025f), Vector3.zero,
                    Vector3.one, 0.92f);
                neon.Add(MeshGen.SoftBox(0.014f, 0.24f, 0.020f, 0.35f),
                    new Vector3(outer * 0.058f, 0.055f, -0.018f),
                    Vector3.zero, Vector3.one, 1f);
                neon.Add(MeshGen.SoftBox(0.014f, 0.24f, 0.020f, 0.35f),
                    new Vector3(-outer * 0.058f, 0.055f, -0.018f),
                    Vector3.zero, Vector3.one, 1f);
                for (int i = 0; i < 3; i++)
                    charcoal.Add(MeshGen.Box(0.072f, 0.016f, 0.014f),
                        new Vector3(0f, 0.105f - i * 0.045f, 0.052f),
                        Vector3.zero, Vector3.one, 0.96f);
                var r = Finish("NeonShoe_" + side, foot, toe,
                               Vector3.up,
                               Bag.Merge(black, charcoal, neon));
                if (r != null) renderers.Add(r);
            }
        }
        return renderers.ToArray();
    }
}
