// Shared stone shader for the Keeper's Court hub. World-space triplanar, so any mesh (the huge
// temple FBXs with stretched UVs, kit blocks, pillars) gets the same stone scale. One shader,
// five material presets (limestone / moss / damp / carved / rune) - see Art/Hub/Materials.
//   moss  grows on upward-facing surfaces, broken up by noise
//   damp  darkens the lowest metres above _DampBaseY (river/ground line)
//   rune  glows teal where the rune mask is lit (kept dim and steady, no flicker)
Shader "Reliquary/Cave/Stone"
{
    Properties
    {
        [MainTexture] _BaseMap("Stone albedo (tileable)", 2D) = "grey" {}
        [MainColor] _BaseColor("Stone tint", Color) = (0.62, 0.60, 0.54, 1)
        _Scale("Tiles per metre", Float) = 0.2
        _Smoothness("Smoothness", Range(0,1)) = 0.12
        _Contrast("Albedo contrast", Range(0.5, 2)) = 1.0
        _EntranceBlend("Entrance moss blend", Range(0,1)) = 0
        _CaveFill("Cave indirect fill", Range(0,1)) = 0.16
        _Fire0("Steady brazier 0", Vector) = (0,0,0,0)
        _Fire1("Steady brazier 1", Vector) = (0,0,0,0)
        _Fire2("Steady brazier 2", Vector) = (0,0,0,0)
        _Fire3("Steady brazier 3", Vector) = (0,0,0,0)
        _Fire4("Steady cavern fire 4", Vector) = (0,0,0,0)
        _Fire5("Steady cavern fire 5", Vector) = (0,0,0,0)
        _Fire6("Steady cavern fire 6", Vector) = (0,0,0,0)
        _Fire7("Steady cavern fire 7", Vector) = (0,0,0,0)
        _Fire8("Steady cavern fire 8", Vector) = (0,0,0,0)
        _Fire9("Steady cavern fire 9", Vector) = (0,0,0,0)
        _Fire10("Steady cavern fire 10", Vector) = (0,0,0,0)
        _Fire11("Steady cavern fire 11", Vector) = (0,0,0,0)
        _Fire12("Steady cavern fire 12", Vector) = (0,0,0,0)
        _Fire13("Steady cavern fire 13", Vector) = (0,0,0,0)
        _Fire14("Steady cavern fire 14", Vector) = (0,0,0,0)
        _Fire15("Steady cavern fire 15", Vector) = (0,0,0,0)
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
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Cull Off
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
            half _EntranceBlend;
            half _CaveFill;
            float4 _Fire4;
            float4 _Fire5;
            float4 _Fire6;
            float4 _Fire7;
            float4 _Fire8;
            float4 _Fire9;
            float4 _Fire10;
            float4 _Fire11;
            float4 _Fire12;
            float4 _Fire13;
            float4 _Fire14;
            float4 _Fire15;

            float4 _Fire0, _Fire1, _Fire2, _Fire3;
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
        CBUFFER_END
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

            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 n = normalize(IN.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 p = IN.positionWS;
                float3 stoneP = p + 0.8 * sin(p.yzx * 0.37 + cos(p.zxy * 0.21));
                half3 albedo = triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), stoneP, n, _Scale).rgb * 0.60;
                albedo += triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), stoneP.yzx + float3(21.5,13.2,7.7), n.yzx, _Scale * 0.713).rgb * 0.40;
                albedo = saturate((albedo - 0.5) * _Contrast + 0.5) * _BaseColor.rgb * 3.4;

                // damp: dark band near the ground / river line
                half damp = (1.0 - saturate((p.y - _DampBaseY) / max(_DampHeight, 0.01))) * _DampAmount;
                damp *= 0.6 + 0.4 * vnoise(p * 1.7);
                albedo = lerp(albedo, albedo * _DampColor.rgb * 2.2, saturate(damp));

                // moss: tops and noisy patches
                float nz = vnoise(p * _MossNoiseScale) * 0.65 + vnoise(p * _MossNoiseScale * 3.1) * 0.35;
                half up = saturate(n.y * 0.5 + 0.5);
                float entranceMoss = _EntranceBlend * smoothstep(168.0, 183.0, p.x) * (1-smoothstep(512.0,540.0,p.z));
                float mossField = nz + (up - 0.5) * _MossUpBias + (_MossAmount + entranceMoss * 0.85 - 0.5) * 1.2;
                half moss = smoothstep(0.55, 0.75, mossField);
                albedo = lerp(albedo, _MossColor.rgb * (0.85 + 0.3 * vnoise(p * 4.0)), moss * step(0.001, _MossAmount));

                // rune glow (steady, no animation)
                half rune = triplanar(TEXTURE2D_ARGS(_RuneMap, sampler_RuneMap), p, n, _RuneScale).r;
                half3 emission = _RuneColor.rgb * rune * _RuneStrength * (1.0 - moss);

                // Stable local indirect light keeps the giant island renderer readable when
                // URP chooses its four per-object lights elsewhere on the island.
                float3 f0 = _Fire0.xyz - p, f1 = _Fire1.xyz - p, f2 = _Fire2.xyz - p, f3 = _Fire3.xyz - p;
                float warm = pow(saturate(1 - length(f0)/12),2)*_Fire0.w * (0.2 + 0.8*saturate(dot(n,normalize(f0))))
                           + pow(saturate(1 - length(f1)/12),2)*_Fire1.w * (0.2 + 0.8*saturate(dot(n,normalize(f1))))
                           + pow(saturate(1 - length(f2)/12),2)*_Fire2.w * (0.2 + 0.8*saturate(dot(n,normalize(f2))))
                           + pow(saturate(1 - length(f3)/12),2)*_Fire3.w * (0.2 + 0.8*saturate(dot(n,normalize(f3))));
                { float3 d = _Fire4.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire4.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire5.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire5.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire6.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire6.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire7.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire7.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire8.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire8.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire9.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire9.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire10.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire10.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire11.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire11.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire12.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire12.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire13.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire13.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire14.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire14.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                { float3 d = _Fire15.xyz - p; warm += pow(saturate(1-length(d)/22),2)*_Fire15.w*(0.2+0.8*saturate(dot(n,normalize(d)))); }
                emission += albedo * (_CaveFill + float3(1.0,0.43,0.13)*warm*0.9);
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
                float caveMask = max(1-smoothstep(166.0,186.0,p.x),smoothstep(510.0,540.0,p.z));
                col.rgb = lerp(col.rgb, albedo*0.16 + emission, caveMask);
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
            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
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
