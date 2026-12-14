// N Zone diffuse shader (v1.2.0 realistic-humans pass).
// Still dependency-free by design: no LightMode tag, no light
// uniforms, no SH ambient, fixed sun direction, hemisphere ambient
// floor — cannot render black on any GLES3 driver (PowerVR GE8320
// included), and needs no shader-variant compilation at first use.
//
// Realistic-humans upgrades (secret research team, 2026-12-13):
//   - per-material surface parameters (_Surface/_SpecColor/_WrapRGB,
//     set by NZoneMaterials.SurfaceFor): material separation —
//     matte cloth vs oily skin vs wet eyes vs metal — is the
//     biggest real-vs-toy cue
//   - coloured wrap diffuse (red scatters furthest in skin) +
//     backlight translucency (fake SSS through ears/nose/fingers),
//     gated by a uniform branch so scenery pays nothing
//   - dual-lobe skin specular (broad sheen + tight oil glint);
//     dielectric specular is white and albedo-independent (the old
//     luminance modulation was backwards)
//   - cloth sheen (grazing-angle fibre brightening) instead of
//     plastic specular on jackets
//   - Kajiya-Kay anisotropic hair highlight (tangent derived from
//     the normal; strands flow downward)
//   - vertex-colour AO (R) + SSS thickness (G): contact shadow
//     under chin/straps/pouches without shadow maps; white = no-op
//     so scenery is unchanged
//   - lower ambient floor + gentler grade (exposure/saturation)
//     so faces keep a modelling shadow side; hash dither vs banding
// Hemisphere ambient, height-aware fog with sun inscatter and the
// vignette from the earlier realism pass are kept.
// v1.5.0 scenery beauty: _Macro world-space large-scale variation
// (dry/lush patchiness, up-facing only, uniform-gated so heroes and
// props pay nothing) breaks ground tiling; fog unified with the
// cutout/transparent/sky shaders (start 48 m, range 240 m, one fog
// colour family); saturation grade eased so grass/foliage stop
// reading neon.
// Colour-grade upgrade (map beauty round): scenery gets a clearly
// richer grade — golden sun, deep sky-blue hemisphere, exposure
// 1.16, saturation 1.22, S-curve 0.36, stronger split tone, richer
// blue fog with stronger sun inscatter, stronger macro patchiness.
// Hero/skin materials are gated back toward the old gentle grade
// (via _Fill/_Surface.y/_HairAniso) so people don't go toy/neon,
// and _Warmth damps the extra grade so the lobby look is kept.
Shader "NZone/Diffuse"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
        _Specular("Specular", Range(0,1)) = 0.10
        _Gloss("Gloss", Range(4,96)) = 18
        // x=wrap, y=SSS strength, z=cloth sheen, w=fresnel scale
        _Surface("Surface", Vector) = (0.35, 0, 0, 1)
        _SpecColor("Spec Color", Color) = (1,1,1,1)
        _WrapRGB("Wrap RGB", Vector) = (0.35, 0.35, 0.35, 0)
        _DiffuseScale("Diffuse Scale", Range(0,1)) = 1
        _HairAniso("Hair Aniso", Range(0,1)) = 0
        _Fill("Hero Fill", Range(0,0.4)) = 0
        _Warmth("Golden Hour", Range(0,1)) = 0
        _Macro("Macro Variation", Range(0,1)) = 0
        _EmissionColor("Emission Color", Color) = (0,0,0,1)
        _EmissionStrength("Emission Strength", Range(0,3)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Pass
        {
            Cull Back ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half _Specular;
            half _Gloss;
            half4 _Surface;
            half4 _SpecColor;
            half4 _WrapRGB;
            half _DiffuseScale;
            half _HairAniso;
            half _Fill;
            half _Warmth;
            half _Macro;
            half4 _EmissionColor;
            half _EmissionStrength;

            // Cheap smooth value noise for macro variation.
            float NZHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7)))
                            * 43758.5453);
            }
            float NZNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(NZHash(i), NZHash(i + float2(1, 0)), f.x),
                            lerp(NZHash(i + float2(0, 1)),
                                 NZHash(i + float2(1, 1)), f.x), f.y);
            }

            struct appdata
            {
                float4 vertex:POSITION; float3 normal:NORMAL;
                float2 uv:TEXCOORD0; half4 color:COLOR;
            };
            struct v2f
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 wn:TEXCOORD1;
                float3 wp:TEXCOORD2;
                half4 vc:TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vc = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                half3 albedo = tex.rgb * _Color.rgb * _DiffuseScale;
                half ao = i.vc.r;            // vertex AO (1 = none)
                half thick = i.vc.g;         // SSS thickness (1 = thin)
                half emissionMask = i.vc.b;  // neon mask (0 = none)

                float3 n = normalize(i.wn);
                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                // Fixed sun, matching the directional light GameBootstrap sets.
                float3 sun = normalize(lerp(float3(0.458, 0.814, 0.356),
                                        float3(-0.52, 0.34, 0.78), _Warmth));
                half ndl = dot(n, sun);
                half ndv = saturate(dot(n, v));
                half fres = 1.0 - ndv;
                fres = fres * fres * fres;

                // Hero/skin mask for the colour grade below: hero
                // atlases carry _Fill > 0, skin/lips/eyes carry
                // _Surface.y (SSS), hair carries _HairAniso.
                // Scenery is ~0 (diffuse leaves only 0.08 SSS), so
                // scenery takes the full rich grade while people
                // stay near the old gentle grade. _Warmth damps
                // the extra grade so the lobby grade is preserved.
                half hero = saturate(max(_Fill * 5.0,
                    _Surface.y * 2.6 + _HairAniso * 0.6));
                half grade = (1.0 - hero * 0.85)
                           * (1.0 - _Warmth * 0.35);

                // Macro variation: ~37 m + ~9 m world-space patches
                // of dry-warm vs lush-cool ground, up-facing only.
                if (_Macro > 0.001)
                {
                    float m = (NZNoise(i.wp.xz * 0.027) * 0.65
                             + NZNoise(i.wp.xz * 0.11 + 13.7) * 0.35
                             - 0.5) * _Macro * saturate(n.y);
                    albedo *= 1.0 + m * 0.45;
                    albedo = lerp(albedo,
                                  albedo * half3(1.12, 1.02, 0.76),
                                  saturate(m * 1.7));
                    albedo = lerp(albedo,
                                  albedo * half3(0.84, 1.05, 0.90),
                                  saturate(-m * 1.7));
                }

                // Hemisphere ambient: sky blue above, warm bounce
                // below. Lower than before so faces keep modelling;
                // still a floor — never black. AO darkens ambient
                // more than direct sun (contact shadow).
                half hemiT = n.y * 0.5 + 0.5;
                // Richer sky-blue hemisphere + warmer ground bounce
                // for scenery; heroes keep the old ambient so skin
                // shadow sides don't go blue.
                half3 ambGround = lerp(half3(0.36, 0.28, 0.18),
                                       half3(0.33, 0.28, 0.20), hero);
                half3 ambSky = lerp(half3(0.28, 0.42, 0.60),
                                    half3(0.32, 0.42, 0.55), hero);
                half3 ambient = lerp(ambGround, ambSky, hemiT);
                // Golden-hour lobby grade (uniform, 0 in gameplay):
                // teal dusk sky ambient + warm ground bounce.
                ambient = lerp(ambient, lerp(half3(0.40, 0.24, 0.15),
                                             half3(0.20, 0.34, 0.46), hemiT),
                               _Warmth);

                // Coloured wrap diffuse: per-channel wrap makes the
                // terminator glow warm on skin (red scatters
                // furthest); grey wrap elsewhere = soft Lambert.
                half3 wrapRGB = _WrapRGB.rgb;
                half3 diffRGB = saturate((ndl + wrapRGB) / (1.0 + wrapRGB));
                diffRGB = diffRGB * diffRGB * (3.0 - 2.0 * diffRGB);
                // Warmer golden sun for scenery; heroes keep the
                // old sun colour so skin doesn't go orange.
                half3 sunCol = lerp(half3(1.22, 1.02, 0.72),
                                    half3(1.14, 1.00, 0.80), hero);
                sunCol = lerp(sunCol, half3(1.30, 0.74, 0.44), _Warmth);
                half3 col = albedo * (ambient * ao
                            + sunCol * diffRGB * (0.72 * (0.55 + 0.45 * ao)));

                // Hero-only portrait fill (uniform is 0 for scenery):
                // camera-facing people get soft warm frontal light
                // instead of rendering as backlit silhouettes.
                if (_Fill > 0.001)
                {
                    float3 fillDir = normalize(v * 0.75 +
                                               float3(-0.30, 0.50, 0.0));
                    half fillAmt = saturate((dot(n, fillDir) + 0.35) / 1.35);
                    fillAmt *= sqrt(fillAmt);
                    col += albedo * fillAmt * _Fill
                         * half3(1.0, 0.93, 0.84);
                }

                float3 h = normalize(sun + v);
                half ndh = saturate(dot(n, h));
                half diffGate = 0.25 + 0.75 * saturate(ndl * 0.5 + 0.5);

                if (_HairAniso > 0.01)
                {
                    // Kajiya-Kay: strands flow downward, tangent
                    // derived from the normal (no attribute needed).
                    // Two lobes: primary near-white, secondary
                    // tinted by hair colour; strand jitter from the
                    // hair texture luminance breaks the band up.
                    float3 up = abs(n.y) > 0.92 ? float3(0, 0, 1)
                                                : float3(0, 1, 0);
                    float3 t = normalize(cross(n, cross(up, n)));
                    half lum = dot(tex.rgb, half3(0.299, 0.587, 0.114));
                    float3 t1 = normalize(t - 0.18 * n
                                          + (lum - 0.5) * 0.35 * n);
                    float3 t2 = normalize(t + 0.10 * n);
                    half s1 = sqrt(saturate(1.0 - dot(t1, h) * dot(t1, h)));
                    half s2 = sqrt(saturate(1.0 - dot(t2, h) * dot(t2, h)));
                    col += sunCol * (pow(s1, 42.0) * 0.34
                          + albedo * pow(s2, 12.0) * 0.55) * diffGate;
                }
                else if (_Surface.y > 0.01)
                {
                    // Skin/lips/eyes: dual-lobe specular — broad
                    // sheen + tight oil glint, white (dielectric).
                    half spec = (0.10 * pow(ndh, 8.0)
                               + _Specular * pow(ndh, _Gloss)) * diffGate;
                    col += sunCol * _SpecColor.rgb * spec;
                    // Backlight translucency: light through thin
                    // parts (ears, nose edge, fingers) glows red.
                    float3 hd = normalize(sun + n * 0.4);
                    half trans = saturate(dot(v, -hd));
                    trans *= trans; trans *= trans;      // pow4
                    half thin = (0.30 + 0.70 * fres) * thick;
                    col += half3(0.55, 0.14, 0.07)
                         * trans * thin * _Surface.y;
                }
                else
                {
                    // Sun glint (Blinn-Phong), spec colour per
                    // material (white dielectric, tinted metal).
                    half spec = pow(ndh, _Gloss) * _Specular * diffGate;
                    col += sunCol * _SpecColor.rgb * spec;
                }

                // Cloth sheen: fabric brightens at grazing angles
                // with desaturated albedo — fibres, not plastic.
                if (_Surface.z > 0.01)
                {
                    half sheen = fres * fres
                               * saturate(ndl * 0.5 + 0.5) * _Surface.z;
                    col += lerp(albedo, half3(1, 1, 1), 0.45)
                         * sheen * 0.30;
                }

                // Fresnel sky reflection / rim, scaled per material
                // (strong on eyes/metal/water, weak on skin/cloth);
                // warmed on skin so rims don't go blue-grey.
                half3 fresCol = lerp(half3(0.38, 0.58, 0.88),
                                     half3(0.72, 0.55, 0.42),
                                     saturate(_Surface.y * 1.6));
                col += fresCol * fres * (0.05 + 0.30 * _Specular)
                     * _Surface.w;
                // Golden rim light in the lobby grade.
                col += half3(1.0, 0.62, 0.34) * fres * fres * 0.20 * _Warmth;

                // Photographic grade, gated by `grade` above:
                // scenery (grade 1) gets exposure 1.16, saturation
                // 1.22, S-curve 0.36 and a stronger split tone;
                // heroes (grade ~0.15-0.4) stay close to the old
                // gentle 1.09 / 1.05 / 0.24 so skin and jackets
                // don't go toy/neon.
                col *= lerp(1.12, 1.16, grade); // exposure (beauty2: heroes brighter)
                half gLum = dot(col, half3(0.299, 0.587, 0.114));
                // Split tone: cool blue shadows, warm highlights.
                half3 shadowTint = lerp(half3(0.985, 1.0, 1.03),
                                        half3(0.96, 0.99, 1.07), grade);
                half3 highTint = lerp(half3(1.04, 1.0, 0.94),
                                      half3(1.07, 1.0, 0.90), grade);
                col *= lerp(shadowTint, highTint, saturate(gLum));
                col = lerp(half3(gLum, gLum, gLum), col,
                           lerp(1.11, 1.22, grade)); // saturation (beauty2: heroes fresher)
                half3 sc = saturate(col);
                col = lerp(col, sc * sc * (3.0 - 2.0 * sc),
                           lerp(0.24, 0.36, grade)); // S-curve

                // Height-aware fog with sun inscatter: denser near the
                // ground, warm glow when looking toward the sun, capped
                // at 0.88 so distant silhouettes never fully vanish.
                half fogF = saturate((dist - lerp(48.0, 13.0, _Warmth)) / lerp(240.0, 78.0, _Warmth));
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                fogF *= lerp(1.08, 0.55, saturate(i.wp.y / 50.0));
                half sv = saturate(dot(-v, sun));
                half sv2 = sv * sv;
                half inscatter = sv2 * sv2 * sv2; // pow6, no pow()
                // Richer blue fog, stronger warm sun inscatter.
                half3 fogCol = lerp(half3(0.62, 0.78, 0.92),
                                    half3(1.05, 0.80, 0.48), inscatter * 0.78);
                fogCol = lerp(fogCol, half3(0.98, 0.70, 0.50), _Warmth * 0.85);
                fogCol = lerp(fogCol, half3(0.52, 0.72, 0.94),
                              saturate(i.wp.y / 80.0) * 0.35);
                col = lerp(col, fogCol, min(fogF * 0.88, 0.88));

                // Emissive neon (Kosal piping/soles/rifle lines):
                // added after grade + fog so cyan stays visibly
                // glowing in lobby and gameplay. Default strength
                // is 0, so every existing material is unchanged;
                // no bloom/post-processing dependency on the Y21.
                col += _EmissionColor.rgb * _EmissionStrength
                     * emissionMask;

                // Slight vignette (also applied in sky/transparent so
                // the whole frame grades consistently; HUD is UI, safe).
                float2 sp = i.pos.xy / _ScreenParams.xy - 0.5;
                sp.x *= _ScreenParams.x / _ScreenParams.y;
                col *= 1.0 - 0.16 * saturate((dot(sp, sp) - 0.18) / 0.75);

                // Hash dither (~1/255) kills banding on smooth skin.
                half dith = frac(sin(dot(i.pos.xy,
                    float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                col += dith * (1.0 / 255.0);

                return half4(col, tex.a * _Color.a);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
