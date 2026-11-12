Shader "Hidden/Reliquary/UnderwaterV7"
{
    Properties { _WaterColor("Water colour", Color) = (0.035,0.22,0.26,1) _Density("Density", Float) = 0.13 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "Water volume"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                float _Density, _V7UnderwaterWeight, _V7CameraDepth;
            CBUFFER_END
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 original = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float distanceToScene = min(60.0, LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams));
                float fog = saturate(1.0 - exp(-max(0.0, distanceToScene - 0.3) * _Density));
                half3 submerged = original.rgb * half3(0.43, 0.83, 0.9) + _WaterColor.rgb * 0.16;
                submerged = lerp(submerged, _WaterColor.rgb, min(0.95, fog));
                return half4(lerp(original.rgb, submerged, _V7UnderwaterWeight), original.a);
            }
            ENDHLSL
        }
    }
}
