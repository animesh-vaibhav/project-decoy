Shader "Custom/LightweightOcean"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.08, 0.56, 0.64, 0.84)
        _DeepColor ("Deep Water Color", Color) = (0.02, 0.14, 0.28, 0.92)
        _SkyColor ("Sky / Zenith Tint", Color) = (0.58, 0.84, 0.98, 1.0)
        _FoamColor ("Crest & Shore Foam Color", Color) = (0.86, 0.96, 1.0, 1.0)
        _WaveHeight ("Wave Height (m)", Float) = 0.6
        _WavePeriod ("Wave Period (s)", Float) = 6.5
        _WaveDirRad ("Wave Direction (rad)", Float) = 0.785
        _SimTime ("Simulation Time (s)", Float) = 0.0
        _SeabedY ("Seabed Y (m)", Float) = -75.0
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 4.2
        _Smoothness ("Surface Specular Power", Range(16.0, 256.0)) = 128.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardOcean"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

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
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  crestFactor : TEXCOORD2;
            };

            void EvaluateGerstnerWave(
                float2 xz, float2 dir, float amp, float omega, float steepness, float time,
                inout float3 disp, inout float3 tangentX, inout float3 tangentZ)
            {
                float k = (omega * omega) / 9.80665;
                float phase = k * dot(dir, xz) - omega * time;
                float s = sin(phase);
                float c = cos(phase);

                float q = steepness / max(0.001, k * amp * 4.0);
                q = clamp(q, 0.0, 0.35);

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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float2 xz = posWS.xz;

                float baseAmp = max(0.02, 0.48 * _WaveHeight);
                float baseOmega = 6.2831853 / max(1.2, _WavePeriod);
                // Primary direction uses Z=North, X=East
                float2 d0 = normalize(float2(sin(_WaveDirRad), cos(_WaveDirRad)));
                float2 d1 = normalize(float2(sin(_WaveDirRad + 0.42), cos(_WaveDirRad + 0.42)));
                float2 d2 = normalize(float2(sin(_WaveDirRad - 0.55), cos(_WaveDirRad - 0.55)));
                float2 d3 = normalize(float2(sin(_WaveDirRad + 1.15), cos(_WaveDirRad + 1.15)));

                float3 disp = float3(0, 0, 0);
                float3 tx = float3(1, 0, 0);
                float3 tz = float3(0, 0, 1);

                EvaluateGerstnerWave(xz, d0, baseAmp * 0.58, baseOmega * 1.00, 0.45, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d1, baseAmp * 0.24, baseOmega * 1.42, 0.35, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d2, baseAmp * 0.12, baseOmega * 1.95, 0.28, _SimTime, disp, tx, tz);
                EvaluateGerstnerWave(xz, d3, baseAmp * 0.06, baseOmega * 2.70, 0.22, _SimTime, disp, tx, tz);

                posWS += disp;
                float3 nWS = normalize(cross(tz, tx));

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nWS;
                OUT.crestFactor = saturate((disp.y / max(0.05, baseAmp)) * 0.5 + 0.35);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float2 p = IN.positionWS.xz;
                float t = _SimTime;

                // Dual scrolling analytic capillary ripples (zero texture fetches needed)
                float r1 = sin(p.x * 0.95 + p.y * 0.65 - t * 1.8) * 0.035;
                float r2 = cos(p.x * 1.45 - p.y * 1.15 + t * 2.2) * 0.025;
                float3 N = normalize(IN.normalWS + float3(r1, 0.0, r2));

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                bool underwaterView = (facing < 0.0) || (_WorldSpaceCameraPos.y < IN.positionWS.y);
                if (underwaterView)
                {
                    N = -N;
                }

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float NdotV = saturate(dot(N, V));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);
                float ndotl = saturate(dot(N, L));
                float spec = pow(saturate(dot(N, H)), _Smoothness) * 1.25;

                // Water depth absorption gradient
                float columnDepth = max(0.2, IN.positionWS.y - _SeabedY);
                float shallowMask = exp(-columnDepth * 0.14);
                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallowMask);

                // Snell's window bright dome when viewed from underwater
                if (underwaterView)
                {
                    float snell = smoothstep(0.28, 0.78, NdotV);
                    waterCol = lerp(waterCol * 0.72, _SkyColor.rgb * 0.95, snell * 0.65);
                }
                else
                {
                    waterCol = lerp(waterCol, _SkyColor.rgb, fresnel * 0.72);
                }

                // Sunlit subsurface scatter + crest/shoreline foam
                waterCol += mainLight.color.rgb * (ndotl * 0.16 + spec * 0.95);
                float crestFoam = smoothstep(0.78, 1.05, IN.crestFactor) * saturate(_WaveHeight * 0.65);
                float shoreFoam = exp(-max(0.0, columnDepth - 0.15) * 1.6) * 0.75;
                float foamMask = saturate(crestFoam + shoreFoam);
                waterCol = lerp(waterCol, _FoamColor.rgb, foamMask * 0.78);

                float alpha = lerp(_DeepColor.a, _ShallowColor.a, shallowMask);
                alpha = saturate(max(alpha, foamMask * 0.85 + fresnel * 0.25));
                if (underwaterView) alpha = saturate(alpha * 0.82);

                return half4(waterCol, alpha);
            }
            ENDHLSL
        }
    }
}
