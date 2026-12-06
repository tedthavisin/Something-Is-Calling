// A far-off light seen through the night: a soft bright dot with a halo, added on top and ignoring fog (like the
// anomalies), so a campfire or headlights can be made out across the valley. DistantLights tints it per frame.
Shader "SomethingIsCalling/DistantGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.6, 0.3, 1)
        _Core ("Core size", Range(0.01, 0.5)) = 0.08
        _Halo ("Halo strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Core;
                half _Halo;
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
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float r = length(input.uv);
                half core = smoothstep(_Core, 0.0, r);
                half halo = pow(saturate(1.0 - r), 3.0) * _Halo;
                return half4(_Color.rgb * (core + halo), 1);
            }
            ENDHLSL
        }
    }
}
