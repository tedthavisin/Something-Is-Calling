// A soft round pool of coloured light, drawn on a flat quad: brightest in the middle, fading to nothing at the edge.
// Additive, so it only brightens what's under it. Cheap stand-in for a small light that has to read across a dark room
// (the trapdoor bolt's lamp), where a real point light would be lost under the per-object light limit on Quest.
// _Color and _Intensity are set per renderer (TrapdoorLock).
Shader "SomethingIsCalling/GlowPool"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.1, 0.05, 1)
        _Intensity ("Intensity", Range(0, 4)) = 0.35
        _Falloff ("Falloff", Range(0.5, 6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Falloff;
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

            half4 frag(Varyings input) : SV_Target
            {
                half d = saturate(length(input.uv - 0.5) * 2.0);
                half a = pow(1.0 - d, _Falloff) * _Intensity;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
