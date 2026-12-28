// Body of every MuckTD creature: palette texture, glow map with a pulse, rim light, white flash when hit,
// and a burning edge that eats the body when it dies (or uncovers it when it appears).
Shader "MuckTD/Creature"
{
    Properties
    {
        _MainTex ("Palette", 2D) = "white" {}
        _GlowTex ("Glow", 2D) = "black" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow strength", Float) = 1.4
        _Rim ("Rim colour", Color) = (0.5,0.7,1,1)
        _RimPower ("Rim power", Float) = 3
        _Flash ("Flash", Range(0,1)) = 0
        _FlashColor ("Flash colour", Color) = (1,1,1,1)
        _Dissolve ("Dissolve", Range(0,1)) = 0
        _EdgeColor ("Edge colour", Color) = (1,0.5,0.1,1)
        _Grain ("Dissolve grain", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert nolightmap nodynlightmap nodirlightmap noshadowmask nometa
        #pragma target 3.0
        sampler2D _MainTex, _GlowTex;
        fixed4 _Tint, _Rim, _FlashColor, _EdgeColor;
        half _Glow, _RimPower, _Flash, _Dissolve;
        float _Grain;

        struct Input { float2 uv_MainTex; float3 viewDir; float3 local; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.local = v.vertex.xyz;
        }

        float hash (float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

        float noise (float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            half edge = 0;
            if (_Dissolve > 0.001)
            {
                float n = noise(IN.local * _Grain) * 0.65 + noise(IN.local * _Grain * 2.7) * 0.35;
                float left = n - _Dissolve * 1.12 + 0.06;
                clip(left);
                edge = saturate(1 - left * 9);
            }
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb * _Tint.rgb;
            half rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            o.Albedo = lerp(c, _FlashColor.rgb, _Flash * 0.8);
            o.Emission = tex2D(_GlowTex, IN.uv_MainTex).rgb * _Glow * (1 - _Flash) + _Rim.rgb * (rim * _Rim.a) + _FlashColor.rgb * (_Flash * 0.75) + _EdgeColor.rgb * (edge * edge * 3.2);
            o.Metallic = 0;
            o.Smoothness = 0.22;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
