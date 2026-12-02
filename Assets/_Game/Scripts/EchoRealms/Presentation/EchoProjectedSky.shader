Shader "Shirel/Echo/Projected Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.28,.46,.58,1)
        _Horizon ("Horizon", Color) = (.55,.60,.59,1)
        [HideInInspector] _Skybox ("Camera skybox mode", Float) = 0
        [HideInInspector] _WriteDepth ("Write depth", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull [_Cull]
            ZWrite [_WriteDepth]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon;
                float _Skybox;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.ray = _Skybox > .5 ? positionOS : world - GetCameraPositionWS();
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float rise = smoothstep(-.10, .78, ray.y);
                float variation = smoothstep(.40, .90, ray.y * .55 + ray.z * .37 - ray.x * .12);
                return lerp(_Horizon, _Zenith, saturate(rise + variation * .10));
            }
            ENDHLSL
        }
        Pass
        {
            Name "SkyDepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon;
                float _Skybox;
            CBUFFER_END
            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }
            half4 Frag() : SV_Target
            {
                // Camera depth sees the cap occluder. Its color is directional sky, so keep its normal
                // continuous across adjoining sections for the normal-based outline test.
                clip(.5 - _Skybox);
                half3 skyNormal = half3(0, 1, 0);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(skyNormal) * .5 + .5), 0);
                #else
                    return half4(skyNormal, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
