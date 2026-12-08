// Full-screen drawing pass: thin dark lines, tinted by the color underneath, where depth or surface
// direction changes sharply; optional pen hatching, a color push, a vignette and a soft glow.
Shader "Hidden/Azazel/Ink"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _BloomTex ("", 2D) = "black" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    sampler2D _CameraDepthNormalsTexture;

    fixed4 _InkColor;
    float _Thickness, _DepthSens, _NormalSens, _InkStrength;
    float _FadeStart, _FadeEnd;
    float _Hatch, _Saturation, _Contrast, _Vignette, _Exposure;
    float _Halftone, _DotSize, _Misprint;
    float _BloomThreshold, _BloomIntensity, _BlurStep;

    void SampleDN (float2 uv, out float depth, out float3 n)
    {
        DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture, uv), depth, n);
    }

    half4 fragInk (v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float2 duv = uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) duv.y = 1.0 - duv.y;
        #endif

        half4 col = tex2D(_MainTex, uv);
        // Print misregistration: red and blue slip apart a little toward the edges of the screen.
        float2 slip = (uv - 0.5) * 0.0028 * _Misprint;
        col.r = tex2D(_MainTex, uv + slip).r;
        col.b = tex2D(_MainTex, uv - slip).b;

        float2 t = abs(_MainTex_TexelSize.xy) * _Thickness;
        float dc, d0, d1, d2, d3;
        float3 nc, n0, n1, n2, n3;
        SampleDN(duv, dc, nc);
        SampleDN(duv + t * float2( 1,  1), d0, n0);
        SampleDN(duv + t * float2(-1, -1), d1, n1);
        SampleDN(duv + t * float2(-1,  1), d2, n2);
        SampleDN(duv + t * float2( 1, -1), d3, n3);

        // Depth jump relative to distance; surfaces seen at a slant get more tolerance.
        float dd = (abs(d0 - d1) + abs(d2 - d3)) / max(dc, 0.0001);
        float slant = max(abs(nc.z), 0.25);
        float depthEdge = smoothstep(_DepthSens / slant, 2.0 * _DepthSens / slant, dd);
        float dn = length(n0 - n1) + length(n2 - n3);
        float normalEdge = smoothstep(_NormalSens, _NormalSens * 1.5, dn);
        float edge = saturate(max(depthEdge, normalEdge));

        float isSky = step(0.999, dc);
        float eye = dc * _ProjectionParams.z;
        float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, eye);   // lines dissolve into the fog
        edge *= fade * _InkStrength;

        // Pen hatching in the darkest areas (not on the sky).
        float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
        float2 px = uv * _ScreenParams.xy;
        float h1 = smoothstep(0.72, 0.9, frac((px.x + px.y) / 7.0));
        float h2 = smoothstep(0.72, 0.9, frac((px.x - px.y) / 7.0));
        float dark1 = 1.0 - smoothstep(0.05, 0.16, lum);
        float dark2 = 1.0 - smoothstep(0.02, 0.07, lum);
        float hatch = saturate(h1 * dark1 + h2 * dark2) * _Hatch * (1.0 - isSky) * fade;
        col.rgb *= 1.0 - hatch * 0.6;

        // Brightness (SETTINGS > BRIGHTNESS), then the color push.
        col.rgb *= _Exposure;
        float l2 = dot(col.rgb, float3(0.299, 0.587, 0.114));
        col.rgb = lerp(float3(l2, l2, l2), col.rgb, _Saturation);
        col.rgb = (col.rgb - 0.5) * _Contrast + 0.5;
        col.rgb = max(col.rgb, 0.0);

        // The line is a darkened version of the color under it, pulled toward the ink color.
        col.rgb = lerp(col.rgb, col.rgb * 0.1 + _InkColor.rgb, edge);

        float2 v = uv - 0.5;
        col.rgb *= 1.0 - dot(v, v) * _Vignette;

        col.a = 1.0 - isSky;   // glow mask: the sky never glows
        return col;
    }

    half4 fragBright (v2f_img i) : SV_Target
    {
        half4 c = tex2D(_MainTex, i.uv);
        float m = max(c.r, max(c.g, c.b));
        float k = saturate((m - _BloomThreshold) / max(_BloomThreshold * 0.5, 0.001));
        return half4(c.rgb * k * c.a, 1);
    }

    half4 fragBlur (v2f_img i) : SV_Target
    {
        float2 o = abs(_MainTex_TexelSize.xy) * _BlurStep;
        half4 c = tex2D(_MainTex, i.uv + o * float2( 1,  1));
        c += tex2D(_MainTex, i.uv + o * float2(-1,  1));
        c += tex2D(_MainTex, i.uv + o * float2( 1, -1));
        c += tex2D(_MainTex, i.uv + o * float2(-1, -1));
        return c * 0.25;
    }

    half4 fragCombine (v2f_img i) : SV_Target
    {
        half4 c = tex2D(_MainTex, i.uv);
        half3 b = tex2D(_BloomTex, i.uv).rgb;
        c.rgb += b * _BloomIntensity;
        c.a = 1;
        return c;
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragInk
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragCombine
            ENDCG }
    }
    FallBack Off
}
