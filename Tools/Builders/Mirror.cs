// Builds Assets/Scenes/Mirror.unity: one room, divided by glass, with the same room behind it.
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Mirror
    {
        const float HalfX = 7f, Depth = 9f, Height = 4.6f, PlaneZ = 9f;
        static Material floor, wall, ceiling, trim, accent, lightPanel, glassMat, padBase, padRing, padFill, panelMat, signEdge, crackMat;

        /// <summary>Flat, unlit colour: hanging signs that should not pick up the room's light or reflections.</summary>
        static Material Unlit(string name, Color color)
        {
            var m = B.Custom(name, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Geometry;
            m.SetOverrideTag("RenderType", "Opaque");
            m.SetShaderPassEnabled("DepthOnly", true);
            return m;
        }

        public static string Build()
        {
            var scene = B.NewScene();
            floor = B.Lit("M_Floor", B.Hex("DDE4E8"), 0.88f);
            wall = B.Lit("M_Wall", B.Hex("EEF2F4"), 0.25f);
            ceiling = B.Lit("M_Ceiling", B.Hex("F4F7F8"), 0.1f);
            trim = B.Lit("M_Trim", B.Hex("202A33"), 0.6f);
            accent = B.Glow("M_Accent", B.Hex("45DCCB"), 2.4f);
            lightPanel = B.Glow("M_LightPanel", B.Hex("EAFBF8"), 1.6f);
            glassMat = B.Glass("M_Glass", B.Hex("D8F4F1", 0.07f), 0.97f);
            padBase = B.Lit("M_PadBase", B.Hex("1B242C"), 0.7f);
            padRing = B.Glow("M_PadRing", Color.white, 1f);
            padFill = B.Glow("M_PadFill", Color.white, 1f);
            panelMat = Unlit("M_Panel", B.Hex("10171E"));
            signEdge = B.Glow("M_SignEdge", B.Hex("DFF6F4"), 1.6f);
            crackMat = B.Glow("M_Crack", Color.white, 3f);

            var sky = B.Custom("Sky_Mirror", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("AEB9C2"));
            sky.SetColor("_Horizon", B.Hex("E4EAED"));
            sky.SetColor("_Bottom", B.Hex("C5CDD3"));
            sky.SetFloat("_SunStrength", 0f);
            B.Environment(B.Hex("B5C2CA"), B.Hex("9DAAB2"), B.Hex("7C868D"), sky, false, Color.white, 0f);

            var root = new GameObject("Mirror").transform;
            var level = root.gameObject.AddComponent<MirrorLevel>();
            level.music = "mus_mirror";
            level.ambience = "amb_facility";
            level.surface = "hard";
            level.planeZ = PlaneZ;

            var env = B.Group(root, "Environment");
            var lights = B.Group(root, "Lighting");

            // ---- one shell around both halves
            float len = Depth * 2f;
            B.Box(env, "Floor", new Vector3(0f, -0.1f, Depth), new Vector3(HalfX * 2f + 0.4f, 0.2f, len + 0.4f), floor);
            B.Box(env, "Ceiling", new Vector3(0f, Height + 0.1f, Depth), new Vector3(HalfX * 2f + 0.4f, 0.2f, len + 0.4f), ceiling, true, false);
            B.Box(env, "Wall Left", new Vector3(-HalfX - 0.1f, Height * 0.5f, Depth), new Vector3(0.2f, Height, len), wall);
            B.Box(env, "Wall Right", new Vector3(HalfX + 0.1f, Height * 0.5f, Depth), new Vector3(0.2f, Height, len), wall);
            B.Box(env, "Wall Near", new Vector3(0f, Height * 0.5f, -0.1f), new Vector3(HalfX * 2f + 0.4f, Height, 0.2f), wall);
            B.Box(env, "Wall Far", new Vector3(0f, Height * 0.5f, len + 0.1f), new Vector3(HalfX * 2f + 0.4f, Height, 0.2f), wall);

            // everything on this side has a twin on the other
            var whites = new List<Light>();
            for (int side = 0; side < 2; side++)
            {
                float m(float z) => side == 0 ? z : 2f * PlaneZ - z;
                string tag = side == 0 ? "" : " (twin)";
                // door she came in by
                B.Box(env, "Door" + tag, new Vector3(0f, 1.25f, m(0.03f)), new Vector3(1.8f, 2.5f, 0.05f), B.Lit("M_Door", B.Hex("DCE3E7"), 0.7f), false, false);
                B.Box(env, "Door Frame L" + tag, new Vector3(-0.95f, 1.25f, m(0.05f)), new Vector3(0.1f, 2.5f, 0.06f), trim, false, false);
                B.Box(env, "Door Frame R" + tag, new Vector3(0.95f, 1.25f, m(0.05f)), new Vector3(0.1f, 2.5f, 0.06f), trim, false, false);
                B.Box(env, "Door Frame T" + tag, new Vector3(0f, 2.55f, m(0.05f)), new Vector3(2f, 0.1f, 0.06f), trim, false, false);
                B.Box(env, "Door Light" + tag, new Vector3(0f, 2.64f, m(0.06f)), new Vector3(1.8f, 0.03f, 0.03f), accent, false, false);
                // floor lines and ceiling light
                B.Box(env, "Strip L" + tag, new Vector3(-HalfX + 0.015f, 0.05f, m(4.5f)), new Vector3(0.03f, 0.04f, Depth - 0.2f), accent, false, false);
                B.Box(env, "Strip R" + tag, new Vector3(HalfX - 0.015f, 0.05f, m(4.5f)), new Vector3(0.03f, 0.04f, Depth - 0.2f), accent, false, false);
                foreach (float x in new[] { -3.5f, 3.5f })
                {
                    B.Box(env, "Light Panel" + tag, new Vector3(x, Height - 0.01f, m(4.5f)), new Vector3(2.4f, 0.02f, 1.2f), lightPanel, false, false);
                    var l = B.PointLight(lights, "Light" + tag, new Vector3(x, Height - 0.7f, m(4.5f)), B.Hex("EFFBFA"), 6.5f, 11f);
                    if (side == 1) whites.Add(l);
                }
            }
            level.herWhite = whites.ToArray();

            // what her side becomes as the truth reaches it
            var warm = new List<Light>
            {
                B.PointLight(lights, "Her Amber", new Vector3(0f, 2.6f, 13.5f), B.Hex("FFB66B"), 9f, 11f),
                B.PointLight(lights, "Her Rose", new Vector3(-4.5f, 1.8f, 15.5f), B.Hex("FF8FB8"), 5f, 8f),
                B.PointLight(lights, "Her Blue", new Vector3(4.5f, 1.8f, 15.5f), B.Hex("7CC4FF"), 5f, 8f),
            };
            level.herWarm = warm.ToArray();

            // ---- the glass
            var divider = B.Group(env, "Divider");
            B.Box(divider, "Sill", new Vector3(0f, 0.03f, PlaneZ), new Vector3(HalfX * 2f, 0.06f, 0.16f), trim, false, false);
            B.Box(divider, "Head", new Vector3(0f, Height - 0.04f, PlaneZ), new Vector3(HalfX * 2f, 0.08f, 0.16f), trim, false, false);
            B.Box(divider, "Post L", new Vector3(-HalfX + 0.05f, Height * 0.5f, PlaneZ), new Vector3(0.1f, Height, 0.16f), trim, false, false);
            B.Box(divider, "Post R", new Vector3(HalfX - 0.05f, Height * 0.5f, PlaneZ), new Vector3(0.1f, Height, 0.16f), trim, false, false);

            var glass = B.Group(root, "Glass", new Vector3(0f, 0f, PlaneZ));
            B.Box(glass, "Pane", new Vector3(0f, Height * 0.5f, 0f), new Vector3(HalfX * 2f - 0.2f, Height - 0.14f, 0.03f), glassMat, false, false);
            level.glass = glass.gameObject;
            level.glassCollider = B.Blocker(root, "Glass Blocker", new Vector3(0f, Height * 0.5f, PlaneZ), new Vector3(HalfX * 2f, Height, 0.3f)).GetComponent<Collider>();
            level.cracks[0] = Crack(glass, "Crack 1", new Vector2(-1.6f, 1.7f), 6, 0.55f, 11);
            level.cracks[1] = Crack(glass, "Crack 2", new Vector2(2.3f, 2.5f), 7, 0.7f, 23);
            level.cracks[2] = Crack(glass, "Crack 3", new Vector2(0.2f, 1.5f), 9, 1.0f, 37);

            var shardMat = B.Custom("M_Shard", "Universal Render Pipeline/Particles/Unlit");
            shardMat.SetColor("_BaseColor", new Color(0.9f, 0.98f, 1f, 0.85f));
            shardMat.SetFloat("_Surface", 1f);
            shardMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            shardMat.SetFloat("_DstBlend", (float)BlendMode.One);
            shardMat.SetFloat("_ZWrite", 0f);
            shardMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            shardMat.renderQueue = (int)RenderQueue.Transparent;
            level.shards = Shards(root, shardMat);

            // if she is erased, this is all that is left: an ordinary mirror
            var mirror = B.Group(root, "Plain Mirror", new Vector3(0f, Height * 0.5f, PlaneZ - 0.04f));
            mirror.localRotation = Quaternion.Euler(0f, 180f, 0f);   // reflecting side faces the player's half
            var mirrorMat = B.Custom("M_Mirror", "CleanInstall/Mirror");
            var surface = B.Quad(mirror, "Surface", Vector3.zero, new Vector2(HalfX * 2f - 0.2f, Height - 0.14f), mirrorMat, new Vector3(0f, 180f, 0f));
            var pm = mirror.gameObject.AddComponent<PlanarMirror>();
            pm.surface = surface.GetComponent<Renderer>();
            pm.maxDistance = 30f;
            level.mirrorSurface = mirror.gameObject;
            mirror.gameObject.SetActive(false);

            // ---- pads and statements
            float[] px = { -3.6f, 0f, 3.6f };
            for (int i = 0; i < 3; i++) level.pads[i] = Pad(root, i, px[i]);

            // ---- her
            var holder = B.Group(root, "Reflection", new Vector3(0f, 0f, 2f * PlaneZ - 1.6f));
            var avatarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(B.PrefabDir + "/Avatar.prefab");
            var body = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab, holder);
            body.name = "Avatar";
            var av = body.GetComponent<AvatarAppearance>();
            av.tracksPlayer = false;
            var md = holder.gameObject.AddComponent<MirrorDouble>();
            md.avatar = av;
            md.planeZ = PlaneZ;
            level.reflection = md;

            // ---- everything she kept, hanging in the air on her side
            string[] phrases =
            {
                "hold still, baby", "Saturday morning", "tender-headed, just like me", "low and slow",
                "three, always three", "say it with me", "off the fire, then in", "come taste this",
                "they learned to breathe", "the water remembers", "now you look like yourself", "eleven times",
            };
            string[] tints = { "E08A1E", "DB5A93", "3F93DB", "D19B25" };
            var rng = new System.Random(303);
            var frags = new List<TextMeshPro>();
            var fragRoot = B.Group(root, "Kept Things");
            for (int i = 0; i < phrases.Length; i++)
            {
                // long phrases are set smaller, and every phrase is kept clear of the side walls
                float size = Mathf.Lerp(3.6f, 2.5f, Mathf.InverseLerp(10f, 27f, phrases[i].Length)) * (0.92f + (float)rng.NextDouble() * 0.16f);
                float half = phrases[i].Length * size * 0.024f;
                float x = -4.8f + (i % 4) * 3.2f + (float)rng.NextDouble() * 1.2f - 0.6f;
                x = Mathf.Clamp(x, -6.4f + half, 6.4f - half);
                float y = 1.1f + (i / 4) * 1.05f + (float)rng.NextDouble() * 0.4f;
                float z = 13.2f + (float)rng.NextDouble() * 4f;
                var t = B.Text(fragRoot, "Kept " + i, phrases[i], new Vector3(x, y, z), new Vector3(0f, (float)rng.NextDouble() * 12f - 6f, 0f),
                    size, B.Hex(tints[i % tints.Length]), FontKind.SansItalic, 7f, 0.7f);
                var fl = t.gameObject.AddComponent<Floaty>();
                fl.height = 0.08f + (float)rng.NextDouble() * 0.08f;
                fl.period = 5f + (float)rng.NextDouble() * 4f;
                frags.Add(t);
            }
            level.fragments = frags.ToArray();

            B.GlobalVolume(lights, "Global Volume", "Mirror", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.6f);
                bloom.threshold.Override(1.0f);
                bloom.scatter.Override(0.72f);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.0f);
                color.contrast.Override(12f);
                color.saturation.Override(-2f);
                B.Fx<WhiteBalance>(p).temperature.Override(-9f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.3f);
                vig.smoothness.Override(0.5f);
            });
            B.Sun(lights, "Top Light", new Vector3(90f, 0f, 0f), B.Hex("F2FAFF"), 0.25f, false);
            B.Probe(lights, "Probe Near", new Vector3(0f, Height * 0.5f, 4.5f), new Vector3(HalfX * 2f, Height, Depth));
            B.Probe(lights, "Probe Far", new Vector3(0f, Height * 0.5f, 13.5f), new Vector3(HalfX * 2f, Height, Depth));

            level.spawn = B.Point(root, "Spawn", new Vector3(0f, 0f, 1.6f), 0f);
            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawn.position, 0f);
            player.transform.SetAsFirstSibling();
            B.SaveScene(scene, "Mirror");
            return "Mirror built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers";
        }

        static AnswerPad Pad(Transform root, int index, float x)
        {
            const float z = 5.8f, panelZ = 8.5f;
            var pad = B.Group(root, "Pad " + index, new Vector3(x, 0f, z));
            var ap = pad.gameObject.AddComponent<AnswerPad>();
            ap.radius = 0.9f;
            ap.ring = B.Prim(PrimitiveType.Cylinder, pad, "Ring", new Vector3(0f, 0.008f, 0f), new Vector3(2f, 0.008f, 2f), padRing, false, false).GetComponent<Renderer>();
            B.Prim(PrimitiveType.Cylinder, pad, "Base", new Vector3(0f, 0.012f, 0f), new Vector3(1.78f, 0.012f, 1.78f), padBase, false, false);
            var fill = B.Prim(PrimitiveType.Cylinder, pad, "Fill", new Vector3(0f, 0.02f, 0f), new Vector3(1.7f, 0.006f, 1.7f), padFill, false, false);
            ap.fill = fill.transform;
            ap.fillRenderer = fill.GetComponent<Renderer>();

            // the statement: a sign hanging high over the glass line, tipped down, so it never hides who is behind the glass
            // (verdict on top, statement underneath: the statement stays in view from the pad without looking up)
            var panel = B.Group(pad, "Sign", new Vector3(0f, 2.92f, panelZ - z));
            panel.localRotation = Quaternion.Euler(-13f, 0f, 0f);
            B.Box(panel, "Backing", Vector3.zero, new Vector3(3.3f, 1.3f, 0.02f), panelMat, false, false);
            B.Box(panel, "Edge", new Vector3(0f, -0.65f, -0.012f), new Vector3(3.3f, 0.014f, 0.012f), signEdge, false, false);
            ap.label = B.Text(panel, "Label", "", new Vector3(0f, 0.45f, -0.02f), Vector3.zero, 1.2f, B.Hex("45DCCB"), FontKind.MonoBold, 3.0f, 0.26f, TextAlignmentOptions.Center, 26f);
            ap.statement = B.Text(panel, "Statement", "", new Vector3(0f, -0.13f, -0.02f), Vector3.zero, 2.0f, Color.white, FontKind.SansBold, 3.0f, 0.86f, TextAlignmentOptions.Center);
            ap.panel = panel.gameObject;

            // its twin behind the glass: only the facility's verdict, hanging over where she will stand,
            // seen from behind, the way a mirror would show it
            float tz = 2f * PlaneZ - z;
            var twin = B.Group(root, "Pad " + index + " (twin)", new Vector3(x, 0f, tz));
            ap.twinRing = B.Prim(PrimitiveType.Cylinder, twin, "Ring", new Vector3(0f, 0.008f, 0f), new Vector3(2f, 0.008f, 2f), padRing, false, false).GetComponent<Renderer>();
            B.Prim(PrimitiveType.Cylinder, twin, "Base", new Vector3(0f, 0.012f, 0f), new Vector3(1.78f, 0.012f, 1.78f), padBase, false, false);
            var verdict = B.Group(twin, "Verdict", new Vector3(0f, 2.3f, 0f));
            B.Box(verdict, "Backing", new Vector3(0f, 0f, 0.02f), new Vector3(2.9f, 0.5f, 0.02f), panelMat, false, false);
            ap.twinPanel = verdict.gameObject;
            ap.twinLabel = B.Text(twin, "Label", "", new Vector3(0f, 2.3f, 0f), new Vector3(0f, 180f, 0f), 3.3f, B.Hex("45DCCB"), FontKind.MonoBold, 4.4f, 0.6f, TextAlignmentOptions.Center, 20f);
            ap.twinGlow = B.PointLight(twin, "Glow", new Vector3(0f, 1.2f, 0f), Color.white, 0f, 3.5f);
            return ap;
        }

        /// <summary>A star of jagged lines on the glass, made of thin bright slivers.</summary>
        static GameObject Crack(Transform glass, string name, Vector2 origin, int rays, float reach, int seed)
        {
            var group = B.Group(glass, name, new Vector3(origin.x, origin.y, -0.022f));
            var rng = new System.Random(seed);
            for (int r = 0; r < rays; r++)
            {
                float angle = (r / (float)rays) * 360f + (float)rng.NextDouble() * 30f;
                Vector2 p = Vector2.zero;
                int segments = 2 + rng.Next(3);
                for (int s = 0; s < segments; s++)
                {
                    float length = reach * (0.35f + (float)rng.NextDouble() * 0.45f);
                    float a = (angle + ((float)rng.NextDouble() * 50f - 25f)) * Mathf.Deg2Rad;
                    Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * length;
                    Vector2 mid = (p + q) * 0.5f;
                    float width = Mathf.Lerp(0.014f, 0.005f, s / (float)segments);
                    B.Box(group, "Sliver", new Vector3(mid.x, mid.y, 0f), new Vector3(length, width, 0.004f), crackMat, false, false,
                        new Vector3(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg));
                    p = q;
                }
            }
            return group.gameObject;
        }

        static ParticleSystem Shards(Transform root, Material m)
        {
            var go = new GameObject("Shards");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, Height * 0.5f, PlaneZ);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.11f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 0.9f;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 700) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(HalfX * 2f - 0.4f, Height - 0.3f, 0.05f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 1.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-2.4f, 0.8f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }
    }
}
