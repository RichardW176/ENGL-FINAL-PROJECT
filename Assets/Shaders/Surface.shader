// Large built surfaces: floors, walls, ceilings, counters. It is lit by URP's own lighting code (so shadows,
// lamps, reflection probes and ambient occlusion all apply), with the detail drawn here instead of in
// textures, because every surface in this game is a stretched box:
//   Panels  a grid of tiles or wall panels with a recessed seam. Each panel sits a hair off true, which is
//           what makes a polished floor read as tiles in its reflections.
//   Planks  floorboards: long, staggered, each a slightly different colour, with grain along the length.
//   Sand    wind ripples.
//   Plain   only the mottle.
// The pattern is laid out in world space, so neighbouring boxes line up, unless Object Space is ticked,
// which is for things that move.
Shader "CleanInstall/Surface"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Tint2 ("Second Tint (plank variation)", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [KeywordEnum(Plain, Panels, Planks, Sand)] _Pattern ("Pattern", Float) = 1
        [Toggle(_OBJECT_SPACE)] _ObjectSpace ("Object Space (moving things)", Float) = 0
        _Tile ("Tile Size (m): x across, y up or along", Vector) = (1.2, 1.2, 0, 0)
        _Offset ("Pattern Offset (m)", Vector) = (0, 0, 0, 0)
        _RowShift ("Row Shift", Range(0, 1)) = 0
        _SeamWidth ("Seam Width (m)", Range(0, 0.05)) = 0.006
        _SeamDark ("Seam Darkness", Range(0, 1)) = 0.35
        _Bevel ("Bevel", Range(0, 1)) = 0.25
        _BevelWidth ("Bevel Width (m)", Range(0.001, 0.1)) = 0.02
        _Variation ("Panel Variation", Range(0, 0.3)) = 0.02
        _Tilt ("Panel Tilt", Range(0, 0.05)) = 0.004
        _Grain ("Mottle / Grain", Range(0, 1)) = 0.1
        _GrainScale ("Mottle Scale", Float) = 3
        _SmoothVar ("Smoothness Variation", Range(0, 0.5)) = 0.05
        [Header(Sand beside water)]
        _Shore ("Waterline z, damp band (m), its fade (m), on (0 or 1)", Vector) = (0, 4, 1.5, 0)
        _WetTint ("Wet Sand Tint", Color) = (0.78, 0.76, 0.75, 1)
        _WetSmoothness ("Wet Sand Smoothness", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Tint2;
            half4 _EmissionColor;
            float4 _Tile;
            float4 _Offset;
            half _Smoothness;
            half _Metallic;
            half _RowShift;
            half _SeamWidth;
            half _SeamDark;
            half _Bevel;
            half _BevelWidth;
            half _Variation;
            half _Tilt;
            half _Grain;
            half _GrainScale;
            half _SmoothVar;
            float4 _Shore;
            half4 _WetTint;
            half _WetSmoothness;
        CBUFFER_END

        // The tide on the Shore (ShoreBoard): x is how far up the beach the last wash reached, in metres
        // from where the sea rests; y is how wet it has left the sand, 1 falling to 0 as it dries.
        float4 _CITideWet;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _PATTERN_PLAIN _PATTERN_PANELS _PATTERN_PLANKS _PATTERN_SAND
            #pragma shader_feature_local _ _OBJECT_SPACE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 patternPos : TEXCOORD2;      // where the pattern is laid out: world space, or object space in metres
                float3 patternNormal : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if defined(_OBJECT_SPACE)
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(float3(m._m00, m._m10, m._m20)), length(float3(m._m01, m._m11, m._m21)), length(float3(m._m02, m._m12, m._m22)));
                o.patternPos = v.positionOS.xyz * scale;
                o.patternNormal = v.normalOS;
            #else
                o.patternPos = o.positionWS;
                o.patternNormal = o.normalWS;
            #endif
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.55 + ValueNoise(p * 2.13 + 11.7) * 0.3 + ValueNoise(p * 4.37 + 3.1) * 0.15;
            }

            // A recessed line `width` metres wide, `dist` metres away, drawn so it thins out
            // instead of shimmering once it is narrower than a pixel (`px` metres across).
            float Seam(float dist, float width, float px)
            {
                px = max(px, 0.00001);
                return saturate((width * 0.5 - dist) / px + 0.5) * saturate(width / px);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Lay the pattern on whichever plane this face is closest to.
                float3 an = abs(normalize(i.patternNormal));
                float2 uv;
                float3 T, B;
                if (an.y >= an.x && an.y >= an.z) { uv = i.patternPos.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); }
                else if (an.x >= an.z)            { uv = i.patternPos.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); }
                else                              { uv = i.patternPos.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
            #if defined(_OBJECT_SPACE)
                T = TransformObjectToWorldDir(T);
                B = TransformObjectToWorldDir(B);
            #endif
                uv += _Offset.xy;
                float px = max(fwidth(uv.x), fwidth(uv.y));   // metres per pixel

                half3 albedo = _BaseColor.rgb;
                half smooth = _Smoothness;
                float2 bend = 0.0;   // how far the normal leans along T and B

            #if defined(_PATTERN_PLANKS)
                float2 size = max(_Tile.xy, 0.01);   // x = board length, y = board width
                float row = floor(uv.y / size.y);
                float2 g = float2((uv.x + Hash11(row * 1.37 + 0.5) * size.x) / size.x, uv.y / size.y);
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 edge = min(f, 1.0 - f) * size;
                float seam = max(Seam(edge.y, _SeamWidth, px), Seam(edge.x, _SeamWidth * 0.6, px));
                float tone = Hash21(cell + 1.3);
                albedo = lerp(_BaseColor.rgb, _Tint2.rgb, tone);
                albedo *= 1.0 + (Hash21(cell + 5.1) - 0.5) * 2.0 * _Variation;
                float grainFade = saturate(1.0 - px * 45.0);
                float grain = ValueNoise(float2(uv.x * 1.3 + tone * 31.0, uv.y * 55.0)) * 0.6
                            + ValueNoise(float2(uv.x * 4.0 + tone * 17.0, uv.y * 140.0)) * 0.4;
                albedo *= 1.0 + (grain - 0.5) * _Grain * grainFade;
                smooth += (grain - 0.5) * _SmoothVar * grainFade;
                float bevelFade = saturate(_BevelWidth / max(px * 2.0, 0.00001));
                bend.y += sign(f.y - 0.5) * (1.0 - smoothstep(0.0, _BevelWidth, edge.y)) * _Bevel * bevelFade;
                bend += (Hash22(cell) - 0.5) * _Tilt * 2.0;
                albedo *= 1.0 - seam * _SeamDark;
                smooth *= 1.0 - seam * 0.6;
            #else
                float mottle = Fbm(uv * _GrainScale);
                albedo *= 1.0 + (mottle - 0.5) * _Grain;
                smooth += (mottle - 0.5) * _SmoothVar;
            #endif

            #if defined(_PATTERN_PANELS)
                float2 size = max(_Tile.xy, 0.01);
                float2 g = uv / size;
                g.x += _RowShift * floor(g.y);
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 edge = min(f, 1.0 - f) * size;   // metres to the nearest seam, per axis
                float seam = Seam(min(edge.x, edge.y), _SeamWidth, px);
                float bevelFade = saturate(_BevelWidth / max(px * 2.0, 0.00001));
                bend += sign(f - 0.5) * (1.0 - smoothstep(0.0, _BevelWidth, edge)) * _Bevel * bevelFade;
                bend += (Hash22(cell) - 0.5) * _Tilt * 2.0;
                albedo *= 1.0 + (Hash21(cell + 3.7) - 0.5) * 2.0 * _Variation;
                smooth += (Hash21(cell + 9.1) - 0.5) * _SmoothVar;
                albedo *= 1.0 - seam * _SeamDark;
                smooth *= 1.0 - seam * 0.6;
            #elif defined(_PATTERN_SAND)
                // _Tile.y is the distance between ripples. They wander a little, enough not to be ruled lines
                // and not so much that they bunch up, and they fade out with distance.
                float wave = max(_Tile.y, 0.05);
                float phase = (uv.y + Fbm(uv * 0.35) * 0.5 + Fbm(uv * 0.11 + 7.0) * 1.2) * (6.28318 / wave);
                float rippleFade = saturate(1.0 - px * 7.0 / wave);

                // Toward the water the same sand is damp: darker, glassier, its ripples worn nearly flat.
                // The edge of the damp wanders the way a tide line does, and the dunes stand clear of it.
                float wet = 0.0, soaked = 0.0;
                if (_Shore.w > 0.5)
                {
                    float inland = _Shore.x - i.positionWS.z;   // metres up the beach from where the water rests
                    float wander = (ValueNoise(float2(i.positionWS.x * 0.23, 3.7)) - 0.5) * 0.5 + (ValueNoise(float2(i.positionWS.x * 0.9, 9.1)) - 0.5) * 0.2;
                    float low = 1.0 - smoothstep(0.02, 0.22, i.positionWS.y);
                    wet = (1.0 - smoothstep(_Shore.y, _Shore.y + _Shore.z, inland + wander)) * low;
                    // Where the last wash reached, the sand is soaked through, and dries.
                    soaked = _CITideWet.y * (1.0 - smoothstep(_CITideWet.x - 0.3, _CITideWet.x + 0.3, inland + wander * 0.6)) * low;
                    wet = max(wet, soaked);
                }
                bend.y += cos(phase) * _Bevel * 0.6 * rippleFade * (1.0 - wet * 0.55);
                albedo *= 1.0 + sin(phase) * 0.05 * rippleFade;
                albedo *= lerp(half3(1.0, 1.0, 1.0), _WetTint.rgb, wet) * (1.0 - soaked * 0.22);
                smooth = lerp(smooth, _WetSmoothness, wet) + soaked * 0.25;
            #endif

                float3 n = normalize(normalize(i.normalWS) + T * bend.x + B * bend.y);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(albedo);
                surface.metallic = _Metallic;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = saturate(smooth);
                surface.normalTS = half3(0, 0, 1);
                surface.emission = _EmissionColor.rgb;
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex svert
            #pragma fragment sfrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct SAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 svert(SAttributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 sfrag() : SV_Target
            {
                return 0;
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
