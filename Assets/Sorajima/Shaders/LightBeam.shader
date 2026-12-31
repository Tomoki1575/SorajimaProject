// 風の羽根などの目印になる、光の柱。後ろの景色に色を足すだけなので、景色を隠さない
Shader "Sorajima/LightBeam"
{
    Properties
    {
        [HDR] _Color ("光の色", Color) = (0.45, 0.95, 1.0, 1)
        _NearDistance ("この距離（m）より近いと見えない", Float) = 5
        _FullDistance ("この距離（m）で一番はっきり見える", Float) = 18
        _FarDistance ("この距離（m）より遠いと見えない", Float) = 210
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _NearDistance;
                float _FullDistance;
                float _FarDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half height : TEXCOORD2;
                half visibility : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.height = input.uv.y;

                // 近くでは羽根そのものを見せ、遠すぎる所では島じゅうが光の柱だらけにならないように消す
                float distance = length(TransformObjectToWorld(float3(0, 0, 0)) - GetCameraPositionWS());
                output.visibility = smoothstep(_NearDistance, _FullDistance, distance) * (1 - smoothstep(_FarDistance * 0.6, _FarDistance, distance));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 筒の端ほど薄くして、輪郭のない光に見せる
                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half2 normal = normalize(input.normalWS.xz);
                half facing = abs(dot(normal, normalize(viewDir.xz + 0.0001h)));
                half alpha = facing * facing * facing * pow(saturate(1.0h - input.height), 1.4h);
                return half4(_Color.rgb * alpha * input.visibility * 0.42h, 1);
            }
            ENDHLSL
        }
    }
}
