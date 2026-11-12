// P6b COPY of HubStoneMoving.shader for the P6 awakening parts (towers, ring pillars, heads): adds _Lift (albedo as a
// little emission so the stone does not go black against the sky) and a cyan view rim scaled by the global _P6Awake (0..1,
// set by TempleAwakeningP6 from the timeline: pure, steady, no flicker).
// P4 COPY of HubStone.shader: identical except _TexOffset (world vector) is subtracted before texturing, so a
// moving stone (the P4 portal frame rising) keeps its texture. Set it per renderer with a MaterialPropertyBlock.
// Shared stone shader for the Keeper's Court hub. World-space triplanar, so any mesh (the huge
// temple FBXs with stretched UVs, kit blocks, pillars) gets the same stone scale. One shader,
// five material presets (limestone / moss / damp / carved / rune) - see Art/Hub/Materials.
//   moss  grows on upward-facing surfaces, broken up by noise
//   damp  darkens the lowest metres above _DampBaseY (river/ground line)
//   rune  glows teal where the rune mask is lit (kept dim and steady, no flicker)
Shader "Reliquary/Hub/StoneAwaken"
{
    Properties
    {
        [MainTexture] _BaseMap("Stone albedo (tileable)", 2D) = "grey" {}
        [MainColor] _BaseColor("Stone tint", Color) = (0.62, 0.60, 0.54, 1)
        _Scale("Tiles per metre", Float) = 0.2
        _Smoothness("Smoothness", Range(0,1)) = 0.12
        _Contrast("Albedo contrast", Range(0.5, 2)) = 1.0
        [Header(Moss)]
        _MossColor("Moss colour", Color) = (0.28, 0.42, 0.14, 1)
        _MossAmount("Moss amount", Range(0,1)) = 0.35
        _MossNoiseScale("Moss patch size (per m)", Float) = 0.35
        _MossUpBias("Moss prefers tops", Range(0,2)) = 1.0
        [Header(Damp)]
        _DampColor("Damp colour", Color) = (0.20, 0.24, 0.26, 1)
        _DampBaseY("Damp starts at world Y", Float) = 60
        _DampHeight("Damp height (m)", Float) = 2.5
        _DampAmount("Damp amount", Range(0,1)) = 0.0
        [Header(Rune glow)]
        _RuneMap("Rune mask (R)", 2D) = "black" {}
        _RuneScale("Rune tiles per metre", Float) = 0.5
        [HDR] _RuneColor("Rune colour", Color) = (0.15, 0.9, 0.85, 1)
        _RuneStrength("Rune strength", Range(0,3)) = 0.0
        [Header(P6b awakening look)]
        _Lift("Ambient lift (albedo as emission)", Range(0,1)) = 0.0
        [HDR] _RimColor("Rim colour", Color) = (0.25, 1.1, 1.05, 1)
        _RimPower("Rim power", Range(1,8)) = 3.0
        _RimStrength("Rim strength (x global _P6Awake)", Range(0,2)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Scale;
            half _Smoothness;
            half _Contrast;
            half4 _MossColor;
            half _MossAmount;
            float _MossNoiseScale;
            half _MossUpBias;
            half4 _DampColor;
            float _DampBaseY;
            float _DampHeight;
            half _DampAmount;
            float4 _RuneMap_ST;
            float _RuneScale;
            half4 _RuneColor;
            half _RuneStrength;
            float4 _TexOffset;
            half _Lift;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
        CBUFFER_END
        float _P6Awake;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP   // V6: the PC renderer is Forward+, without this no point light reaches the stone
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RuneMap); SAMPLER(sampler_RuneMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 lightmapUV : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 fogAndVertexLight : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 3);
                float4 shadowCoord : TEXCOORD4;
            };

            float hash31(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }
            float vnoise(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash31(i + float3(0,0,0)), hash31(i + float3(1,0,0)), f.x),
                                 lerp(hash31(i + float3(0,1,0)), hash31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash31(i + float3(0,0,1)), hash31(i + float3(1,0,1)), f.x),
                                 lerp(hash31(i + float3(0,1,1)), hash31(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 triplanar(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 n, float scale)
            {
                float3 w = pow(abs(n), 6.0); w /= (w.x + w.y + w.z + 1e-5);
                half4 cx = SAMPLE_TEXTURE2D(tex, samp, pos.zy * scale);
                half4 cy = SAMPLE_TEXTURE2D(tex, samp, pos.xz * scale);
                half4 cz = SAMPLE_TEXTURE2D(tex, samp, pos.xy * scale);
                return cx * w.x + cy * w.y + cz * w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.normalWS = vn.normalWS;
                half3 vertexLight = VertexLighting(vp.positionWS, vn.normalWS);
                OUT.fogAndVertexLight = half4(ComputeFogFactor(vp.positionCS.z), vertexLight);
                OUTPUT_LIGHTMAP_UV(IN.lightmapUV, unity_LightmapST, OUT.lightmapUV);
                OUTPUT_SH(vn.normalWS, OUT.vertexSH);
                OUT.shadowCoord = GetShadowCoord(vp);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 p = IN.positionWS;
                float3 pt = p - _TexOffset.xyz; // texture space follows the moving object (P4 portal rise)
                half3 albedo = triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), pt, n, _Scale).rgb;
                albedo = saturate((albedo - 0.5) * _Contrast + 0.5) * _BaseColor.rgb * 3.4;

                // damp: dark band near the ground / river line
                half damp = (1.0 - saturate((pt.y - _DampBaseY) / max(_DampHeight, 0.01))) * _DampAmount;
                damp *= 0.6 + 0.4 * vnoise(pt * 1.7);
                albedo = lerp(albedo, albedo * _DampColor.rgb * 2.2, saturate(damp));

                // moss: tops and noisy patches
                float nz = vnoise(pt * _MossNoiseScale) * 0.65 + vnoise(pt * _MossNoiseScale * 3.1) * 0.35;
                half up = saturate(n.y * 0.5 + 0.5);
                float mossField = nz + (up - 0.5) * _MossUpBias + (_MossAmount - 0.5) * 1.2;
                half moss = smoothstep(0.55, 0.75, mossField);
                albedo = lerp(albedo, _MossColor.rgb * (0.85 + 0.3 * vnoise(pt * 4.0)), moss * step(0.001, _MossAmount));

                // rune glow (steady, no animation)
                half rune = triplanar(TEXTURE2D_ARGS(_RuneMap, sampler_RuneMap), pt, n, _RuneScale).r;
                half3 emission = _RuneColor.rgb * rune * _RuneStrength * (1.0 - moss);
                half3 vdir = GetWorldSpaceNormalizeViewDir(p);
                half rim = pow(1.0 - saturate(dot(n, vdir)), _RimPower);
                emission += albedo * _Lift + _RimColor.rgb * rim * _RimStrength * saturate(_P6Awake);

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);   // per pixel: required for cascaded shadows
                inputData.fogCoord = IN.fogAndVertexLight.x;
                inputData.vertexLighting = IN.fogAndVertexLight.yzw;
                inputData.bakedGI = SAMPLE_GI(IN.lightmapUV, IN.vertexSH, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1,1,1,1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = _Smoothness * (1.0 - moss * 0.6);
                s.occlusion = 1;
                s.emission = emission;
                s.alpha = 1;
                half4 col = UniversalFragmentPBR(inputData, s);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                col.a = 1;
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                OUT.positionCS = positionCS;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes IN) { Varyings OUT; OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return OUT; }
            half frag(Varyings IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = NormalizeNormalPerPixel(IN.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
