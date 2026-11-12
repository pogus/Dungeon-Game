Shader "Reliquary/Hub/TwinEyeBeamV7"
{
    Properties { _Color("Colour",Color)=(.2,1,.6,1) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
        Blend SrcAlpha One ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _EyeLeft,_EyeRight,_Target;half4 _Color;float _Alpha,_Phase;CBUFFER_END
            struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;float2 slot:TEXCOORD1;};
            struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(A v){V o;float3 start=lerp(_EyeLeft.xyz,_EyeRight.xyz,v.slot.x);float3 delta=_Target.xyz-start;float3 direction=normalize(delta);float3 side=normalize(cross(direction,float3(0,1,0)));side=lerp(side,cross(side,direction),v.slot.y);float3 world=start+delta*v.positionOS.z+side*v.positionOS.x;o.positionCS=TransformWorldToHClip(world);o.uv=v.uv;return o;}
            half4 Frag(V v):SV_Target{float edge=exp(-v.uv.x*v.uv.x*5);float ends=smoothstep(0,.015,v.uv.y)*(1-smoothstep(.97,1,v.uv.y));float flow=.9+.1*sin(v.uv.y*24-_Phase);return half4(_Color.rgb*(1.2+edge),edge*ends*_Alpha*flow);}
            ENDHLSL
        }
    }
}
