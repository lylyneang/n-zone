// N Zone sky dome shader (v1.2.0 realism pass).
// Unlit, BackSide (Cull Front), Background queue, no depth write,
// no dependencies — never black. The painted sky texture is blended
// with an analytic gradient so the horizon always matches the fog
// colour used by NZone/Diffuse (0.74, 0.85, 0.92) and the zenith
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
                half3 horizon = lerp(half3(0.74, 0.84, 0.90),
                                     half3(1.02, 0.68, 0.44), _Warmth);
                half3 zenith  = lerp(half3(0.17, 0.43, 0.78),
                                     half3(0.08, 0.26, 0.52), _Warmth);
                half3 below   = lerp(half3(0.80, 0.85, 0.88),
                                     half3(0.85, 0.58, 0.44), _Warmth);
                half3 grad = lerp(lerp(horizon, below, saturate(-y * 3.0)),
                                  lerp(horizon, zenith, sqrt(saturate(y))),
                                  step(0.0, y));

                // Texture carries the painted detail (clouds etc.);
                // gradient guarantees the overall photographic falloff.
                half3 col = lerp(grad, tex.rgb * _Color.rgb, lerp(0.55, 0.16, _Warmth));

                // Warm haze band hugging the horizon.
                half haze = 1.0 / (1.0 + abs(y) * 10.0);
                col = lerp(col, lerp(half3(0.95, 0.88, 0.78), half3(1.05, 0.72, 0.46), _Warmth), haze * lerp(0.42, 0.62, _Warmth));

                // Sun halo + disc in the fixed sun direction
                // (multiplies only, no pow()).
                float3 sun = normalize(lerp(float3(0.458, 0.814, 0.356), float3(-0.52, 0.34, 0.78), _Warmth));
                half s = saturate(dot(dir, sun));
                half s2 = s * s;
                half s4 = s2 * s2;
                half s8 = s4 * s4;
                half s16 = s8 * s8;
                half s64 = s16 * s16;
                s64 = s64 * s64;
                // One coherent sun: wide warm halo, tighter glow,
                // small bright disc (all multiplies, no pow()).
                col += half3(1.0, 0.82, 0.55)
                     * (s4 * lerp(0.10, 0.30, _Warmth)
                      + s16 * lerp(0.34, 0.80, _Warmth));
                col += half3(1.05, 0.88, 0.62)
                     * s64 * lerp(1.15, 1.6, _Warmth);

                // Slight saturation to match the graded world.
                half lum = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(half3(lum, lum, lum), col, 1.08);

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
