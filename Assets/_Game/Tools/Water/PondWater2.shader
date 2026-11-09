Shader "Custom/URP/PondWater2"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.24, 0.58, 0.57, 0.28)
        _DeepColor ("Deep Color", Color) = (0.075, 0.26, 0.34, 0.995)
        _FoamColor ("Edge Foam Color", Color) = (0.9, 0.95, 1.0, 0.9)

        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.22
        _NormalTiling ("Normal Tiling", Float) = 0.4
        _WaveSpeed ("Wave Speed", Range(0, 0.08)) = 0.035

        _FoamAmount ("Edge Foam Amount", Range(0, 2)) = 1.1
        _FoamWidth ("Foam Width", Range(0.1, 3)) = 0.24
        _FoamNoise ("Foam Breakup", Range(0, 1)) = 0.5
        _FoamNoiseScale ("Foam Breakup Scale", Float) = 0.7
        _FoamMax ("Foam Max Opacity", Range(0, 0.55)) = 0.55
        _FoamInterior ("Foam Strength Away From Shore", Range(0, 1)) = 0.18
        _PoolColor ("Waterfall Pool Blend Colour", Color) = (0.17, 0.42, 0.62, 1.0)
        _DepthDistance ("Deep Tint Distance (metres)", Range(0.2, 8)) = 1.4
        _SkyColor ("Soft Sky Reflection", Color) = (0.55, 0.72, 0.8, 1)
        _FresnelStrength ("Sky Reflection Strength", Range(0, 0.5)) = 0.18
        _GlintStrength ("Broad Sun Glint", Range(0, 0.2)) = 0.045
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _Opacity ("Opacity", Range(0.4, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _NormalMap_ST;
                float _NormalStrength;
                float _NormalTiling;
                float _WaveSpeed;
                float _FoamAmount;
                float _FoamWidth;
                float _FoamNoise;
                float _FoamNoiseScale;
                float _FoamMax;
                float _FoamInterior;
                float4 _PoolColor;
                float _DepthDistance;
                float4 _SkyColor;
                float _FresnelStrength;
                float _GlintStrength;
                float _Smoothness;
                float _Opacity;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD5;
                float fogFactor : TEXCOORD6;
                float vertexAlpha : TEXCOORD7;
                float shoreProx : TEXCOORD8;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.vertexAlpha = input.color.a;   // river mesh fades its cut end into the waterfall pool; meshes without colours read white = 1
                o.shoreProx = input.color.g;   // generator: 1 within ~1.5 m of the mesh edge (the shore), fading to 0 inside; meshes without colours read white = 1
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.fogFactor = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // World-space sampling survives regenerated UVs and needs no mesh tangents.
                float2 uv = input.positionWS.xz * _NormalTiling;
                float2 uv1 = uv + float2(-0.7, 0.5) * _Time.y * min(_WaveSpeed, 0.08);
                float2 uv2 = uv * 1.3 - float2(0.4, 0.8) * _Time.y * min(_WaveSpeed, 0.08) * 0.7;

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2), _NormalStrength * 0.6);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z));

                float3 baseNormal = normalize(input.normalWS);
                float3 axis = abs(baseNormal.y) > 0.95 ? float3(1,0,0) : float3(0,1,0);
                float3 tangent = normalize(axis - baseNormal * dot(axis, baseNormal));
                float3 bitangent = cross(tangent, baseNormal);
                float3 normalWS = normalize(baseNormal * normalTS.z + tangent * normalTS.x + bitangent * normalTS.y);

                // Depth-based foam at edges
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (unity_OrthoParams.w > 0.5)
                {
                    float orthoDepth = rawDepth;
                    #if UNITY_REVERSED_Z
                        orthoDepth = 1.0 - orthoDepth;
                    #endif
                    sceneEyeDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, orthoDepth);
                }
                float surfaceEyeDepth = -TransformWorldToView(input.positionWS).z;
                float eyeGap = max(0.0, sceneEyeDepth - surfaceEyeDepth);
                // Convert view-ray thickness to vertical depth without inverse-matrix dependence.
                float verticalScale = abs((_WorldSpaceCameraPos.y - input.positionWS.y) / max(surfaceEyeDepth, 0.001));
                if (unity_OrthoParams.w > 0.5) verticalScale = abs(UNITY_MATRIX_V[2][1]);
                float depthDiff = eyeGap * verticalScale;

                // Foam spans the whole _FoamWidth band (strongest at the bank, fading smoothly out), with a gentle
                // value-noise breakup that only drifts slowly (no time-varying amplitude, so nothing can flicker).
                float band = 1.0 - saturate(depthDiff / _FoamWidth);
                float2 np = input.positionWS.xz * _FoamNoiseScale + float2(_Time.y * 0.02, -_Time.y * 0.015);
                float nz = ValueNoise(np) * 0.65 + ValueNoise(np * 2.7 + 13.1) * 0.35;
                float edgeFoam = band * _FoamAmount + (nz - 0.5) * _FoamNoise * saturate(band * 3.0);
                // cap: foam is a soft translucent line, never solid white; weaker in the middle of wide shallow reaches (under bridges)
                edgeFoam = smoothstep(0.12, 0.8, edgeFoam) * input.vertexAlpha * clamp(_FoamMax, 0.0, 0.55) * lerp(_FoamInterior, 1.0, saturate(input.shoreProx));

                float depthBlend = 1.0 - exp2(-depthDiff / max(_DepthDistance, 0.01));
                half4 col = lerp(_ShallowColor, _DeepColor, depthBlend);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), 4.0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                // Soft diffuse lighting retains the cartoon palette; shadowed posts do not glint.
                half illumination = 0.75 + 0.25 * saturate(dot(baseNormal, sun.direction)) * sun.shadowAttenuation;
                col.rgb *= illumination;
                col.rgb = lerp(col.rgb, _SkyColor.rgb, fresnel * _FresnelStrength);
                float3 halfDir = SafeNormalize(viewDir + sun.direction);
                // Broad lobe, low amplitude and slowly drifting mipmapped normals: no threshold sparkle.
                float glint = pow(saturate(dot(normalWS, halfDir)), lerp(12.0, 32.0, _Smoothness));
                col.rgb += sun.color * glint * _GlintStrength * sun.shadowAttenuation;
                col.rgb = lerp(col.rgb, _FoamColor.rgb, edgeFoam);
                col.a = saturate(col.a * _Opacity + fresnel * _FresnelStrength * 0.25);
                col.a = lerp(col.a, max(col.a, _FoamColor.a), edgeFoam);
                float fade = saturate(input.vertexAlpha);
                col.rgb = lerp(_PoolColor.rgb, col.rgb, fade);
                // Preserve the pool colour transition and actually fade the cut end out.
                col.a *= fade;
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}