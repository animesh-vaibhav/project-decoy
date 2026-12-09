Shader "Custom/LightweightOcean"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.07, 0.48, 0.56, 0.80)
        _DeepColor ("Deep Pelagic Color", Color) = (0.015, 0.11, 0.22, 0.92)
        _SkyColor ("Horizon / Sky Tint", Color) = (0.54, 0.78, 0.92, 1.0)
        _FoamColor ("Crest & Shore Foam Color", Color) = (0.86, 0.94, 0.98, 1.0)
        _WaveHeight ("Wave Height (m)", Float) = 0.6
        _WavePeriod ("Wave Period (s)", Float) = 6.5
        _WaveDirRad ("Wave Direction (rad)", Float) = 0.785
        _SimTime ("Simulation Time (s)", Float) = 0.0
        _SeabedY ("Seabed Y (m)", Float) = -75.0
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 4.6
        _Smoothness ("Surface Specular Power", Range(32.0, 384.0)) = 180.0
        _CausticsStrength ("Caustics Intensity", Range(0.0, 1.5)) = 0.50
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardOcean"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyColor;
                half4 _FoamColor;
                float _WaveHeight;
                float _WavePeriod;
                float _WaveDirRad;
                float _SimTime;
                float _SeabedY;
                float _FresnelPower;
                float _Smoothness;
                float _CausticsStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float  crestFactor : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Loop-free multi-phase organic caustic network (SM 2.0 safe)
            float OrganicOceanCaustics(float2 p, float t)
            {
                float2 warp = float2(
                    sin(p.y * 0.72 + t * 0.65),
                    cos(p.x * 0.68 - t * 0.58)
                ) * 0.55;
                float2 q = p + warp;
                float c1 = abs(sin(q.x * 1.15 + q.y * 0.85 + t * 0.90));
                float c2 = abs(sin(q.x * -0.92 + q.y * 1.34 - t * 1.08));
                float c3 = abs(cos(q.x * 1.55 - q.y * 1.12 + t * 0.76));
                float r1 = pow(saturate(1.0 - c1), 4.0);
                float r2 = pow(saturate(1.0 - c2), 4.0);
                float r3 = pow(saturate(1.0 - c3), 4.0);
                return saturate((r1 + r2 + 0.75 * r3) * 0.65);
            }

            void EvaluateGerstnerWave(
                float2 xz, float2 dir, float amp, float omega, float steepness, float time,
                inout float3 disp, inout float3 tangentX, inout float3 tangentZ)
            {
                float k = (omega * omega) / 9.80665;
                float phase = k * dot(dir, xz) - omega * time;
                float s = sin(phase);
                float c = cos(phase);

                float q = clamp(steepness / max(0.001, k * amp * 4.0), 0.0, 0.35);
                disp.x += q * amp * dir.x * c;
                disp.y += amp * s;
                disp.z += q * amp * dir.y * c;

                float wa = k * amp;
                tangentX += float3(-q * dir.x * dir.x * wa * s, dir.x * wa * c, -q * dir.x * dir.y * wa * s);
                tangentZ += float3(-q * dir.x * dir.y * wa * s, dir.y * wa * c, -q * dir.y * dir.y * wa * s);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float2 xz = posWS.xz;

                float baseAmp = max(0.02, 0.48 * _WaveHeight);
                float baseOmega = 6.2831853 / max(1.2, _WavePeriod);
                float2 d0 = normalize(float2(sin(_WaveDirRad), cos(_WaveDirRad)));
                float2 d1 = normalize(float2(sin(_WaveDirRad + 0.44), cos(_WaveDirRad + 0.44)));
                float2 d2 = normalize(float2(sin(_WaveDirRad - 0.58), cos(_WaveDirRad - 0.58)));
                float2 d3 = normalize(float2(sin(_WaveDirRad + 1.18), cos(_WaveDirRad + 1.18)));

                float3 disp = float3(0.0, 0.0, 0.0);
                float3 tx = float3(1.0, 0.0, 0.0);
                float3 tz = float3(0.0, 0.0, 1.0);

                EvaluateGerstnerWave(xz, d0, baseAmp * 0.56, baseOmega * 1.00, 0.44, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d1, baseAmp * 0.25, baseOmega * 1.44, 0.34, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d2, baseAmp * 0.13, baseOmega * 1.98, 0.28, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d3, baseAmp * 0.06, baseOmega * 2.85, 0.22, _SimTime, disp, tx, tz);

                posWS += disp;
                float3 nWS = SafeNormalize(cross(tz, tx) + float3(0.0, 0.0001, 0.0));

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nWS;
                OUT.crestFactor = saturate((disp.y / max(0.05, baseAmp)) * 0.5 + 0.35);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 p = IN.positionWS.xz;
                float t = _SimTime;

                // Dual-scale capillary micro-ripples for natural broken sun glints
                float rx = sin(p.x * 1.4 + p.y * 0.9 - t * 2.1) * 0.045 + cos(p.x * 3.7 - p.y * 2.9 + t * 3.4) * 0.022;
                float rz = cos(p.x * 1.2 - p.y * 1.6 + t * 2.4) * 0.045 + sin(p.x * 3.2 + p.y * 4.1 - t * 3.1) * 0.022;
                float3 N = SafeNormalize(IN.normalWS + float3(rx, 0.0, rz));

                float3 viewVec = GetWorldSpaceViewDir(IN.positionWS);
                float viewDist = length(viewVec);
                float3 V = viewVec / max(viewDist, 0.001);
                bool underwaterView = (_WorldSpaceCameraPos.y < IN.positionWS.y);
                if (underwaterView) N = -N;

                Light mainLight = GetMainLight();
                float3 L = SafeNormalize(mainLight.direction + float3(0.0, 0.0001, 0.0));
                float3 H = SafeNormalize(L + V);

                float NdotV = saturate(dot(N, V));
                float fresnel = pow(saturate(1.0 - NdotV), _FresnelPower);
                float ndotl = saturate(dot(N, L));

                float broadSpec = pow(saturate(dot(N, H)), max(8.0, _Smoothness * 0.35)) * 0.28;
                float glintSpec = pow(saturate(dot(N, H)), max(16.0, _Smoothness)) * 1.15;

                float columnDepth = max(0.2, IN.positionWS.y - _SeabedY);
                float shallowMask = exp(-columnDepth * 0.14);
                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, (half)shallowMask);

                float causticField = OrganicOceanCaustics(p * 0.52 + float2(t * 0.08, -t * 0.06), t);
                float caustic = causticField * _CausticsStrength * saturate(shallowMask + 0.32);

                if (underwaterView)
                {
                    float snell = smoothstep(0.24, 0.80, NdotV);
                    waterCol = lerp(waterCol * (half)0.68, _SkyColor.rgb * (half)0.88, (half)(snell * 0.62));
                    waterCol += (half3)mainLight.color * (half)(caustic * 0.42 + glintSpec * 0.35);
                }
                else
                {
                    waterCol = lerp(waterCol, _SkyColor.rgb, (half)(fresnel * 0.78));
                    waterCol += (half3)mainLight.color * (half)(caustic * 0.18 + broadSpec + glintSpec);
                }

                waterCol += (half3)mainLight.color * (half)(ndotl * 0.12);
                #if defined(_ADDITIONAL_LIGHTS)
                half3 addOcean = half3(0.0, 0.0, 0.0);
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float diffA = saturate(abs(dot(N, addL.direction)) * 0.65 + 0.35);
                    float3 H_a = SafeNormalize(addL.direction + V);
                    float specA = pow(saturate(dot(N, H_a)), 48.0) * 0.42;
                    addOcean += (half3)(addL.color * (addL.distanceAttenuation * (diffA * 0.65 + specA)));
                }
                waterCol += (addOcean / (1.0h + addOcean * 2.0h)) * 0.50h;
                #endif
                float crestFoam = smoothstep(0.80, 1.06, IN.crestFactor) * saturate(_WaveHeight * 0.55);
                float shoreFoam = exp(-max(0.0, columnDepth - 0.15) * 1.8) * 0.65;
                float foamMask = saturate(crestFoam + shoreFoam);
                waterCol = lerp(waterCol, _FoamColor.rgb, (half)(foamMask * 0.68));

                float horizonFade = saturate((viewDist - 35.0) / 95.0);
                waterCol = lerp(waterCol, _SkyColor.rgb * (half)(underwaterView ? 0.22 : 0.92), (half)(horizonFade * 0.65));
                waterCol = MixFog(waterCol, (half)IN.fogFactor);

                half alpha = lerp(_DeepColor.a, _ShallowColor.a, (half)shallowMask);
                alpha = saturate(max(alpha, (half)(foamMask * 0.82 + fresnel * 0.28)));
                if (underwaterView) alpha = saturate(alpha * (half)0.78);

                return half4(waterCol, alpha);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
