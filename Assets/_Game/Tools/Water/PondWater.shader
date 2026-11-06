Shader "Custom/URP/PondWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.3, 0.65, 0.8, 0.8)
        _DeepColor ("Deep Color", Color) = (0.05, 0.15, 0.35, 0.95)
        _FoamColor ("Edge Foam Color", Color) = (0.9, 0.95, 1.0, 0.9)

        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.35
        _NormalTiling ("Normal Tiling", Float) = 0.4
        _WaveSpeed ("Wave Speed", Range(0, 1)) = 0.15

        _FoamAmount ("Edge Foam Amount", Range(0, 2)) = 1.1
        _FoamWidth ("Foam Width", Range(0.1, 3)) = 0.8
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _Opacity ("Opacity", Range(0.4, 1)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _NormalMap_ST;
                float _NormalStrength;
                float _NormalTiling;
                float _WaveSpeed;
                float _FoamAmount;
                float _FoamWidth;
                float _Smoothness;
                float _Opacity;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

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
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float4 screenPos : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.fogFactor = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * _NormalTiling;
                float2 uv1 = uv + float2(0, _Time.y * _WaveSpeed);
                float2 uv2 = uv * 1.3 - float2(0, _Time.y * _WaveSpeed * 0.7);

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2), _NormalStrength * 0.6);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z));

                float3x3 t2w = float3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, t2w));

                // Depth-based foam at edges
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfaceDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float depthDiff = sceneDepth - surfaceDepth;

                float edgeFoam = 1.0 - saturate(depthDiff / _FoamWidth);
                edgeFoam = saturate(edgeFoam * _FoamAmount);
                edgeFoam = smoothstep(0.1, 0.7, edgeFoam);

                half4 col = lerp(_DeepColor, _ShallowColor, saturate(depthDiff * 0.5));
                col = lerp(col, _FoamColor, edgeFoam);
                col.a *= _Opacity;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col.rgb;
                surfaceData.smoothness = _Smoothness;
                surfaceData.metallic = 0;
                surfaceData.occlusion = 1;
                surfaceData.alpha = col.a;
                surfaceData.normalTS = normalTS;

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                finalColor.a = col.a;
                finalColor.rgb = MixFog(finalColor.rgb, inputData.fogCoord);
                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}