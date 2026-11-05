// もじもじ牧場：池の水（頂点カラーのアルファ = 深さ。トゥーンのさざなみと、ふちの白いあわ）
Shader "Mojimoji/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.55, 0.88, 0.96, 1)
        _Deep ("Deep", Color) = (0.2, 0.6, 0.9, 1)
        _Foam ("Foam", Color) = (1, 1, 1, 1)
        _RippleScale ("Ripple Scale", Float) = 1.6
        _RippleSpeed ("Ripple Speed", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Foam;
                float _RippleScale;
                float _RippleSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half depth : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p.y += sin(_Time.y * 1.7 + p.x * 1.3 + p.z * 0.9) * 0.012 * v.color.a;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.depth = v.color.a;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;
                float2 q = i.positionWS.xz * _RippleScale;
                half r1 = sin(q.x * 2.1 + t * 2.0 + sin(q.y * 1.7 + t)) * 0.5h + 0.5h;
                half r2 = sin(q.y * 2.6 - t * 1.6 + sin(q.x * 1.3 - t * 0.7)) * 0.5h + 0.5h;
                half ripple = step(0.93h, r1 * r2 + 0.05h);
                half3 col = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.1h, 0.9h, i.depth));
                col += ripple * 0.25h;
                // ふちのあわ（ゆっくり、ゆらぐ）
                half foam = smoothstep(0.16h, 0.06h, i.depth + sin(t * 3.0 + q.x * 3.0 + q.y * 2.0) * 0.02h);
                col = lerp(col, _Foam.rgb, foam * 0.85h);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half sh = lerp(0.72h, 1.0h, mainLight.shadowAttenuation);
                col *= (mainLight.color * 0.75h + SampleSH(half3(0, 1, 0)) * 0.5h) * sh;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
