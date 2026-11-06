Shader "Custom/URP/SplineWater"
{
    Properties
    {
        [Header(Water Color)]
        _ShallowColor ("Shallow Color", Color) = (0.25, 0.65, 0.82, 0.72)
        _DeepColor ("Deep Color", Color) = (0.04, 0.12, 0.38, 0.92)

        [Header(Flow)]
        _FlowSpeed ("Flow Speed", Float) = 0.45
        [Toggle] _ReverseFlow ("Reverse Flow Direction", Float) = 0
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.35
        _NormalScale ("Normal Tiling", Float) = 0.6

        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _FresnelPower ("Edge Reflectance", Range(0.5, 10)) = 3.0
        _WaveHeight ("Wave Displacement", Range(0, 0.3)) = 0.02
        _WaveFreq ("Wave Frequency", Float) = 3.0

        [Header(Foam)]
        _FoamColor ("Foam Color", Color) = (0.85, 0.92, 1.0, 0.9)
        _FoamScale ("Foam Scale", Float) = 4.0
        _FoamSharpness ("Foam Sharpness", Range(0.01, 1)) = 0.4
        _FoamSpeed ("Foam Speed", Float) = 0.6

        [Header(Waterfall vs Calm)]
        _WaterfallThreshold ("Waterfall Start (Slope)", Range(0.1, 0.9)) = 0.38
        _WaterfallSoftness ("Waterfall Softness", Range(0.05, 0.4)) = 0.18
        _CalmFlowMultiplier ("Calm Areas Flow Speed", Range(0.05, 1)) = 0.35
        _CalmFoamMultiplier ("Calm Areas Foam", Range(0, 1)) = 0.25

        [Header(Edge)]
        _EdgeFadeStart ("Edge Fade Start", Range(0, 0.5)) = 0.02
        _EdgeFadeEnd ("Edge Fade End", Range(0, 0.5)) = 0.15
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
                float _ReverseFlow;
                float _NormalStrength;
                float _NormalScale;
                float _Smoothness;
                float _FresnelPower;
                float _WaveHeight;
                float _WaveFreq;
                float _FoamScale;
                float _FoamSharpness;
                float _FoamSpeed;
                float _WaterfallThreshold;
                float _WaterfallSoftness;
                float _CalmFlowMultiplier;
                float _CalmFoamMultiplier;
                float _EdgeFadeStart;
                float _EdgeFadeEnd;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            // ── Smooth gradient noise ──
            float2 _hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float _gradNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float2 ga = _hash22(i) * 2.0 - 1.0;
                float2 gb = _hash22(i + float2(1,0)) * 2.0 - 1.0;
                float2 gc = _hash22(i + float2(0,1)) * 2.0 - 1.0;
                float2 gd = _hash22(i + float2(1,1)) * 2.0 - 1.0;

                float va = dot(ga, f);
                float vb = dot(gb, f - float2(1,0));
                float vc = dot(gc, f - float2(0,1));
                float vd = dot(gd, f - float2(1,1));

                return lerp(lerp(va, vb, u.x), lerp(vc, vd, u.x), u.y) + 0.5;
            }

            float _fbm(float2 p, int octaves)
            {
                float value = 0.0;
                float amp = 0.5;
                float2 shift = float2(100.0, 100.0);
                for (int k = 0; k < octaves; k++)
                {
                    value += amp * _gradNoise(p);
                    p = p * 2.0 + shift;
                    amp *= 0.5;
                }
                return value;
            }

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

                float3 posOS = input.positionOS.xyz;
                if (input.color.a > 0.5)
                {
                    float phase = posOS.x * _WaveFreq + posOS.z * _WaveFreq * 0.7
                        + _Time.y * _FlowSpeed * 2.0;
                    posOS.y += sin(phase) * _WaveHeight;
                    posOS.y += cos(phase * 1.3 + 1.7) * _WaveHeight * 0.5;
                }

                VertexPositionInputs vertexInput = GetVertexPositionInputs(posOS);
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
                float2 uv = input.uv;
                float slopeFactor = saturate(input.vertexColor.g);   // 0 = flat, 1 = vertical

                // How much this pixel should behave like a waterfall
                float waterfallMask = smoothstep(
                    _WaterfallThreshold - _WaterfallSoftness,
                    _WaterfallThreshold + _WaterfallSoftness,
                    slopeFactor);

                // Flow direction + speed that slows down on flat areas
                float direction = _ReverseFlow > 0.5 ? -1.0 : 1.0;
                float localSpeed = lerp(_CalmFlowMultiplier, 1.0, waterfallMask);
                float flowTime = _Time.y * _FlowSpeed * localSpeed * direction;

                // ── 3-layer scrolling normals ──
                float2 flowUV1 = uv * _NormalScale + float2(0, flowTime);
                float2 flowUV2 = uv * _NormalScale * 0.79 + float2(0.41, flowTime * 0.67 + 0.5);
                float2 flowUV3 = uv * _NormalScale * 1.37 + float2(-0.23, flowTime * 1.2 - 0.3);

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV1), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV2), _NormalStrength * 0.5);
                half3 n3 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV3), _NormalStrength * 0.3);
                half3 normalTS = normalize(half3(n1.xy + n2.xy + n3.xy, n1.z));

                float3x3 tangentToWorld = float3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, tangentToWorld));

                // ── Fresnel ──
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(input.normalWS, viewDir));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);

                // ── Water color ──
                half4 waterColor = lerp(_ShallowColor, _DeepColor, slopeFactor * 0.55);

                // ── Foam ──
                float foamZone = input.vertexColor.r;
                float2 foamUV = uv * _FoamScale + float2(0, _Time.y * _FoamSpeed * direction);
                float foamCloud1 = _fbm(foamUV, 4);
                float foamCloud2 = _fbm(foamUV * 0.5 + float2(7.3, 3.1) + float2(0, _Time.y * _FoamSpeed * 0.5 * direction), 3);
                float foamCloud = foamCloud1 * 0.6 + foamCloud2 * 0.4;

                float baseFoam = smoothstep(1.0 - _FoamSharpness, 1.0, foamCloud + foamZone * 0.7);

                // Extra spray only on steep parts
                float sprayNoise = _fbm(foamUV * 1.5 + float2(0, _Time.y * _FoamSpeed * 2.0 * direction), 3);
                float waterfallFoam = waterfallMask * smoothstep(0.3, 0.7, sprayNoise);

                float foamMask = saturate(baseFoam * lerp(_CalmFoamMultiplier, 1.0, waterfallMask) + waterfallFoam);

                waterColor = lerp(waterColor, _FoamColor, foamMask);

                // ── Edge transparency ──
                float edgeDist = input.vertexColor.b;
                float edgeSoft = smoothstep(_EdgeFadeStart, _EdgeFadeEnd, edgeDist);

                // ── Final alpha ──
                float baseAlpha = lerp(waterColor.a * 0.65, min(waterColor.a + 0.15, 1.0), fresnel);
                waterColor.a = baseAlpha * edgeSoft;
                waterColor.a = lerp(waterColor.a, min(waterColor.a + 0.3, 1.0), foamMask * 0.5);

                // ── Lighting ──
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