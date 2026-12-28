// Flying splinters: lit, coloured by the particle; alpha of the particle colour is its glow.
Shader "MuckTD/Chunk"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert nolightmap nodynlightmap nodirlightmap noshadowmask nometa noforwardadd
        struct Input { fixed4 tint; };
        void vert (inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.tint = v.color; }
        void surf (Input IN, inout SurfaceOutput o) { o.Albedo = IN.tint.rgb; o.Emission = IN.tint.rgb * IN.tint.a * 1.5; }
        ENDCG
    }
}
