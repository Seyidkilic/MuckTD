// Soft particles for all effects. _Src/_Dst choose between glowing (One, One) and covering (SrcAlpha, OneMinusSrcAlpha).
Shader "MuckTD/Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Boost ("Brightness", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 1
        _Pull ("Depth offset", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_Src] [_Dst]
        ZWrite Off
        Cull Off
        Lighting Off
        Offset [_Pull], [_Pull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half _Boost;
            float _Dst;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb *= _Boost;
                if (_Dst < 1.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0,0,0,0)); }
                else { UNITY_APPLY_FOG(i.fogCoord, c); }
                return c;
            }
            ENDCG
        }
    }
}
