// The air. One full-screen pass drawn over the finished frame, before bloom, by a Full Screen Pass renderer
// feature (see Tools/Builders/Setup.cs, Look). It adds four things, all computed from the depth buffer:
//   haze      distance fog that levels off at a maximum, so a long room goes soft without going blank
//   far       a slow second fade that only matters outdoors (the city, the horizon)
//   low mist  a layer that thickens toward the ground
//   lamps     the glow of nearby point and spot lights in the air (the exact integral of 1/d^2 along the view ray)
// Every value comes from the Atmosphere component as a global, so nothing here is a material property.
Shader "Hidden/CleanInstall/Fog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "Fog"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #define CI_MAX_FOG_LIGHTS 24

            float _CIFogOn;
            float4 _CIFogHaze;         // rgb colour, a = most the haze may hide (0..1)
            float4 _CIFogParams;       // x = haze density, y = far density, z = haze start (m), w = distance assumed for sky
            float4 _CIFogFar;          // rgb colour of the far fade
            float4 _CIFogMist;         // rgb colour, a = density at the base height
            float4 _CIFogMistParams;   // x = base height, y = falloff (1/m), z = noise amount, w = noise scale
            float4 _CIFogSunDir;       // xyz = direction toward the sun, w = tightness of the glow
            float4 _CIFogSun;          // rgb added to the fog when looking toward the sun
            float4 _CIFogSky;          // x = how much of the fog reaches the sky, y = how fast it thins above the horizon
            float4 _CIFogLamp;         // x = scatter strength, y = lamp count, z = smallest core radius (m)
            float4 _CIFogLampPos[CI_MAX_FOG_LIGHTS];     // xyz = position, w = reach (m)
            float4 _CIFogLampColor[CI_MAX_FOG_LIGHTS];   // rgb = colour * intensity

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            // Light scattered toward the eye by one lamp, along the ray from the eye to distance t.
            // Density is taken as (1/d^2 - 1/R^2) inside the lamp's reach R, which is zero at the edge.
            float LampGlow(float3 ro, float3 rd, float t, float3 lampPos, float reach, float minRadius)
            {
                float3 toLamp = lampPos - ro;
                float tp = dot(toLamp, rd);
                float h2 = dot(toLamp, toLamp) - tp * tp;
                float r2 = reach * reach;
                if (h2 >= r2) return 0.0;
                float halfChord = sqrt(r2 - h2);
                float t0 = max(tp - halfChord, 0.0);
                float t1 = min(tp + halfChord, t);
                if (t1 <= t0) return 0.0;
                float h = sqrt(max(h2, minRadius * minRadius));
                float s0 = t0 - tp;
                float s1 = t1 - tp;
                return max(0.0, (atan(s1 / h) - atan(s0 / h)) / h - (s1 - s0) / r2);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                // The frame so far (the renderer feature hands this pass a copy of it).
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                if (_CIFogOn < 0.5) return scene;

                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                bool sky = raw < 0.0000001;
                float deviceDepth = raw;
                float midDepth = 0.5;
            #else
                bool sky = raw > 0.9999999;
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                float midDepth = 0.5;
            #endif

                float3 ro = _WorldSpaceCameraPos;
                // The sky has no position: take its direction from a point part-way into the view.
                float3 target = ComputeWorldSpacePosition(uv, sky ? midDepth : deviceDepth, UNITY_MATRIX_I_VP);
                float3 v = target - ro;
                float t = length(v);
                float3 rd = v / max(t, 0.0001);
                if (sky) t = _CIFogParams.w;

                // ---- haze + far
                float haze = _CIFogHaze.a * (1.0 - exp(-max(0.0, t - _CIFogParams.z) * _CIFogParams.x));
                float farT = exp(-t * _CIFogParams.y);
                float nearOpacity = haze;
                float farOpacity = 1.0 - farT;

                // ---- low mist: exponential in height, integrated along the ray
                float mistOpacity = 0.0;
                if (_CIFogMist.a > 0.00001)
                {
                    float b = max(_CIFogMistParams.y, 0.001);
                    float k = rd.y * b;
                    float tm = min(t, 400.0);
                    float along = abs(k) > 0.0001 ? (1.0 - exp(clamp(-tm * k, -30.0, 30.0))) / k : tm;
                    float od = _CIFogMist.a * exp(min(-(ro.y - _CIFogMistParams.x) * b, 3.0)) * along;
                    if (_CIFogMistParams.z > 0.001)
                    {
                        // Slow drifting patches, read where the ray is about to reach the ground layer.
                        float3 p = ro + rd * min(tm, 14.0);
                        float2 q = p.xz * _CIFogMistParams.w;
                        float n = ValueNoise(q + _Time.y * float2(0.035, 0.02)) * 0.65 + ValueNoise(q * 2.7 - _Time.y * float2(0.05, 0.03)) * 0.35;
                        od *= lerp(1.0, n * 2.0, _CIFogMistParams.z);
                    }
                    mistOpacity = 1.0 - exp(-max(od, 0.0));
                }

                // ---- combine: opacity is one minus the product of what each layer lets through
                float opacity = 1.0 - (1.0 - nearOpacity) * farT * (1.0 - mistOpacity);
                float wSum = nearOpacity + farOpacity + mistOpacity + 0.0001;
                float3 col = (_CIFogHaze.rgb * nearOpacity + _CIFogFar.rgb * farOpacity + _CIFogMist.rgb * mistOpacity) / wSum;

                // ---- brighter toward the sun
                float sun = pow(saturate(dot(rd, normalize(_CIFogSunDir.xyz))), max(_CIFogSunDir.w, 0.01));
                col += _CIFogSun.rgb * sun;

                // ---- the sky keeps some of itself, more of it higher up
                if (sky) opacity *= _CIFogSky.x * exp(-max(rd.y, 0.0) * _CIFogSky.y);

                // ---- lamps
                float3 glow = 0.0;
                int count = (int)_CIFogLamp.y;
                for (int i = 0; i < CI_MAX_FOG_LIGHTS; i++)
                {
                    if (i >= count) break;
                    glow += _CIFogLampColor[i].rgb * LampGlow(ro, rd, t, _CIFogLampPos[i].xyz, _CIFogLampPos[i].w, _CIFogLamp.z);
                }
                glow *= _CIFogLamp.x;

                opacity = saturate(opacity);
                return half4(scene.rgb * (1.0 - opacity) + col * opacity + glow, scene.a);
            }
            ENDHLSL
        }
    }
}
