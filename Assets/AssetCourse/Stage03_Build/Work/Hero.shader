Shader "AssetCourse/Stage03/Hero"
{
    Properties
    {
        _BaseColor ("颜色", Color) = (0.2, 0.55, 0.9, 1)
        [Toggle(_RIM_ON)] _Rim ("边缘光", Float) = 0
        [Toggle(_DETAIL_ON)] _Detail ("条纹细节", Float) = 0
        [Toggle(_GRAY_ON)] _Gray ("灰度", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // 实验 4：四个开关，每个都有“开 / 关”两种状态，全部组合是 2×2×2×2 = 16 个 variant。
            // multi_compile        所有组合都进包，不管有没有材质用到
            // shader_feature_local 只有材质用到的组合才进包
            #pragma shader_feature_local _ _RIM_ON      // 边缘光：只在材质上勾选
            #pragma shader_feature_local _ _DETAIL_ON   // 条纹：  只在材质上勾选
            #pragma shader_feature_local _ _GRAY_ON     // 灰度：  只在材质上勾选
            #pragma multi_compile _ _FLASH_ON    // 受击闪白：由 HitFlash.cs 在运行时打开

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Rim, _Detail, _Gray;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                half3 color = _BaseColor.rgb * (0.45 + 0.55 * saturate(dot(normal, normalize(float3(0.4, 0.8, -0.5)))));
            #if defined(_DETAIL_ON)
                color *= 0.75 + 0.25 * step(0.5, frac(input.positionWS.y * 6));
            #endif
            #if defined(_RIM_ON)
                float rim = 1 - saturate(dot(normal, normalize(GetCameraPositionWS() - input.positionWS)));
                color += pow(rim, 3) * half3(1, 0.8, 0.4);
            #endif
            #if defined(_GRAY_ON)
                color = dot(color, half3(0.3, 0.59, 0.11)).xxx;
            #endif
            #if defined(_FLASH_ON)
                color = lerp(color, 1, 0.8);
            #endif
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
