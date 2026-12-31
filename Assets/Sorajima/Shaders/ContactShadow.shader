// 足元の地面に重ねる、ふちのぼけた影。太陽の影だけでは靴底の周りが明るく残り、浮いて見えるために使う
Shader "Sorajima/ContactShadow"
{
    Properties
    {
        _ShadowTint ("影の色（地面の色に掛ける）", Color) = (0.30, 0.34, 0.46, 1)
        _Strength ("濃さ（スクリプトから変える）", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        Pass
        {
            // 下にある地面の色に掛け算する
            Blend DstColor Zero
            ZWrite Off
            // 地面と同じ高さに重なっても、ちらつかないように少し手前へ寄せる
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowTint;
                half _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * 2 - 1;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half rate = saturate(1 - dot(input.uv, input.uv));
                return half4(lerp(half3(1, 1, 1), _ShadowTint.rgb, rate * rate * _Strength), 1);
            }
            ENDHLSL
        }
    }
}
