// N Zone alpha-cutout shader (v1.2.0 realism pass) — foliage, fronds,
// grass tufts. Same dependency-free lighting model as NZone/Diffuse
// (fixed sun, hemisphere floor, no light uniforms — cannot render
// black on PowerVR GE8320 GLES3), plus two foliage-specific touches:
//   - the normal is flipped toward the viewer, so back faces of
//     double-sided leaves are lit instead of going dark
//   - a backlit translucency glow when looking toward the sun
//     through leaves
// Alpha behaviour is unchanged: clip at 0.45, ZWrite On, AlphaTest
// queue — sorting/depth behaviour identical to v1.1.0.
Shader "NZone/Cutout"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Texture", 2D) = "white" {}
        _Specular("Specular", Range(0,1)) = 0.22
        _Gloss("Gloss", Range(4,96)) = 22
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
                clip(tex.a - 0.45); // unchanged cutout threshold
                half3 albedo = tex.rgb * _Color.rgb;

                float3 viewVec = _WorldSpaceCameraPos - i.wp;
                float dist = length(viewVec);
                float3 v = viewVec / max(dist, 0.001);
                float3 n = normalize(i.wn);
                // Double-sided foliage: light the side we can see.
                n *= sign(dot(n, v) + 0.0001);
                float3 sun = float3(0.458, 0.814, 0.356);

                half hemiT = n.y * 0.5 + 0.5;
                half3 ambient = lerp(half3(0.36, 0.31, 0.24),
                                     half3(0.40, 0.50, 0.64), hemiT);
                half ndl = dot(n, sun);
                half wrap = saturate((ndl + 0.4) / 1.4);
                half diff = wrap * wrap * (3.0 - 2.0 * wrap);
                half3 sunCol = half3(1.08, 0.99, 0.84);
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
                col = lerp(half3(gLum, gLum, gLum), col, 1.12);
                half3 sc = saturate(col);
                col = lerp(col, sc * sc * (3.0 - 2.0 * sc), 0.30);

                // Same height fog + sun inscatter as NZone/Diffuse.
                half fogF = saturate((dist - 65.0) / 285.0);
                fogF = fogF * fogF * (3.0 - 2.0 * fogF);
                fogF *= lerp(1.12, 0.50, saturate(i.wp.y / 50.0));
                half inscatter = sv2 * sv2 * sv2;
                half3 fogCol = lerp(half3(0.74, 0.85, 0.92),
                                    half3(1.0, 0.82, 0.58), inscatter * 0.55);
                fogCol = lerp(fogCol, half3(0.62, 0.76, 0.90),
                              saturate(i.wp.y / 80.0) * 0.35);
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
