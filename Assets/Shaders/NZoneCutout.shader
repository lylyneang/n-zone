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
                    albedo *= 1.0 + m * 0.30;
                    albedo = lerp(albedo,
                                  albedo * half3(1.08, 1.02, 0.82),
                                  saturate(m * 1.4));
                    albedo = lerp(albedo,
                                  albedo * half3(0.88, 1.02, 0.94),
                                  saturate(-m * 1.4));
                }

                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                float3 n = normalize(i.wn);
                // Double-sided foliage: light the side we can see.
                n *= sign(dot(n, v) + 0.0001);
                float3 sun = normalize(lerp(float3(0.458, 0.814, 0.356), float3(-0.52, 0.34, 0.78), _Warmth));

                half hemiT = n.y * 0.5 + 0.5;
                half3 ambient = lerp(half3(0.36, 0.31, 0.24),
                                     half3(0.40, 0.50, 0.64), hemiT);
                ambient = lerp(ambient, lerp(half3(0.42, 0.26, 0.16),
                                             half3(0.22, 0.36, 0.48), hemiT),
                               _Warmth);
                half ndl = dot(n, sun);
                half wrap = saturate((ndl + 0.4) / 1.4);
                half diff = wrap * wrap * (3.0 - 2.0 * wrap);
                half3 sunCol = lerp(half3(1.08, 0.99, 0.84), half3(1.32, 0.76, 0.46), _Warmth);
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
                col += half3(0.45, 0.62, 0.82) * fres * (0.06 + 0.30 * _Specular);

                // Backlit translucency: sun shining through the leaf
                // toward the camera glows warm green.
                half sv = saturate(dot(-v, sun));
                half sv2 = sv * sv;
                col += albedo * half3(1.0, 0.85, 0.55)
                     * (sv2 * sv2) * saturate(0.35 - ndl) * 0.55;

                // Same gentle grade as NZone/Diffuse.
                col *= 1.14;
                half gLum = dot(col, half3(0.299, 0.587, 0.114));
                col *= lerp(half3(0.97, 1.0, 1.05), half3(1.05, 1.0, 0.93),
                            saturate(gLum));
                col = lerp(half3(gLum, gLum, gLum), col, 1.06);
                half3 sc = saturate(col);
                col = lerp(col, sc * sc * (3.0 - 2.0 * sc), 0.30);

                // Same height fog + sun inscatter as NZone/Diffuse.
                half fogF = saturate((dist - lerp(48.0, 13.0, _Warmth)) / lerp(240.0, 78.0, _Warmth));
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                fogF *= lerp(1.08, 0.55, saturate(i.wp.y / 50.0));
                half inscatter = sv2 * sv2 * sv2;
                half3 fogCol = lerp(half3(0.70, 0.82, 0.90),
                                    half3(1.0, 0.79, 0.52), inscatter * 0.62);
                fogCol = lerp(fogCol, half3(0.62, 0.76, 0.90),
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
