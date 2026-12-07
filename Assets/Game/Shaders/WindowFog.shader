// Condensation on the inside of the cab glass. One global value, _CabFog (0 clear .. 1 opaque), drives every pane.
// - It creeps in from the frame and the bottom of each pane first (cold air sinks), in uneven patches.
// - It's a mist of tiny droplets: light from the room scatters in them, so the fog glows warm by the stove and the
//   bulbs and goes dark with them; at a glancing angle it looks thicker.
// - As it thickens the droplets swell and merge, a few grow into beads (clear lenses with a bright rim), and some
//   run down the glass, leaving a clear trail with a drop at its foot.
// Expects UV1 (TEXCOORD1) to run 0..1 across each pane, bottom to top in y (the stove setup writes it). The panes stand
// on the cab's north, south, east and west walls, so world x + z runs along the glass.
Shader "SomethingIsCalling/WindowFog"
{
    Properties
    {
        _Color ("Fog colour", Color) = (0.55, 0.6, 0.68, 1)
        _Brightness ("Ambient brightness", Range(0, 2)) = 0.28
        _LightGain ("Room lights glowing in it", Range(0, 4)) = 0.3
        _NoiseScale ("Patch size (per metre)", Float) = 6
        _MaxAlpha ("Opacity when fully fogged", Range(0, 1)) = 0.9
        _DropletScale ("Droplets (per metre)", Float) = 260
        _BeadScale ("Beads (per metre)", Float) = 34
        _RunScale ("Run columns (per metre)", Float) = 28
        _RunShare ("Share of columns that run", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Name "Fog"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Brightness;
                half _LightGain;
                float _NoiseScale;
                half _MaxAlpha;
                float _DropletScale;
                float _BeadScale;
                float _RunScale;
                half _RunShare;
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

            // ---------------------------------------------------------------- noise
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

            // two random numbers per cell (no sin: steady at large coordinates on mobile GPUs)
            float2 Hash2(float2 p)
            {
                float3 p3 = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float Hash1(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // distance to the nearest scattered point (cell units), that point's offset, and a random number for it
            void Cells(float2 x, out float dist, out float2 toPoint, out float rand)
            {
                float2 n = floor(x), f = frac(x);
                float best = 8.0;
                toPoint = 0;
                rand = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 h = Hash2(n + g);
                    float2 r = g + 0.1 + 0.8 * h - f;
                    float d = dot(r, r);
                    if (d < best) { best = d; toPoint = r; rand = Hash2(n + g + 17.31).x; }
                }
                dist = sqrt(best);
            }

            // ---------------------------------------------------------------- light
            // What reaches the mist here: the sky and room light, the moon, and every lamp nearby. Droplets scatter it
            // every way, so there's no facing term: a lamp lights the fog near it whichever side it's on.
            half3 LightIn(float3 positionWS, float4 positionCS, half3 normalWS)
            {
                half3 light = SampleSH(normalWS) * _Brightness * 0.55 + _Brightness * 0.12;
                Light moon = GetMainLight();
                light += moon.color * 0.05;
            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX) || USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light lamp = GetAdditionalLight(lightIndex, positionWS);
                    light += lamp.color * lamp.distanceAttenuation * _LightGain;
                LIGHT_LOOP_END
            #endif
                // a lamp right by the glass lights the mist strongly, but it shouldn't burn to flat white
                return light * rcp(1.0 + light * 0.9) * 1.25;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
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
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float fog = saturate(_CabFog);
                if (fog <= 0.001) discard;

                float3 posWS = input.positionWS;
                float2 pane = input.pane;
                float2 q = float2(posWS.x + posWS.z, posWS.y);          // metres along the glass, and up
                float3 V = GetWorldSpaceNormalizeViewDir(posWS);
                float3 N = normalize(cross(ddy(posWS), ddx(posWS)));
                if (dot(N, V) < 0.0) N = -N;
                float facing = saturate(dot(N, V));

                // -------- where it has fogged: the frame and the bottom first, then uneven patches
                float2 d = min(pane, 1.0 - pane) * 2.0;
                float edge = min(d.x, d.y * 1.4 + 0.15 * pane.y);
                float3 p = posWS * _NoiseScale;
                float n = Noise(p) * 0.65 + Noise(p * 2.7 + 11.0) * 0.35;
                float resist = saturate(edge * 0.75 + n * 0.45);
                float cover = smoothstep(resist - 0.45, resist + 0.25, fog * 1.15);
                // how far into this spot's own fogging it is: the droplets here are as grown as that
                float local = saturate((fog * 1.15 - resist + 0.45) * 1.2);

                // -------- the droplets: separate specks at first, swelling until they touch
                float cellsPerPixel = length(fwidth(q)) * _DropletScale;
                float detail = saturate(1.6 - cellsPerPixel * 1.6);    // too small to see: their average
                float gaps = lerp(0.25, 0.8, local);                     // the glass between them hazes over too
                float meanRadius = lerp(0.16, 0.5, local) * 0.82;
                float grain = lerp(gaps, 1.0, saturate(3.14 * meanRadius * meanRadius));
                float droplet = 0.5;
                if (detail > 0.0)   // only near enough to see single droplets (most of the glass, most of the time, isn't)
                {
                    float dropD, dropR; float2 dropTo;
                    Cells(q * _DropletScale, dropD, dropTo, dropR);
                    float sizeVar = 0.7 + 0.6 * Noise(posWS * 9.0 + 3.0);
                    float radius = lerp(0.16, 0.5, local) * (0.65 + 0.35 * dropR) * sizeVar;
                    float soft = max(cellsPerPixel, 0.06);
                    droplet = 1.0 - smoothstep(radius - soft, radius + soft, dropD);
                    grain = lerp(grain, lerp(gaps, 1.0, droplet), detail);
                }

                float drift = Noise(posWS * 2.2 + 7.0) * 0.6 + Noise(posWS * 5.3 + 2.0) * 0.4;
                half thickness = lerp(0.66, 1.0, drift) * lerp(1.0, 0.86, pane.y);
                half alpha = cover * lerp(0.3, _MaxAlpha, fog * fog) * grain * thickness;
                half shade = lerp(0.9, 1.08, lerp(0.5, droplet, detail)) * lerp(0.85, 1.05, drift);  // droplets catch a little more light

                // -------- beads: some droplets grow into lenses, clearer in the middle with a bright rim
                float beads = saturate((fog - 0.45) / 0.35) * cover;
                float rim = 0.0;
                if (beads > 0.0)
                {
                    float beadD, beadR; float2 beadTo;
                    Cells(q * _BeadScale, beadD, beadTo, beadR);
                    float beadSoft = max(length(fwidth(q)) * _BeadScale, 0.02);
                    float beadSize = (0.06 + 0.3 * beadR * beadR) * beads * step(0.62, beadR);
                    float inBead = 1.0 - smoothstep(beadSize - beadSoft, beadSize + beadSoft, beadD);
                    float ring = inBead * smoothstep(beadSize * 0.45, beadSize, beadD);
                    // the light sits on the upper side of each bead, its lower side is darker (it bends the view)
                    float upper = saturate(0.5 + dot(normalize(-beadTo + 1e-5), float2(0.3, 0.95)) * 0.5);
                    rim = ring * upper * upper * 0.7;
                    alpha *= lerp(1.0, lerp(0.45, 0.9, ring), inBead);
                }

                // -------- runs: a few heavy drops slide down, clearing a channel behind them
                float running = saturate((fog - 0.62) / 0.3);
                float runFoot = 0.0;
                if (running > 0.0)
                {
                    float colX = q.x * _RunScale;
                    float col = floor(colX);
                    float pick = Hash1(col + 0.37);
                    if (pick < _RunShare)
                    {
                        float wobble = (Noise(float3(col * 1.7, q.y * 9.0, 0.5)) - 0.5) * 0.5;
                        float across = abs(frac(colX) - 0.5 - wobble);        // cell units from the channel's middle
                        float width = 0.16 + 0.16 * Hash1(col + 5.1);
                        float top = 0.55 + 0.45 * Hash1(col + 9.7);           // where it began (pane height)
                        float foot = top - running * (0.35 + 0.6 * Hash1(col + 2.3)) * top;
                        float inRun = step(foot, pane.y) * step(pane.y, top);
                        float channel = (1.0 - smoothstep(width * 0.7, width, across)) * inRun;
                        // the channel fogs back over towards its top, where it was cleared longest ago
                        float refog = saturate((pane.y - foot) / max(top - foot, 1e-3));
                        alpha *= lerp(1.0, lerp(0.12, 0.6, refog * refog), channel);
                        // the drop at its foot (a pane is about 0.7 m tall)
                        float2 toFoot = float2((frac(colX) - 0.5 - wobble) / _RunScale, (pane.y - foot) * 0.7);
                        float footR = width * 1.6 / _RunScale;
                        float footSoft = max(length(fwidth(q)), 0.0004);
                        runFoot = (1.0 - smoothstep(footR - footSoft, footR + footSoft, length(toFoot * float2(1.0, 1.25)))) * step(pane.y, top);
                        alpha *= lerp(1.0, 0.35, runFoot);
                        rim = max(rim, runFoot * smoothstep(footR * 0.4, footR, length(toFoot)) * 0.8);
                    }
                }

                // looked at side-on, the eye goes through more of the mist
                alpha = 1.0 - pow(saturate(1.0 - alpha), 1.0 / max(facing, 0.3));
                alpha = min(alpha, 0.985);

                half3 light = LightIn(posWS, input.positionCS, N);
                half3 colour = _Color.rgb * light * shade;
                colour += light * rim * 0.45;                          // glints on the beads' edges
                return half4(colour, saturate(alpha + rim * 0.15 * cover));
            }
            ENDHLSL
        }
    }
}
