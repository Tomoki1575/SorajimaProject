// 地面以外のほぼ全て（木・岩・建物・主人公）に使うアニメ調シェーダー
// メッシュに頂点カラーがあれば、_BaseColor と掛け合わせて使う
Shader "Sorajima/ToonLit"
{
    Properties
    {
        [MainColor] _BaseColor ("基本の色", Color) = (1, 1, 1, 1)
        _ShadowTint ("影の色（元の色に掛ける）", Color) = (0.55, 0.6, 0.8, 1)
        _Threshold ("影になり始める位置", Range(0, 1)) = 0.5
        _Softness ("影の境目のぼかし幅", Range(0.001, 0.3)) = 0.03
        _RimStrength ("輪郭の明るさ", Range(0, 1)) = 0.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("描かない面（Off で両面を描く）", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "ToonCommon.hlsl"

        // [重要] : 全パスで同じ内容にする。違うと SRP Batcher（描画をまとめて軽くする仕組み）が効かなくなる
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowTint;
            half _Threshold;
            half _Softness;
            half _RimStrength;
            half _Cull;
        CBUFFER_END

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
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            half4 color : COLOR;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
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
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                half3 albedo = _BaseColor.rgb * input.color.rgb;
                half3 color = ApplyToonLight(albedo, input.positionWS, normalize(input.normalWS), input.positionCS, _ShadowTint.rgb, _Threshold, _Softness, _RimStrength);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        // 他の物へ影を落とすためのパス
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // 画面の奥行きと向きを書き込むパス。SSAO など、奥行きを使う画面効果のために必要
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            half4 NormalsFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
