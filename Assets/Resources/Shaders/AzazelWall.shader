// Building walls with the comic look off: the model's own flat colour, with a wall pattern (brick, plaster, concrete, siding)
// laid over it by position in the world, so the bricks are the same size on every building however it was scaled.
// Only upright faces get the pattern; roofs and ledges keep the plain colour.
Shader "Azazel/Wall"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _DetailTex ("Wall Pattern (grey)", 2D) = "white" {}
        _Tile ("Metres Per Tile", Float) = 4
        _Strength ("Pattern Strength", Range(0,1)) = 0.85
        _Glossiness ("Smoothness", Range(0,1)) = 0.08
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _DetailTex;
        fixed4 _Color;
        half4 _EmissionColor;
        half _Tile, _Strength, _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float3 n = abs(IN.worldNormal);
            float2 uv = (n.x > n.z ? IN.worldPos.zy : IN.worldPos.xy) / max(_Tile, 0.01);
            half pattern = tex2D(_DetailTex, uv).r * 1.275;      // the pictures average 200 of 255: that is "no change"
            half upright = 1.0 - smoothstep(0.55, 0.8, n.y);
            c.rgb *= lerp(1.0, pattern, _Strength * upright);
            o.Albedo = c.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Emission = _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
