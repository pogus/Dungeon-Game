Shader "Reliquary/Hub/RestorationRunesV7"
{
    Properties { _RuneMap("Rune atlas",2D)="white"{} _Color("Colour",Color)=(.1,1,.5,1) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5"}
        Blend SrcAlpha One ZWrite Off Cull Off Offset -1,-1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RuneMap);SAMPLER(sampler_RuneMap);
            CBUFFER_START(UnityPerMaterial) half4 _Color;float _Seconds,_Intensity;CBUFFER_END
            struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;float2 arrival:TEXCOORD1;};
            struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float arrival:TEXCOORD1;};
            V Vert(A v){V o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.uv=v.uv;o.arrival=v.arrival.x;return o;}
            half4 Frag(V v):SV_Target{float fade=smoothstep(v.arrival,v.arrival+1.5,_Seconds)*(1-smoothstep(46,50,_Seconds));float glyph=SAMPLE_TEXTURE2D(_RuneMap,sampler_RuneMap,v.uv).a;return half4(_Color.rgb,glyph*fade*_Intensity*.8);}
            ENDHLSL
        }
    }
}
