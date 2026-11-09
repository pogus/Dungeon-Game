Shader "Reliquary/N1 Rune Inlay"
{
    Properties
    {
        _RuneGlow("Rune glow", Range(0,1)) = 0
        _BaseColor("Carved recess", Color) = (0.025,0.065,0.064,1)
        [HDR] _EmissionColor("Lit rune", Color) = (0.15,2.8,2.2,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            Name "Rune"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; };
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float4 _EmissionColor; float _RuneGlow;
            CBUFFER_END
            V vert(A i) { V o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 frag(V i):SV_Target { return half4(_BaseColor.rgb + _EmissionColor.rgb*saturate(_RuneGlow),1); }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
