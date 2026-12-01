// A sheet of foam sliding over the sand: the wave that erases the writing.
// The quad's UV.y runs from the leading (land-side) edge at 0 to the sea at 1.
Shader "CleanInstall/Foam"
{
    Properties
    {
        _Color ("Foam Color", Color) = (0.95, 0.97, 1, 1)
        _Water ("Water Tint", Color) = (0.35, 0.55, 0.62, 1)
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Scale ("Noise Scale", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Water;
                half _Opacity;
                float _Scale;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = uv;
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz * _Scale;
                float n = Noise(p + float2(0.0, t * 0.8)) * 0.45 + Noise(p * 2.3 - float2(t * 0.5, 0.0)) * 0.3 + Noise(p * 5.1 + float2(t * 0.3, t * 0.4)) * 0.25;
                // A ragged leading edge, thick foam just behind it, thinning water further back.
                float edge = smoothstep(0.0, 0.07, i.uv.y - n * 0.06);
                float lace = smoothstep(0.34, 0.72, n + (1.0 - saturate(i.uv.y * 3.0)) * 0.5);
                float sides = smoothstep(0.0, 0.06, i.uv.x) * smoothstep(0.0, 0.06, 1.0 - i.uv.x);
                float back = 1.0 - smoothstep(0.75, 1.0, i.uv.y);
                half3 col = lerp(_Water.rgb, _Color.rgb, lace);
                float alpha = edge * sides * back * lerp(0.5, 0.96, lace) * _Opacity;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
