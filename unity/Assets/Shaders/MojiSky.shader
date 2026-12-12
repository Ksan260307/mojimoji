// もじもじ牧場：空（上から下へのグラデーションと、太陽のまわりの光）
Shader "Mojimoji/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.36, 0.7, 0.98, 1)
        _Horizon ("Horizon", Color) = (0.83, 0.94, 1, 1)
        _Bottom ("Bottom", Color) = (0.72, 0.86, 0.95, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.96, 0.82, 1)
        _SunSize ("Sun Size", Range(0.001, 0.2)) = 0.03
        _Stars ("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Bottom;
                half4 _SunColor;
                half _SunSize;
                half _Stars;
            CBUFFER_END

            float StarHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // 星（方向を こまかい ます目に わけて、ところどころの ますに 1 つ。ちらちら またたく）
            half StarField(float3 d, float scale, half density)
            {
                float3 p = d * scale;
                float3 cell = floor(p);
                float h = StarHash(cell);
                if (h > density) return 0.0h;
                float3 jitter = float3(StarHash(cell + 11.3), StarHash(cell + 27.1), StarHash(cell + 41.7)) - 0.5;
                float dist = length(p - cell - 0.5 - jitter * 0.5);
                half size = 0.08h + 0.1h * frac(h * 91.7);
                half tw = 0.65h + 0.35h * sin(_Time.y * (1.5 + h * 4.0) + h * 60.0);
                return smoothstep(size, size * 0.2h, dist) * tw;
            }

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = saturate(d.y);
                half down = saturate(-d.y);
                half3 col = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.55h));
                col = lerp(col, _Bottom.rgb, saturate(down * 3.0h));
                float3 L = _MainLightPosition.xyz;
                half sd = saturate(dot(d, L));
                col += _SunColor.rgb * (pow(sd, 48.0h) * 0.6h + smoothstep(1.0h - _SunSize, 1.0h - _SunSize * 0.6h, sd) * 1.2h);
                if (_Stars > 0.001h)
                {
                    half s = StarField(d, 90.0, 0.09h * _Stars) + StarField(d, 46.0, 0.035h * _Stars) * 1.3h;
                    half3 tint = lerp(half3(1.0h, 0.95h, 0.8h), half3(0.8h, 0.9h, 1.0h), frac(d.x * 37.0 + d.z * 13.0));
                    col += tint * s * smoothstep(-0.05h, 0.25h, d.y);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
