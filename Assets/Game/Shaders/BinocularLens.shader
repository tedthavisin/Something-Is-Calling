// The view through the binoculars: the lens camera's picture inside two overlapping circles, black around them, with a
// faint compass tape along the bottom. Drawn on a quad far in front of the player's eyes, over everything else.
Shader "SomethingIsCalling/BinocularLens"
{
    Properties
    {
        _MainTex ("Lens view (3:2, the circles' bounding box)", 2D) = "black" {}
        _Radius ("Circle radius (quad UV)", Range(0.05, 0.5)) = 0.2
        _Apart ("Circle centres apart (quad UV)", Range(0, 0.5)) = 0.2
        _Open ("How far open (0 shut, 1 open)", Range(0, 1)) = 1
        _Gain ("Light gathering", Range(0.5, 3)) = 1.4
        _Heading ("Compass heading, degrees (0 north, 90 east)", Float) = 0
        _Compass ("Compass tape strength", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" }
        ZTest Always
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Radius;
                half _Apart;
                half _Open;
                half _Gain;
                float _Heading;
                half _Compass;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // 5x5 letters, top row first: N, E, S, W
            static const uint Glyphs[4] = { 18667121u, 33061407u, 16267326u, 18405034u };

            half Letter(uint index, float2 p)    // p in 0..1 across the glyph box, y up
            {
                if (any(p < 0) || any(p >= 1)) return 0;
                uint col = (uint)(p.x * 5), row = 4u - (uint)(p.y * 5);
                return (Glyphs[index] >> (24u - (row * 5u + col))) & 1u;
            }

            // A heading tape: ticks every 15 degrees, taller at 45, tallest with a letter at the four sides.
            half4 Compass(float2 uv)
            {
                const float span = 60.0;                       // degrees from the middle to either end
                float halfWidth = _Radius * 0.9;
                float x = (uv.x - 0.5) / halfWidth;            // -1..1 along the tape
                if (abs(x) > 1) return 0;
                float deg = _Heading + x * span;
                float perUv = span / halfWidth;                // degrees per quad UV
                float baseY = 0.5 - _Radius * 0.78, bandH = _Radius * 0.07;
                float y = (uv.y - baseY) / bandH;              // 0 at the tape's foot, 1 at a full tick
                float nearest15 = round(deg / 15.0) * 15.0;
                float m = fmod(abs(nearest15), 360.0);
                float h = fmod(m, 90.0) < 1 ? 1.0 : (fmod(m, 45.0) < 1 ? 0.65 : 0.4);
                float tickHalf = 0.35;                         // degrees
                half tick = abs(deg - nearest15) < tickHalf && y >= 0 && y <= h ? 1 : 0;
                // the letter over a side
                float nearest90 = round(deg / 90.0) * 90.0;
                uint index = (uint)(((int)round(nearest90 / 90.0) % 4 + 4) % 4);
                float glyph = bandH * 0.9;
                float2 box = float2((uv.x - (0.5 + (nearest90 - _Heading) / perUv)) / glyph + 0.5,
                                    (uv.y - (baseY + bandH * 1.25)) / glyph);
                half letter = Letter(index, box);
                half fade = saturate((1 - abs(x)) * 4);
                half a = saturate(tick + letter) * fade * _Compass;
                half3 c = index == 0 && letter > 0 ? half3(1, 0.35, 0.3) : half3(0.85, 0.9, 0.85);
                return half4(c, a);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 left = float2(0.5 - _Apart * 0.5, 0.5);
                float2 right = float2(0.5 + _Apart * 0.5, 0.5);
                float d = min(distance(uv, left), distance(uv, right));
                float r = max(_Radius * _Open, 1e-4);
                // soft edge, a little darker towards the rim
                half inside = 1.0 - smoothstep(r * 0.9, r, d);
                half rim = lerp(1.0, 0.55, smoothstep(r * 0.55, r, d));
                // the picture covers exactly the two circles' bounding box (3:2 when the centres are a radius apart)
                float2 size = float2(_Apart + 2 * _Radius, 2 * _Radius);
                float2 view = (uv - 0.5) / size + 0.5;
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, view).rgb * _Gain;
                half4 tape = Compass(uv);
                col = lerp(col, tape.rgb, tape.a);
                return half4(col * inside * rim, 1);
            }
            ENDHLSL
        }
    }
}
