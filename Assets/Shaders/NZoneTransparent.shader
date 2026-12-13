// N Zone tiny textured shader (v1.1.0). Dependency-free like the
// original flat version: no LightMode tag, no light uniforms, no SH
// ambient, fixed sun direction, brightness floor — cannot render
// black on any GLES3 driver (PowerVR GE8320 included). Manual
// distance fog uses only camera position (always available).
Shader "NZone/Transparent"
{
    Properties { _Color("Color",Color)=(1,1,1,1) _MainTex("Texture",2D)="white"{} }
    SubShader { Tags { "RenderType"="Transparent" "Queue"="Transparent" } LOD 100
        Pass { Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 wn:TEXCOORD1; float fog:TEXCOORD2; };
            v2f vert(appdata v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=TRANSFORM_TEX(v.uv,_MainTex);
                o.wn=UnityObjectToWorldNormal(v.normal);
                float3 wp=mul(unity_ObjectToWorld,v.vertex).xyz;
                float d=distance(wp,_WorldSpaceCameraPos);
                o.fog=saturate((d-90.0)/260.0); return o; }
            fixed4 shade(v2f i, fixed4 tex){
                float3 n=normalize(i.wn);
                float3 sun=normalize(float3(0.45,0.8,0.35));
                float ndl=max(dot(n,sun),0.0);
                float bright=0.58+0.42*ndl;
                // warm sun tint + cool sky ambient, floor keeps it never black
                float3 col=tex.rgb*_Color.rgb*(bright*float3(1.05,1.0,0.92));
                float3 fogCol=float3(0.74,0.85,0.92);
                col=lerp(col,fogCol,i.fog*0.85);
                return fixed4(col,tex.a*_Color.a); }

            fixed4 frag(v2f i):SV_Target { fixed4 t=tex2D(_MainTex,i.uv); fixed4 c=shade(i,t); c.rgb=t.rgb*_Color.rgb; return c; }
            ENDCG } }
    Fallback "Unlit/Color"
}
