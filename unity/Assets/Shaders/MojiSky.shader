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
            CBUFFER_END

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
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
