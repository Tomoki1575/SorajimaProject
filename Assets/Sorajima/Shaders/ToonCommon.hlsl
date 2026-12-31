#ifndef SORAJIMA_TOON_COMMON_INCLUDED
#define SORAJIMA_TOON_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// 街灯など、太陽以外の光を足した明るさを返す。アニメ調に合わせて、明るさを段に分ける
half3 GetLampLight(float3 positionWS, half3 normalWS, float4 positionCS)
{
    half3 total = 0;
#if defined(_ADDITIONAL_LIGHTS)
    // 下の LIGHT_LOOP_BEGIN が、inputData という名前の変数を使う
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);

    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS);
        half facing = smoothstep(-0.25h, 0.35h, dot(normalWS, light.direction));
        half power = light.distanceAttenuation * facing;
        // 近くの明るい所と、周りのほんのり明るい所の2段にする
        total += light.color * (smoothstep(0.004h, 0.03h, power) * 0.07h + smoothstep(0.03h, 0.12h, power) * 0.07h);
    LIGHT_LOOP_END
#endif
    return total;
}

// アニメ調の陰影を付けた色を返す
// 光が当たる面は元の色、影の面は shadowTint を掛けた色になり、境目は softness の幅だけなめらかにつながる
half3 ApplyToonLight(half3 albedo, float3 positionWS, half3 normalWS, float4 positionCS, half3 shadowTint, half threshold, half softness, half rimStrength)
{
    Light light = GetMainLight(TransformWorldToShadowCoord(positionWS));

    // 面の向きによる陰と、他の物が落とす影を、同じ「影」として1つにまとめる
    half facing = dot(normalWS, light.direction) * 0.5h + 0.5h;
    half lit = smoothstep(threshold - softness, threshold + softness, facing);
    lit *= smoothstep(0.3h, 0.7h, light.shadowAttenuation);

    // 空の色を少し足す。これをしないと影が黒く沈み、アニメの明るい影にならない
    half3 ambient = SampleSH(normalWS);
    half3 color = albedo * lerp(shadowTint, half3(1, 1, 1), lit) * light.color + albedo * ambient * 0.35h;

    // 輪郭側をふんわり明るくする
    half3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);
    half rim = pow(1.0h - saturate(dot(normalWS, viewDir)), 4.0h);
    color += albedo * GetLampLight(positionWS, normalWS, positionCS);
    return color + light.color * rim * rimStrength * lit;
}

#endif
