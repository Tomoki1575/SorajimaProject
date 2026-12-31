// 川・池・滝・噴水の水。深さで色が変わり、岸には白い泡が付く
// uv は x が流れの横、y が流れに沿った位置（m）、z が 1 なら流れる水、0 ならたまった水
// [重要] : 深さを測るため、URP の設定（PC_RPAsset）の Depth Texture をオンにしておくこと
Shader "Sorajima/ToonWater"
{
    Properties
    {
        [Header(Color)]
        _ShallowColor ("浅い所の色", Color) = (0.42, 0.86, 0.88, 1)
        _DeepColor ("深い所の色", Color) = (0.12, 0.48, 0.70, 1)
        _FoamColor ("泡の色", Color) = (0.95, 0.99, 1, 1)
        _ShadowTint ("影の色（元の色に掛ける）", Color) = (0.62, 0.72, 0.9, 1)
        _DepthRange ("深い所の色になるまでの深さ（m）", Float) = 1.6
        _ShallowAlpha ("浅い所の濃さ（小さいほど底が見える）", Range(0, 1)) = 0.5
        _DeepAlpha ("深い所の濃さ", Range(0, 1)) = 0.93

        [Header(Wave)]
        _WaveScale ("水面の網目模様の細かさ", Float) = 0.7
        _WaveStrength ("網目模様の濃さ", Range(0, 1)) = 0.34
        _FlowSpeed ("川の流れる速さ（m/秒）", Float) = 1.6
        _FoamWidth ("岸の泡が付く深さ（m）", Float) = 0.16

        [Header(Light)]
        _Reflection ("遠くの水面に映る空の濃さ", Range(0, 1)) = 0.55
        _Sparkle ("太陽のきらめきの強さ", Range(0, 2)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // 滝は裏側からも見えるため、両面を描く
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "ToonCommon.hlsl"
            #include "Noise.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _ShadowTint;
                float _DepthRange;
                half _ShallowAlpha;
                half _DeepAlpha;
                float _WaveScale;
                half _WaveStrength;
                float _FlowSpeed;
                float _FoamWidth;
                half _Reflection;
                half _Sparkle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                float3 uv : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.uv = input.uv;
                return output;
            }

            // ゆらゆら動く網目の線を返す。線の上が 1
            float GetWaveNet(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float nearest = 8;
                float second = 8;
                // 一番近い点と2番目に近い点が、同じくらいの距離になる所が線になる
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y);
                        float2 random = float2(Hash(cell + offset), Hash(cell + offset + 57.3));
                        float d = distance(offset + 0.5 + 0.38 * sin(_Time.y * 0.7 + random * 6.2831), f);
                        second = min(second, max(nearest, d));
                        nearest = min(nearest, d);
                    }
                }

                // 遠くでは線が1画素より細くなり、ちらつくため、画素の大きさに合わせてぼかす
                float edge = second - nearest;
                float width = fwidth(p.x) + fwidth(p.y);
                return (1 - smoothstep(0.03, 0.1 + width, edge)) * saturate(1.2 - width * 1.6);
            }

            // 水面から底までの、縦の深さ（m）を返す
            float GetWaterDepth(float3 positionWS, float4 positionCS)
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(screenUV);
            #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
            #endif
                float3 bottom = ComputeWorldSpacePosition(screenUV, depth, UNITY_MATRIX_I_VP);
                return max(0, positionWS.y - bottom.y);
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(input.normalWS) * (isFront ? 1 : -1);
                half fall = 1 - smoothstep(0.55, 0.85, abs(normal.y));      // 滝のように立っている面は 1

                float2 uv = input.uv.xy;
                uv.y -= _Time.y * _FlowSpeed * input.uv.z;
                float2 wobble = float2(ValueNoise(uv * 0.8 + _Time.y * 0.2), ValueNoise(uv * 0.8 + 31.7 - _Time.y * 0.17)) - 0.5;
                uv += wobble * 0.5;

                // 裏から見上げた時は、後ろに空しかなく深さを測れないため、深い水として描く
                float depth = isFront ? GetWaterDepth(input.positionWS, input.positionCS) : _DepthRange;
                // 滝は深さで色を変えない。後ろが岩から空に変わる所で、色の境目が線になって見えるため
                half deep = lerp(saturate(depth / _DepthRange), 0.6, fall);
                half3 albedo = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                // 網目が一面に同じ濃さで並ぶと、タイルのように見えるため、濃い所と消えかけの所を作る
                half patches = lerp(0.12, 1, smoothstep(0.38, 0.68, ValueNoise(uv * 0.16 + _Time.y * 0.05)));
                half net = GetWaveNet(uv * _WaveScale * float2(1, 0.8)) * patches * (1 - fall);
                albedo = lerp(albedo, _FoamColor.rgb, net * _WaveStrength);

                // 岸の泡は、ふちの太い線と、少し離れた細い線の2本にする
                float shore = depth / _FoamWidth + wobble.x * 0.9;
                half foam = 1 - smoothstep(0.75, 0.85, shore);
                foam = max(foam, smoothstep(1.35, 1.45, shore) * (1 - smoothstep(1.7, 1.8, shore)) * 0.6);
                foam *= 1 - fall;

                // 滝は、縦に長い白い筋を重ねる
                float streak = ValueNoise(float2(uv.x * 3.2, uv.y * 0.55)) * 0.65 + ValueNoise(float2(uv.x * 7.5, uv.y * 0.9)) * 0.35;
                foam = max(foam, fall * (smoothstep(0.5, 0.54, streak) * 0.55 + smoothstep(0.63, 0.67, streak) * 0.45));
                albedo = lerp(albedo, _FoamColor.rgb, foam);

                half3 up = lerp(normal, half3(0, 1, 0), 0.7);
                half3 color = ApplyToonLight(albedo, input.positionWS, normalize(up), input.positionCS, _ShadowTint.rgb, 0.4, 0.05, 0);

                // 横から見るほど空が映る。霧の色は、いつも空の地平線の色と揃っている
                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half reflection = pow(1 - saturate(dot(normal, viewDir)), 3) * _Reflection * (1 - fall) * (1 - foam);
                color = lerp(color, unity_FogColor.rgb, reflection);

                // 波の傾きがちょうど太陽を映した所だけ、きらっと光る
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float2 tilt = float2(ValueNoise(uv * 2.6 + _Time.y * 0.5), ValueNoise(uv * 2.6 + 11.3 - _Time.y * 0.4)) - 0.5;
                half3 waveNormal = normalize(normal + half3(tilt.x, 0, tilt.y) * 0.3);
                half sparkle = smoothstep(0.988, 0.992, dot(waveNormal, normalize(light.direction + viewDir))) * (1 - fall);
                color += light.color * sparkle * light.shadowAttenuation * _Sparkle;

                half alpha = lerp(_ShallowAlpha, _DeepAlpha, deep);
                alpha = max(max(alpha, foam), max(reflection, sparkle));
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
