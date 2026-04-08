Shader "Custom/URP/SplineWater"
{
    Properties
    {
        [Header(Water Color)]
        _ShallowColor ("Shallow Color", Color) = (0.35, 0.75, 0.85, 0.75)
        _DeepColor ("Deep Color", Color) = (0.05, 0.15, 0.45, 0.92)

        [Header(Flow)]
        _FlowSpeed ("Flow Speed", Float) = 1.0
        _WaveScale ("Wave Scale", Float) = 2.0
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.5

        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _FresnelPower ("Edge Reflectance", Range(0.5, 10)) = 3.0

        [Header(Foam)]
        _FoamColor ("Foam Color", Color) = (0.9, 0.95, 1, 0.85)
        _FoamAmount ("Foam Amount", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _NormalMap_ST;
                float4 _FoamColor;
                float _FlowSpeed;
                float _WaveScale;
                float _NormalStrength;
                float _Smoothness;
                float _FresnelPower;
                float _FoamAmount;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float4 vertexColor : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;
                output.uv = input.uv;
                output.vertexColor = input.color;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Two layers of normals scrolling along V (spline flow direction)
                float2 flowUV1 = input.uv * _WaveScale + float2(0, _Time.y * _FlowSpeed);
                float2 flowUV2 = input.uv * _WaveScale * 0.73
                    + float2(0.37, _Time.y * _FlowSpeed * 0.83 + 0.5);

                half3 n1 = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV1), _NormalStrength);
                half3 n2 = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV2), _NormalStrength * 0.6);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z));

                // TBN transform
                float3x3 tangentToWorld = float3x3(
                    input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, tangentToWorld));

                // Fresnel: edges more reflective/opaque
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(input.normalWS, viewDir));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);

                // Color: blend shallow/deep using vertex color G (slope info)
                float depthBlend = input.vertexColor.g;
                half4 waterColor = lerp(_ShallowColor, _DeepColor, depthBlend);

                // Foam: vertex color R (transition zones) + procedural noise
                float foamMask = input.vertexColor.r;
                float noise1 = frac(sin(dot(flowUV1 * 20, float2(12.9898, 78.233))) * 43758.5453);
                float noise2 = frac(sin(dot(flowUV2 * 15, float2(39.346, 11.135))) * 43758.5453);
                float foamNoise = (noise1 + noise2) * 0.5;
                foamMask = saturate(foamMask * 2 + step(1 - _FoamAmount, foamNoise) * 0.2);
                waterColor = lerp(waterColor, _FoamColor, foamMask);

                // Alpha: base alpha + fresnel boost
                waterColor.a = lerp(waterColor.a * 0.7, min(waterColor.a + 0.2, 1.0), fresnel);

                // Lighting
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDir;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = waterColor.rgb;
                surfaceData.metallic = 0;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = 1;
                surfaceData.alpha = waterColor.a;

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                finalColor.a = waterColor.a;
                finalColor.rgb = MixFog(finalColor.rgb, inputData.fogCoord);

                return finalColor;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
