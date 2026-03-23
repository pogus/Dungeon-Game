Shader "Reliquary/UnifiedToon"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        
        [Header(Shading)]
        _ShadingMode ("Shading Mode", Float) = 1
        _CelBands ("Cel Shading Bands", Float) = 3
        _ShadowIntensity ("Shadow Intensity", Range(0, 1)) = 0.5
        _ShadowSharpness ("Shadow Edge Sharpness", Range(0.001, 0.5)) = 0.05
        
        [Header(Outline)]
        [Toggle(_OUTLINE_ON)] _OutlineEnabled ("Enable Outline", Float) = 1
        _OutlineWidth ("Outline Width", Range(0.001, 0.1)) = 0.02
        _OutlineColor ("Outline Color", Color) = (0.1, 0.1, 0.1, 1)
        
        [Header(Toon Enhancement)]
        _RimPower ("Rim Light Power", Range(0.1, 8)) = 3
        _RimIntensity ("Rim Light Intensity", Range(0, 1)) = 0.5
        _ColorBoost ("Color Saturation Boost", Range(1, 3)) = 1.5
        
        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
        
        [Header(Emission)]
        [Toggle(_EMISSION)] _EmissionEnabled ("Enable Emission", Float) = 0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }
    
    SubShader
    {
        Tags 
        { 
            "RenderType" = "Opaque" 
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        // OUTLINE PASS
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile _ _OUTLINE_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float _OutlineWidth;
                float4 _OutlineColor;
                float _OutlineEnabled;
            CBUFFER_END

            Varyings OutlineVert(Attributes input)
            {
                Varyings output;
                
                #ifdef _OUTLINE_ON
                    if (_OutlineEnabled > 0.5)
                    {
                        // Expand in view space for consistent thickness
                        float3 positionVS = TransformWorldToView(TransformObjectToWorld(input.positionOS.xyz));
                        float3 normalVS = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, input.normalOS));
                        
                        positionVS.xy += normalVS.xy * _OutlineWidth * 10.0;
                        output.positionCS = TransformWViewToHClip(positionVS);
                    }
                    else
                    {
                        output.positionCS = float4(0, 0, 0, 0);
                    }
                #else
                    output.positionCS = float4(0, 0, 0, 0);
                #endif
                
                return output;
            }

            half4 OutlineFrag(Varyings input) : SV_Target
            {
                #ifdef _OUTLINE_ON
                    if (_OutlineEnabled > 0.5)
                        return _OutlineColor;
                    else
                        discard;
                #else
                    discard;
                #endif
                return half4(0, 0, 0, 0);
            }
            ENDHLSL
        }

        // MAIN SHADING PASS
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex LitVert
            #pragma fragment LitFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _ShadingMode;
                float _CelBands;
                float _ShadowIntensity;
                float _ShadowSharpness;
                float _RimPower;
                float _RimIntensity;
                float _ColorBoost;
                float _Smoothness;
                float _Metallic;
                float4 _EmissionColor;
            CBUFFER_END

            Varyings LitVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 LitFrag(Varyings input) : SV_Target
            {
                // Sample texture
                half4 baseMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseMap.rgb * _BaseColor.rgb;
                
                // DRAMATIC COLOR BOOST
                half3 grayScale = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = lerp(grayScale, albedo, _ColorBoost);
                albedo = saturate(albedo);
                
                // Vectors
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                
                // Main light
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float NdotL = dot(normalWS, mainLight.direction);
                float shadowAtten = mainLight.shadowAttenuation;
                
                // CEL-SHADING
                half lighting = 1.0;
                
                if (_ShadingMode < 0.5)
                {
                    // Realistic
                    lighting = saturate(NdotL) * shadowAtten;
                }
                else if (_ShadingMode < 1.5)
                {
                    // Toon - DRAMATIC bands
                    float litAmount = saturate(NdotL * shadowAtten);
                    float bandStep = 1.0 / _CelBands;
                    float band = floor(litAmount / bandStep) * bandStep;
                    float nextBand = band + bandStep;
                    float transition = smoothstep(band - _ShadowSharpness, band + _ShadowSharpness, litAmount);
                    lighting = lerp(band, nextBand, transition);
                }
                else
                {
                    // Flat
                    lighting = 1.0;
                }
                
                lighting = lerp(_ShadowIntensity, 1.0, lighting);
                
                // RIM LIGHTING
                float NdotV = 1.0 - saturate(dot(normalWS, viewDirWS));
                float rimLight = pow(NdotV, _RimPower) * _RimIntensity;
                lighting = saturate(lighting + rimLight);
                
                // FINAL COLOR
                half3 finalColor = albedo * mainLight.color * lighting;
                finalColor += albedo * 0.1; // Low ambient
                
                #ifdef _EMISSION
                    finalColor += _EmissionColor.rgb;
                #endif
                
                finalColor = saturate(finalColor * 1.1);
                
                return half4(finalColor, _BaseColor.a);
            }
            ENDHLSL
        }

        // SHADOW CASTER
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // DEPTH ONLY
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

