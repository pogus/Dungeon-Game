// V6 soft halo for the temple head eyes / forehead runes and the finale focus. Camera-facing quads built in the vertex
// shader: POSITION = halo centre (object space), uv = corner (-1..1), uv1.x = radius in metres. Additive, steady (no flicker).
// _Glow (0..1) is driven per renderer by TempleHeadStates / TempleFinale through a MaterialPropertyBlock.
Shader "Reliquary/Hub/EyeHalo"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (1, 0.8, 0.2, 1)
        _Glow("Glow", Range(0, 1)) = 0
        _Strength("Strength", Range(0, 3)) = 0.9
        _Pull("Pull towards camera (m)", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Glow, _Strength;
                float _Pull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 size : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 posVS = TransformWorldToView(TransformObjectToWorld(i.positionOS.xyz));
                posVS.xy += i.uv * i.size.x;
                posVS.z += _Pull;                 // view space looks down -z: + is towards the camera
                o.positionCS = TransformWViewToHClip(posVS);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half r2 = dot(i.uv, i.uv);
                half soft = exp(-r2 * 3.2) * saturate(1.0 - r2);
                half core = exp(-r2 * 22.0);
                half3 c = _Color.rgb / max(1.0, max(_Color.r, max(_Color.g, _Color.b)));   // HDR head colours -> 0..1
                half3 col = c * soft * 0.75 + lerp(c, half3(1, 1, 1), 0.55) * core * 0.6;
                return half4(col * _Glow * _Strength, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
