#ifndef MOJIMOJI_TOON_INCLUDED
#define MOJIMOJI_TOON_INCLUDED

// もじもじ牧場：絵本のようなトゥーン（頂点カラー + 2 階調 + リム + 輪郭線）。しゃくとりの森の ToonLit を元にした

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ---- グローバル（スクリプトから設定） ----
float4 _MojiWind;   // xy = 風向き(XZ), z = 強さ, w = ゆれの位相（スクリプトで積み上げる）

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half _VertexColorSRGB;
    half4 _ShadowTint;
    half _ShadowThreshold;
    half _ShadowSoftness;
    half4 _RimColor;
    half _RimStrength;
    half _RimWidth;
    half _SpecularStrength;
    half _SpecularSize;
    half4 _EmissionColor;
    half4 _OutlineColor;
    half _OutlineWidth;
    half _OutlineSmoothNormals;
    half _WindStrength;
    half _Cull;
CBUFFER_END

float MojiObjectPhase()
{
    float3 o = GetObjectToWorldMatrix()._m03_m13_m23;
    return dot(o, float3(0.371, 0.113, 0.719));
}

// 風（頂点カラーのアルファ = ゆれる重み）
float3 MojiDeformWS(float3 positionWS, half weight)
{
#if defined(_WIND)
    float w = weight * weight;
    float t = _MojiWind.w;
    float ph = MojiObjectPhase();
    float wave = sin(t * 1.3 + positionWS.x * 0.21 + positionWS.z * 0.17 + ph) * 0.65
               + sin(t * 2.9 + positionWS.x * 0.73 - positionWS.z * 0.41 + ph * 1.7) * 0.25 + 0.35;
    float3 offset = float3(_MojiWind.x, 0.0, _MojiWind.y) * wave * _WindStrength * _MojiWind.z * w;
    offset.y += sin(t * 4.3 + ph * 3.1 + positionWS.y * 2.0) * 0.03 * _WindStrength * w;
    positionWS += offset;
#endif
    return positionWS;
}

half3 MojiAlbedo(half4 vcolor)
{
    half3 c = _VertexColorSRGB > 0.5h ? SRGBToLinear(vcolor.rgb) : vcolor.rgb;
    return _BaseColor.rgb * c;
}

// アニメ調ライティング（2 階調 + やわらかい境目 + リム + ハイライト）
half3 MojiToonLighting(half3 albedo, float3 positionWS, float3 N, float3 V)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
    half3 L = mainLight.direction;
    half NdotL = dot(N, L);
    half halfL = NdotL * 0.5h + 0.5h;
    half ramp = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, halfL);
    half shadow = smoothstep(0.25h, 0.75h, mainLight.shadowAttenuation);
    half lit = ramp * shadow;

    half3 ambient = max(SampleSH(N), half3(0.05h, 0.05h, 0.05h));
    half3 shadowLight = (mainLight.color * 0.45h + ambient * 0.9h) * _ShadowTint.rgb;
    half3 directLight = mainLight.color + ambient * 0.3h;
    half3 col = albedo * lerp(shadowLight, directLight, lit);

    half fres = 1.0h - saturate(dot(N, V));
    half rim = smoothstep(1.0h - _RimWidth, 1.0h - _RimWidth + 0.06h, fres);
    col += rim * _RimColor.rgb * _RimStrength * lerp(0.3h, 1.0h, lit) * (albedo * 0.6h + 0.4h);

    half3 H = normalize(L + V);
    half spec = smoothstep(1.0h - _SpecularSize, 1.0h - _SpecularSize + 0.015h, saturate(dot(N, H)));
    col += spec * lit * _SpecularStrength * mainLight.color;
    return col;
}

float4 MojiShadowPositionCS(float3 positionWS, float3 normalWS, float3 lightDir, float3 lightPos)
{
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirectionWS = normalize(lightPos - positionWS);
#else
    float3 lightDirectionWS = lightDir;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
    return ApplyShadowClamping(positionCS);
}

#endif
