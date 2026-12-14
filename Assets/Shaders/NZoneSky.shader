// N Zone sky dome shader (v1.2.0 realism pass).
// Unlit, BackSide (Cull Front), Background queue, no depth write,
// no dependencies — never black. The painted sky texture is blended
// with an analytic gradient so the horizon always matches the fog
// colour used by NZone/Diffuse (0.62, 0.78, 0.92) and the zenith
// stays deep blue even if the texture changes. Adds a warm horizon
// haze band and a sun halo/disc in the fixed sun direction.
// No procedural clouds here on purpose: cloud geometry and the sky
// texture are owned by the scenery/texture work — doubling them
// would look cluttered. Same slight vignette as the world shaders.
// v1.5.0: this shader's sun is now the ONLY sun in the gameplay
// sky (the separate SunGlow quad in MapBuilder was removed — it
// doubled the disc). Halo tiers widened so the single sun still
// reads warm and present; warmth sun direction aligned with
// NZone/Diffuse; zenith softened from saturated royal blue.
// Colour-grade upgrade: deeper azure zenith with a mid-blue band,
// golden horizon haze (wider/stronger), texture weight eased so
// the analytic gradient carries the colour, larger/brighter sun
// (extra pow8 halo tier + pow32 disc shoulder). Sun direction
// unchanged, still matching NZone/Diffuse at _Warmth = 0.
Shader "NZone/Sky"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
        _Warmth("Golden Hour", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" }
        LOD 100
        Pass
        {
            Cull Front ZWrite Off ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half _Warmth;

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 dir:TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                // View direction to this dome point, so the gradient
                // and sun halo stay correct wherever the player stands.
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.dir = wp - _WorldSpaceCameraPos;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half4 tex = tex2D(_MainTex, i.uv);

                // Analytic gradient: horizon matches scene fog,
                // zenith deep blue, below-horizon warm haze (seen
                // over the sea / past the map edge).
                half y = dir.y;
                half3 horizon = lerp(half3(0.66, 0.80, 0.92),
                                     half3(1.02, 0.68, 0.44), _Warmth);
                half3 mid     = lerp(half3(0.28, 0.56, 0.90),
                                     half3(0.16, 0.34, 0.62), _Warmth);
                half3 zenith  = lerp(half3(0.10, 0.36, 0.80),
                                     half3(0.08, 0.26, 0.52), _Warmth);
                half3 below   = lerp(half3(0.72, 0.82, 0.90),
                                     half3(0.85, 0.58, 0.44), _Warmth);
                // Two-stop gradient: horizon -> azure mid band ->
                // deep zenith, so the blue stays rich at eye level
                // instead of washing to pale horizon colour.
                half up = saturate(y);
                half3 skyGrad = lerp(horizon, mid,
                                     sqrt(saturate(up * 2.2)));
                skyGrad = lerp(skyGrad, zenith,
                               up * up * (3.0 - 2.0 * up));
                half3 grad = lerp(lerp(horizon, below, saturate(-y * 3.0)),
                                  skyGrad, step(0.0, y));

                // Texture carries the painted detail (clouds etc.);
                // gradient guarantees the overall photographic falloff.
                // Texture weight eased (0.55 -> 0.42) so the richer
                // analytic sky is not diluted back to pale.
                half3 col = lerp(grad, tex.rgb * _Color.rgb, lerp(0.42, 0.16, _Warmth));

                // Golden haze band hugging the horizon (wider and
                // stronger than before).
                half haze = 1.0 / (1.0 + abs(y) * 7.5);
                col = lerp(col, lerp(half3(1.02, 0.86, 0.62), half3(1.05, 0.72, 0.46), _Warmth), haze * lerp(0.50, 0.62, _Warmth));

                // Sun halo + disc in the fixed sun direction
                // (multiplies only, no pow()).
                float3 sun = normalize(lerp(float3(0.458, 0.814, 0.356), float3(-0.52, 0.34, 0.78), _Warmth));
                half s = saturate(dot(dir, sun));
                half s2 = s * s;
                half s4 = s2 * s2;
                half s8 = s4 * s4;
                half s16 = s8 * s8;
                half s32 = s16 * s16;
                half s64 = s32 * s32;
                // One coherent sun: wide warm halo, mid glow,
                // tighter glow, then a larger bright disc (pow32
                // shoulder + pow64 core). All multiplies, no pow().
                col += half3(1.05, 0.80, 0.48)
                     * (s4 * lerp(0.16, 0.34, _Warmth)
                      + s8 * lerp(0.22, 0.45, _Warmth)
                      + s16 * lerp(0.52, 0.90, _Warmth));
                col += half3(1.10, 0.90, 0.60)
                     * (s32 * lerp(0.55, 0.80, _Warmth)
                      + s64 * lerp(1.35, 1.70, _Warmth));

                // Saturation to match the graded world.
                half lum = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(half3(lum, lum, lum), col, 1.14);

                float2 sp = i.pos.xy / _ScreenParams.xy - 0.5;
                sp.x *= _ScreenParams.x / _ScreenParams.y;
                col *= 1.0 - 0.16 * saturate((dot(sp, sp) - 0.18) / 0.75);

                // Absolute floor: the sky can never render black.
                col = max(col, half3(0.10, 0.16, 0.24));
                return half4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
