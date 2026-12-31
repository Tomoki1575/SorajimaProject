// 窓・街灯・時計の文字盤など、夜になると光る面に使う
// 昼の色は頂点カラーの rgb、明かりがつく順番は a（0 が最初、1 に近いと夜でも消えたまま）
Shader "Sorajima/ToonGlow"
{
    Properties
    {
        [HDR] _GlowColor ("光っている時の色", Color) = (1.5, 0.82, 0.24, 1)
        _ShadowTint ("影の色（元の色に掛ける）", Color) = (0.6, 0.66, 0.85, 1)
        _DarkRate ("夜でも明かりをつけない割合", Range(0, 1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "ToonCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GlowColor;
            half4 _ShadowTint;
            half _DarkRate;
        CBUFFER_END

        // DayNightScript が毎フレーム入れる、夜の深さ（0 で昼、1 で夜）
        half _NightRate;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            half4 color : COLOR;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fog = ComputeFogFactor(output.positionCS.z);
            output.color = input.color;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            half4 Frag(Varyings input) : SV_Target
            {
                half3 day = ApplyToonLight(input.color.rgb, input.positionWS, normalize(input.normalWS), input.positionCS, _ShadowTint.rgb, 0.5, 0.05, 0.3);
                // 窓ごとに違う時刻で、ぽつぽつと明かりがつくようにする
                half order = input.color.a * 0.75;
                half on = smoothstep(order, order + 0.12, _NightRate) * step(input.color.a, 1 - _DarkRate);
                return half4(MixFog(lerp(day, _GlowColor.rgb, on), input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            half4 DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalsFrag
            half4 NormalsFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
