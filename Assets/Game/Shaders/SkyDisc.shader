// The moon or the sun on a quad: a soft round disc with a glow around it, added on top of the sky and ignoring fog.
// SkyCycle sets _Color per frame (light colour times how visible it is), so one material serves both.
Shader "SomethingIsCalling/SkyDisc"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _Radius ("Disc radius (0..1 of the quad)", Range(0.02, 1)) = 0.32
        _Softness ("Disc edge softness", Range(0.001, 0.2)) = 0.02
        _Glow ("Glow strength", Range(0, 2)) = 0.35
        _GlowFalloff ("Glow falloff", Range(1, 12)) = 4
        _Mottle ("Surface marks (moon)", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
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
                half _Radius;
                half _Softness;
                half _Glow;
                half _GlowFalloff;
                half _Mottle;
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
                half disc = smoothstep(_Radius, _Radius - _Softness, r);
                // a few soft darker patches, like maria on the moon
                float2 p = input.uv / max(_Radius, 0.001);
                half marks = saturate(0.5 + 0.5 * sin(p.x * 5.1 + 1.3) * sin(p.y * 4.3 - 0.7) + 0.3 * sin((p.x + p.y) * 9.0));
                disc *= lerp(1.0, 0.72 + 0.28 * marks, _Mottle);
                half glow = pow(saturate(1.0 - r), _GlowFalloff) * _Glow;
                return half4(_Color.rgb * (disc + glow), 1);
            }
            ENDHLSL
        }
    }
}
