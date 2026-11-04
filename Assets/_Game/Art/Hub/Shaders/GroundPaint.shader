// Forest-floor paint: vertex-coloured, alpha-blended mesh draped 6 cm above the terrain. Lit by the main light (+ receives shadows), no animation.
Shader "Reliquary/GroundPaint"
{
    Properties { _Strength ("Strength", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            struct A { float4 pos : POSITION; float4 col : COLOR; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; };
            V vert(A a)
            {
                V v; v.wp = TransformObjectToWorld(a.pos.xyz); v.pos = TransformWorldToHClip(v.wp);
                v.col = a.col; v.n = TransformObjectToWorldNormal(a.n); return v;
            }
            half4 frag(V v) : SV_Target
            {
                float4 sc = TransformWorldToShadowCoord(v.wp);
                Light l = GetMainLight(sc);
                half nl = saturate(dot(normalize(v.n), l.direction));
                half3 lit = l.color * l.shadowAttenuation * nl + SampleSH(normalize(v.n));
                return half4(v.col.rgb * lit, v.col.a * _Strength);
            }
            ENDHLSL
        }
    }
}
