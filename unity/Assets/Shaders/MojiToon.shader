// もじもじ牧場：絵本のようなトゥーンシェーダー（頂点カラー + 2 階調 + リム + 輪郭線 + 風）
Shader "Mojimoji/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        [Toggle] _VertexColorSRGB ("Vertex Color is sRGB", Float) = 1

        [Header(Shading)]
        _ShadowTint ("Shadow Tint", Color) = (0.74, 0.72, 0.95, 1)
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.45
        _ShadowSoftness ("Shadow Softness", Range(0.001, 0.5)) = 0.06
        _RimColor ("Rim Color", Color) = (1, 0.97, 0.88, 1)
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.3
        _RimWidth ("Rim Width", Range(0, 1)) = 0.25
        _SpecularStrength ("Specular Strength", Range(0, 2)) = 0
        _SpecularSize ("Specular Size", Range(0, 0.5)) = 0.05
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)

        [Header(Outline)]
        _OutlineColor ("Outline Color (multiplies albedo)", Color) = (0.35, 0.27, 0.3, 1)
        _OutlineWidth ("Outline Width", Range(0, 3)) = 0.5
        [Toggle] _OutlineSmoothNormals ("Use Smooth Normals (UV3)", Float) = 1

        [Header(Wind)]
        [Toggle(_WIND)] _Wind ("Wind", Float) = 0
        _WindStrength ("Wind Strength", Float) = 0.3
        [Header(Glow)]
        [Toggle(_GLOW)] _Glow ("Glow (vertex alpha)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WIND
            #pragma shader_feature_local_fragment _GLOW
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "MojiToon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 posWS = MojiDeformWS(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 albedo = MojiAlbedo(i.color);
                float3 N = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                half3 col = MojiToonLighting(albedo, i.positionWS, N, V);
                col += _EmissionColor.rgb * (albedo * 0.5h + 0.5h);
#if defined(_GLOW)
                // 光る ところは、かげを うけず 明るい色のまま
                col = lerp(col, albedo * 1.2h + 0.08h, saturate(i.color.a));
#endif
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WIND
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "MojiToon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float3 smoothNormal : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 nOS = v.normalOS;
                if (_OutlineSmoothNormals > 0.5 && dot(v.smoothNormal, v.smoothNormal) > 0.01)
                    nOS = v.smoothNormal;
                float3 posWS = MojiDeformWS(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                float3 nWS = normalize(TransformObjectToWorldNormal(nOS));
                float dist = distance(posWS, _WorldSpaceCameraPos.xyz);
                float width = _OutlineWidth * 0.0028 * clamp(dist, 0.5, 30.0);
                posWS += nWS * width;
                o.positionCS = TransformWorldToHClip(posWS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                if (_OutlineWidth <= 0.001h) discard;
                half3 albedo = MojiAlbedo(i.color);
                half3 col = albedo * _OutlineColor.rgb * (_MainLightColor.rgb * 0.5h + 0.5h);
                col += _EmissionColor.rgb * 0.3h;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WIND
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "MojiToon.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = MojiDeformWS(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = MojiShadowPositionCS(posWS, nWS, _LightDirection, _LightPosition);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WIND
            #pragma multi_compile_instancing
            #include "MojiToon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(MojiDeformWS(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
