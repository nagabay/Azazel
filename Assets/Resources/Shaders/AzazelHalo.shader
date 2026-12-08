// A soft see-through shell around a figure: the enemy the mouse is pointing at. Drawn as an extra material on its meshes.
Shader "Azazel/Halo"
{
    Properties
    {
        _HaloColor ("Color", Color) = (1,0.2,0.12,0.3)
        _HaloWidth ("Width (m)", Float) = 0.06
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Front
            ZWrite Off
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _HaloColor;
            float _HaloWidth;
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                world += n * _HaloWidth;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return _HaloColor; }
            ENDCG
        }
    }
}
