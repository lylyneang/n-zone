// N Zone transparent shader (v1.2.0 realism pass) — blob shadows,
// sun glow, clouds. Deliberately stays UNLIT like v1.1.0: blob
// shadows must remain plain dark alpha and the sun glow plain warm
// alpha, so no diffuse/specular here. Only photographic touches:
//   - mild saturation / exposure so clouds match the graded world
//   - gentle distance haze, capped at 0.35 and scaled by luminance
//     so distant blob shadows stay dark (never fog-coloured patches)
//     and the far sun glow keeps its warm colour (fog toward the
//     sun is warm inscatter, matching NZone/Diffuse)
//   - same slight vignette as the opaque shaders
// Blending/depth unchanged: SrcAlpha/OneMinusSrcAlpha, ZWrite Off,
// Transparent queue. v1.5.0: fog unified with the opaque shaders
// (48 m / 240 m, same fog colour) and alpha is softened with a
// gentle power curve so cloud/decal edges feather instead of
// ending in a visible quad-shaped plateau; blob shadows are dark
// and low-alpha, the curve only makes them a touch softer.
// Colour-grade upgrade: grade/fog matched to the richer diffuse
// scenery grade (saturation 1.14, exposure 1.08, mild split tone,
// richer blue fog + stronger inscatter). No fresnel/sparkle here:
// this shader has no normal input and water does NOT use it
// (water is NZone/Diffuse, which already has fresnel) — its users
// are blob shadows, clouds, motes, decals, lobby/weapon glow, all
// of which a fresnel term would break. Blob shadows stay black:
// every grade term is multiplicative on a near-zero colour and
// the haze stays luminance-gated.
Shader "NZone/Transparent"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        LOD 100
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 wp:TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                half3 col = tex.rgb * _Color.rgb;

                // Grade matched toward the diffuse scenery grade —
                // still no S-curve, so soft alpha edges and shadow
                // darkness are untouched. Mild split tone (cool
                // shadows / warm highlights) like the opaque pass.
                half lum = dot(col, half3(0.299, 0.587, 0.114));
                col *= lerp(half3(0.98, 1.0, 1.04),
                            half3(1.05, 1.0, 0.92), saturate(lum));
                col = lerp(half3(lum, lum, lum), col, 1.14) * 1.08;

                // Gentle haze for distant clouds; luminance scaling
                // keeps blob shadows dark at any distance.
                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                float3 sun = float3(0.458, 0.814, 0.356);
                half fogF = saturate((dist - 48.0) / 240.0);
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                half sv = saturate(dot(-v, sun));
                half sv2 = sv * sv;
                half3 fogCol = lerp(half3(0.62, 0.78, 0.92),
                                    half3(1.05, 0.80, 0.48),
                                    (sv2 * sv2 * sv2) * 0.78);
                col = lerp(col, fogCol,
                           fogF * 0.35 * saturate(lum * 2.0));

                float2 sp = i.pos.xy / _ScreenParams.xy - 0.5;
                sp.x *= _ScreenParams.x / _ScreenParams.y;
                col *= 1.0 - 0.16 * saturate((dot(sp, sp) - 0.18) / 0.75);

                // Feathered alpha: pow curve pulls the mid-alpha
                // plateau down so soft sprites melt into the sky /
                // ground instead of showing their quad silhouette.
                half a = tex.a * _Color.a;
                a = a * (0.55 + 0.45 * a);
                return half4(col, a);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
