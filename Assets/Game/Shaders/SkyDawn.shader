// The dawn sky: a dome around the player (the inside of a sphere) added over the night skybox as the sky lightens.
// Bluish overhead, the fog's colour at the horizon (so the far treeline melts into it), warm toward the sun.
// SkyCycle sets the colours, the sun's direction and _Amount (0 at night: drawn off) every frame.
Shader "SomethingIsCalling/SkyDawn"
{
    Properties
    {
        [HDR] _ZenithColor ("Overhead", Color) = (0.22, 0.32, 0.5, 1)
        [HDR] _HorizonColor ("Horizon", Color) = (0.7, 0.6, 0.6, 1)
        [HDR] _SunColor ("Toward the sun", Color) = (1, 0.55, 0.3, 1)
        _SunDir ("Direction to the sun", Vector) = (0, 0, 1, 0)
        _Amount ("Amount", Range(0, 1)) = 0
        _HorizonPower ("Horizon band", Range(1, 8)) = 3
        _SunPower ("Sun glow tightness", Range(1, 32)) = 6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Front
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _SunColor;
                float4 _SunDir;
                half _Amount;
                half _HorizonPower;
                half _SunPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.positionWS - GetCameraPositionWS());
                half up = saturate(d.y);
                half horizon = pow(1.0 - up, _HorizonPower);
                half3 sky = lerp(_ZenithColor.rgb, _HorizonColor.rgb, horizon);
                half sunward = pow(saturate(dot(d, normalize(_SunDir.xyz)) * 0.5 + 0.5), _SunPower);
                sky += _SunColor.rgb * sunward * (0.35 + 0.65 * horizon);
                return half4(sky * _Amount, 1);
            }
            ENDHLSL
        }
    }
}
