// B8d Beyond the Painted Sky: soft additive light lines (constellation marks, beams, the temple outline). uv.x = arrival
// (0..1, drawn while uv.x < _Reveal with a soft head), uv.y = across (0 rim .. .5 core .. 1 rim). _Intensity comes from a
// MaterialPropertyBlock (PaintedSkyAnchors), so every fade is a slow script ramp: static shader, no time terms, no flicker.
Shader "Shirel/Echo/PaintedSkyLine"
{
    Properties
    {
        _Color ("Colour", Color) = (1,.95,.82,1)
        _Intensity ("Intensity", Float) = 1
        _Reveal ("Reveal (uv.x)", Float) = 2
        _Head ("Reveal head softness", Float) = .04
        _Core ("Core sharpness", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Intensity, _Reveal, _Head, _Core;
            CBUFFER_END
            struct A { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS); o.uv = i.uv; return o; }
            half4 Frag(V i) : SV_Target
            {
                float across = 1 - abs(i.uv.y * 2 - 1);                 // 0 at the rims, 1 on the centre line
                float soft = pow(saturate(across), _Core);
                float shown = 1 - smoothstep(_Reveal - _Head, _Reveal, i.uv.x);
                return half4(_Color.rgb * soft * shown * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
