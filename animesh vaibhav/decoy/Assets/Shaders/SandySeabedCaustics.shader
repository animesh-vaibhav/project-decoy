Shader "Custom/SandySeabedCaustics"
{
    Properties
    {
        _SandColor ("Sand Base Color", Color) = (0.72, 0.65, 0.48, 1.0)
        _RippleColor ("Sand Trough Tint", Color) = (0.56, 0.50, 0.36, 1.0)
        _WaterTint ("Underwater Depth Tint", Color) = (0.06, 0.34, 0.44, 1.0)
        _CausticsIntensity ("Sun Caustics Intensity", Range(0.0, 1.5)) = 0.48
        _SimTime ("Simulation Time", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardSand"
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
                half4 _SandColor;
                half4 _RippleColor;
                half4 _WaterTint;
                float _CausticsIntensity;
                float _SimTime;
            CBUFFER_END
            float _GlobalOceanTime;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Loop-free organic caustic ridges for SM 2.0 compatibility
            float OrganicSandCaustics(float2 p, float t)
            {
                float2 warp = float2(
                    sin(p.y * 0.78 + t * 0.70),
                    cos(p.x * 0.74 - t * 0.62)
                ) * 0.52;
                float2 q = p + warp;
                float c1 = abs(sin(q.x * 1.25 + q.y * 0.92 + t * 0.95));
                float c2 = abs(sin(q.x * -0.96 + q.y * 1.42 - t * 1.12));
                float r1 = pow(saturate(1.0 - c1), 4.2);
                float r2 = pow(saturate(1.0 - c2), 4.2);
                return saturate((r1 + r2) * 0.72);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 xz = IN.positionWS.xz;
                float ripple = 0.5 + 0.5 * sin(xz.x * 2.4 + sin(xz.y * 0.7) * 1.4);
                float grain = frac(sin(dot(floor(xz * 18.0), float2(12.9898, 78.233))) * 43758.5453) * 0.06;

                half3 albedo = lerp(_RippleColor.rgb, _SandColor.rgb, (half)ripple) + (half)grain;
                float3 N = SafeNormalize(IN.normalWS + float3(cos(xz.x * 2.4) * 0.08, 0.0, 0.0));

                Light mainLight = GetMainLight();
                float3 L = SafeNormalize(mainLight.direction + float3(0.0, 0.0001, 0.0));
                float ndotl = saturate(dot(N, L));
                float t = _GlobalOceanTime + _SimTime;
                float c = (OrganicSandCaustics(xz * 0.58, t) + 0.45 * OrganicSandCaustics(xz * 1.12 + 2.3, t * 1.25))
                        * _CausticsIntensity * ndotl;

                half3 litCol = albedo * ((half3)mainLight.color * (half)ndotl * 0.55h + half3(0.20, 0.27, 0.29))
                             + (half3)mainLight.color * (half)(saturate(c) * 0.28);
                #if defined(_ADDITIONAL_LIGHTS)
                half3 addAccum = half3(0.0, 0.0, 0.0);
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    float diffA = saturate(dot(N, addL.direction));
                    addAccum += (half3)(addL.color * (addL.distanceAttenuation * (diffA * 0.65 + 0.12)));
                }
                litCol += albedo * (addAccum / (1.0h + addAccum * 2.2h)) * 0.48h;
                #endif
                // Soft HDR shoulder keeps sunlit coastal sand & close spotlights cleanly below bloom blowout
                litCol = litCol / (1.0h + max(litCol - half3(0.55, 0.55, 0.55), half3(0.0, 0.0, 0.0)) * 1.1h);
                float dist = length(_WorldSpaceCameraPos - IN.positionWS);
                float depthFog = 1.0 - exp(-dist * 0.016);
                litCol = lerp(litCol, _WaterTint.rgb, (half)saturate(depthFog * 0.72));
                litCol = MixFog(litCol, (half)IN.fogFactor);
                return half4(litCol, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
