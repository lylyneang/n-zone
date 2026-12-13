// N Zone — NZoneMaterials.cs
// Shared flat-colour materials for every primitive in the game (map,
// characters, cover walls), using the tiny NZone/Diffuse shader.
//
// Why not the built-in Standard shader: it is huge, and compiling it
// on first render can stall or hang weak PowerVR drivers (the user's
// Vivo Y21 / GE8320 sat on the loading screen forever when the first
// map objects rendered behind it). The custom shader is a few lines
// and compiles instantly. The template material lives in Resources
// so the shader is always included in the build (Shader.Find alone
// only finds shaders already in the build).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class NZoneMaterials
{
    static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
    static Material template;
    static bool templateTried;

    static Material Template()
    {
        if (templateTried) return template;
        templateTried = true;
        template = Resources.Load<Material>("NZoneDiffuse");
        if (template == null)
        {
            // Fallbacks, cheapest first. All use _Color.
            var shader = Shader.Find("Mobile/Diffuse")
                      ?? Shader.Find("Unlit/Color")
                      ?? Shader.Find("Standard");
            if (shader != null) template = new Material(shader);
        }
        return template;
    }

    // One shared material per colour — hundreds of primitives sharing
    // a handful of materials is far cheaper on a weak GPU than a
    // fresh material instance per object. Null only if no shader at
    // all is available (headless test player); callers stay null-safe.
    public static Material For(Color c)
    {
        if (cache.TryGetValue(c, out var cached)) return cached;
        var t = Template();
        if (t == null) return null;
        var mat = new Material(t) { color = c };
        cache[c] = mat;
        return mat;
    }

    public static void Apply(GameObject go, Color c)
    {
        var renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;
        var mat = For(c);
        if (mat != null) renderer.sharedMaterial = mat;
        // No real-time shadows anywhere: shadow maps are far too
        // expensive for the target GPU (see GameBootstrap).
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
