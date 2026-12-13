// N Zone — MeshGen.cs
// Small original procedural meshes (sphere with controlled UVs so a
// face texture lands on the front, lathe limbs, tapered cylinders,
// cones, roof prisms, quads). Low-poly, cached and shared — the
// whole game reuses a handful of meshes. No external models.
using System.Collections.Generic;
using UnityEngine;

public static class MeshGen
{
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    static Mesh Cached(string key, System.Func<Mesh> make)
    {
        if (cache.TryGetValue(key, out var m)) return m;
        m = make();
        m.RecalculateNormals();
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }

    // Sphere, u=0.5 at +Z (front), v=1 at top — face textures are
    // drawn centred, so the face looks along +Z.
    public static Mesh Sphere(float r, int lon = 18, int lat = 12) =>
        Cached($"sph{r:0.000}_{lon}_{lat}", () =>
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float v = j / (float)lat;
                float phi = v * Mathf.PI;               // 0 top .. PI bottom
                float y = Mathf.Cos(phi) * r;
                float ring = Mathf.Sin(phi) * r;
                for (int i = 0; i <= lon; i++)
                {
                    float u = i / (float)lon;
                    float th = (u - 0.5f) * Mathf.PI * 2f; // u=0.5 -> +Z
                    verts.Add(new Vector3(Mathf.Sin(th) * ring, y, Mathf.Cos(th) * ring));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + 1, c = a + lon + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            return Build(verts, uvs, tris);
        });

    // Lathe around Y from a (radius, y) profile, bottom to top.
    public static Mesh Lathe(string key, Vector2[] profile, int seg = 14) =>
        Cached("lathe" + key, () =>
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            float totalY = profile[profile.Length - 1].y - profile[0].y;
            for (int j = 0; j < profile.Length; j++)
                for (int i = 0; i <= seg; i++)
                {
                    float u = i / (float)seg;
                    float th = (u - 0.5f) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Sin(th) * profile[j].x, profile[j].y,
                                          Mathf.Cos(th) * profile[j].x));
                    uvs.Add(new Vector2(u, totalY > 0 ? (profile[j].y - profile[0].y) / totalY : 0f));
                }
            for (int j = 0; j < profile.Length - 1; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            return Build(verts, uvs, tris);
        });

    // Rounded limb segment along Y, centred, total height h.
    public static Mesh Limb(float r, float h) =>
        Lathe($"limb{r:0.000}_{h:0.000}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(r * 0.75f, -h / 2f + r * 0.5f),
            new Vector2(r, -h / 2f + r), new Vector2(r, h / 2f - r),
            new Vector2(r * 0.75f, h / 2f - r * 0.5f), new Vector2(0.001f, h / 2f),
        }, 12);

    public static Mesh TaperedCyl(float rBottom, float rTop, float h, int seg = 14) =>
        Lathe($"cyl{rBottom:0.00}_{rTop:0.00}_{h:0.00}_{seg}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(rBottom, -h / 2f),
            new Vector2(rTop, h / 2f), new Vector2(0.001f, h / 2f),
        }, seg);

    public static Mesh Cone(float r, float h, int seg = 14) =>
        Lathe($"cone{r:0.00}_{h:0.00}_{seg}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(r, -h / 2f),
            new Vector2(0.001f, h / 2f),
        }, seg);

    // Triangular prism: ridge along Z, width w (x), height h, depth d.
    public static Mesh Prism(float w, float h, float d) =>
        Cached($"prism{w:0.00}_{h:0.00}_{d:0.00}", () =>
        {
            float x = w / 2f, z = d / 2f;
            // 0,1 bottom front L/R; 2 ridge front; 3,4 bottom back; 5 ridge back
            var p = new[]
            {
                new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(0, h, z),
                new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(0, h, -z),
            };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Quad(int a, int b, int c, int e)
            {
                int s = verts.Count;
                verts.Add(p[a]); verts.Add(p[b]); verts.Add(p[c]); verts.Add(p[e]);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            void Tri(int a, int b, int c)
            {
                int s = verts.Count;
                verts.Add(p[a]); verts.Add(p[b]); verts.Add(p[c]);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }
            Quad(0, 2, 5, 3);   // left slope
            Quad(2, 1, 4, 5);   // right slope
            Tri(0, 1, 2);       // front gable
            Tri(4, 3, 5);       // back gable
            Quad(3, 4, 1, 0);   // underside
            return Build(verts, uvs, tris);
        });

    // XY quad facing +Z.
    public static Mesh Quad(float w, float h) =>
        Cached($"quad{w:0.00}_{h:0.00}", () =>
        {
            var verts = new List<Vector3>
            {
                new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0),
                new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, h / 2, 0),
            };
            var uvs = new List<Vector2>
            { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            return Build(verts, uvs, new List<int> { 0, 1, 2, 0, 2, 3 });
        });

    static Mesh Build(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var m = new Mesh { name = "NZoneProc" };
        if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        return m;
    }
}
