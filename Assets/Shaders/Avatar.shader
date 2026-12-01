// Her body. Unlit, with a fixed key light in view space so she reads the same in every scene and in the
// profile portrait. The corrections the facility applies are material parameters: _Desat drains her colour,
// _Shift pulls it toward the facility default, _Flash is the scan that plays while it edits her.
Shader "CleanInstall/Avatar"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.42, 0.26, 0.16, 1)
        _ShadeColor ("Shade Tint", Color) = (0.52, 0.42, 0.58, 1)
        _RimColor ("Rim Color", Color) = (1, 0.9, 0.8, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.3
        _Glow ("Glow", Range(0, 8)) = 0
        _Desat ("Correction: Desaturate", Range(0, 1)) = 0
        _Shift ("Correction: Shift To Neutral", Range(0, 1)) = 0
        _ShiftColor ("Neutral Color", Color) = (0.79, 0.76, 0.73, 1)
        _Flash ("Scan Flash", Range(0, 1)) = 0
        _FlashColor ("Scan Color", Color) = (0.55, 1, 0.94, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadeColor;
            half4 _RimColor;
            half4 _ShiftColor;
            half4 _FlashColor;
            half _RimPower;
            half _RimStrength;
            half _Glow;
            half _Desat;
            half _Shift;
            half _Flash;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalVS : TEXCOORD0;
                float3 viewDirVS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionVS = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWViewToHClip(positionVS);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normalOS), true);
                o.viewDirVS = -positionVS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalVS);
                float3 v = normalize(i.viewDirVS);
                // Key light fixed relative to the viewer: above, slightly left, toward the camera.
                float3 l = normalize(float3(-0.45, 0.65, 0.62));
                float lit = smoothstep(0.36, 0.64, dot(n, l) * 0.5 + 0.5);

                half3 base = _BaseColor.rgb;
                half3 lum = half3(0.299, 0.587, 0.114);
                half3 neutral = lerp(_ShiftColor.rgb, dot(_ShiftColor.rgb, lum).xxx, _Desat);
                base = lerp(base, dot(base, lum).xxx, _Desat * 0.92);
                base = lerp(base, neutral, _Shift * 0.86);

                half3 col = base * lerp(_ShadeColor.rgb, half3(1, 1, 1), lit);
                float rim = pow(saturate(1.0 - dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim * lit;
                col += base * _Glow;
                col = lerp(col, _FlashColor.rgb * 1.5, _Flash * 0.75);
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            #include "CIDepthPasses.hlsl"
            ENDHLSL
        }
    }
}
