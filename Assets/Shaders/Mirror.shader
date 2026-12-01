// Mirror surface: shows the texture rendered by PlanarMirror, sampled in screen space.
Shader "CleanInstall/Mirror"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.93, 0.97, 0.98, 1)
        _Silver ("Silvering", Range(0, 1)) = 0
        _SilverColor ("Silver Color", Color) = (0.82, 0.88, 0.9, 1)
        [Toggle] _FlipY ("Flip Vertically", Float) = 0
        [NoScaleOffset] _ReflectionTex ("Reflection", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _SilverColor;
            half _Silver;
            half _FlipY;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                if (_FlipY > 0.5) uv.y = 1.0 - uv.y;
                half3 col = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, uv).rgb * _Tint.rgb;
                col = lerp(col, _SilverColor.rgb, _Silver);
                return half4(col, 1);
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
            #pragma vertex CIDepthVert
            #pragma fragment CIDepthFrag
            #include "CIDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex CIDepthVert
            #pragma fragment CIDepthNormalsFrag
            #include "CIDepthPasses.hlsl"
            ENDHLSL
        }
    }
}
