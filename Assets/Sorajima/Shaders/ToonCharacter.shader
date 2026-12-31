// 主人公に使うアニメ調シェーダー。ToonLit に、布や革の細かい模様と、つやを足したもの
// メッシュに頂点カラーがあれば、_BaseColor と掛け合わせて使う
// [重要] : 模様は、メッシュの uv に入れた「動く前の位置」から作る。動いた後の位置を使うと、体を動かすたびに模様が流れてしまう
Shader "Sorajima/ToonCharacter"
{
    Properties
    {
        [MainColor] _BaseColor ("基本の色", Color) = (1, 1, 1, 1)
        _ShadowTint ("影の色（元の色に掛ける）", Color) = (0.55, 0.6, 0.8, 1)
        _Threshold ("影になり始める位置", Range(0, 1)) = 0.5
        _Softness ("影の境目のぼかし幅", Range(0.001, 0.5)) = 0.16
        _RimStrength ("輪郭の明るさ", Range(0, 1)) = 0.15
        _GlossColor ("つやの色", Color) = (1, 1, 1, 1)
        _Gloss ("つやの強さ", Range(0, 2)) = 0
        _GlossSharpness ("つやの鋭さ。大きいほど金属に近い", Range(2, 200)) = 30
        _Grain ("布や革の模様の濃さ", Range(0, 1)) = 0
        _GrainScale ("模様の細かさ（1mにいくつ並ぶか）", Vector) = (300, 300, 300, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("描かない面（Off で両面を描く）", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "ToonCommon.hlsl"
        #include "Noise.hlsl"

        // [重要] : 全パスで同じ内容にする。違うと SRP Batcher（描画をまとめて軽くする仕組み）が効かなくなる
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowTint;
            half _Threshold;
            half _Softness;
            half _RimStrength;
            half4 _GlossColor;
            half _Gloss;
            half _GlossSharpness;
            half _Grain;
            float4 _GrainScale;
            half _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float3 restPosition : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            half4 color : COLOR;
            float3 restPosition : TEXCOORD3;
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
            output.restPosition = input.restPosition;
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
                half3 normal = normalize(input.normalWS);
                half3 albedo = _BaseColor.rgb * input.color.rgb;

                // 細かい模様と、大きめの色むらを重ねる。均一な色だと、プラスチックに見えるため
                float3 grainPosition = input.restPosition * _GrainScale.xyz;
                float2 grainUV = grainPosition.xy + grainPosition.zz * float2(0.73, 0.31);
                // 遠くでは模様が1ピクセルより細かくなり、ちらついて見えるため消す
                half grainFade = saturate(1.5h - max(length(ddx(grainUV)), length(ddy(grainUV))) * 1.5h);
                half grain = (ValueNoise(grainUV) - 0.5h) * grainFade + (ValueNoise(grainUV * 0.06) - 0.5h) * 0.6h;
                albedo *= 1.0h + grain * _Grain;

                half3 color = ApplyToonLight(albedo, input.positionWS, normal, input.positionCS, _ShadowTint.rgb, _Threshold, _Softness, _RimStrength);

                // つや。光の当たる面だけに出す
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 halfDir = normalize(light.direction + GetWorldSpaceNormalizeViewDir(input.positionWS));
                half gloss = pow(saturate(dot(normal, halfDir)), _GlossSharpness) * _Gloss * (1.0h + grain * _Grain * 2.0h);
                color += _GlossColor.rgb * light.color * gloss * light.shadowAttenuation * input.color.g;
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
