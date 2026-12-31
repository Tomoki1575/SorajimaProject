// Unity の Terrain 専用のアニメ調シェーダー
// Terrain の Paint Texture で塗った4種類（草・道・岩・雪）を、くっきりした境目で塗り分ける
Shader "Sorajima/ToonTerrain"
{
    Properties
    {
        _ShadowTint ("影の色（元の色に掛ける）", Color) = (0.5, 0.62, 0.78, 1)
        _Threshold ("影になり始める位置", Range(0, 1)) = 0.62
        _Softness ("影の境目のぼかし幅", Range(0.001, 0.3)) = 0.05
        _Sharpness ("塗り分けの境目のくっきり度", Range(1, 16)) = 6

        // Terrain が自動で入れるテクスチャ
        [HideInInspector] _Control ("Control", 2D) = "red" {}
        [HideInInspector] _Splat0 ("Layer 0", 2D) = "white" {}
        [HideInInspector] _Splat1 ("Layer 1", 2D) = "white" {}
        [HideInInspector] _Splat2 ("Layer 2", 2D) = "white" {}
        [HideInInspector] _Splat3 ("Layer 3", 2D) = "white" {}
        [HideInInspector] _TerrainHolesTexture ("Holes", 2D) = "white" {}
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Main Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "ToonCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Control_ST;
            float4 _Splat0_ST;
            float4 _Splat1_ST;
            float4 _Splat2_ST;
            float4 _Splat3_ST;
            half4 _ShadowTint;
            half4 _BaseColor;
            half _Threshold;
            half _Softness;
            half _Sharpness;
        CBUFFER_END

        TEXTURE2D(_Control);             SAMPLER(sampler_Control);
        TEXTURE2D(_Splat0);              SAMPLER(sampler_Splat0);
        TEXTURE2D(_Splat1);
        TEXTURE2D(_Splat2);
        TEXTURE2D(_Splat3);
        TEXTURE2D(_TerrainHolesTexture); SAMPLER(sampler_TerrainHolesTexture);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv;
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        // Terrain の「穴」の部分を描かないようにする。島の外側は全て穴になっている
        void ClipHoles(float2 uv)
        {
            clip(SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, uv).r - 0.5);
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
                ClipHoles(input.uv);

                // 塗りの濃さを累乗して、一番濃い素材だけが目立つようにする（＝境目がくっきりする）
                half4 weight = pow(SAMPLE_TEXTURE2D(_Control, sampler_Control, input.uv), _Sharpness);
                weight /= max(dot(weight, 1), 0.0001h);

                half3 albedo = 0;
                albedo += SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, input.uv * _Splat0_ST.xy).rgb * weight.r;
                albedo += SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, input.uv * _Splat1_ST.xy).rgb * weight.g;
                albedo += SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, input.uv * _Splat2_ST.xy).rgb * weight.b;
                albedo += SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, input.uv * _Splat3_ST.xy).rgb * weight.a;

                half3 color = ApplyToonLight(albedo, input.positionWS, normalize(input.normalWS), input.positionCS, _ShadowTint.rgb, _Threshold, _Softness, 0);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = Vert(input);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, _LightDirection)));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { ClipHoles(input.uv); return 0; }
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
            half4 DepthFrag(Varyings input) : SV_Target { ClipHoles(input.uv); return input.positionCS.z; }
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
            half4 NormalsFrag(Varyings input) : SV_Target { ClipHoles(input.uv); return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
