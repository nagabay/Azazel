// The see-through version of the toon surface (used by Fadeable).
// Painted-animation surfaces: light falls in three flat tones with crisp edges (shadow, mid, light),
// like brushed planes of color, with a faint warm light along the edges.
Shader "Azazel/ToonFade"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _ShadeColor ("Shadow Tint", Color) = (0.50,0.50,0.70,1)
        _MidColor ("Mid Tone", Color) = (0.80,0.80,0.88,1)
        _Lift ("Minimum Light", Range(0,0.5)) = 0.1
        _Threshold2 ("Highlight Edge", Range(0,1)) = 0.55
        _Threshold ("Light Edge", Range(0,1)) = 0.12
        _Soft ("Edge Softness", Range(0.001,0.2)) = 0.025
        _RimColor ("Rim Color", Color) = (0.55,0.8,1,1)
        _RimStrength ("Rim Strength", Range(0,2)) = 0.3
        _Dots ("Print Dots In Shadow", Range(0,1)) = 1
        _Fade ("Solid Amount", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows
        // Print dots: the grid is laid over the screen, not over each object, so one even sheet of dots runs across heroes,
        // enemies, cars and buildings. But a surface only shows it where its own light turns to shadow.

        struct SurfaceOutputDots
        {
            fixed3 Albedo;
            fixed3 Normal;
            fixed3 Emission;
            half Specular;
            fixed Gloss;
            fixed Alpha;
            half Dot;       // distance from this pixel to the middle of its dot cell (0 .. 0.71)
        };

        // Where this pixel sits in the screen-wide dot grid (turned 45 degrees, like a printing screen).
        inline half AzazelDotField (float4 screenPos)
        {
            float2 px = screenPos.xy / max(screenPos.w, 0.0001) * _ScreenParams.xy;
            float size = 8.0 * max(1.0, _ScreenParams.y / 1080.0);
            float2 cell = float2(px.x + px.y, px.x - px.y) * 0.7071 / size;
            return length(frac(cell) - 0.5);
        }

        // 1 = lit, 0 = shadow ink. `d` is how much light reaches the surface, `edge` is where light turns to shadow.
        // In the light: no dots at all. Across the turn: dots that grow. Deep in shadow: dots merged, with small gaps of light left.
        inline half AzazelDotLight (half d, half edge, half dotDist)
        {
            half shade = 1.0 - smoothstep(edge - 0.45, edge + 0.06, d);
            half r = sqrt(shade * 0.74 / 3.14159);
            half ink = 1.0 - smoothstep(r - 0.05, r + 0.05, dotDist);
            return 1.0 - ink * step(0.015, shade);
        }
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half4 _EmissionColor;
        fixed4 _ShadeColor;
        fixed4 _MidColor;
        half _Threshold2;
        half _Lift;
        half _Threshold;
        half _Soft;
        fixed4 _RimColor;
        half _RimStrength;

        half _Dots;
        half _Fade;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            float4 screenPos;
        };

        inline half4 LightingToon (SurfaceOutputDots s, half3 lightDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half d = ndl * atten;
            half lit = smoothstep(_Threshold - _Soft, _Threshold + _Soft, d);
            half4 c;
            #ifdef UNITY_PASS_FORWARDADD
                // Lamps, fires and neon: two rings of light with hard edges.
                // Lower edges than the sun's, so a lamp's pool of light reaches about as far as it did before.
                half near = smoothstep(0.03 - 0.01, 0.03 + 0.01, d);
                half lit2 = smoothstep(0.30 - _Soft, 0.30 + _Soft, d);
                c.rgb = s.Albedo * _LightColor0.rgb * (near * 0.5 + lit2 * 0.5);
            #else
                half hi = smoothstep(_Threshold2 - _Soft, _Threshold2 + _Soft, d);
                // Light stays clean and flat. Where it turns to shadow the shadow is printed as dots:
                // small at the edge of the light, growing and merging deeper in.
                lit = lerp(lit, AzazelDotLight(lerp(-0.45, ndl, atten), _Threshold, s.Dot), _Dots);
                half3 tone = lerp(_ShadeColor.rgb, _MidColor.rgb, lit);
                tone = lerp(tone, half3(1,1,1), hi);
                c.rgb = s.Albedo * _LightColor0.rgb * tone;
            #endif
            c.a = s.Alpha;
            return c;
        }

        void surf (Input IN, inout SurfaceOutputDots o)
        {
            o.Dot = AzazelDotField(IN.screenPos);
            // Something that hides the hero is punched full of round holes (the same grid as the print dots), so you see through it.
            clip(o.Dot - sqrt(saturate(1.0 - _Fade) / 3.14159));
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = 1;
            half ndv = saturate(dot(normalize(IN.viewDir), o.Normal));
            half rim = smoothstep(0.80, 0.86, 1.0 - ndv);
            o.Emission = _EmissionColor.rgb + c.rgb * _Lift + rim * _RimStrength * lerp(_RimColor.rgb, c.rgb, 0.5);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
