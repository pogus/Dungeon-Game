Shader "Shirel/Echo Realms/B2 Fixture River"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.2, 0.5, 0.75, 0.85)
        _FoamColor ("Foam Color", Color) = (0.9, 0.95, 1.0, 0.95)

        _FlowSpeed ("Flow Speed", Range(0.1, 3)) = 0.6
        _ReverseFlow ("Reverse Flow (0 or 1)", Float) = 0

        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.4
        _Tiling ("Normal Tiling", Float) = 1.2

        _FoamAmount ("Foam Amount", Range(0, 1.5)) = 0.7
        _FoamScale ("Foam Scale", Float) = 3.5
        _Opacity ("Opacity", Range(0.4, 1)) = 0.88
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _FoamColor;
                float4 _NormalMap_ST;
                float _FlowSpeed;
                float _ReverseFlow;
                float _NormalStrength;
                float _Tiling;
                float _FoamAmount;
                float _FoamScale;
                float _Opacity;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float gradNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float va = dot(hash22(i)*2-1, f);
                float vb = dot(hash22(i+float2(1,0))*2-1, f-float2(1,0));
                float vc = dot(hash22(i+float2(0,1))*2-1, f-float2(0,1));
                float vd = dot(hash22(i+float2(1,1))*2-1, f-float2(1,1));
                return lerp(lerp(va,vb,u.x), lerp(vc,vd,u.x), u.y) + 0.5;
            }

            float fbm(float2 p)
            {
                float v = 0;
                float a = 0.5;
                for(int i=0; i<3; i++)
                {
                    v += a * gradNoise(p);
                    p = p*2.1 + 11.3;
                    a *= 0.5;
                }
                return v;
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
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.uv = input.uv;
                o.vertexColor = input.color;
                o.fogFactor = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float dir = _ReverseFlow > 0.5 ? -1.0 : 1.0;
                float speed = _FlowSpeed * dir;

                float2 flowUV = uv * _Tiling + float2(0, _Time.y * speed);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV), _NormalStrength);

                float3x3 t2w = float3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, t2w));

                // Foam mainly controlled by vertex color (R) so you can paint start/end of segments
                float2 foamUV = uv * _FoamScale + float2(0, _Time.y * speed * 0.4);
                float noise = fbm(foamUV);
                float foam = smoothstep(0.5, 0.75, noise) * input.vertexColor.r * _FoamAmount;

                half4 col = lerp(_BaseColor, _FoamColor, foam);
                col.a *= _Opacity * saturate(input.vertexColor.b + 0.3);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col.rgb;
                surfaceData.smoothness = 0.85;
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