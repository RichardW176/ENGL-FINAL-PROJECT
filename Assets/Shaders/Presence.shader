// A remembered person, drawn as a figure of light: bright at the silhouette, faint at the core.
// _Alive fades between the warm, shimmering memory (1) and the flat grey stand-in the facility leaves behind (0).
Shader "CleanInstall/Presence"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.72, 0.36, 1)
        _GreyColor ("Corrected Color", Color) = (0.7, 0.76, 0.78, 1)
        _Core ("Core Brightness", Range(0, 1)) = 0.16
        _Rim ("Rim Brightness", Range(0, 4)) = 1.5
        _Power ("Rim Power", Range(0.5, 6)) = 2.2
        _Alive ("Alive", Range(0, 1)) = 1
        _Solid ("Solid (corrected look)", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _GreyColor;
                half _Core;
                half _Rim;
                half _Power;
                half _Alive;
                half _Solid;
                half _Fade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(saturate(1.0 - abs(dot(n, v))), _Power);
                float shimmer = lerp(1.0, 0.82 + 0.18 * sin(_Time.y * 2.3 + i.positionWS.y * 11.0 + i.positionWS.x * 3.0), _Alive);
                half3 col = lerp(_GreyColor.rgb, _Color.rgb, _Alive);
                float glow = (_Core + fres * _Rim) * shimmer * _Fade;
                // _Solid 0: purely additive light. _Solid 1: an opaque matte stand-in.
                float alpha = saturate(lerp(0.0, 0.55 + fres * 0.45, _Solid)) * _Fade;
                half3 rgb = lerp(col * glow, col * (0.5 + 0.5 * fres) * alpha, _Solid);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
