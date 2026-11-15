Shader "Reliquary/Hub/PillarTrailV8"
{
    // Speed trail swept by the finale pillars. Driven only by a MaterialPropertyBlock (IslandRestorationV8); _Alpha 0 = invisible.
    Properties { _Alpha("Alpha",Float)=0 }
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
            float4x4 _Temple; float4 _Head[24]; float4 _Tail[24]; float4 _Centre,_Focus; float _Alpha,_Tilt;
            struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;float2 slot:TEXCOORD1;half4 colour:COLOR;};
            struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 colour:COLOR;};
            V Vert(A v)
            {
                V o; int i=(int)round(v.slot.x); float4 p=lerp(_Head[i],_Tail[i],v.uv.x);
                float3 local=float3(_Centre.x+sin(p.x)*p.y,p.z,_Centre.z+cos(p.x)*p.y);
                float3 toFocus=_Focus.xyz-local; float3 radial=toFocus/max(length(toFocus),.001);
                float3 axis=normalize(lerp(float3(0,1,0),radial,_Tilt));
                local+=axis*v.uv.y*p.w;
                o.positionCS=TransformWorldToHClip(mul(_Temple,float4(local,1)).xyz); o.uv=v.uv; o.colour=v.colour; return o;
            }
            half4 Frag(V v):SV_Target
            {
                float along=pow(saturate(1-v.uv.x),1.6)*smoothstep(0,.06,v.uv.x+.06);
                float across=1-v.uv.y*v.uv.y;
                return half4(v.colour.rgb,along*across*_Alpha);
            }
            ENDHLSL
        }
    }
}
