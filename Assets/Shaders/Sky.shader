// Gradient skybox with an optional soft sun glow, a sun disc and a faint star field.
Shader "CleanInstall/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.5, 0.7, 0.95, 1)
        _Horizon ("Horizon", Color) = (0.9, 0.95, 1, 1)
        _Bottom ("Below Horizon", Color) = (0.8, 0.85, 0.9, 1)
        _Exponent ("Falloff", Range(0.2, 4)) = 0.8
        _SunDir ("Sun Direction", Vector) = (0, 0.2, 1, 0)
        [HDR] _SunColor ("Sun Glow Color", Color) = (1, 0.8, 0.6, 1)
        _SunGlow ("Sun Glow Tightness", Range(1, 200)) = 12
        _SunStrength ("Sun Glow Strength", Range(0, 2)) = 0.4
        _Stars ("Stars", Range(0, 1)) = 0
        _Disc ("Sun Disc Size (degrees, 0 = none)", Range(0, 12)) = 0
        [HDR] _DiscColor ("Sun Disc Color", Color) = (1, 0.8, 0.6, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Bottom;
                float4 _SunDir;
                half4 _SunColor;
                half _Exponent;
                half _SunGlow;
                half _SunStrength;
                half _Stars;
                half _Disc;
                half4 _DiscColor;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir = positionOS.xyz;
                return o;
            }

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 col = d.y >= 0.0
                    ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(d.y), _Exponent))
                    : lerp(_Horizon.rgb, _Bottom.rgb, pow(saturate(-d.y), 0.45));
                float sun = pow(saturate(dot(d, normalize(_SunDir.xyz))), _SunGlow);
                col += _SunColor.rgb * sun * _SunStrength;
                if (_Disc > 0.001)
                {
                    // the sun itself: a soft-edged disc
                    float edge = cos(radians(_Disc));
                    col += _DiscColor.rgb * smoothstep(edge, lerp(edge, 1.0, 0.3), dot(d, normalize(_SunDir.xyz)));
                }
                if (_Stars > 0.001 && d.y > 0.12)
                {
                    float3 p = d * 260.0;
                    float3 cell = floor(p);
                    float h = hash(cell);
                    float3 f = frac(p) - 0.5;
                    float spark = smoothstep(0.32, 0.0, length(f));
                    float high = saturate((d.y - 0.12) * 2.2);
                    col += step(0.9935, h) * spark * high * _Stars * (0.45 + 0.55 * hash(cell + 7.0));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
