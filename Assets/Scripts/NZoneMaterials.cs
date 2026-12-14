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
    // ForTexture cache keyed by managed texture identity: Unity
    // instance IDs are reused after generated atlases are freed,
    // which returned another palette's material (rotated shop
    // colours). ReferenceEquals verification prevents that.
    static readonly Dictionary<string, System.Tuple<Texture, Material>>
        texMatCache = new Dictionary<string, System.Tuple<Texture, Material>>();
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
        if (n == "sky" || n == "blobshadow" || n == "sunglow" ||
            n == "cloud" || n == "cloudshadow")
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 1;
        }
        else if (n == "frond" || n == "bush" || n == "grasstuft" ||
                 n == "foliagecard")
        {
            // Alpha-cutout foliage (v1.5.0): bilinear + negative mip
            // bias, and the importer metas for these four textures
            // enable mipMapsPreserveCoverage with
            // alphaTestReferenceValue 0.45 (the shader clip), so
            // minified mips keep their leaf coverage instead of
            // thinning to nothing. foliageCard was missing here and
            // got trilinear, which blended its alpha across mips.
            // (leaf is opaque canopy mass: trilinear below.)
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.mipMapBias = -0.4f;
        }
        else if (n.StartsWith("face") || n == "skin" || n == "hair" ||
                 n == "eye")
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

    // Per-material surface parameters (realistic-humans pass,
    // secret research team 2026-12-13): material separation is the
    // biggest real-vs-toy cue, so skin/lips/eyes/hair/cloth/
    // leather/polymer/metal each get their own wrap, SSS, sheen,
    // fresnel scale, specular colour and diffuse scale in the one
    // dependency-free shader (uniforms only — no variants).
    // Deterministic from (texName, kind); folded into the cache key.
    struct Surface
    {
        public float specular, gloss, diffuseScale, hairAniso, fill, macro;
        public Vector4 surf;      // wrap, SSS, sheen, fresnel scale
        public Vector4 wrapRGB;   // per-channel wrap (skin)
        public Color specColor;
    }

    static Surface SurfaceFor(string texName, NZMatKind kind)
    {
        string n = (texName ?? "").ToLowerInvariant();
        var s = new Surface
        {
            specular = 0.10f, gloss = 18f, diffuseScale = 1f, hairAniso = 0f,
            fill = 0f, macro = 0f,
            surf = new Vector4(0.35f, 0f, 0f, 1f),
            wrapRGB = new Vector4(0.35f, 0.35f, 0.35f, 0f),
            specColor = Color.white,
        };
        void Set(float wrap, float sss, float sheen, float fres,
                 float spec, float gloss)
        {
            s.surf = new Vector4(wrap, sss, sheen, fres);
            s.wrapRGB = new Vector4(wrap, wrap, wrap, 0f);
            s.specular = spec; s.gloss = gloss;
        }
        // Licensed hero atlases mix surfaces in three materials.
        // Give each atlas a beauty profile instead of the generic
        // default: skin/hair/eyes on head, cloth + hands on body,
        // fabric/gear on gear. Fill is a gentle portrait light so
        // camera-facing heroes are not backlit silhouettes.
        if (n == "herorifle")
        {
            // Textured held rifle: metal/polymer separation without
            // the gear atlas cloth sheen or an over-dark diffuse.
            Set(0.05f, 0f, 0f, 0.85f, 0.50f, 36f);
            s.specColor = new Color(0.82f, 0.84f, 0.87f);
            s.diffuseScale = 0.88f; s.fill = 0.08f;
        }
        else if (n.EndsWith("_head"))
        {
            // People-team pass: stronger sky rim + portrait fill so
            // faces separate from sky/grass at phone distance.
            Set(0.55f, 0.18f, 0f, 0.85f, 0.22f, 48f);
            s.wrapRGB = new Vector4(0.65f, 0.45f, 0.30f, 0f);
            s.diffuseScale = 1.00f; s.fill = 0.18f;
        }
        else if (n.EndsWith("_body"))
        {
            Set(0.22f, 0.06f, 0.32f, 0.70f, 0.08f, 12f);
            s.diffuseScale = 1.04f; s.fill = 0.15f;
        }
        else if (n.EndsWith("_gear"))
        {
            Set(0.18f, 0f, 0.25f, 0.80f, 0.16f, 24f);
            s.diffuseScale = 1.03f; s.fill = 0.15f;
        }
        else if (kind == NZMatKind.Transparent || kind == NZMatKind.Sky)
            Set(0.35f, 0f, 0f, 1f, 0f, 8f);
        else if (n.StartsWith("face") || n.Contains("skin"))
        {
            // Skin: coloured wrap (red scatters furthest), SSS
            // translucency, white dual-lobe specular, weak fresnel.
            Set(0.55f, 0.35f, 0f, 0.45f, 0.22f, 28f);
            s.wrapRGB = new Vector4(0.65f, 0.45f, 0.30f, 0f);
        }
        else if (n == "ear")
        {
            Set(0.60f, 0.80f, 0f, 0.45f, 0.20f, 26f);
            s.wrapRGB = new Vector4(0.70f, 0.48f, 0.32f, 0f);
        }
        else if (n.Contains("lips"))
        {
            Set(0.60f, 0.50f, 0f, 0.50f, 0.45f, 48f);
            s.wrapRGB = new Vector4(0.68f, 0.46f, 0.32f, 0f);
        }
        else if (n.Contains("eye"))
            Set(0.30f, 0.15f, 0f, 1f, 0.90f, 96f);   // wet eyeball
        else if (n.Contains("hair"))
        {
            Set(0.25f, 0.10f, 0f, 0.6f, 0.30f, 42f);
            s.hairAniso = 1f;                          // Kajiya-Kay
        }
        else if (n.Contains("jacket") || n.Contains("shirt") ||
                 n.Contains("fabric") || n.Contains("krama") ||
                 n.Contains("camo") || n.Contains("pants") ||
                 n.Contains("sleeve") || n.Contains("cap") ||
                 n.Contains("backpack") || n.Contains("cloth") ||
                 n.Contains("glove") || n.Contains("belt") ||
                 n.Contains("hat") || n.Contains("bag") || n == "stripes")
            Set(0.15f, 0f, 0.50f, 0.3f, 0.03f, 8f);   // cotton cloth
        else if (n.Contains("denim") || n.Contains("vest"))
            Set(0.12f, 0f, 0.35f, 0.3f, 0.04f, 10f);  // webbing/denim
        else if (n.Contains("boot") || n.Contains("shoe"))
            Set(0.20f, 0f, 0.10f, 0.6f, 0.30f, 30f);  // leather
        else if (n == "gunpolymer")
            Set(0.10f, 0f, 0.15f, 0.4f, 0.08f, 14f);  // polymer
        else if (n.Contains("gunmetal") || n.Contains("rifle") || n == "metal")
        {
            Set(0f, 0f, 0f, 1f, 0.75f, 40f);          // metal
            s.specColor = new Color(0.80f, 0.82f, 0.85f);
            s.diffuseScale = 0.55f;
        }
        else if (n == "vehicleglass")
        {
            // Dedicated vehicle glass (v1.5.0): reflective blue-grey
            // with a tight sun glint and strong sky fresnel, so
            // windscreens read as glass, not black panels. One
            // shared material for every vehicle (merged).
            Set(0.05f, 0f, 0f, 1.25f, 0.95f, 72f);
            s.specColor = new Color(0.88f, 0.94f, 1f);
        }
        else if (n == "water") Set(0.2f, 0f, 0f, 1f, 0.90f, 64f);
        else if (n == "glass") Set(0.2f, 0f, 0f, 1f, 0.85f, 48f);
        else if (n == "leaf" || n == "frond" || n == "bush" ||
                 n == "grasstuft" || n == "foliagecard")
            Set(0.30f, 0.08f, 0.10f, 0.6f, 0.28f, 24f);
        else if (n == "rooftile") Set(0.3f, 0f, 0f, 0.8f, 0.30f, 30f);
        else if (n == "wood" || n == "wooddark" || n == "palmbark" ||
                 n == "treebark")
            Set(0.3f, 0f, 0.05f, 0.6f, 0.15f, 18f);
        else if (n == "stone" || n == "rock")
            Set(0.3f, 0f, 0f, 0.6f, 0.12f, 16f);
        else if (kind == NZMatKind.Cutout)
            Set(0.3f, 0.05f, 0.05f, 0.6f, 0.22f, 22f);
        // World-space macro variation (v1.5.0, shader _Macro):
        // large-scale dry/lush patchiness on ground surfaces breaks
        // texture tiling across the 400 m map. Determined by texture
        // name only, so it never splits a shared material. Heroes,
        // clothes and props stay 0 (uniform branch, no cost).
        if (n == "grass") s.macro = 1f;
        else if (n == "rice") s.macro = 0.8f;
        else if (n == "dirt") s.macro = 0.7f;
        else if (n == "sand") s.macro = 0.55f;
        else if (n == "distanthill") s.macro = 0.8f;
        else if (n == "leaf") s.macro = 0.35f;
        else if (n == "stone" || n == "rock") s.macro = 0.3f;
        else if (n == "frond" || n == "bush" || n == "grasstuft" ||
                 n == "foliagecard") s.macro = 0.5f;
        return s;
    }

    // One shared material per (kind, texture, colour, tiling) — the
    // whole map shares a few dozen materials, which keeps draw-call
    // state changes cheap on a weak GPU. Null only if no shader at
    // all is available (headless); callers stay null-safe.
    public static Material For(Color c) => For(null, c, Vector2.one, NZMatKind.Diffuse);

    public static Material For(string texName, Color c) => For(texName, c, Vector2.one, NZMatKind.Diffuse);

    public static Material For(string texName, Color c, Vector2 tiling, NZMatKind kind = NZMatKind.Diffuse, float warmth = 0f,
                               Color? emission = null, float emissionStrength = 0f)
    {
        // Quantize colour/tiling so near-identical materials share
        // one material (and one merged draw call) instead of dozens.
        c = new Color(Mathf.Round(c.r * 20f) / 20f, Mathf.Round(c.g * 20f) / 20f,
                      Mathf.Round(c.b * 20f) / 20f, Mathf.Round(c.a * 20f) / 20f);
        tiling = new Vector2(Mathf.Max(0.5f, Mathf.Round(tiling.x * 2f) / 2f),
                             Mathf.Max(0.5f, Mathf.Round(tiling.y * 2f) / 2f));
        Surface s = SurfaceFor(texName, kind);
        string key = kind + "|" + texName + "|" + c.r.ToString("0.00") + "," +
                     c.g.ToString("0.00") + "," + c.b.ToString("0.00") + "," +
                     c.a.ToString("0.00") + "|" + tiling.x.ToString("0.0") + "x" +
                     tiling.y.ToString("0.0") + "|s" + s.specular.ToString("0.00") +
                     "g" + s.gloss.ToString("0") + "|w" + warmth.ToString("0.00") +
                     "|m" + s.macro.ToString("0.00") +
                     "|e" + (emission?.ToString() ?? "none") +
                     emissionStrength.ToString("0.00");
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
        // Guarded: transparent/sky/cutout shaders (and any fallback
        // shader) may lack these properties; template materials in
        // Resources predate them and take shader defaults until set.
        if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", s.specular);
        if (mat.HasProperty("_Gloss")) mat.SetFloat("_Gloss", s.gloss);
        if (mat.HasProperty("_Surface")) mat.SetVector("_Surface", s.surf);
        if (mat.HasProperty("_WrapRGB")) mat.SetVector("_WrapRGB", s.wrapRGB);
        if (mat.HasProperty("_SpecColor")) mat.SetColor("_SpecColor", s.specColor);
        if (mat.HasProperty("_DiffuseScale"))
            mat.SetFloat("_DiffuseScale", s.diffuseScale);
        if (mat.HasProperty("_HairAniso")) mat.SetFloat("_HairAniso", s.hairAniso);
        if (mat.HasProperty("_Fill")) mat.SetFloat("_Fill", s.fill);
        if (mat.HasProperty("_Warmth")) mat.SetFloat("_Warmth", warmth);
        if (mat.HasProperty("_Macro")) mat.SetFloat("_Macro", s.macro);
        if (kind == NZMatKind.Diffuse)
        {
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.SetFloat("_EmissionStrength", emissionStrength);
        }
        cache[key] = mat;
        return mat;
    }

    // Sculpted-hero material remap: same NZone/Diffuse shader (with
    // its vertex-colour AO multiply and cannot-render-black floor),
    // but the texture comes from the imported FBX material / hero
    // texture folder instead of Resources/Textures. Surface
    // parameters are picked from the material name (Face/Skin/Eye/
    // Hair/Jacket/...), so placeholder (15 materials) and final
    // atlased heroes (<=3) both get material separation for free.
    // Shared/cached like For(): 12 characters reuse a handful of
    // materials instead of cloning per character.
    public static Material ForTexture(Texture tex, Color c, string surfaceKey, float warmth = 0f, float fillBoost = 0f,
                                      Color? emission = null, float emissionStrength = 0f)
    {
        c = new Color(Mathf.Round(c.r * 20f) / 20f, Mathf.Round(c.g * 20f) / 20f,
                      Mathf.Round(c.b * 20f) / 20f, 1f);
        string key = "hero|" + (tex != null
                         ? System.Runtime.CompilerServices.RuntimeHelpers
                               .GetHashCode(tex).ToString()
                         : "none") +
                     "|" + surfaceKey + "|" + c.r.ToString("0.00") + "," +
                     c.g.ToString("0.00") + "," + c.b.ToString("0.00") +
                     "|w" + warmth.ToString("0.00") + "f" + fillBoost.ToString("0.00") +
                     "|e" + (emission?.ToString() ?? "none") +
                     emissionStrength.ToString("0.00");
        if (texMatCache.TryGetValue(key, out var hit) &&
            ReferenceEquals(hit.Item1, tex) && hit.Item2 != null)
            return hit.Item2;
        var t = Template(NZMatKind.Diffuse);
        if (t == null) return null;
        Surface s = SurfaceFor(surfaceKey, NZMatKind.Diffuse);
        var mat = new Material(t) { color = c, name = "Hero_" + surfaceKey };
        if (tex != null) mat.mainTexture = tex;
        if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", s.specular);
        if (mat.HasProperty("_Gloss")) mat.SetFloat("_Gloss", s.gloss);
        if (mat.HasProperty("_Surface")) mat.SetVector("_Surface", s.surf);
        if (mat.HasProperty("_WrapRGB")) mat.SetVector("_WrapRGB", s.wrapRGB);
        if (mat.HasProperty("_SpecColor")) mat.SetColor("_SpecColor", s.specColor);
        if (mat.HasProperty("_DiffuseScale"))
            mat.SetFloat("_DiffuseScale", s.diffuseScale);
        if (mat.HasProperty("_HairAniso")) mat.SetFloat("_HairAniso", s.hairAniso);
        if (mat.HasProperty("_Fill")) mat.SetFloat("_Fill", s.fill + fillBoost);
        if (mat.HasProperty("_Warmth")) mat.SetFloat("_Warmth", warmth);
        mat.SetColor("_EmissionColor", emission ?? Color.black);
        mat.SetFloat("_EmissionStrength", emissionStrength);
        texMatCache[key] = System.Tuple.Create(tex, mat);
        return mat;
    }

    // Fully transparent material used to hide a merged-in rifle
    // submesh when the hand-parented weapon visual replaces it.
    // Same draw call count as the submesh it hides, writes no depth.
    public static Material Invisible()
    {
        if (cache.TryGetValue("invisible", out var cached)) return cached;
        var t = Template(NZMatKind.Transparent);
        if (t == null) return null;
        var mat = new Material(t) { color = new Color(0f, 0f, 0f, 0f),
                                    name = "Hero_Invisible" };
        cache["invisible"] = mat;
        return mat;
    }

    public static void Apply(GameObject go, Color c) => Apply(go, null, c, Vector2.one);

    public static void Apply(GameObject go, string texName, Color c) =>
        Apply(go, texName, c, Vector2.one);

    public static void Apply(GameObject go, string texName, Color c, Vector2 tiling,
                             NZMatKind kind = NZMatKind.Diffuse, float warmth = 0f)
    {
        var renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;
        var mat = For(texName, c, tiling, kind, warmth);
        if (mat != null) renderer.sharedMaterial = mat;
        // No real-time shadows: shadow maps are far too expensive for
        // the target GPU. Blob shadows fake grounding instead.
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
