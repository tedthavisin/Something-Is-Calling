// Smoke for the sightings: an unlit glow like AnomalyUnlit, but see-through, fading out towards each puff's edge so
// the overlapping puffs read as one soft column through the binoculars instead of a flat cut-out. Ignores fog.
Shader "SomethingIsCalling/AnomalySoft"
{
    Properties
    {
        [HDR] _Color ("Colour (alpha: density at the middle of a puff)", Color) = (0.3, 0.32, 0.34, 0.6)
        _Edge ("Edge softness", Range(0.2, 4)) = 1.5
        _Flicker ("Flicker", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Edge;
                half _Flicker;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half soft = pow(facing, _Edge);
                half wave = 0.5 + 0.25 * sin(_Time.y * 11.0) + 0.25 * sin(_Time.y * 27.0);
                half3 col = _Color.rgb * lerp(0.75, 1.2, soft) * lerp(1.0, wave, _Flicker);
                return half4(col, _Color.a * soft);
            }
            ENDHLSL
        }
    }
}
