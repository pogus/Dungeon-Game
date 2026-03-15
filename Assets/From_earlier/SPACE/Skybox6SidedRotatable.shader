Shader "Custom/Skybox6SidedFogLightning"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (1,1,1,1)
        _Exposure ("Exposure", Range(0,8)) = 1.0
        _Rotation ("Rotation", Range(0,360)) = 0.0

        [NoScaleOffset] _FrontTex ("Front [+Z]", 2D) = "white" {}
        [NoScaleOffset] _BackTex ("Back [-Z]", 2D) = "white" {}
        [NoScaleOffset] _LeftTex ("Left [+X]", 2D) = "white" {}
        [NoScaleOffset] _RightTex ("Right [-X]", 2D) = "white" {}
        [NoScaleOffset] _UpTex ("Up [+Y]", 2D) = "white" {}
        [NoScaleOffset] _DownTex ("Down [-Y]", 2D) = "white" {}

        _FogColor ("Fog Color", Color) = (0.5,0.5,0.5,1)
        _FogDensity ("Fog Density", Range(0,1)) = 0.0
        _FogEnabled ("Fog Enabled", Float) = 0.0

        _LightningIntensity ("Lightning Intensity", Range(0,5)) = 0.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            sampler2D _FrontTex, _BackTex, _LeftTex, _RightTex, _UpTex, _DownTex;
            float4 _Tint;
            float _Exposure;
            float _Rotation;

            float4 _FogColor;
            float _FogDensity;
            float _FogEnabled;

            float _LightningIntensity;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);

                o.dir = v.vertex.xyz;

                // Apply rotation around Y axis
                float rad = radians(_Rotation);
                float s = sin(rad);
                float c = cos(rad);
                float3 dir = o.dir;
                o.dir.x = dir.x * c - dir.z * s;
                o.dir.z = dir.x * s + dir.z * c;

                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                fixed4 col;

                // Pick the cube face
                float3 ad = abs(d);
                if (ad.z >= ad.x && ad.z >= ad.y)
                    col = (d.z > 0) ? tex2D(_FrontTex, d.xy / ad.z * 0.5 + 0.5) 
                                    : tex2D(_BackTex,  d.xy / ad.z * 0.5 + 0.5);
                else if (ad.x >= ad.y)
                    col = (d.x > 0) ? tex2D(_LeftTex,  float2(-d.z, d.y) / ad.x * 0.5 + 0.5)
                                    : tex2D(_RightTex, float2(d.z, d.y) / ad.x * 0.5 + 0.5);
                else
                    col = (d.y > 0) ? tex2D(_UpTex,    float2(d.x, -d.z) / ad.y * 0.5 + 0.5)
                                    : tex2D(_DownTex,  float2(d.x, d.z) / ad.y * 0.5 + 0.5);

                // Apply tint, exposure, lightning
                col.rgb *= _Tint.rgb * _Exposure * (1.0 + _LightningIntensity);

                // Fog (simple: based on direction.y, horizon fade)
                if (_FogEnabled > 0.5)
                {
                    float horizon = saturate(exp(-abs(d.y) * 10.0 * _FogDensity));
                    col.rgb = lerp(_FogColor.rgb, col.rgb, horizon);
                }

                return col;
            }
            ENDCG
        }
    }
}
