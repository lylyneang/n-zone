// N Zone — MeshGen.cs
// Small original procedural meshes (sphere with controlled UVs so a
// face texture lands on the front, shaped head, hair cap with a real
// hairline, lathe limbs with muscle profiles, soft/rounded boxes,
// torus straps, curved magazine, cones, roof prisms, quads).
// Low-poly, cached and shared — the whole game reuses a handful of
// meshes, which keeps the weak target GPU (Vivo Y21) happy.
// No external models.
//
// Winding convention (verified numerically): for the parametric
// grids below u increases around Y from the back (-Z) through +X to
// the front (+Z at u=0.5), v increases downward from the top, and
// triangles (a,c,b)/(b,c,d) face outward. Lathe/Torus profiles run
// bottom-to-top / around the tube and use (a,b,c)/(b,d,c).
using System.Collections.Generic;
using UnityEngine;

public static class MeshGen
{
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    static Mesh Cached(string key, System.Func<Mesh> make) =>
        Cached(key, make, false);

    // weld=true averages normals of coincident verts (UV seam +
    // poles of parametric grids/lathes) so no shading seam shows.
    // Flat-shaded meshes (Box/Prism/magazine) must NOT weld.
    static Mesh Cached(string key, System.Func<Mesh> make, bool weld)
    {
        if (cache.TryGetValue(key, out var m)) return m;
        m = make();
        m.RecalculateNormals();
        if (weld || m.name == "NZoneProcWeld") WeldNormals(m);
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }

    static void WeldNormals(Mesh m)
    {
        var verts = m.vertices;
        var normals = m.normals;
        var sums = new Dictionary<string, Vector3>();
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < verts.Length; i++)
        {
            string k = K(verts[i].x) + "," + K(verts[i].y) + "," + K(verts[i].z);
            sums[k] = sums.TryGetValue(k, out var s) ? s + normals[i] : normals[i];
            counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1;
        }
        for (int i = 0; i < verts.Length; i++)
        {
            string k = K(verts[i].x) + "," + K(verts[i].y) + "," + K(verts[i].z);
            if (counts[k] > 1) normals[i] = sums[k].normalized;
        }
        m.normals = normals;
    }

    // Variant of a shared mesh with uniform vertex colour:
    // R = AO, G = SSS thickness. Cached per (mesh, ao, thick) so
    // character parts can carry contact shadow without new draws.
    static readonly Dictionary<string, Mesh> aoCache =
        new Dictionary<string, Mesh>();
    public static Mesh WithAO(Mesh mesh, float ao, float thick = 1f,
                              float emission = 0f)
    {
        if (mesh == null || (ao >= 0.999f && thick >= 0.999f &&
            emission <= 0.001f)) return mesh;
        string key = mesh.GetInstanceID() + "|" + K(ao) + "|" + K(thick)
                   + "|" + K(emission);
        if (aoCache.TryGetValue(key, out var m)) return m;
        m = Object.Instantiate(mesh);
        var cols = new Color[m.vertexCount];
        // R=AO, G=SSS thickness, B=emissive-neon mask.
        var c = new Color(ao, thick, emission, 1f);
        for (int i = 0; i < cols.Length; i++) cols[i] = c;
        m.colors = cols;
        aoCache[key] = m;
        return m;
    }

    static string K(float v) => v.ToString("0.000");

    // Sphere, u=0.5 at +Z (front), v=1 at top — face textures are
    // drawn centred, so the face looks along +Z.
    public static Mesh Sphere(float r, int lon = 18, int lat = 12) =>
        Cached($"sph{K(r)}_{lon}_{lat}", () =>
            Grid(lon, lat, (u, v) =>
            {
                float phi = v * Mathf.PI;               // 0 top .. PI bottom
                float th = (u - 0.5f) * Mathf.PI * 2f;  // u=0.5 -> +Z
                float ring = Mathf.Sin(phi) * r;
                return new Vector3(Mathf.Sin(th) * ring, Mathf.Cos(phi) * r,
                                   Mathf.Cos(th) * ring);
            }));

    // Shaped human head v2 (realistic-humans pass): real adult
    // proportions — halfW ≈0.0775, height 0.235, depth ≈0.19
    // (w/h ≈0.66, not a ball) — with flattened face plane, temple
    // narrowing, cheekbones, jaw angle tapering to the chin
    // (jaw 0 = narrow, 1 = strong/square), brow shelf, recessed
    // eye sockets, chin point and fuller occiput. Scale is baked
    // into the mesh (no non-uniform transform scaling). UVs use a
    // remap (u' = 0.5+0.5·sign(θ)(|θ|/π)^0.65) so the front 90°
    // gets ~40% of the face texture width instead of 25% — face
    // sharpness ×1.6 for free; gen_textures.py paints landmarks
    // through the same remap. cheek 0..1 widens cheekbones.
    public static Mesh Head(float halfW, float jaw, float cheek) =>
        Cached($"head2{K(halfW)}_{K(jaw)}_{K(cheek)}", () =>
        {
            const int lon = 28, lat = 20;
            float ry = 0.1175f * (halfW / 0.0775f);
            float rz = 0.095f * (halfW / 0.0775f);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float v = j / (float)lat;
                float phi = v * Mathf.PI;
                float dy = Mathf.Cos(phi);              // 1 crown .. -1 chin
                float ring = Mathf.Sin(phi);
                for (int i = 0; i <= lon; i++)
                {
                    float u = i / (float)lon;
                    float th = (u - 0.5f) * Mathf.PI * 2f;
                    float dx = Mathf.Sin(th) * ring;
                    float dz = Mathf.Cos(th) * ring;
                    float front = Mathf.Max(0f, dz);
                    float side = Mathf.Abs(dx);

                    float xs = 1f, zs = 1f;
                    // Jaw angle + taper below the cheek line; the
                    // corner under the ear stays, chin stays forward.
                    if (dy < -0.10f)
                    {
                        float t = Smooth01((-dy - 0.10f) / 0.90f);
                        xs = Mathf.Lerp(1f, 0.52f + 0.34f * jaw, t);
                        zs = Mathf.Lerp(1f, 0.74f + 0.14f * jaw, t);
                    }
                    // Cheekbones widest just below eye level.
                    xs *= 1f + (0.015f + 0.045f * cheek) *
                          Mathf.Exp(-Mathf.Pow((dy + 0.04f) / 0.18f, 2f)) * side;
                    // Temple narrowing above the cheekbones.
                    xs *= 1f - 0.045f *
                          Mathf.Exp(-Mathf.Pow((dy - 0.34f) / 0.20f, 2f)) * side;
                    // Flattened face plane (forehead + midface).
                    if (front > 0.01f)
                    {
                        float flat = 0.10f * Smooth01((dy + 0.55f) / 1.1f);
                        zs -= flat * front * front;
                    }
                    // Brow shelf, recessed eye sockets.
                    zs += 0.030f * Mathf.Exp(-Mathf.Pow((dy - 0.16f) / 0.09f, 2f)) * front;
                    zs -= 0.026f * Mathf.Exp(-Mathf.Pow((dy - 0.00f) / 0.10f, 2f)) * front;
                    // Nose root dip between the eyes.
                    zs -= 0.016f * Mathf.Exp(-Mathf.Pow((dy + 0.10f) / 0.08f, 2f)) * front;
                    // Chin point.
                    zs += 0.11f * Mathf.Exp(-Mathf.Pow((dy + 0.90f) / 0.15f, 2f)) * front;
                    // Fuller occiput at the back.
                    zs += 0.07f * Mathf.Max(0f, -dz) *
                          Mathf.Exp(-Mathf.Pow((dy - 0.10f) / 0.50f, 2f));
                    // Slightly flattened sides above the ears.
                    xs *= 1f - 0.025f * Smooth01((dy - 0.1f) / 0.9f) * side;
                    verts.Add(new Vector3(dx * xs * halfW, dy * ry,
                                          dz * zs * rz));
                    // UV remap: more texels for the face.
                    float t01 = th / Mathf.PI;          // -1..1
                    float uu = 0.5f + 0.5f * Mathf.Sign(t01) *
                               Mathf.Pow(Mathf.Abs(t01), 0.65f);
                    uvs.Add(new Vector2(uu, 1f - v));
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
        }, true);

    // Hair cap: a shell over the skull whose lower edge is a real
    // hairline — high on the forehead (frontPhi, radians from the
    // crown), lower at the sides, lowest at the nape (backPhi) — so
    // it never covers the eyes and does not read as a helmet. The
    // shell bulges a little mid-way for hair volume and tucks in at
    // the edge. Open underneath; the head fills the gap.
    public static Mesh HairCap(float r, float frontPhi, float sidePhi, float backPhi) =>
        Cached($"hair{K(r)}_{K(frontPhi)}_{K(sidePhi)}_{K(backPhi)}", () =>
            Grid(24, 10, (u, v) =>
            {
                float th = (u - 0.5f) * Mathf.PI * 2f;
                float c = Mathf.Cos(th);                // 1 front, -1 back
                float phiMax = sidePhi
                    + (frontPhi - sidePhi) * Mathf.Pow(Mathf.Max(0f, c), 1.4f)
                    + (backPhi - sidePhi) * Mathf.Pow(Mathf.Max(0f, -c), 1.4f);
                float phi = v * phiMax;
                float bulge = 1f + 0.045f * Mathf.Sin(v * Mathf.PI)
                                   - 0.03f * Smooth01((v - 0.85f) / 0.15f);
                float ring = Mathf.Sin(phi) * r * bulge;
                return new Vector3(Mathf.Sin(th) * ring,
                                   Mathf.Cos(phi) * r * bulge,
                                   Mathf.Cos(th) * ring);
            }));

    // Rounded box (superellipsoid): flat-ish faces with soft edges,
    // for backpacks, vest panels, pouches, boots and gun parts.
    // round 0 = ellipsoid, ~0.55 = nicely padded box. u wraps the
    // sides with the front (+Z) centred at u=0.5, v=1 at the top.
    public static Mesh SoftBox(float w, float h, float d, float round = 0.55f) =>
        Cached($"sbox{K(w)}_{K(h)}_{K(d)}_{K(round)}", () =>
            Grid(16, 10, (u, v) =>
            {
                float phi = v * Mathf.PI;
                float th = (u - 0.5f) * Mathf.PI * 2f;
                float e = 1f - round * 0.55f;           // exponent < 1 = boxier
                float ring = PowSign(Mathf.Sin(phi), e);
                return new Vector3(
                    w * 0.5f * ring * PowSign(Mathf.Sin(th), e),
                    h * 0.5f * PowSign(Mathf.Cos(phi), e),
                    d * 0.5f * ring * PowSign(Mathf.Cos(th), e));
            }));

    // Parametric grid helper: pos(u, v), u 0..1 around, v 0..1 top
    // to bottom. UV v is flipped so v=1 in the texture is the top.
    static Mesh Grid(int lon, int lat, System.Func<float, float, Vector3> pos)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int j = 0; j <= lat; j++)
        {
            float v = j / (float)lat;
            for (int i = 0; i <= lon; i++)
            {
                float u = i / (float)lon;
                verts.Add(pos(u, v));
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
        return Build(verts, uvs, tris, true);
    }

    static float Smooth01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    static float PowSign(float x, float e) =>
        Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);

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
            return Build(verts, uvs, tris, true);
        });

    // Rounded limb segment along Y, centred, total height h.
    public static Mesh Limb(float r, float h) =>
        Lathe($"limb{K(r)}_{K(h)}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(r * 0.75f, -h / 2f + r * 0.5f),
            new Vector2(r, -h / 2f + r), new Vector2(r, h / 2f - r),
            new Vector2(r * 0.75f, h / 2f - r * 0.5f), new Vector2(0.001f, h / 2f),
        }, 12);

    // Muscle-shaped limb along Y, centred, height h. radii are the
    // cross-section radius at t = 0, .25, .5, .75, 1 (bottom to top),
    // so a forearm can bulge near the elbow and taper to the wrist,
    // a thigh can taper to the knee, a calf can bulge high, etc.
    // Ends round off to near-points hidden inside the next joint.
    public static Mesh ProfileLimb(float h, float r0, float r1, float r2,
                                   float r3, float r4, int seg = 12)
    {
        string key = $"plimb{K(h)}_{K(r0)}_{K(r1)}_{K(r2)}_{K(r3)}_{K(r4)}_{seg}";
        float[] r = { r0, r1, r2, r3, r4 };
        var profile = new List<Vector2> { new Vector2(0.001f, -h / 2f) };
        for (int i = 0; i < r.Length; i++)
        {
            float t = i / (float)(r.Length - 1);
            // Pull the end rings in a little so joints look rounded.
            float inset = (i == 0 || i == r.Length - 1) ? r[i] * 0.55f : 0f;
            float y = -h / 2f + t * h + (i == 0 ? inset : i == r.Length - 1 ? -inset : 0f);
            profile.Add(new Vector2(r[i], y));
        }
        profile.Add(new Vector2(0.001f, h / 2f));
        return Lathe(key, profile.ToArray(), seg);
    }

    // Hair strand clump along Y, centred: thick near the top,
    // tapering to a soft point at the bottom. Flatten in Z and tilt
    // when placing; layer several for strands instead of a helmet.
    public static Mesh Clump(float r, float h) =>
        Lathe($"clump{K(r)}_{K(h)}", new[]
        {
            new Vector2(0.001f, -h / 2f),
            new Vector2(r * 0.38f, -h / 2f + h * 0.16f),
            new Vector2(r * 0.78f, -h / 2f + h * 0.42f),
            new Vector2(r, h / 2f - h * 0.22f),
            new Vector2(r * 0.82f, h / 2f - h * 0.06f),
            new Vector2(0.001f, h / 2f),
        }, 10);

    public static Mesh TaperedCyl(float rBottom, float rTop, float h, int seg = 14) =>
        Lathe($"cyl{K(rBottom)}_{K(rTop)}_{K(h)}_{seg}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(rBottom, -h / 2f),
            new Vector2(rTop, h / 2f), new Vector2(0.001f, h / 2f),
        }, seg);

    public static Mesh Cone(float r, float h, int seg = 14) =>
        Lathe($"cone{K(r)}_{K(h)}_{seg}", new[]
        {
            new Vector2(0.001f, -h / 2f), new Vector2(r, -h / 2f),
            new Vector2(0.001f, h / 2f),
        }, seg);


    // Flat circular disc in the XZ plane with planar UVs: plaza /
    // stage floors where a square quad's corners would show.
    public static Mesh Disc(float r, int seg = 36) =>
        Cached($"disc{K(r)}_{seg}", () =>
        {
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float th = i / (float)seg * Mathf.PI * 2f;
                float x = Mathf.Sin(th) * r, z = Mathf.Cos(th) * r;
                verts.Add(new Vector3(x, 0f, z));
                uvs.Add(new Vector2(0.5f + x / (2f * r),
                                    0.5f + z / (2f * r)));
                if (i > 0)
                {
                    tris.Add(0); tris.Add(i + 1); tris.Add(i);
                }
            }
            return Build(verts, uvs, tris, true);
        });

    // Torus ring in the XZ plane (axis Y): collars, cuffs, wrist
    // wraps, hair ties, boot tops, trigger guards. arcDeg < 360
    // makes a partial strap starting at startDeg (0 = +Z front,
    // increasing toward +X); open ends should hide inside the body.
    public static Mesh Torus(float ringR, float tubeR,
                             float arcDeg = 360f, float startDeg = 0f)
    {
        return Cached($"torus{K(ringR)}_{K(tubeR)}_{K(arcDeg)}_{K(startDeg)}", () =>
        {
            int seg = arcDeg >= 359f ? 20 : Mathf.Max(6, (int)(arcDeg / 18f));
            int tube = 8;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float th = (startDeg + u * arcDeg) * Mathf.Deg2Rad;
                var centre = new Vector3(Mathf.Sin(th) * ringR, 0f,
                                         Mathf.Cos(th) * ringR);
                var radial = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
                for (int j = 0; j <= tube; j++)
                {
                    float v = j / (float)tube;
                    float ph = v * Mathf.PI * 2f;
                    verts.Add(centre + radial * (Mathf.Cos(ph) * tubeR)
                                     + Vector3.up * (Mathf.Sin(ph) * tubeR));
                    uvs.Add(new Vector2(u * 3f, v));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    int c = a + 1, d = b + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            return Build(verts, uvs, tris, true);
        });
    }

    // Curved rifle magazine: a rectangular section swept downward
    // while bending forward (+Z), like a real curved box magazine.
    // Origin at the top (magazine well), extends to y=-len.
    public static Mesh CurvedMag(float w, float d, float len, float bend)
    {
        return Cached($"mag{K(w)}_{K(d)}_{K(len)}_{K(bend)}", () =>
        {
            int steps = 5;
            var rings = new Vector3[steps + 1][];
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                // Centreline curves forward; tangent tilts with it.
                float cy = -len * t;
                float cz = bend * t * t;
                float tilt = Mathf.Atan2(2f * bend * t, len); // from vertical
                // Front normal in the YZ plane, perpendicular to tangent.
                var n = new Vector3(0f, Mathf.Sin(tilt), Mathf.Cos(tilt));
                var c = new Vector3(0f, cy, cz);
                float taper = 1f - 0.12f * t;
                rings[s] = new[]
                {
                    c + new Vector3(-w / 2f * taper, 0, 0) + n * (d / 2f * taper),
                    c + new Vector3( w / 2f * taper, 0, 0) + n * (d / 2f * taper),
                    c + new Vector3( w / 2f * taper, 0, 0) - n * (d / 2f * taper),
                    c + new Vector3(-w / 2f * taper, 0, 0) - n * (d / 2f * taper),
                };
            }
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Quad with duplicated verts (flat shading). Corner order
            // per ring: 0 front-left, 1 front-right, 2 back-right,
            // 3 back-left. Orders below face outward (checked by
            // signed volume / face-normal test).
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, float v0, float v1)
            {
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(e);
                uvs.Add(new Vector2(0, v0)); uvs.Add(new Vector2(1, v0));
                uvs.Add(new Vector2(1, v1)); uvs.Add(new Vector2(0, v1));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            for (int s = 0; s < steps; s++)
            {
                float v0 = 1f - s / (float)steps, v1 = 1f - (s + 1) / (float)steps;
                var r0 = rings[s]; var r1 = rings[s + 1];
                Quad(r0[0], r1[0], r1[1], r0[1], v0, v1); // front
                Quad(r0[1], r1[1], r1[2], r0[2], v0, v1); // right
                Quad(r0[2], r1[2], r1[3], r0[3], v0, v1); // back
                Quad(r0[3], r1[3], r1[0], r0[0], v0, v1); // left
            }
            var top = rings[0]; var bot = rings[steps];
            Quad(top[3], top[2], top[1], top[0], 0, 1);   // top cap
            Quad(bot[0], bot[1], bot[2], bot[3], 0, 1);   // bottom cap
            return Build(verts, uvs, tris);
        });
    }

    // Flat-shaded box, centred, UV 0..1 per face. Replaces the Cube
    // primitive for character parts (no collider class involved, so
    // nothing for engine stripping to remove on Android).
    public static Mesh Box(float w, float h, float d) =>
        Cached($"box{K(w)}_{K(h)}_{K(d)}", () =>
        {
            float x = w / 2f, y = h / 2f, z = d / 2f;
            // Each face: 4 corners counter-clockwise seen from outside.
            var faces = new[]
            {
                new[] { new Vector3(-x,-y, z), new Vector3( x,-y, z), new Vector3( x, y, z), new Vector3(-x, y, z) }, // +Z
                new[] { new Vector3( x,-y,-z), new Vector3(-x,-y,-z), new Vector3(-x, y,-z), new Vector3( x, y,-z) }, // -Z
                new[] { new Vector3( x,-y, z), new Vector3( x,-y,-z), new Vector3( x, y,-z), new Vector3( x, y, z) }, // +X
                new[] { new Vector3(-x,-y,-z), new Vector3(-x,-y, z), new Vector3(-x, y, z), new Vector3(-x, y,-z) }, // -X
                new[] { new Vector3(-x, y, z), new Vector3( x, y, z), new Vector3( x, y,-z), new Vector3(-x, y,-z) }, // +Y
                new[] { new Vector3(-x,-y,-z), new Vector3( x,-y,-z), new Vector3( x,-y, z), new Vector3(-x,-y, z) }, // -Y
            };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            foreach (var f in faces)
            {
                int s = verts.Count;
                verts.AddRange(f);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            return Build(verts, uvs, tris);
        });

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

    // Irregular foliage cluster: a sphere displaced by seeded
    // low+mid-frequency lumps (variant 0..5) with a flattened
    // underside, so canopies read as layered leaf masses, not
    // smooth balls. v1.5.0: stronger multi-octave displacement and
    // per-variant axis stretch — the v1.4 canopies/bushes read as
    // blobby lollipops. Same triangle count. Unit radius; scale
    // non-uniformly when placing.
    public static Mesh CanopyBlob(int variant) =>
        Cached($"canopy{variant}", () =>
            Grid(18, 12, (u, v) =>
            {
                float phi = v * Mathf.PI;
                float th = (u - 0.5f) * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(th) * Mathf.Sin(phi),
                                      Mathf.Cos(phi),
                                      Mathf.Cos(th) * Mathf.Sin(phi));
                float s = variant * 1.73f;
                float lump = 1f
                    + 0.19f * Mathf.Sin(dir.x * 3.1f + s) * Mathf.Cos(dir.z * 2.7f - s)
                    + 0.13f * Mathf.Sin(dir.y * 4.3f + dir.x * 2.2f + s * 2f)
                    + 0.09f * Mathf.Sin((dir.x + dir.z) * 6.1f - s)
                    + 0.055f * Mathf.Sin(dir.x * 9.3f - dir.y * 7.1f + s * 3f)
                    + 0.04f * Mathf.Cos(dir.z * 11.7f + dir.y * 5.3f - s);
                var p = dir * lump;
                if (p.y < 0f) p.y *= 0.62f;          // flat-ish underside
                // Per-variant stretch: never a perfect ball, and
                // neighbouring clusters do not share a silhouette.
                p.x *= 1.04f + (variant % 3) * 0.07f;
                p.z *= 0.98f - (variant % 2) * 0.09f;
                p.y *= 0.92f + ((variant + 1) % 3) * 0.06f;
                return p;
            }));

    // Curved palm/banana frond strip along +X: 7 segments following
    // an arc (rises, then droops by `droop`), width tapering to a
    // point at both ends, V-fold cross-section (edges hang below
    // the centre ridge). UV u runs base->tip, v across the width,
    // matching the frond alpha texture (stem along the middle).
    public static Mesh FrondStrip(float len, float width, float droop) =>
        Cached($"frond{K(len)}_{K(width)}_{K(droop)}", () =>
        {
            const int seg = 9; // v1.5.0: smoother arc, same cost class
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float x = t * len;
                float y = len * (0.20f * Mathf.Sin(t * Mathf.PI * 0.72f)
                                 - droop * t * t);
                float w = width * 0.5f * Mathf.Sin(Mathf.PI * (0.06f + 0.88f * t))
                          * (1f - 0.25f * t);
                float fold = w * 0.42f;
                // Slight asymmetric fold + lateral sweep so fronds
                // do not read as identical stamped strips.
                float sweep = Mathf.Sin(t * 2.4f) * width * 0.05f;
                verts.Add(new Vector3(x, y - fold * 0.82f, -w + sweep));
                verts.Add(new Vector3(x, y, sweep));
                verts.Add(new Vector3(x, y - fold * 1.12f, w + sweep));
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 0.5f));
                uvs.Add(new Vector2(t, 1f));
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k, b = a + 3;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            return Build(verts, uvs, tris);
        });

    // Gloved fingers as ONE merged mesh: four tapered rounded
    // fingers of natural relative lengths side by side, origin at
    // the knuckle row, extending down -Y, slightly curled forward.
    // Finger separation silhouette matters (left hand under the
    // handguard); gloves hide skin detail.
    public static Mesh Fingers(bool grip) =>
        Cached(grip ? "fingersGrip" : "fingersOpen", () =>
        {
            float[] lens = { 0.062f, 0.072f, 0.068f, 0.052f };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int f = 0; f < 4; f++)
            {
                float len = lens[f] * (grip ? 0.82f : 1f);
                var seg = SoftBox(0.0165f, len, 0.017f, 0.45f);
                float x = -0.027f + f * 0.018f;
                float curl = grip ? 0.55f : 0.18f;
                int baseIdx = verts.Count;
                foreach (var v in seg.vertices)
                {
                    // Curl: rotate lower half forward around knuckle.
                    float t = Mathf.Clamp01(-v.y / (len * 0.5f));
                    float ang = curl * t * t;
                    float y = v.y - len * 0.5f;
                    float cy = Mathf.Cos(ang) * y - Mathf.Sin(ang) * v.z;
                    float cz = Mathf.Sin(ang) * y + Mathf.Cos(ang) * v.z;
                    verts.Add(new Vector3(v.x + x, cy, cz));
                }
                uvs.AddRange(seg.uv);
                foreach (var t in seg.triangles) tris.Add(t + baseIdx);
            }
            return Build(verts, uvs, tris, true);
        });

    // Triangular pennant flag (v1.5.0): top edge along X, point
    // hanging down -Y with a slight cloth billow in Z. Geometry is
    // double-sided (two windings) because the diffuse shader culls
    // back faces — bunting reads as cloth triangles from both
    // sides instead of the old rectangular slabs. UVs cover the
    // fabric texture once.
    public static Mesh Pennant(float w, float h) =>
        Cached($"pennant{K(w)}_{K(h)}", () =>
        {
            var a = new Vector3(-w / 2f, 0f, 0f);
            var b = new Vector3(w / 2f, 0f, 0f);
            var c = new Vector3(w * 0.08f, -h, w * 0.10f); // billowed tip
            var verts = new List<Vector3> { a, b, c, a, c, b };
            var uvs = new List<Vector2>
            {
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.55f, 0),
                new Vector2(0, 1), new Vector2(0.55f, 0), new Vector2(1, 1),
            };
            return Build(verts, uvs, new List<int> { 0, 1, 2, 3, 4, 5 });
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

    static Mesh Build(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                      bool weld = false)
    {
        var m = new Mesh { name = weld ? "NZoneProcWeld" : "NZoneProc" };
        if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        // Vertex colours always present (white = AO 1, thickness 1)
        // so the diffuse shader can read COLOR on every mesh.
        var cols = new Color[verts.Count];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        m.SetColors(cols);
        m.SetTriangles(tris, 0);
        return m;
    }
}
