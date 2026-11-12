Shader "Reliquary/Hub/MasterDiamondV7"
{
    Properties { _Color("Emerald colour",Color)=(.05,.8,.42,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
            struct V {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float3 positionWS:TEXCOORD1;};
            CBUFFER_START(UnityPerMaterial) half4 _Color; CBUFFER_END
            V Vert(A v){V o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;}
            half4 Frag(V v):SV_Target{float3 n=normalize(v.normalWS);float rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(v.positionWS))),3);float face=.48+.52*saturate(dot(n,normalize(float3(-.4,.8,-.3))));return half4(_Color.rgb*face+half3(.12,.5,.4)*rim,1);}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 VertDepth(float4 positionOS:POSITION):SV_POSITION{return TransformObjectToHClip(positionOS.xyz);}
            half4 FragDepth():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags {"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex VertNormal
            #pragma fragment FragNormal
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;};
            struct V{float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;};
            V VertNormal(A v){V o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;}
            half4 FragNormal(V v):SV_Target{return half4(normalize(v.normalWS),0);}
            ENDHLSL
        }
    }
}
