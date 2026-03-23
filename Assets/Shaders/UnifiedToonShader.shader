Shader "Reliquary/UnifiedToon"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        
        [Header(Shading)]
        _ShadingMode ("Shading Mode (0=Real 1=Toon 2=Flat)", Float) = 1
        _CelBands ("Cel Shading Bands", Float) = 3
        _ShadowIntensity ("Shadow Intensity", Range(0, 1)) = 0.5
        _ShadowSharpness ("Shadow Edge Sharpness", Range(0.001, 0.5)) = 0.05
        
        [Header(Outline)]
        [Toggle(_OUTLINE_ON)] _OutlineEnabled ("Enable Outline", Float) = 1
        _OutlineWidth ("Outline Width", Range(0.001, 0.1)) = 0.02
        _OutlineColor ("Outline Color", Color) = (0.1, 0.1, 0.1, 1)
        
        [Header(Rim Light)]
        _RimPower ("Rim Light Power", Range(0.1, 8)) = 3
        _RimIntensity ("Rim Light Intensity", Range(0, 1)) = 0.5
        _RimColor ("Rim Light Color", Color) = (1, 1, 1, 1)
        
        [Header(Color)]
        _ColorBoost ("Color Saturation Boost", Range(1, 3)) = 1.5
        _Posterize ("Color Posterize Steps (0=off)", Range(0, 32)) = 0
        _TextureFlatten ("Texture Flatten (0=original 1=flat)", Range(0, 1)) = 0
        
        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
        
        [Header(Specular)]
        _SpecularIntensity ("Specular Intensity", Range(0, 2)) = 0.5
        _SpecularSize ("Specular Size", Range(1, 256)) = 32
        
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

        // ── OUTLINE PASS ──────────────────────────────────────────────────────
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
                // All per-material properties declared for SRP Batcher compatibility
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _BumpMap_ST;
                float _BumpScale;
                float _ShadingMode;
                float _CelBands;
                float _ShadowIntensity;
                float _ShadowSharpness;
                float _RimPower;
                float _RimIntensity;
                float4 _RimColor;
                float _ColorBoost;
                float _Posterize;
                float _TextureFlatten;
                float _Smoothness;
                float _Metallic;
                float _SpecularIntensity;
                float _SpecularSize;
                float4 _EmissionColor;
            CBUFFER_END

            Varyings OutlineVert(Attributes input)
            {
                Varyings output;
                
                #ifdef _OUTLINE_ON
                    if (_OutlineEnabled > 0.5)
                    {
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

        // ── MAIN SHADING PASS ─────────────────────────────────────────────────
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex LitVert
            #pragma fragment LitFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
                float3 tangentWS : TEXCOORD4;
                float3 bitangentWS : TEXCOORD5;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _BumpMap_ST;
                float _BumpScale;
                float _ShadingMode;
                float _CelBands;
                float _ShadowIntensity;
                float _ShadowSharpness;
                float _OutlineWidth;
                float4 _OutlineColor;
                float _OutlineEnabled;
                float _RimPower;
                float _RimIntensity;
                float4 _RimColor;
                float _ColorBoost;
                float _Posterize;
                float _TextureFlatten;
                float _Smoothness;
                float _Metallic;
                float _SpecularIntensity;
                float _SpecularSize;
                float4 _EmissionColor;
            CBUFFER_END

            // Compute cel-shaded lighting from NdotL and shadow
            half ComputeCelLighting(float NdotL, float shadowAtten)
            {
                float litAmount = saturate(NdotL * shadowAtten);
                float bandStep = 1.0 / max(_CelBands, 1.0);
                float band = floor(litAmount / bandStep) * bandStep;
                float nextBand = band + bandStep;
                float transition = smoothstep(band - _ShadowSharpness, band + _ShadowSharpness, litAmount);
                return lerp(band, nextBand, transition);
            }

            // Compute specular highlight (toon-thresholded in cel mode)
            half ComputeSpecular(float3 normalWS, float3 viewDirWS, float3 lightDir)
            {
                float3 halfDir = normalize(lightDir + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float spec = pow(NdotH, _SpecularSize) * _SpecularIntensity;
                if (_ShadingMode > 0.5 && _ShadingMode < 1.5)
                {
                    spec = step(0.5, spec) * _SpecularIntensity;
                }
                return spec;
            }

            Varyings LitVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                output.bitangentWS = cross(output.normalWS, output.tangentWS) * input.tangentOS.w;
                return output;
            }

            half4 LitFrag(Varyings input) : SV_Target
            {
                // Sample textures
                half4 baseMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseMap.rgb * _BaseColor.rgb;

                // Texture flattening — lerp toward base color for unified look
                albedo = lerp(albedo, _BaseColor.rgb, _TextureFlatten);

                // Color posterization — quantize to fewer color steps
                if (_Posterize > 1.5)
                {
                    albedo = floor(albedo * _Posterize + 0.5) / _Posterize;
                }

                // Normal mapping
                half3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 normalWS = normalize(
                    normalTS.x * normalize(input.tangentWS) +
                    normalTS.y * normalize(input.bitangentWS) +
                    normalTS.z * normalize(input.normalWS));
                
                float3 viewDirWS = normalize(input.viewDirWS);
                
                // Color saturation boost
                half gray = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = lerp((half3)gray, albedo, _ColorBoost);
                albedo = saturate(albedo);
                
                // ── Main Light ────────────────────────────────────────────────
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(normalWS, mainLight.direction);
                float shadowAtten = mainLight.shadowAttenuation;
                
                half lighting = 1.0;
                if (_ShadingMode < 0.5)
                {
                    lighting = saturate(NdotL) * shadowAtten;
                }
                else if (_ShadingMode < 1.5)
                {
                    lighting = ComputeCelLighting(NdotL, shadowAtten);
                }
                
                lighting = lerp(_ShadowIntensity, 1.0, lighting);
                half spec = ComputeSpecular(normalWS, viewDirWS, mainLight.direction);
                half3 mainContrib = albedo * mainLight.color * lighting + mainLight.color * spec;
                
                // ── Additional Lights ─────────────────────────────────────────
                half3 addLightContrib = half3(0, 0, 0);
                #ifdef _ADDITIONAL_LIGHTS
                {
                    uint addCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < addCount; li++)
                    {
                        Light addLight = GetAdditionalLight(li, input.positionWS);
                        float addNdotL = dot(normalWS, addLight.direction);
                        half addLit;
                        if (_ShadingMode < 0.5)
                            addLit = saturate(addNdotL) * addLight.shadowAttenuation * addLight.distanceAttenuation;
                        else if (_ShadingMode < 1.5)
                            addLit = ComputeCelLighting(addNdotL, addLight.shadowAttenuation) * addLight.distanceAttenuation;
                        else
                            addLit = addLight.distanceAttenuation;
                        addLightContrib += albedo * addLight.color * addLit * 0.5;
                    }
                }
                #endif

                // ── Rim Light ─────────────────────────────────────────────────
                float NdotV = 1.0 - saturate(dot(normalWS, viewDirWS));
                half3 rimContrib = pow(NdotV, _RimPower) * _RimIntensity * _RimColor.rgb;
                
                // ── Ambient ───────────────────────────────────────────────────
                half3 ambient = albedo * 0.08;
                
                // ── Final Composite ───────────────────────────────────────────
                half3 finalColor = mainContrib + addLightContrib + rimContrib + ambient;
                
                #ifdef _EMISSION
                    finalColor += _EmissionColor.rgb;
                #endif
                
                return half4(saturate(finalColor), _BaseColor.a);
            }
            ENDHLSL
        }

        // ── SHADOW CASTER ─────────────────────────────────────────────────────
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

        // ── DEPTH ONLY ────────────────────────────────────────────────────────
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

