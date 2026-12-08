// Heroes, enemies and bosses with the comic look off: the figure as it was painted, under plain smooth light.
// Both sides of every surface are drawn. The sculpted models have faces that point inward and hairline gaps between
// pieces; drawn one-sided, those are holes you can see through.
Shader "Azazel/Figure"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.1
        _Lift ("Own Light", Range(0,0.6)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Lift;

        struct Input
        {
            float2 uv_MainTex;
            fixed facing : VFACE;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            // A little of the figure's own paint always shows, so a dark costume in a night shadow is still a figure.
            o.Emission = c.rgb * _Lift;
            // Seen from behind, a surface is lit as if it faced the viewer.
            o.Normal = float3(0, 0, IN.facing > 0 ? 1 : -1);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
