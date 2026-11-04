Shader "Hidden/Reliquary/ScreenSpaceOutline_V3"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.1, 0.1, 0.1, 1)
        _OutlineWidth ("Outline Width", Float) = 1
        _DepthThreshold ("Depth Threshold", Float) = 0.2
        _NormalThreshold ("Normal Threshold", Float) = 0.4
        _DepthMultiplier ("Depth Multiplier", Float) = 1
        _TexelSize ("Texel Size", Vector) = (0.001, 0.001, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ScreenSpaceOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            TEXTURE2D(_BlitTexture);
            SAMPLER(sampler_BlitTexture);
            float4 _BlitScaleBias;
            float4 _TexelSize; // xy = 1/width, 1/height â€” set explicitly by feature

            float4 _OutlineColor;
            float _OutlineWidth;
            float _DepthThreshold;
            float _NormalThreshold;
            float _DepthMultiplier;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 uv = float2((input.vertexID << 1) & 2, input.vertexID & 2);
                output.positionCS = float4(uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    output.uv = float2(uv.x, 1.0 - uv.y);
                #else
                    output.uv = uv;
                #endif
                output.uv = output.uv * _BlitScaleBias.xy + _BlitScaleBias.zw;
                return output;
            }

            float SampleLinearDepth(float2 uv)
            {
                float rawDepth = SampleSceneDepth(uv);
                return LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            // Raw perspective depth is affine across a plane. Reject its first-order slope
            // so a grazing riverbed is not mistaken for a screen-sized silhouette.
            // A depth discontinuity still has a large second difference on either side.
            float ComputeDepthEdge(float2 uv, float2 offset)
            {
                float center = SampleSceneDepth(uv);
                float left = SampleSceneDepth(uv - float2(offset.x, 0));
                float right = SampleSceneDepth(uv + float2(offset.x, 0));
                float down = SampleSceneDepth(uv - float2(0, offset.y));
                float up = SampleSceneDepth(uv + float2(0, offset.y));
                float residual = abs(left + right - 2.0 * center) + abs(up + down - 2.0 * center);
                float distanceFromFar = abs(center - UNITY_RAW_FAR_CLIP_VALUE);
                return saturate(residual / max(distanceFromFar * 0.1, 0.000001) * _DepthMultiplier);
            }

            // Roberts Cross normal edge detection with zero-normal safety
            float ComputeNormalEdge(float2 uv, float2 offset)
            {
                float3 n00 = SampleSceneNormals(uv + float2(-offset.x, -offset.y));
                float3 n11 = SampleSceneNormals(uv + float2( offset.x,  offset.y));
                float3 n01 = SampleSceneNormals(uv + float2(-offset.x,  offset.y));
                float3 n10 = SampleSceneNormals(uv + float2( offset.x, -offset.y));

                // Reject samples with near-zero normals (skybox, background, unpopulated)
                float len00 = length(n00);
                float len11 = length(n11);
                float len01 = length(n01);
                float len10 = length(n10);

                float minLen = min(min(len00, len11), min(len01, len10));
                if (minLen < 0.01)
                    return 0.0;

                // Normalize to unit length for accurate dot products
                n00 = n00 / max(len00, 0.001);
                n11 = n11 / max(len11, 0.001);
                n01 = n01 / max(len01, 0.001);
                n10 = n10 / max(len10, 0.001);

                // Roberts Cross: measure angular difference across diagonals
                float crossA = 1.0 - saturate(dot(n00, n11));
                float crossB = 1.0 - saturate(dot(n01, n10));
                // Average the two cross differences (range 0-1 instead of 0-2)
                return (crossA + crossB) * 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half4 sceneColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, uv);

                // Compute sampling offset from explicit texel size
                float2 offset = _TexelSize.xy * _OutlineWidth;

                // Edge detection
                float depthEdge = ComputeDepthEdge(uv, offset);
                float normalEdge = ComputeNormalEdge(uv, offset);

                // Soft threshold with smoothstep for cleaner transition
                float dEdge = smoothstep(_DepthThreshold * 0.8, _DepthThreshold * 1.2, depthEdge);
                float nEdge = smoothstep(_NormalThreshold * 0.8, _NormalThreshold * 1.2, normalEdge);
                float edge = saturate(max(dEdge, nEdge));

                // Composite outline over scene
                half3 finalColor = lerp(sceneColor.rgb, _OutlineColor.rgb, edge * _OutlineColor.a);
                return half4(finalColor, sceneColor.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
