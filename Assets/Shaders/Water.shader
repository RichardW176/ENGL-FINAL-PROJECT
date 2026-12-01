// Stylized sea. Vertex waves, a fresnel blend from deep water to the colour of the sky at the horizon,
// a glint toward the low sun, lines of foam where it meets the sand, and a glow from underneath (_Glow)
// that the Shore level raises as the memory is held.
Shader "CleanInstall/Water"
{
    Properties
    {
        _Deep ("Deep Color", Color) = (0.03, 0.08, 0.18, 1)
        _Shallow ("Shallow Color", Color) = (0.1, 0.32, 0.42, 1)
        _Horizon ("Horizon Reflection", Color) = (0.95, 0.62, 0.5, 1)
        [HDR] _SunColor ("Glint Color", Color) = (1.6, 1.1, 0.8, 1)
        _SunDir ("Sun Direction", Vector) = (0, 0.06, 1, 0)
        _Foam ("Foam Color", Color) = (0.95, 0.97, 1, 1)
        _ShoreZ ("Shoreline Z", Float) = 7
        _WaveHeight ("Wave Height", Range(0, 0.6)) = 0.12
        _WaveSpeed ("Wave Speed", Range(0, 3)) = 0.9
        [HDR] _GlowColor ("Glow Color", Color) = (0.3, 0.9, 1.2, 1)
        _GlowCenter ("Glow Center (xz)", Vector) = (0, 0, 55, 0)
        _GlowRadius ("Glow Radius", Float) = 42
        _Glow ("Glow", Range(0, 2)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Deep;
            half4 _Shallow;
            half4 _Horizon;
            half4 _SunColor;
            float4 _SunDir;
            half4 _Foam;
            half4 _GlowColor;
            float4 _GlowCenter;
            float _ShoreZ;
            float _WaveHeight;
            float _WaveSpeed;
            float _GlowRadius;
            float _Glow;
        CBUFFER_END

        // Three crossing swells. Returns height in y and the surface slope in xz.
        float3 Swell(float2 p, float t)
        {
            float2 d1 = normalize(float2(0.15, -1.0));
            float2 d2 = normalize(float2(-0.6, -0.8));
            float2 d3 = normalize(float2(0.7, -0.5));
            float a1 = dot(p, d1) * 0.55 + t * 1.1;
            float a2 = dot(p, d2) * 0.95 + t * 1.5;
            float a3 = dot(p, d3) * 1.9 + t * 2.3;
            float h = sin(a1) * 1.0 + sin(a2) * 0.45 + sin(a3) * 0.18;
            float2 slope = d1 * cos(a1) * 0.55 * 1.0 + d2 * cos(a2) * 0.95 * 0.45 + d3 * cos(a3) * 1.9 * 0.18;
            return float3(slope.x, h, slope.y);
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
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                // Waves calm down as they reach the sand.
                float depth = saturate((ws.z - _ShoreZ) / 14.0);
                ws.y += Swell(ws.xz, t).y * _WaveHeight * lerp(0.25, 1.0, depth);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float depth = saturate((i.positionWS.z - _ShoreZ) / 14.0);
                float3 s = Swell(i.positionWS.xz, t);
                float ripple = (Noise(i.positionWS.xz * 2.3 + t * 0.6) - 0.5) * 0.35;
                float3 n = normalize(float3(-s.x * _WaveHeight * 1.6 + ripple * 0.3, 1.0, -s.z * _WaveHeight * 1.6 + ripple * 0.3));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(saturate(1.0 - dot(n, v)), 3.2);

                half3 body = lerp(_Shallow.rgb, _Deep.rgb, saturate(depth * 1.3));
                half3 col = lerp(body, _Horizon.rgb, fres * 0.85);

                // glint
                float3 l = normalize(_SunDir.xyz);
                float3 h = normalize(l + v);
                col += _SunColor.rgb * pow(saturate(dot(n, h)), 90.0) * 0.9;
                col += _SunColor.rgb * pow(saturate(dot(reflect(-v, n), l)), 12.0) * 0.12;

                // what is under the surface
                float d = length(i.positionWS.xz - _GlowCenter.xz) / max(1.0, _GlowRadius);
                float g = saturate(1.0 - d);
                g = g * g * (0.65 + 0.35 * Noise(i.positionWS.xz * 0.12 + t * 0.15)) * (0.8 + 0.2 * sin(t * 0.7 + d * 9.0));
                col += _GlowColor.rgb * g * _Glow * (1.0 - fres * 0.6);

                // foam along the shore
                float shore = saturate(1.0 - (i.positionWS.z - _ShoreZ) / 3.2);
                float lines = sin((i.positionWS.z - _ShoreZ) * 2.6 - t * 1.6 + Noise(i.positionWS.xz * 0.7) * 3.0) * 0.5 + 0.5;
                float foam = saturate(shore * shore * 1.6 * smoothstep(0.55, 0.95, lines + Noise(i.positionWS.xz * 3.0 + t) * 0.35) + smoothstep(0.82, 1.0, shore));
                col = lerp(col, _Foam.rgb, foam * 0.85);

                col = MixFog(col, i.fog);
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
            #pragma vertex dvert
            #pragma fragment dfrag

            float4 dvert(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                float depth = saturate((ws.z - _ShoreZ) / 14.0);
                ws.y += Swell(ws.xz, _Time.y * _WaveSpeed).y * _WaveHeight * lerp(0.25, 1.0, depth);
                return TransformWorldToHClip(ws);
            }

            half dfrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex dvert
            #pragma fragment dfrag

            float4 dvert(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                float depth = saturate((ws.z - _ShoreZ) / 14.0);
                ws.y += Swell(ws.xz, _Time.y * _WaveSpeed).y * _WaveHeight * lerp(0.25, 1.0, depth);
                return TransformWorldToHClip(ws);
            }

            half4 dfrag() : SV_Target
            {
                return half4(0, 1, 0, 0);
            }
            ENDHLSL
        }
    }
}
