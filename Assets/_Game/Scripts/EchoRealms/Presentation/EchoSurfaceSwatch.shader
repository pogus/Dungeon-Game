Shader "Shirel/Echo/Surface Swatch"
{
    Properties
    {
        _BaseColor ("Base", Color) = (.48,.49,.42,1)
        _Haze ("Horizon haze", Color) = (.55,.60,.59,1)
        _Ambient ("Local diffuse", Color) = (.76,.79,.80,1)
        [NoScaleOffset] _Environment ("Local reflection", Cube) = "" {}
        _Reflect ("Reflection weight", Range(0,1)) = 0
        _HazeDensity ("Haze density", Range(0,.05)) = .014
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Haze, _Ambient;
                half _Reflect;
                float _HazeDensity;
            CBUFFER_END
            TEXTURECUBE(_Environment);
            SAMPLER(sampler_Environment);
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 delta = i.world - GetCameraPositionWS();
                half3 n = normalize(i.normal);
                half3 diffuse = _BaseColor.rgb * _Ambient.rgb * (.62 + .38 * saturate(dot(n, half3(.28,.92,.28))));
                half3 reflection = SAMPLE_TEXTURECUBE(_Environment, sampler_Environment, reflect(normalize(delta), n)).rgb;
                half3 surface = lerp(diffuse, reflection, _Reflect);
                float haze = (1 - exp(-length(delta) * _HazeDensity)) * lerp(.75, .32, saturate(abs(delta.y) / 18));
                return half4(lerp(surface, _Haze.rgb, haze), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "EchoDepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Haze, _Ambient;
                half _Reflect;
                float _HazeDensity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half3 normal : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.normal = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 normal = normalize(i.normal);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(normal) * .5 + .5), 0);
                #else
                    return half4(normal, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
