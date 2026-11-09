// O1 2026-11-09: COPY of Custom/URP/SplineWaterfall (the user's shader, unchanged in ../SplineWaterfall.shader).
// Same look upstream; near the waterfall foot (WaterFootO1.hlsl) it lifts the dipping tail to the pool level, adds a soft drifting
// plunge-foam band, softens ground intersections and fades the tail into the hub river. Switch back: see O1/README.md.
Shader "Custom/URP/SplineWaterfall_O1"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.25, 0.55, 0.85, 0.88)
        _FoamColor ("Foam Color", Color) = (0.92, 0.96, 1.0, 0.95)

        _FlowSpeed ("Flow Speed", Range(0.5, 8)) = 3.0
        _ReverseFlow ("Reverse Flow (0 or 1)", Float) = 0

        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.75

        _TilingX ("Tiling Across Width", Float) = 2.0
        _TilingY ("Tiling Down the Fall", Float) = 0.35

        _FoamAmount ("Foam Amount", Range(0, 1.5)) = 0.85
        _FoamScale ("Foam Scale", Float) = 4.0
        _Opacity ("Opacity", Range(0.3, 1)) = 0.87

        [Header(O1 waterfall foot)]
        _FootLine ("Foot cap line A.xz B.xz", Vector) = (-39.3, 364.3, -23.9, 379.9)
        _PoolLevel ("Pool level (m)", Float) = 59.52
        _FootZone ("Foot zone: full s, end s, edge soft m", Vector) = (7, 13, 0.6, 0)
        _TailFade ("Tail fade: start s, gone s, tint, flatten", Vector) = (2.5, -3, 0.85, 0.75)
        _FoamLine ("Plunge foam: s, width up, width down, max alpha", Vector) = (3.8, 1.3, 3.5, 0.8)
        _FoamNoise ("Foam noise: scale, drift m/s, wobble m", Vector) = (0.45, 0.25, 1.3, 0)
        _PoolTint ("Pool tint (river _PoolColor)", Color) = (0.17, 0.42, 0.62, 1)
        _FootFoamColor ("Plunge foam colour", Color) = (0.9, 0.95, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+1"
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
                float _TilingX;
                float _TilingY;
                float _FoamAmount;
                float _FoamScale;
                float _Opacity;
                float4 _FootLine;
                float _PoolLevel;
                float4 _FootZone;
                float4 _TailFade;
                float4 _FoamLine;
                float4 _FoamNoise;
                float4 _PoolTint;
                float4 _FootFoamColor;
            CBUFFER_END

            #include "WaterFootO1.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            // Simple hash noise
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

                float va = dot(hash22(i) * 2.0 - 1.0, f);
                float vb = dot(hash22(i + float2(1,0)) * 2.0 - 1.0, f - float2(1,0));
                float vc = dot(hash22(i + float2(0,1)) * 2.0 - 1.0, f - float2(0,1));
                float vd = dot(hash22(i + float2(1,1)) * 2.0 - 1.0, f - float2(1,1));

                return lerp(lerp(va, vb, u.x), lerp(vc, vd, u.x), u.y) + 0.5;
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * gradNoise(p);
                    p = p * 2.05 + 19.7;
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
                float4 screenPos : TEXCOORD7;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = O1_LiftTail(posWS, input.color);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = TransformWorldToHClip(posWS);
                output.positionWS = posWS;
                output.normalWS = n.normalWS;
                output.tangentWS = n.tangentWS;
                output.bitangentWS = n.bitangentWS;
                output.uv = input.uv;
                output.vertexColor = input.color;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                float dir = _ReverseFlow > 0.5 ? -1.0 : 1.0;
                float speed = _FlowSpeed * dir;

                // Vertical streaks
                float2 flowUV = uv * float2(_TilingX, _TilingY);
                flowUV.y += _Time.y * speed;

                float2 flowUV2 = uv * float2(_TilingX * 1.3, _TilingY * 0.75);
                flowUV2.y += _Time.y * speed * 1.45;

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flowUV2), _NormalStrength * 0.55);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z));

                O1Out o1 = O1_Evaluate(input.positionWS, input.screenPos, input.positionCS.z);
                normalTS = normalize(lerp(normalTS, half3(0, 0, 1), o1.flatten));

                float3x3 t2w = float3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, t2w));

                // ---------- Better foam (no stripes) ----------
                float2 foamUV = uv * _FoamScale;
                foamUV.y += _Time.y * speed * 0.6;

                float noise1 = fbm(foamUV);
                float noise2 = fbm(foamUV * 1.7 + float2(4.2, 9.1));
                float foamNoise = noise1 * 0.65 + noise2 * 0.35;

                // Soft threshold so it doesn't look striped
                float foam = smoothstep(0.42, 0.72, foamNoise);
                foam = saturate(foam * _FoamAmount + input.vertexColor.r * 0.6 * (1.0 - o1.tint));

                half4 col = lerp(_BaseColor, _FoamColor, foam);
                col.a *= _Opacity * saturate(input.vertexColor.b + 0.25);

                // O1: pool colour below the plunge, tail fade, soft ground edge, plunge foam on top
                col.rgb = lerp(col.rgb, _PoolTint.rgb, o1.tint);
                float aWater = col.a * o1.waterMul * o1.edge;
                float aFoam = o1.foam * o1.edge;
                float aOut = aWater + aFoam * (1.0 - aWater);
                float foamMix = aFoam / max(aOut, 1e-4);
                col.rgb = lerp(col.rgb, _FootFoamColor.rgb, foamMix);

                // Lighting
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col.rgb;
                surfaceData.smoothness = lerp(0.75, 0.92, o1.tint);
                surfaceData.metallic = 0;
                surfaceData.occlusion = 1;
                surfaceData.alpha = aOut;
                surfaceData.normalTS = normalTS;

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                // sun-lit PBR turns pale foam beige; pull it back toward the flat foam colour (as PondWater does)
                finalColor.rgb = lerp(finalColor.rgb, _FootFoamColor.rgb, foamMix * 0.6);
                finalColor.a = aOut;
                finalColor.rgb = MixFog(finalColor.rgb, inputData.fogCoord);

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
