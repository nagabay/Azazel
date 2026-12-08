// Heroes, enemies and their weapons: the painted texture shown clean and bright, a soft two-tone shadow,
// a colored light along the edges, and a drawn outline around the whole figure.
Shader "Azazel/ToonCharacter"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _ShadeColor ("Shadow Tint", Color) = (0.62,0.60,0.78,1)
        _Lift ("Minimum Light", Range(0,0.6)) = 0.32
        _Threshold ("Light Edge", Range(-0.5,1)) = 0.05
        _Soft ("Edge Softness", Range(0.001,0.3)) = 0.05
        _Punch ("Color Punch", Range(0.8,1.6)) = 1.15
        _RimColor ("Rim Color", Color) = (0.75,0.88,1,1)
        _RimStrength ("Rim Strength", Range(0,2)) = 0.7
        _Dots ("Print Dots In Shadow", Range(0,1)) = 1
        _OutlineColor ("Outline Color", Color) = (0.05,0.04,0.07,1)
        _OutlineWidth ("Outline Width (pixels)", Range(0,6)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Figure fullforwardshadows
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
        half _Lift;
        half _Threshold;
        half _Soft;
        half _Punch;
        fixed4 _RimColor;
        half _RimStrength;

        half _Dots;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            float4 screenPos;
        };

        inline half4 LightingFigure (SurfaceOutputDots s, half3 lightDir, half atten)
        {
            half d = dot(s.Normal, lightDir);
            half4 c;
            #ifdef UNITY_PASS_FORWARDADD
                half lit = smoothstep(0.0, 0.25, d * atten);
                c.rgb = s.Albedo * min(_LightColor0.rgb, half3(1.2, 1.2, 1.2)) * lit * 0.45;   // lamps tint the figure, they never bleach it
            #else
                // The shadow a figure throws on itself is kept gentle, so faces and costumes stay readable.
                // The lit side of a figure is clean paint; its shadow side is printed in dots.
                half lit = smoothstep(_Threshold - _Soft, _Threshold + _Soft, d) * lerp(0.55, 1.0, atten);
                lit = lerp(lit, AzazelDotLight(lerp(-0.45, d, atten), _Threshold, s.Dot), _Dots);
                half3 tone = lerp(_ShadeColor.rgb, half3(1,1,1), lit);
                half3 light = clamp(_LightColor0.rgb, half3(0.55, 0.55, 0.6), half3(1.05, 1.05, 1.05));   // never let a dark night swallow the hero
                c.rgb = s.Albedo * light * tone * (1.0 - _Lift);
            #endif
            c.a = s.Alpha;
            return c;
        }

        void surf (Input IN, inout SurfaceOutputDots o)
        {
            o.Dot = AzazelDotField(IN.screenPos);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half grey = dot(c.rgb, half3(0.299, 0.587, 0.114));
            c.rgb = saturate(lerp(half3(grey, grey, grey), c.rgb, _Punch));
            o.Albedo = c.rgb;
            o.Alpha = 1;
            half ndv = saturate(dot(normalize(IN.viewDir), o.Normal));
            half rim = smoothstep(0.62, 0.78, 1.0 - ndv);
            // The light along the edges is what lifts a figure off the ground behind it. Dark costumes get more of it, or they sink into a dark street.
            half need = lerp(1.6, 1.0, saturate(grey * 2.5));
            o.Emission = _EmissionColor.rgb + c.rgb * _Lift + rim * _RimStrength * need * lerp(_RimColor.rgb, c.rgb, 0.4) * 0.6;
        }
        ENDCG

        // The outline: the figure drawn again slightly bigger, inside out, in ink.
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            half _OutlineWidth;

            struct v2f
            {
                float4 pos : SV_POSITION;
                UNITY_FOG_COORDS(0)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, wn).xy;
                float len = max(length(dir), 1e-5);
                // The line keeps its weight on a dense screen: its width is counted in 1080-line pixels, like the print dots.
                float dense = max(1.0, _ScreenParams.y / 1080.0);
                o.pos.xy += dir / len * (_OutlineWidth * dense * 2.0 / _ScreenParams.xy) * o.pos.w;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = _OutlineColor;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
