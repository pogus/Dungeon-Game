// V6 surface-only copy: underside is rendered by the closed water volume.
// O1 2026-11-09: COPY of Custom/URP/PondWater (the user's shader, unchanged in ../PondWater.shader). Only change: the river's cut
// end under the waterfall tail fades its ALPHA in world space (side of the cap line, same as ValleyRiverV3.CapSide) instead of a
// hard straight edge, so it cross-fades with the SplineWaterfall_O1 tail under the plunge foam. Switch back: see O1/README.md.
Shader "Custom/URP/PondWater_V6Surface"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.3, 0.65, 0.8, 0.8)
        _DeepColor ("Deep Color", Color) = (0.05, 0.15, 0.35, 0.95)
        _FoamColor ("Edge Foam Color", Color) = (0.9, 0.95, 1.0, 0.9)

        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.35
        _NormalTiling ("Normal Tiling", Float) = 0.4
        _WaveSpeed ("Wave Speed", Range(0, 1)) = 0.15

        _FoamAmount ("Edge Foam Amount", Range(0, 2)) = 1.1
        _FoamWidth ("Foam Width", Range(0.1, 3)) = 0.8
        _FoamNoise ("Foam Breakup", Range(0, 1)) = 0.5
        _FoamNoiseScale ("Foam Breakup Scale", Float) = 0.7
        _FoamMax ("Foam Max Opacity", Range(0, 1)) = 0.55
        _FoamInterior ("Foam Strength Away From Shore", Range(0, 1)) = 0.3
        _PoolColor ("Waterfall Pool Blend Colour", Color) = (0.17, 0.42, 0.62, 1.0)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _Opacity ("Opacity", Range(0.4, 1)) = 0.9
        [Header(O1 waterfall foot)]
        _FootLine ("Foot cap line A.xz B.xz", Vector) = (-39.3, 364.3, -23.9, 379.9)
        _RiverFade ("River fade-in: side gone, side full, wobble m", Vector) = (2.8, 0.5, 1.0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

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
                float _Smoothness;
                float _Opacity;
                float4 _FootLine;
                float4 _RiverFade;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float4 screenPos : TEXCOORD5;
                float fogFactor : TEXCOORD6;
                float vertexAlpha : TEXCOORD7;
                float shoreProx : TEXCOORD8;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.uv = input.uv;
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
                float2 uv = input.uv * _NormalTiling;
                float2 uv1 = uv + float2(0, _Time.y * _WaveSpeed);
                float2 uv2 = uv * 1.3 - float2(0, _Time.y * _WaveSpeed * 0.7);

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2), _NormalStrength * 0.6);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z));

                float3x3 t2w = float3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                float3 normalWS = normalize(mul(normalTS, t2w));

                // Depth-based foam at edges
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfaceDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float depthDiff = sceneDepth - surfaceDepth;

                // Foam spans the whole _FoamWidth band (strongest at the bank, fading smoothly out), with a gentle
                // value-noise breakup that only drifts slowly (no time-varying amplitude, so nothing can flicker).
                float band = 1.0 - saturate(depthDiff / _FoamWidth);
                float2 np = input.positionWS.xz * _FoamNoiseScale + float2(_Time.y * 0.02, -_Time.y * 0.015);
                float nz = ValueNoise(np) * 0.65 + ValueNoise(np * 2.7 + 13.1) * 0.35;
                float edgeFoam = band * _FoamAmount + (nz - 0.5) * _FoamNoise * saturate(band * 3.0);
                // cap: foam is a soft translucent line, never solid white; weaker in the middle of wide shallow reaches (under bridges)
                edgeFoam = smoothstep(0.12, 0.8, edgeFoam) * input.vertexAlpha * _FoamMax * lerp(_FoamInterior, 1.0, saturate(input.shoreProx));

                half4 col = lerp(_DeepColor, _ShallowColor, saturate(depthDiff * 0.5));
                col = lerp(col, _FoamColor, edgeFoam);
                // vertexAlpha < 1 only on the river mesh near the waterfall pool: blend towards the pool colour so the two water materials meet softly
                float pool = 1.0 - input.vertexAlpha;
                col = lerp(col, _PoolColor, pool);
                col.a *= _Opacity;
                float waterfallFoam = 0;
                {
                    // O1: soft world-space fade-in of the river's cut end (wobbled so it is never a straight line)
                    float2 A = _FootLine.xy, dl = _FootLine.zw - _FootLine.xy;
                    float side = ((input.positionWS.z - A.y) * dl.x - (input.positionWS.x - A.x) * dl.y) / max(length(dl), 1e-3);
                    float along = dot(input.positionWS.xz, normalize(dl));
                    float across = dot(input.positionWS.xz - A, normalize(dl)) / max(length(dl), 1e-3);
                    float footprint = smoothstep(0, 0.18, across) * (1 - smoothstep(0.82, 1, across));
                    float reach = smoothstep(-18, -2, side) * footprint;
                    float turbulence = ValueNoise(float2(along * 1.6, (side + _Time.y * 1.1) * 0.44));
                    waterfallFoam = reach * smoothstep(0.53, 0.86, turbulence) * 0.24;
                    side += (ValueNoise(float2(along * 0.13, 5.3)) - 0.5) * 2.0 * _RiverFade.z;
                    col.a *= smoothstep(_RiverFade.x, _RiverFade.y, side);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col.rgb;
                surfaceData.smoothness = _Smoothness;
                surfaceData.metallic = 0;
                surfaceData.occlusion = 1;
                surfaceData.alpha = col.a;
                surfaceData.normalTS = normalTS;

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                // Sun-lit PBR turns the pale foam beige (reads as sand); pull it back towards the flat foam colour so it reads white.
                finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, saturate(edgeFoam * 0.7 + waterfallFoam));
                finalColor.a = col.a;
                finalColor.rgb = MixFog(finalColor.rgb, inputData.fogCoord);
                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
