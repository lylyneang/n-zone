// N Zone diffuse shader (v1.2.0 realism pass).
// Still dependency-free by design: no LightMode tag, no light
// uniforms, no SH ambient, fixed sun direction, hemisphere ambient
// floor — cannot render black on any GLES3 driver (PowerVR GE8320
// included), and needs no shader-variant compilation at first use.
//
// v1.2.0 photographic upgrades, all cheap closed-form math:
//   - hemisphere ambient (cool sky from above, warm ground bounce)
//   - wrap diffuse for a soft terminator instead of a hard Lambert edge
//   - Blinn-Phong sun glint (_Specular/_Gloss, set per texture name
//     by NZoneMaterials; defaults suit template materials in Resources)
//   - fresnel sky reflection / rim, stronger on glossy surfaces
//   - gentle grade: exposure, warm highlights / cool shadows,
//     saturation, soft S-curve, slight screen-space vignette
//   - height-aware distance fog with sun-direction inscatter glow
// One pow() (specular) and one sqrt (view distance) per pixel; the
// rest is multiplies. half precision for colour (fp16 on PowerVR),
// float only for world position / directions.
Shader "NZone/Diffuse"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
        _Specular("Specular", Range(0,1)) = 0.12
        _Gloss("Gloss", Range(4,96)) = 20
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
                half3 albedo = tex.rgb * _Color.rgb;

                float3 n = normalize(i.wn);
                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                // Fixed sun, matching the directional light GameBootstrap sets.
                float3 sun = float3(0.458, 0.814, 0.356);

                // Hemisphere ambient: sky blue above, warm bounce below.
                // This is the brightness floor — the darkest possible
                // surface still gets ~0.36 warm ambient, never black.
                half hemiT = n.y * 0.5 + 0.5;
                half3 ambient = lerp(half3(0.36, 0.31, 0.24),
                                     half3(0.40, 0.50, 0.64), hemiT);

                // Wrap diffuse: light wraps 0.4 past the terminator,
                // smoothstep-shaped so faces/ground shade softly.
                half ndl = dot(n, sun);
                half wrap = saturate((ndl + 0.4) / 1.4);
                half diff = wrap * wrap * (3.0 - 2.0 * wrap);
                half3 sunCol = half3(1.08, 0.99, 0.84);
                half3 col = albedo * (ambient + sunCol * (diff * 0.68));

                // Sun glint (Blinn-Phong). Texture luminance modulates
                // it so water/metal sparkle where the texture is bright.
                float3 h = normalize(sun + v);
                half ndh = saturate(dot(n, h));
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                half spec = pow(ndh, _Gloss) * _Specular
                          * (0.65 + 0.7 * lum) * (0.25 + 0.75 * diff);
                col += sunCol * spec;

                // Fresnel sky reflection / rim: grazing angles pick up
                // sky colour, much stronger on glossy surfaces (water,
                // metal, glass) than on matte cloth or skin.
                half ndv = saturate(dot(n, v));
                half fres = 1.0 - ndv;
                fres = fres * fres * fres;
                col += half3(0.45, 0.62, 0.82) * fres * (0.06 + 0.30 * _Specular);

                // Gentle photographic grade.
                col *= 1.14; // exposure
                half gLum = dot(col, half3(0.299, 0.587, 0.114));
                // Split tone: cool shadows, warm highlights.
                col *= lerp(half3(0.97, 1.0, 1.05), half3(1.05, 1.0, 0.93),
                            saturate(gLum));
                col = lerp(half3(gLum, gLum, gLum), col, 1.12); // saturation
                half3 sc = saturate(col);
                col = lerp(col, sc * sc * (3.0 - 2.0 * sc), 0.30); // S-curve

                // Height-aware fog with sun inscatter: denser near the
                // ground, warm glow when looking toward the sun, capped
                // at 0.88 so distant silhouettes never fully vanish.
                half fogF = saturate((dist - 65.0) / 285.0);
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                fogF *= lerp(1.12, 0.50, saturate(i.wp.y / 50.0));
                half sv = saturate(dot(-v, sun));
                half sv2 = sv * sv;
                half inscatter = sv2 * sv2 * sv2; // pow6, no pow()
                half3 fogCol = lerp(half3(0.74, 0.85, 0.92),
                                    half3(1.0, 0.82, 0.58), inscatter * 0.55);
                fogCol = lerp(fogCol, half3(0.62, 0.76, 0.90),
                              saturate(i.wp.y / 80.0) * 0.35);
                col = lerp(col, fogCol, min(fogF * 0.88, 0.88));

                // Slight vignette (also applied in sky/transparent so
                // the whole frame grades consistently; HUD is UI, safe).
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
