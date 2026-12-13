// N Zone — NZoneMaterials.cs
// Shared materials for the whole game, using the tiny NZone shaders
// (flat colour, textured, alpha-cutout, transparent, sky).
//
// Why not the built-in Standard shader: it is huge, and compiling it
// on first render can stall weak PowerVR drivers (Vivo Y21). The
// custom shaders are a few lines, dependency-free (fixed sun, no
// light uniforms), and cannot render black. Template materials live
// in Resources so the shaders are always included in the build.
// Textures are original procedural art in Resources/Textures
// (Tools/gen_textures.py) — no third-party assets.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum NZMatKind { Diffuse, Cutout, Transparent, Sky }

public static class NZoneMaterials
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<NZMatKind, Material> templates = new Dictionary<NZMatKind, Material>();
    static readonly HashSet<NZMatKind> templateTried = new HashSet<NZMatKind>();

    static Material Template(NZMatKind kind)
    {
        if (templateTried.Contains(kind))
            return templates.TryGetValue(kind, out var t) ? t : null;
        templateTried.Add(kind);
        string res = kind == NZMatKind.Cutout ? "NZoneCutout"
                   : kind == NZMatKind.Transparent ? "NZoneTransparent"
                   : kind == NZMatKind.Sky ? "NZoneSky" : "NZoneDiffuse";
        var template = Resources.Load<Material>(res);
        if (template == null)
        {
            var shader = Shader.Find("NZone/" + kind)
                      ?? Shader.Find("Mobile/Diffuse")
                      ?? Shader.Find("Unlit/Color")
                      ?? Shader.Find("Standard");
            if (shader != null) template = new Material(shader);
        }
        if (template != null) templates[kind] = template;
        return template;
    }

    public static Texture2D Tex(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (texCache.TryGetValue(name, out var cached)) return cached;
        var tex = Resources.Load<Texture2D>("Textures/" + name);
        if (tex != null)
        {
            tex.wrapMode = TextureWrapMode.Repeat;
            ConfigureTexture(name, tex);
        }
        texCache[name] = tex;
        return tex;
    }

    // Per-texture sampling (v1.2.0): ground/scenery seen at grazing
    // angles gets aniso 4 + trilinear (kills mip banding shimmer on
    // the grass/dirt the player stares across; textures are small
    // 256-512 and cache-friendly, and GameBootstrap enables
    // anisotropic filtering so these levels are honoured). Faces,
    // skin and hair are trilinear so close-ups stay smooth.
    // Alpha-cutout foliage stays bilinear (trilinear blends alpha
    // across mips and thins leaves) with a small negative mip bias
    // so leaf coverage survives minification. Sky/blob/glow are
    // screen-space-ish: bilinear, aniso 1.
    static void ConfigureTexture(string name, Texture2D tex)
    {
        string n = name.ToLowerInvariant();
        if (n == "sky" || n == "blobshadow" || n == "sunglow")
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 1;
        }
        else if (n == "frond" || n == "leaf" || n == "bush" || n == "grasstuft")
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.mipMapBias = -0.4f;
        }
        else if (n.StartsWith("face") || n == "skin" || n == "hair")
        {
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
        }
        else
        {
            // Ground, paths, buildings, water, clothes, props.
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
        }
    }

    // Sun-glint strength/sharpness per texture (v1.2.0 shader
    // _Specular/_Gloss). Water/glass/metal glint hard, hair and
    // waxy leaves sheen softly, skin barely, matte cloth/ground
    // almost not at all. Deterministic from (texName, kind), and
    // also folded into the material cache key below.
    static void SurfaceFor(string texName, NZMatKind kind,
                           out float specular, out float gloss)
    {
        string n = (texName ?? "").ToLowerInvariant();
        if (kind == NZMatKind.Transparent || kind == NZMatKind.Sky)
        { specular = 0f; gloss = 8f; }
        else if (n == "water") { specular = 0.90f; gloss = 64f; }
        else if (n == "glass") { specular = 0.85f; gloss = 48f; }
        else if (n == "metal") { specular = 0.75f; gloss = 40f; }
        else if (n == "hair") { specular = 0.35f; gloss = 28f; }
        else if (n == "leaf" || n == "frond" || n == "bush" || n == "grasstuft")
        { specular = 0.28f; gloss = 24f; }
        else if (n == "rooftile") { specular = 0.30f; gloss = 30f; }
        else if (n.StartsWith("face") || n == "skin")
        { specular = 0.18f; gloss = 20f; }
        else if (n == "wood" || n == "wooddark") { specular = 0.15f; gloss = 18f; }
        else if (n == "stone" || n == "rock") { specular = 0.12f; gloss = 16f; }
        else if (kind == NZMatKind.Cutout) { specular = 0.22f; gloss = 22f; }
        else { specular = 0.10f; gloss = 18f; }
    }

    // One shared material per (kind, texture, colour, tiling) — the
    // whole map shares a few dozen materials, which keeps draw-call
    // state changes cheap on a weak GPU. Null only if no shader at
    // all is available (headless); callers stay null-safe.
    public static Material For(Color c) => For(null, c, Vector2.one, NZMatKind.Diffuse);

    public static Material For(string texName, Color c) => For(texName, c, Vector2.one, NZMatKind.Diffuse);

    public static Material For(string texName, Color c, Vector2 tiling, NZMatKind kind = NZMatKind.Diffuse)
    {
        // Quantize colour/tiling so near-identical materials share
        // one material (and one merged draw call) instead of dozens.
        c = new Color(Mathf.Round(c.r * 20f) / 20f, Mathf.Round(c.g * 20f) / 20f,
                      Mathf.Round(c.b * 20f) / 20f, Mathf.Round(c.a * 20f) / 20f);
        tiling = new Vector2(Mathf.Max(0.5f, Mathf.Round(tiling.x * 2f) / 2f),
                             Mathf.Max(0.5f, Mathf.Round(tiling.y * 2f) / 2f));
        SurfaceFor(texName, kind, out float specular, out float gloss);
        string key = kind + "|" + texName + "|" + c.r.ToString("0.00") + "," +
                     c.g.ToString("0.00") + "," + c.b.ToString("0.00") + "," +
                     c.a.ToString("0.00") + "|" + tiling.x.ToString("0.0") + "x" +
                     tiling.y.ToString("0.0") + "|s" + specular.ToString("0.00") +
                     "g" + gloss.ToString("0");
        if (cache.TryGetValue(key, out var cached)) return cached;
        var t = Template(kind);
        if (t == null) return null;
        var mat = new Material(t) { color = c };
        var tex = Tex(texName);
        if (tex != null)
        {
            mat.mainTexture = tex;
            mat.mainTextureScale = tiling;
        }
        // Guarded: transparent/sky shaders (and any fallback shader)
        // have no _Specular/_Gloss; template materials in Resources
        // predate the properties and simply take the shader defaults
        // until this sets them per texture.
        if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", specular);
        if (mat.HasProperty("_Gloss")) mat.SetFloat("_Gloss", gloss);
        cache[key] = mat;
        return mat;
    }

    public static void Apply(GameObject go, Color c) => Apply(go, null, c, Vector2.one);

    public static void Apply(GameObject go, string texName, Color c) =>
        Apply(go, texName, c, Vector2.one);

    public static void Apply(GameObject go, string texName, Color c, Vector2 tiling,
                             NZMatKind kind = NZMatKind.Diffuse)
    {
        var renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;
        var mat = For(texName, c, tiling, kind);
        if (mat != null) renderer.sharedMaterial = mat;
        // No real-time shadows: shadow maps are far too expensive for
        // the target GPU. Blob shadows fake grounding instead.
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
