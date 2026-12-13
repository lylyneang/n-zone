// Gradient sky dome: unlit, BackSide, no fog, no dependencies.
Shader "NZone/Sky"
{
    Properties { _Color("Color",Color)=(1,1,1,1) _MainTex("Texture",2D)="white"{} }
    SubShader { Tags { "RenderType"="Background" "Queue"="Background" } LOD 100
        Pass { Cull Front ZWrite Off ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; sampler2D _MainTex; float4 _MainTex_ST;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=TRANSFORM_TEX(v.uv,_MainTex); return o; }
            fixed4 frag(v2f i):SV_Target { return tex2D(_MainTex,i.uv)*_Color; }
            ENDCG } }
    Fallback "Unlit/Color"
}
