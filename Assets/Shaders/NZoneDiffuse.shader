// N Zone — tiny flat-colour diffuse shader.
// The built-in Standard shader is huge; compiling it on first render
// can stall or hang weak PowerVR drivers (Vivo Y21 / GE8320) — the
// game sat on the loading screen forever when the first map objects
// rendered behind it.
//
// v1.0.4: the world then rendered BLACK on the same phone (HUD fine,
// no map/characters/sky) even though this shader had an ambient
// floor. The Linux test player runs -nographics, so the exact
// device-only cause (light uniforms / SH ambient / ForwardBase
// variant selection on that driver) cannot be reproduced here.
// So this shader now depends on NOTHING device- or scene-specific:
// no LightMode pass tag, no _LightColor0, no _WorldSpaceLightPos0,
// no ShadeSH9, no fog, no textures. Fixed sun direction, brightness
// floor 0.55 — it cannot render black on any GLES3 driver as long
// as the material colour is not black.
Shader "NZone/Diffuse"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Cull Back
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                // Fixed sun direction (matches the scene light's
                // Euler(50,-35,0) roughly) — no light uniforms.
                float3 sunDir = normalize(float3(0.45, 0.8, 0.35));
                float ndl = max(dot(n, sunDir), 0.0);
                float brightness = 0.55 + 0.45 * ndl;
                return fixed4(_Color.rgb * brightness, _Color.a);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
