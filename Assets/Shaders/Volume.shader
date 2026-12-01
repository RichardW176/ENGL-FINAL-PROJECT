// Light you can see in the air, and banks of mist. Each one is a plain cube. The shader works out how far
// the view ray travels inside the cube (stopping at whatever solid thing is in the way), samples how dense
// the air is along that stretch, and adds light for it. Because it is measured thickness and not a painted
// card, it holds up from any angle, including from inside.
//   Beam  a shaft from the cube's top face (+Y) to its bottom face, narrower at the top, fading toward the end
//   Mist  a soft slab, thickest at the bottom, with slow drifting gaps in it
Shader "CleanInstall/Volume"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Density ("Density (per m)", Range(0, 4)) = 0.3
        [KeywordEnum(Beam, Mist)] _Shape ("Shape", Float) = 0
        _Additive ("Adds Light (1) or Veils (0)", Range(0, 1)) = 1
        _Narrow ("Beam: Width At The Top", Range(0.05, 1)) = 0.7
        _Soft ("Edge Softness", Range(0.01, 1)) = 0.4
        _Falloff ("Beam: Fade Along Its Length", Range(0, 4)) = 1
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _NoiseScale ("Noise Scale (1/m)", Float) = 0.25
        _NoiseAmount ("Noise Amount", Range(0, 1)) = 0.3
        _Drift ("Drift (m/s)", Vector) = (0.03, 0.01, 0.02, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHAPE_BEAM _SHAPE_MIST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Drift;
                half _Density;
                half _Additive;
                half _Narrow;
                half _Soft;
                half _Falloff;
                half _NoiseScale;
                half _NoiseAmount;
            CBUFFER_END

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // Drifting noise, 0..1, read at a world position.
            float Drifting(float3 pw)
            {
                float3 q = pw * _NoiseScale + _Drift.xyz * _Time.y * _NoiseScale;
                float a = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q.xz + q.y * 0.37, 0).r;
                float b = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q.xy * 1.7 + float2(0.31, 0.67) - q.z * 0.23, 0).r;
                return a * 0.6 + b * 0.4;
            }

            // How dense the air is at a point inside the cube (p runs -0.5..0.5 on each axis).
            float DensityAt(float3 p, float3 pw)
            {
            #if defined(_SHAPE_MIST)
                float3 e = 1.0 - smoothstep(1.0 - _Soft, 1.0, abs(p) * 2.0);
                float d = e.x * e.y * e.z * saturate((0.5 - p.y) * 1.8);
                float n = Drifting(pw);
                return d * lerp(1.0, saturate(n * 2.4 - 0.55), _NoiseAmount);
            #else
                float u = 0.5 - p.y;                             // 0 at the source, 1 at the far end
                float spread = lerp(_Narrow, 1.0, u);
                float2 q = abs(p.xz) / (spread * 0.5);
                float edge = (1.0 - smoothstep(1.0 - _Soft, 1.0, q.x)) * (1.0 - smoothstep(1.0 - _Soft, 1.0, q.y));
                float along = pow(saturate(1.0 - u), _Falloff) * smoothstep(0.0, 0.03, u);
                float d = edge * along / spread;
                return d * lerp(1.0, Drifting(pw) * 2.0, _NoiseAmount);
            #endif
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(i.positionWS - ro);

                // How far the ray gets before it hits something solid.
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(suv);
            #if UNITY_REVERSED_Z
                bool sky = raw < 0.0000001;
                float deviceDepth = raw;
            #else
                bool sky = raw > 0.9999999;
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
            #endif
                float sceneT = 100000.0;
                if (!sky) sceneT = dot(ComputeWorldSpacePosition(suv, deviceDepth, UNITY_MATRIX_I_VP) - ro, rd);

                // The stretch of the ray inside the cube. Directions are not re-normalised in object space,
                // so t stays in metres.
                float3 roO = mul(GetWorldToObjectMatrix(), float4(ro, 1.0)).xyz;
                float3 rdO = mul((float3x3)GetWorldToObjectMatrix(), rd);
                float3 inv = 1.0 / float3(abs(rdO.x) < 0.000001 ? 0.000001 : rdO.x,
                                          abs(rdO.y) < 0.000001 ? 0.000001 : rdO.y,
                                          abs(rdO.z) < 0.000001 ? 0.000001 : rdO.z);
                float3 ta = (-0.5 - roO) * inv;
                float3 tb = (0.5 - roO) * inv;
                float3 tmin3 = min(ta, tb);
                float3 tmax3 = max(ta, tb);
                float t0 = max(max(tmin3.x, tmin3.y), max(tmin3.z, 0.0));
                float t1 = min(min(tmax3.x, tmax3.y), min(tmax3.z, sceneT));
                float len = t1 - t0;
                if (len <= 0.0) return half4(0, 0, 0, 0);

                const int steps = 8;
                float jitter = InterleavedGradientNoise(i.positionCS.xy, 0);
                float sum = 0.0;
                for (int s = 0; s < steps; s++)
                {
                    float t = t0 + len * (s + jitter) / steps;
                    sum += DensityAt(roO + rdO * t, ro + rd * t);
                }
                float a = 1.0 - exp(-(sum / steps) * len * _Density);
                return half4(_Color.rgb * a, a * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
}
