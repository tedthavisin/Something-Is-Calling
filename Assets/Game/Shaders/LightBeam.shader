// The flashlight's visible beam: a soft cone of light in the night air. Additive, so it only ever brightens; faint
// where it's seen edge-on (its sides) and along its axis (looking down it from behind the flashlight), brightest across
// its middle, fading in just past the lens and out towards its far end (and softly where something cuts it short), with a slow drift of dust in it.
// Object space: the cone's apex at the origin, its axis along +Z, one unit long (scaled by _Scale).
Shader "SomethingIsCalling/LightBeam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.95, 0.86, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.1
        _Edge ("Edge softness", Range(0.5, 6)) = 3
        _FadeIn ("Fade in past the lens (m)", Range(0.01, 1)) = 0.25
        _Reach ("Distance it fades out over (m)", Range(0.5, 30)) = 9
        _Dust ("Dust", Range(0, 1)) = 0.35
        _Scale ("Length (m, set by FlashlightBeamVisual)", Float) = 1
        _Bright ("Brightness of the light (set by FlashlightBeamVisual)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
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
                half _Intensity;
                half _Edge;
                half _FadeIn;
                half _Reach;
                half _Dust;
                float _Scale;
                half _Bright;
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
                float3 positionWS : TEXCOORD2;
                float along : TEXCOORD3;
                float part : TEXCOORD4;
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
                output.positionWS = positionWS;
                output.along = input.positionOS.z * _Scale;     // metres from the lens
                output.part = input.positionOS.z;               // 0 at the lens, 1 where it ends
                return output;
            }

            // cheap value noise for the dust
            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                half facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half soft = pow(facing, _Edge);
                half fadeIn = saturate(input.along / _FadeIn);
                half fadeOut = 1.0 - saturate(input.along / _Reach);
                fadeOut *= fadeOut;
                fadeOut *= 1.0 - smoothstep(0.55, 1.0, input.part);   // no hard rim where it's cut off
                float3 drift = input.positionWS * 3.0 + float3(0.0, _Time.y * 0.12, _Time.y * 0.05);
                half dust = lerp(1.0, 0.55 + 0.9 * noise(drift), _Dust);
                half a = soft * fadeIn * fadeOut * dust * _Intensity * _Bright;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
