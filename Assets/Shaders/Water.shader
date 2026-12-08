// Stylized sea. Vertex waves, a fresnel blend from deep water to the colour of the sky at the horizon,
// a glint toward the low sun, lines of foam where it meets the sand, and a glow from underneath (_Glow)
// that the Shore level raises as the memory is held.
//
// Where the water ends is worked out for every pixel, from the height of the water and the height of the
// sand under it (_Beach describes the beach), so the waterline is a clean curve however coarse the mesh
// is, and shallow water shows the sand it lies on. The same sum is what lets the tide come in: _CITide.x,
// which ShoreBoard sets, is how far up the beach the sea is to run, and the whole waterline goes with it.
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
        _SandColor ("Sand Under Shallow Water", Color) = (0.5, 0.42, 0.33, 1)
        _Clear ("Depth At Which The Sand Is Lost (m)", Range(0.05, 2)) = 0.45
        _ShoreZ ("Shoreline Z", Float) = 7
        _Beach ("Beach: z where it starts to fall, length of the bend (m), tan(slope)", Vector) = (0.5, 3, 0.07, 0)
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
            half4 _SandColor;
            half4 _GlowColor;
            float4 _GlowCenter;
            float4 _Beach;
            float _ShoreZ;
            float _Clear;
            float _WaveHeight;
            float _WaveSpeed;
            float _GlowRadius;
            float _Glow;
        CBUFFER_END

        // The tide (ShoreBoard): x is how far up the beach the sea has run, in metres from where it rests; y is how much it foams.
        float4 _CITide;

        // Up the beach the mesh is carried this far over the sand: enough to cover what is written there.
        static const float Film = 0.035;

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

        // Height of the sand at a given z: level, then bending over into the slope. (The Shore builder's SandY.)
        float BeachY(float z)
        {
            float bend = max(_Beach.y, 0.001);
            float u = clamp(z - _Beach.x, 0.0, bend);
            return -_Beach.z * (u * u / (2.0 * bend) + max(z - _Beach.x - bend, 0.0));
        }

        // How far up the beach the tide has run at a given x. Its front is not a ruled line: it comes in lobes.
        float TideRun(float x)
        {
            float t = _Time.y;
            float n = Noise(float2(x * 0.42 + t * 0.11, 3.1)) * 0.65 + Noise(float2(x * 1.3 - t * 0.17, 8.7)) * 0.35;
            return _CITide.x * (1.0 + (n - 0.5) * 0.2);
        }

        // When the tide runs, the sea lifts toward the land, by just enough to carry its edge that far up the
        // sand, and falls away again behind it. This is the lift at a point.
        float TideLift(float2 p, float run)
        {
            return run * _Beach.z * exp(-max(p.y - (_ShoreZ - run), 0.0) / (run + 2.5));
        }

        // Height of the water at a point.
        float SeaY(float2 p, float level, float t)
        {
            float run = TideRun(p.x);
            float amp = _WaveHeight * lerp(0.25, 1.0, saturate((p.y - _ShoreZ) / 14.0));   // waves calm down as they reach the sand
            amp *= lerp(1.0, 0.35, saturate((_ShoreZ - p.y) * 0.7) * saturate(run * 1.5)); // and a sheet of water on the sand carries less of them
            return level + Swell(p, t).y * amp + TideLift(p, run);
        }

        float2 Hash2(float2 p)
        {
            return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453);
        }

        // A drifting pattern of cells. Returns how far a point is from the nearest wall between two of them
        // (0 on the wall): foam lies along the walls.
        float Cells(float2 p, float t)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float d1 = 8.0, d2 = 8.0;
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = 0.5 + 0.4 * sin(t + 6.2831 * Hash2(i + g));
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; }
                    else if (d < d2) d2 = d;
                }
            }
            return sqrt(d2) - sqrt(d1);
        }

        float Level()
        {
            return TransformObjectToWorld(float3(0, 0, 0)).y;
        }

        struct SeaVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
        };

        SeaVaryings SeaVert(float4 positionOS : POSITION)
        {
            SeaVaryings o;
            float3 ws = TransformObjectToWorld(positionOS.xyz);
            // Over the beach the mesh rides just above the sand, so there is always something to draw the
            // water on; the fragment decides, pixel by pixel, where the water actually is.
            ws.y = max(SeaY(ws.xz, Level(), _Time.y * _WaveSpeed), BeachY(ws.z) + Film);
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            return o;
        }

        // How much water lies over the sand here. Negative where the beach is dry.
        float Depth(float3 ws)
        {
            return SeaY(ws.xz, Level(), _Time.y * _WaveSpeed) - BeachY(ws.z);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex SeaVert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 frag(SeaVaryings i) : SV_Target
            {
                float under = Depth(i.positionWS);
                clip(under);

                float t = _Time.y * _WaveSpeed;
                float2 p = i.positionWS.xz;
                float run = TideRun(p.x);
                float out01 = saturate((p.y - _ShoreZ) / 14.0);
                float3 s = Swell(p, t);
                float ripple = (Noise(p * 2.3 + t * 0.6) - 0.5) * 0.35;
                float3 n = normalize(float3(-s.x * _WaveHeight * 1.6 + ripple * 0.3, 1.0, -s.z * _WaveHeight * 1.6 + ripple * 0.3));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(saturate(1.0 - dot(n, v)), 3.2);

                // Shallow water shows the sand under it, lit the way the sand is.
                Light sun = GetMainLight();
                float3 sandN = normalize(float3(0.0, 1.0, _Beach.z));
                half3 sand = _SandColor.rgb * (sun.color * saturate(dot(sandN, sun.direction)) + SampleSH(sandN));
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, saturate(out01 * 1.3));
                float murk = saturate(under / max(_Clear, 0.01));
                half3 col = lerp(sand, body, murk * murk * (3.0 - 2.0 * murk));
                col = lerp(col, _Horizon.rgb, fres * 0.85);

                // glint
                float3 l = normalize(_SunDir.xyz);
                float3 h = normalize(l + v);
                col += _SunColor.rgb * pow(saturate(dot(n, h)), 90.0) * 0.9;
                col += _SunColor.rgb * pow(saturate(dot(reflect(-v, n), l)), 12.0) * 0.12;

                // what is under the surface
                float d = length(p - _GlowCenter.xz) / max(1.0, _GlowRadius);
                float g = saturate(1.0 - d);
                g = g * g * (0.65 + 0.35 * Noise(p * 0.12 + t * 0.15)) * (0.8 + 0.2 * sin(t * 0.7 + d * 9.0));
                col += _GlowColor.rgb * g * _Glow * (1.0 - fres * 0.6);

                // ---- foam. `back` is how far behind the water's edge this pixel lies, in metres: its depth over
                // how fast the depth grows going out to sea (the sand's fall here, less the tide's own slope).
                float fall = _Beach.z * saturate((p.y - _Beach.x) / max(_Beach.y, 0.001));
                float back = under / max(fall - TideLift(p, run) / (run + 2.5) * step(_ShoreZ - run, p.y), 0.012);

                // Foam is a net: it lies along the walls of drifting cells. Where there is a lot of it the walls
                // are thick enough to close the cells up; where there is little they thin to threads, then break.
                float2 q = p + (float2(Noise(p * 0.8 + t * 0.07), Noise(p * 0.8 + 31.7 - t * 0.05)) - 0.5) * 0.9;
                q += (float2(Noise(p * 3.3 - t * 0.11), Noise(p * 3.3 + 13.1 + t * 0.09)) - 0.5) * 0.22;   // and the walls wander
                float net = min(Cells(q * 1.5, t * 0.6), Cells(q * 3.4 + 17.0, t * 0.9) * 1.5);
                net += (Noise(p * 6.0 + t * 0.3) - 0.5) * 0.05;
                float patch = Noise(p * 0.55 + float2(t * 0.05, -t * 0.12));

                // At rest: a bright thread at the very edge, and a loose net for a couple of metres behind it
                // that comes and goes with the swell.
                float lines = sin(back * 2.6 - t * 1.6 + Noise(p * 0.7) * 3.0) * 0.5 + 0.5;
                float close = saturate(1.0 - back / 2.4);
                float amount = close * close * (0.3 + 0.35 * lines);
                float lip = 1.0 - smoothstep(0.02, 0.07 + 0.1 * Noise(p * 4.0 + t * 0.8), back);

                // The tide running up the sand: churned white at its front, torn into a net just behind that,
                // and only threads of it across the rest of the sheet.
                float wash = saturate(run * 1.5) * _CITide.y;
                amount = max(amount, wash * (exp(-back / 0.5) * 0.95 + 0.26 * (1.0 - smoothstep(3.0, 9.0, back))));
                lip = max(lip, wash * (1.0 - smoothstep(0.04, 0.12 + 0.22 * Noise(p * 3.0 + t), back)));

                amount = saturate(amount * (0.5 + 1.0 * patch));
                float wall = lerp(0.015, 0.7, amount * amount);
                float foam = max(lip, (1.0 - smoothstep(wall * 0.5, wall, net)) * saturate(amount * 2.6) * 0.86);
                foam *= 0.88 + 0.12 * Noise(p * 9.0);

                // foam is white, but it is lit by the same low sun and dusk sky as everything else
                half3 light = sun.color * saturate(sun.direction.y) + SampleSH(float3(0.0, 1.0, 0.0));
                col = lerp(col, _Foam.rgb * lerp(light, half3(1.0, 1.0, 1.0), 0.3), foam * 0.9);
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
            #pragma vertex SeaVert
            #pragma fragment dfrag

            half dfrag(SeaVaryings i) : SV_Target
            {
                clip(Depth(i.positionWS));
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
            #pragma vertex SeaVert
            #pragma fragment dfrag

            half4 dfrag(SeaVaryings i) : SV_Target
            {
                clip(Depth(i.positionWS));
                return half4(0, 1, 0, 0);
            }
            ENDHLSL
        }
    }
}
