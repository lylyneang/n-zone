// N Zone — tiny flat-colour diffuse shader.
// The built-in Standard shader is huge; compiling it on first render
// can stall or hang weak PowerVR drivers (Vivo Y21 / GE8320) — the
// game sat on the loading screen forever when the first map objects
// rendered behind it. This shader is a few lines, compiles instantly,
// and is all a flat-colour low-poly game needs: one directional
// light + ambient, no shadows, no textures.
Shader "NZone/Diffuse"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 100

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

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
                // Directional light: _WorldSpaceLightPos0.xyz is the
                // direction TO the light.
                float ndl = max(dot(n, _WorldSpaceLightPos0.xyz), 0.0);
                float3 ambient = ShadeSH9(float4(n, 1.0));
                // Never fully black, even if ambient probe is empty.
                ambient = max(ambient, float3(0.35, 0.35, 0.35));
                float3 col = _Color.rgb * (ambient + _LightColor0.rgb * ndl);
                return fixed4(col, _Color.a);
            }
            ENDCG
        }
    }
    Fallback "Mobile/Diffuse"
}
