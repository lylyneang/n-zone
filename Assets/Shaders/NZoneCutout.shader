// N Zone alpha-cutout shader (v1.2.0 realism pass) — foliage, fronds,
// grass tufts. Same dependency-free lighting model as NZone/Diffuse
// (fixed sun, hemisphere floor, no light uniforms — cannot render
// black on PowerVR GE8320 GLES3), plus two foliage-specific touches:
//   - the normal is flipped toward the viewer, so back faces of
//     double-sided leaves are lit instead of going dark
//   - a backlit translucency glow when looking toward the sun
//     through leaves
// Alpha behaviour: ZWrite On, AlphaTest queue — sorting/depth as
// before. v1.5.0 mip-coverage preservation: the foliage texture
// metas enable mipMapsPreserveCoverage (alphaTestReferenceValue
// 0.45) and the clip threshold eases with screen-space footprint
// (fwidth of uv, GLES3 core derivatives) so distant leaves keep
// their mass instead of dissolving. True AlphaToMask is NOT used:
// MSAA is off on the Vivo Y21 (GameBootstrap), where it would be a
// no-op at best. _Macro adds the same world-space patchiness as
// NZone/Diffuse so canopies vary across the map.
// Colour-grade upgrade: sun/ambient/grade/fog matched to the new
// richer NZone/Diffuse scenery grade (golden sun, deep sky-blue
// hemisphere, exposure 1.16, saturation 1.19, S-curve 0.36) so
// foliage sits in the same light as the ground; backlit leaf
// translucency strengthened (wide + tight lobe).
Shader "NZone/Cutout"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
        _Specular("Specular", Range(0,1)) = 0.22
        _Gloss("Gloss", Range(4,96)) = 22
        _Warmth("Golden Hour", Range(0,1)) = 0
        _Macro("Macro Variation", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 100
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            half4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half _Specular;
            half _Gloss;
            half _Warmth;
            half _Macro;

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

            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct v2f
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 wn:TEXCOORD1;
                float3 wp:TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                // Coverage-preserving clip: as the texel footprint
                // grows (minification), mip alpha averages toward
                // the coverage fraction; easing the threshold from
                // 0.45 toward 0.34 keeps distant foliage solid.
                // Near the camera fwidth is tiny: threshold is the
                // authored 0.45, edges unchanged.
                float footprint = max(fwidth(i.uv.x), fwidth(i.uv.y));
                half cutoff = 0.45 - 0.11
                    * saturate(log2(max(footprint * 384.0, 1.0)) / 3.0);
                clip(tex.a - cutoff);
                half3 albedo = tex.rgb * _Color.rgb;
                if (_Macro > 0.001)
                {
                    float m = (NZNoise(i.wp.xz * 0.045) - 0.5)
                            * _Macro;
                    albedo *= 1.0 + m * 0.42;
                    albedo = lerp(albedo,
                                  albedo * half3(1.11, 1.02, 0.78),
                                  saturate(m * 1.6));
                    albedo = lerp(albedo,
                                  albedo * half3(0.85, 1.04, 0.91),
                                  saturate(-m * 1.6));
                }

                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                float3 n = normalize(i.wn);
                // Double-sided foliage: light the side we can see.
                n *= sign(dot(n, v) + 0.0001);
                float3 sun = normalize(lerp(float3(0.458, 0.814, 0.356), float3(-0.52, 0.34, 0.78), _Warmth));

                half hemiT = n.y * 0.5 + 0.5;
                // Same rich hemisphere family as NZone/Diffuse,
                // lifted a touch so canopies don't go muddy.
                half3 ambient = lerp(half3(0.38, 0.30, 0.19),
                                     half3(0.34, 0.47, 0.68), hemiT);
                ambient = lerp(ambient, lerp(half3(0.42, 0.26, 0.16),
                                             half3(0.22, 0.36, 0.48), hemiT),
                               _Warmth);
                half ndl = dot(n, sun);
                half wrap = saturate((ndl + 0.4) / 1.4);
                half diff = wrap * wrap * (3.0 - 2.0 * wrap);
                // Golden sun matched to NZone/Diffuse scenery.
                half3 sunCol = lerp(half3(1.20, 1.01, 0.74), half3(1.32, 0.76, 0.46), _Warmth);
                half3 col = albedo * (ambient + sunCol * (diff * 0.68));

                // Waxy leaf sheen (weaker than water/metal via _Specular).
                float3 h = normalize(sun + v);
                half ndh = saturate(dot(n, h));
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                half spec = pow(ndh, _Gloss) * _Specular
                          * (0.65 + 0.7 * lum) * (0.25 + 0.75 * diff);
                col += sunCol * spec;

                half ndv = saturate(dot(n, v));
                half fres = 1.0 - ndv;
                fres = fres * fres * fres;
                col += half3(0.38, 0.58, 0.88) * fres * (0.06 + 0.30 * _Specular);

                // Backlit translucency: sun shining through the leaf
                // toward the camera glows warm green. Wide soft lobe
                // (pow2) for the through-canopy feel plus the tight
                // pow4 core; both cheap multiplies, no pow().
                half sv = saturate(dot(-v, sun));
                half sv2 = sv * sv;
                col += albedo * half3(1.05, 0.88, 0.50)
                     * (sv2 * 0.16 + sv2 * sv2 * 0.70)
                     * saturate(0.45 - ndl);

                // Same rich scenery grade as NZone/Diffuse
                // (saturation a touch lower: foliage goes neon
                // first). _Warmth damps the extra grade so the
                // lobby foliage keeps its golden-hour look.
                half grade = 1.0 - _Warmth * 0.35;
                col *= lerp(1.09, 1.16, grade);
                half gLum = dot(col, half3(0.299, 0.587, 0.114));
                col *= lerp(lerp(half3(0.985, 1.0, 1.03),
                                 half3(0.96, 0.99, 1.07), grade),
                            lerp(half3(1.04, 1.0, 0.94),
                                 half3(1.07, 1.0, 0.90), grade),
                            saturate(gLum));
                col = lerp(half3(gLum, gLum, gLum), col,
                           lerp(1.05, 1.19, grade));
                half3 sc = saturate(col);
                col = lerp(col, sc * sc * (3.0 - 2.0 * sc),
                           lerp(0.24, 0.36, grade));

                // Same height fog + sun inscatter as NZone/Diffuse.
                half fogF = saturate((dist - lerp(48.0, 13.0, _Warmth)) / lerp(240.0, 78.0, _Warmth));
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                fogF *= lerp(1.08, 0.55, saturate(i.wp.y / 50.0));
                half inscatter = sv2 * sv2 * sv2;
                half3 fogCol = lerp(half3(0.62, 0.78, 0.92),
                                    half3(1.05, 0.80, 0.48), inscatter * 0.78);
                fogCol = lerp(fogCol, half3(0.52, 0.72, 0.94),
                              saturate(i.wp.y / 80.0) * 0.35);
                fogCol = lerp(fogCol, half3(0.98, 0.70, 0.50), _Warmth * 0.85);
                col = lerp(col, fogCol, min(fogF * 0.88, 0.88));

                float2 sp = i.pos.xy / _ScreenParams.xy - 0.5;
                sp.x *= _ScreenParams.x / _ScreenParams.y;
                col *= 1.0 - 0.16 * saturate((dot(sp, sp) - 0.18) / 0.75);

                return half4(col, tex.a * _Color.a);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
