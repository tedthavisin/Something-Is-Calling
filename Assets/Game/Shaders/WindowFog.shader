// Condensation on the inside of the cab glass. One global value, _CabFog (0 clear .. 1 opaque), drives every pane:
// it creeps in from the edges and corners first, in uneven patches, and finally covers the whole pane.
// Expects UV1 (TEXCOORD1) to run 0..1 across each pane (the stove setup writes it).
Shader "SomethingIsCalling/WindowFog"
{
    Properties
    {
        _Color ("Fog colour", Color) = (0.55, 0.6, 0.68, 1)
        _Brightness ("Brightness", Range(0, 2)) = 0.28
        _NoiseScale ("Patch size (per metre)", Float) = 6
        _MaxAlpha ("Opacity when fully fogged", Range(0, 1)) = 0.96
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Brightness;
                float _NoiseScale;
                half _MaxAlpha;
            CBUFFER_END
            float _CabFog;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 pane : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 pane : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.pane = input.pane;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float fog = saturate(_CabFog);
                if (fog <= 0.001) discard;
                // 0 at the frame, 1 in the middle of the pane; the bottom fogs a little sooner (cold air sinks)
                float2 d = min(input.pane, 1.0 - input.pane) * 2.0;
                float edge = min(d.x, d.y * 1.4 + 0.15 * input.pane.y);
                float3 p = input.positionWS * _NoiseScale;
                float n = Noise(p) * 0.65 + Noise(p * 2.7 + 11.0) * 0.35;
                // how hard this spot resists fogging: edges and lucky patches first
                float resist = saturate(edge * 0.75 + n * 0.45);
                float cover = smoothstep(resist - 0.12, resist + 0.12, fog * 1.15);
                // beads of water in thick fog
                float beads = step(0.93, Noise(input.positionWS * 140.0)) * saturate(fog * 2.0 - 1.0);
                half alpha = cover * lerp(0.3, _MaxAlpha, fog * fog) * (1.0 - beads * 0.6);
                half3 colour = _Color.rgb * _Brightness;
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
