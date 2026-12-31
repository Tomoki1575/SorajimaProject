// 島の下に広がる雲海。板の頂点を持ち上げて、もこもこした起伏を作る
Shader "Sorajima/CloudSea"
{
    Properties
    {
        _LightColor ("明るい部分の色", Color) = (1, 1, 1, 1)
        _ShadowColor ("くぼんだ部分の色", Color) = (0.62, 0.78, 0.95, 1)
        _HorizonColor ("遠くの色（空の地平線の色に合わせる）", Color) = (0.82, 0.94, 1, 1)
        _WaveScale ("起伏の細かさ", Float) = 0.006
        _WaveHeight ("起伏の高さ", Float) = 55
        _Speed ("流れる速さ", Float) = 0.012
        _FadeStart ("遠くの色に溶け始める距離", Float) = 500
        _FadeEnd ("完全に溶ける距離", Float) = 1900
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Noise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor;
                half4 _ShadowColor;
                half4 _HorizonColor;
                float _WaveScale;
                float _WaveHeight;
                float _Speed;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionWS.y += Fbm(output.positionWS.xz * _WaveScale + _Time.y * _Speed) * _WaveHeight;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionWS.xz * _WaveScale + _Time.y * _Speed;
                float height = Fbm(uv);
                // 太陽の方向へ少しずらした場所と高さを比べて、日なたと日陰を決める
                float towardSun = Fbm(uv + _MainLightPosition.xz * 0.08);
                float lit = smoothstep(-0.03, 0.05, height - towardSun + (height - 0.5) * 0.35);
                half3 color = lerp(_ShadowColor.rgb, _LightColor.rgb, lit);

                float distanceToCamera = distance(input.positionWS.xz, _WorldSpaceCameraPos.xz);
                return half4(lerp(color, _HorizonColor.rgb, smoothstep(_FadeStart, _FadeEnd, distanceToCamera)), 1);
            }
            ENDHLSL
        }
    }
}
