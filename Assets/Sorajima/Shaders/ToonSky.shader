// アニメ調の空。色のグラデーション・太陽・雲を1枚で描く
Shader "Sorajima/ToonSky"
{
    Properties
    {
        _TopColor ("真上の色", Color) = (0.13, 0.42, 0.85, 1)
        _MiddleColor ("中間の色", Color) = (0.38, 0.72, 0.97, 1)
        _HorizonColor ("地平線の色", Color) = (0.82, 0.94, 1, 1)
        _SunColor ("太陽の色", Color) = (1, 0.97, 0.85, 1)
        _SunSize ("太陽の大きさ", Range(0.001, 0.1)) = 0.025
        _CloudColor ("雲の明るい部分の色", Color) = (1, 1, 1, 1)
        _CloudShadowColor ("雲の影の色", Color) = (0.72, 0.84, 0.96, 1)
        _CloudAmount ("雲の量", Range(0, 1)) = 0.45
        _CloudSpeed ("雲の流れる速さ", Range(0, 0.1)) = 0.008
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Noise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MiddleColor;
                half4 _HorizonColor;
                half4 _SunColor;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                half _SunSize;
                half _CloudAmount;
                half _CloudSpeed;
            CBUFFER_END

            // DayNightScript が入れる値。再生していない時は 0 のままなので、ライトの向きを太陽とみなす
            float3 _SkySunDirection;
            half _NightRate;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            // 夜の星と月を足した空の色を返す
            half3 AddNightSky(half3 color, float3 dir, float3 sunDirection)
            {
                // 星。空を細かいマス目に分けて、何十マスかに1つだけ光らせる
                float3 p = dir * 90;
                float3 cell = floor(p);
                float3 random = frac(sin(float3(dot(cell, float3(127.1, 311.7, 74.7)), dot(cell, float3(269.5, 183.3, 246.1)), dot(cell, float3(113.5, 271.9, 124.6)))) * 43758.5453);
                float star = step(0.975, random.x) * smoothstep(0.22, 0.05, distance(frac(p), 0.3 + random.yzx * 0.4));
                star *= 0.65 + 0.35 * sin(_Time.y * (1 + random.y * 2) + random.z * 40);
                color += star * smoothstep(0.02, 0.3, dir.y) * _NightRate * half3(0.9, 0.95, 1);

                // 月。太陽の反対側に出る。少しずらした円で欠けた所を作る
                float3 moon = -sunDirection;
                float3 side = normalize(cross(moon, float3(0, 1, 0)));
                float disc = smoothstep(0.99885, 0.99900, dot(dir, moon));
                float shade = smoothstep(0.99905, 0.99925, dot(dir, normalize(moon + side * 0.022 + float3(0, 0.012, 0))));
                color += half3(0.45, 0.55, 0.85) * pow(saturate(dot(dir, moon)), 220) * 0.35 * _NightRate;
                return lerp(color, lerp(half3(1.15, 1.12, 0.98), color + 0.06, shade), disc * _NightRate);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float height = saturate(dir.y);

                half3 color = lerp(_HorizonColor.rgb, _MiddleColor.rgb, smoothstep(0.0, 0.25, height));
                color = lerp(color, _TopColor.rgb, smoothstep(0.2, 0.85, height));

                float3 sunDirection = dot(_SkySunDirection, _SkySunDirection) > 0.1 ? _SkySunDirection : _MainLightPosition.xyz;
                color = AddNightSky(color, dir, sunDirection);

                // 太陽。中心のくっきりした円と、周りのぼんやりした光
                float sun = dot(dir, sunDirection);
                color += _SunColor.rgb * pow(saturate(sun), 60) * 0.25 * (1 - _NightRate);
                color = lerp(color, _SunColor.rgb * 1.3, smoothstep(1 - _SunSize * 0.1, 1 - _SunSize * 0.08, sun));

                // 雲。高い所にある平らな板へ模様を貼る計算なので、地平線に近いほど細かく詰まって見える
                float2 uv = dir.xz / (height + 0.18) * 1.6 + _Time.y * _CloudSpeed;
                float shape = Fbm(uv);
                float lightShape = Fbm(uv + _MainLightPosition.xz * 0.12);
                float edge = 1 - _CloudAmount;
                float cloud = smoothstep(edge, edge + 0.05, shape) * smoothstep(0.03, 0.2, dir.y);
                half3 cloudColor = lerp(_CloudColor.rgb, _CloudShadowColor.rgb, smoothstep(-0.02, 0.06, lightShape - edge - 0.08));
                return half4(lerp(color, cloudColor, cloud), 1);
            }
            ENDHLSL
        }
    }
}
