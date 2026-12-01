// Builds Assets/Scenes/Shore.unity: a beach at dusk, the sea, and the place where something is written in the sand.
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Shore
    {
        const float SlopeDegrees = 4f, SlopeStartZ = 2f, WaterLevel = -0.35f;
        static float Tan => Mathf.Tan(SlopeDegrees * Mathf.Deg2Rad);

        /// <summary>Height of the sand at a given Z.</summary>
        static float SandY(float z) => z <= SlopeStartZ ? 0f : -(z - SlopeStartZ) * Tan;

        /// <summary>How high the dunes stand at a point outside the part of the beach she can walk on (0 inside it).</summary>
        static float DuneY(float x, float z)
        {
            // rise behind the beach (z below -16) and to either side (|x| beyond 18); sink again toward the sea
            float behind = Mathf.Clamp01((-16f - z) / 9f);
            float beside = Mathf.Clamp01((Mathf.Abs(x) - 18f) / 9f) * Mathf.Clamp01((8f - z) / 10f);
            float rise = Mathf.Max(behind, beside);
            if (rise <= 0f) return 0f;
            float shape = 1.1f + 5.2f * Shape.Noise2(x * 0.045f + 3.1f, z * 0.06f + 7.7f) + 1.6f * Shape.Noise2(x * 0.16f, z * 0.17f, 2);
            return Mathf.SmoothStep(0f, 1f, rise) * shape;
        }

        public static string Build()
        {
            var scene = B.NewScene();
            Shape.Begin("Shore");

            // sand with wind ripples that the low sun rakes across; the wet strip near the water is darker and glassier
            var sand = B.Surface("S_Sand", B.Hex("C9AE8C"), 0.14f, B.Pattern.Sand, new Vector2(1f, 0.34f), 0f, 0f, 0.2f, 0f, 0f, 0.16f, 0.5f, 0.05f);
            var wetSand = B.Surface("S_WetSand", B.Hex("9C8468"), 0.62f, B.Pattern.Sand, new Vector2(1f, 0.6f), 0f, 0f, 0.1f, 0f, 0f, 0.12f, 0.4f, 0.12f);
            var rock = B.Surface("S_Rock", B.Hex("3C3A44"), 0.28f, B.Pattern.Plain, Vector2.one, 0f, 0f, 0f, 0f, 0f, 0.5f, 2.2f, 0.18f);
            var wood = B.Lit("S_Driftwood", B.Hex("8C7B6B"), 0.15f);
            var print = B.Lit("S_Footprint", B.Hex("8E7860"), 0.1f);
            var grass = B.Lit("S_Grass", B.Hex("6E6A4A"), 0.2f);

            var sky = B.Custom("Sky_Shore", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("131A3D"));
            sky.SetColor("_Horizon", B.Hex("F0A07E"));
            sky.SetColor("_Bottom", B.Hex("1B2946"));
            sky.SetFloat("_Exponent", 0.42f);
            sky.SetVector("_SunDir", new Vector4(0f, 0.035f, 1f, 0f));
            sky.SetColor("_SunColor", B.Hex("FFC79A"));
            sky.SetFloat("_SunGlow", 9f);
            sky.SetFloat("_SunStrength", 0.9f);
            sky.SetFloat("_Stars", 0.8f);
            sky.SetFloat("_Disc", 2.3f);
            sky.SetColor("_DiscColor", new Color(2.6f, 1.5f, 0.85f, 1f));
            B.Environment(B.Hex("4A5E9C"), B.Hex("5E5C88"), B.Hex("2C2D44"), sky);

            var root = new GameObject("Shore").transform;
            var level = root.gameObject.AddComponent<ShoreLevel>();
            level.music = "mus_shore";
            level.ambience = "amb_ocean";
            level.surface = "sand";

            var env = B.Group(root, "Environment");
            var lights = B.Group(root, "Lighting");

            // ---- sand: a flat upper beach and a wet slope running down into the water
            B.Box(env, "Upper Beach", new Vector3(0f, -0.5f, -14f), new Vector3(160f, 1f, 32f), sand);
            B.Box(env, "Wet Slope", new Vector3(0f, -1.5452f, 16.929f), new Vector3(160f, 1f, 30f), wetSand, true, true, new Vector3(SlopeDegrees, 0f, 0f));

            // dunes behind and beside, to hold the eye in: one sheet of ground, flat (and just under the beach) where she walks
            var dunes = B.Model(env, "Dunes", Shape.Ground("dunes", 180f, 76f, 120, 50, (x, z) => SandY(z - 14f) + DuneY(x, z - 14f) - 0.03f), new Vector3(0f, 0f, -14f), sand, false);
            dunes.GetComponent<MeshRenderer>().receiveShadows = true;

            // beach grass along the crests, bent the way the wind goes
            var rng = new System.Random(52);
            var blades = new List<Mesh>();
            for (int i = 0; i < 4; i++)
            {
                float lean = 0.2f + i * 0.1f, tall = 0.9f + i * 0.2f;
                var path = Shape.Smooth(new[] { Vector3.zero, new Vector3(lean * 0.25f, tall * 0.55f, 0f), new Vector3(lean, tall, 0.02f) }, 3);
                var radii = new float[path.Count];
                for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(0.02f, 0.003f, k / (float)(radii.Length - 1));
                blades.Add(Shape.Tube(path, radii, 4));
            }
            var tufts = B.Group(env, "Beach Grass");
            for (int i = 0; i < 70; i++)
            {
                float x = (float)rng.NextDouble() * 150f - 75f, z = -18f - (float)rng.NextDouble() * 22f;
                if (i % 3 == 0) { x = (rng.Next(2) == 0 ? -1f : 1f) * (20f + (float)rng.NextDouble() * 30f); z = -14f + (float)rng.NextDouble() * 12f; }
                float y = DuneY(x, z);
                if (y < 1.4f) continue;   // only up on the dunes
                for (int b = 0; b < 7; b++)
                {
                    var blade = B.Model(tufts, "Blade", blades[rng.Next(blades.Count)], new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 0.3f, y - 0.06f, z + ((float)rng.NextDouble() - 0.5f) * 0.3f), grass, false,
                        new Vector3(0f, -30f + (float)rng.NextDouble() * 60f, 0f), Vector3.one * (0.8f + (float)rng.NextDouble() * 0.7f));
                    blade.GetComponent<MeshRenderer>().receiveShadows = false;
                }
            }

            // rocks near the waterline, and a few stacks standing out in the water
            float[] rx = { -9.5f, -7.8f, -11.2f, 8.4f, 10.6f, 12.1f, -14f, 15f };
            float[] rz = { 6.2f, 7.6f, 8.4f, 6.8f, 8.1f, 5.6f, 9.5f, 9f };
            for (int i = 0; i < rx.Length; i++)
            {
                float s = 0.9f + (float)rng.NextDouble() * 1.5f;
                var stone = B.Model(env, "Rock " + i, Shape.Rock(i + 1, 0.3f), new Vector3(rx[i], SandY(rz[i]) + s * 0.1f, rz[i]), rock, true,
                    new Vector3(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(s * 1.4f, s, s * 1.1f));
                stone.AddComponent<SphereCollider>().radius = 0.42f;
            }
            float[] sx = { -34f, -21f, 19f, 41f, 6f }, sz = { 31f, 46f, 38f, 52f, 70f }, sh = { 7f, 11f, 9f, 13f, 8f };
            for (int i = 0; i < sx.Length; i++)
                B.Model(env, "Stack " + i, Shape.Rock(20 + i, 0.42f), new Vector3(sx[i], WaterLevel - 0.8f + sh[i] * 0.2f, sz[i]), rock, false,
                    new Vector3(0f, i * 67f, (i % 2 == 0 ? 4f : -6f)), new Vector3(sh[i] * 0.55f, sh[i] * 1.5f, sh[i] * 0.5f));

            // driftwood: a bleached trunk with the stubs of two branches
            var log = B.Group(env, "Driftwood", new Vector3(5.2f, 0.11f, 0.6f));
            log.localRotation = Quaternion.Euler(0f, 34f, 0f);
            B.Limb(log, "Trunk", Vector3.zero, Shape.Smooth(new[] { new Vector3(0f, 0f, -1.25f), new Vector3(0.02f, 0.03f, -0.4f), new Vector3(-0.03f, 0.01f, 0.5f), new Vector3(0.02f, 0.05f, 1.3f) }, 4),
                new[] { 0.12f, 0.115f, 0.11f, 0.105f, 0.1f, 0.1f, 0.095f, 0.09f, 0.085f, 0.08f, 0.07f, 0.06f, 0.045f }, wood, 10);
            B.Limb(log, "Branch A", new Vector3(0f, 0.04f, 0.3f), Shape.Smooth(new[] { Vector3.zero, new Vector3(0.25f, 0.2f, 0.1f), new Vector3(0.42f, 0.5f, 0.12f) }, 3), new[] { 0.05f, 0.045f, 0.04f, 0.035f, 0.03f, 0.022f, 0.012f }, wood, 8);
            B.Limb(log, "Branch B", new Vector3(0f, 0.04f, -0.5f), Shape.Smooth(new[] { Vector3.zero, new Vector3(-0.2f, 0.14f, -0.05f), new Vector3(-0.3f, 0.32f, -0.12f) }, 3), new[] { 0.045f, 0.04f, 0.036f, 0.03f, 0.026f, 0.02f, 0.012f }, wood, 8);
            B.Blocker(log, "Log Blocker", new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.3f, 2.6f));

            // footprints leading down to the writing
            for (int i = 0; i < 17; i++)
            {
                float z = -11.2f + i * 0.82f;
                float x = (i % 2 == 0 ? -0.13f : 0.13f) + Mathf.Sin(i * 0.9f) * 0.06f;
                var p = B.Ball(env, "Footprint " + i, new Vector3(x, SandY(z) + 0.004f, z), new Vector3(0.11f, 0.012f, 0.26f), print, false, false);
                p.transform.localRotation = Quaternion.Euler(z > SlopeStartZ ? SlopeDegrees : 0f, (i % 2 == 0 ? -8f : 8f), 0f);
            }

            // ---- sea
            var waterMat = B.Custom("S_Water", "CleanInstall/Water");
            waterMat.SetColor("_Deep", B.Hex("07142E"));
            waterMat.SetColor("_Shallow", B.Hex("1C4E63"));
            waterMat.SetColor("_Horizon", B.Hex("E79A7C"));
            waterMat.SetColor("_SunColor", new Color(1.7f, 1.15f, 0.8f, 1f));
            waterMat.SetVector("_SunDir", new Vector4(0f, 0.07f, 1f, 0f));
            waterMat.SetFloat("_ShoreZ", SlopeStartZ + (-WaterLevel) / Tan);
            waterMat.SetFloat("_WaveHeight", 0.11f);
            waterMat.SetFloat("_WaveSpeed", 0.85f);
            waterMat.SetColor("_GlowColor", new Color(0.35f, 1.5f, 1.9f, 1f));
            waterMat.SetVector("_GlowCenter", new Vector4(0f, 0f, 36f, 0f));
            waterMat.SetFloat("_GlowRadius", 38f);
            waterMat.SetFloat("_Glow", 0.12f);
            var sea = new GameObject("Sea");
            sea.transform.SetParent(env, false);
            sea.transform.localPosition = new Vector3(0f, WaterLevel, 110f);
            sea.AddComponent<MeshFilter>().sharedMesh = GridMesh("WaterGrid", 150, 320f, 220f);
            var seaRenderer = sea.AddComponent<MeshRenderer>();
            seaRenderer.sharedMaterial = waterMat;
            seaRenderer.shadowCastingMode = ShadowCastingMode.Off;
            level.water = seaRenderer;

            // keep her on the beach
            B.Blocker(env, "Bound Sea", new Vector3(0f, 1f, 9.4f), new Vector3(80f, 6f, 0.5f));
            B.Blocker(env, "Bound Back", new Vector3(0f, 1f, -15.5f), new Vector3(80f, 6f, 0.5f));
            B.Blocker(env, "Bound L", new Vector3(-17f, 1f, -3f), new Vector3(0.5f, 6f, 30f));
            B.Blocker(env, "Bound R", new Vector3(17f, 1f, -3f), new Vector3(0.5f, 6f, 30f));

            // ---- light: the sun is on the horizon over the water
            level.sun = B.Sun(lights, "Low Sun", new Vector3(9f, 180f, 0f), B.Hex("FFB08A"), 1.5f, true);
            level.deepGlow = B.PointLight(lights, "Deep Glow", new Vector3(0f, 2.5f, 24f), B.Hex("59D8FF"), 0f, 46f);
            B.Scatter(B.PointLight(lights, "Sand Fill", new Vector3(0f, 3.4f, 2.6f), B.Hex("9FB0F0"), 1.5f, 16f), 0f);

            // ---- the air: sea mist lying on the water and the wet sand, the distance going to dusk, the glow of the sun in all of it
            var air = B.Air(lights, s =>
            {
                s.hazeColor = new Color(0.46f, 0.37f, 0.5f);
                s.hazeDensity = 0.012f;
                s.hazeMax = 0.7f;
                s.hazeStart = 4f;
                s.farColor = new Color(0.62f, 0.44f, 0.47f);
                s.farDensity = 0.007f;
                s.mistColor = new Color(0.66f, 0.55f, 0.64f);
                s.mistDensity = 0.05f;
                s.mistBase = WaterLevel;
                s.mistFalloff = 0.55f;
                s.mistNoise = 0.7f;
                s.mistNoiseScale = 0.07f;
                s.sunColor = new Color(0.95f, 0.5f, 0.28f);
                s.sunTightness = 3.5f;
                s.skyAmount = 0.5f;
                s.skyFalloff = 5f;
                s.lampScatter = 0.0035f;
            }, level.sun);
            air.lampReach = 0.6f;
            air.lampCore = 1.2f;

            // banks of mist out on the water, nearer and further, drifting
            var bank = B.MistMat("S_Mist", new Color(0.78f, 0.6f, 0.62f), 0.045f, 0f, 0.7f, 0.85f, 0.035f);
            bank.SetVector("_Drift", new Vector4(0.25f, 0f, 0.06f, 0f));
            var bankFar = B.MistMat("S_MistFar", new Color(0.86f, 0.62f, 0.56f), 0.03f, 0f, 0.7f, 0.8f, 0.02f);
            bankFar.SetVector("_Drift", new Vector4(0.4f, 0f, 0.1f, 0f));
            B.Volume(root, "Mist Near", new Vector3(-6f, WaterLevel + 1.3f, 20f), new Vector3(90f, 3.4f, 16f), bank);
            B.Volume(root, "Mist Mid", new Vector3(14f, WaterLevel + 2.2f, 42f), new Vector3(150f, 5.5f, 26f), bank);
            B.Volume(root, "Mist Far", new Vector3(0f, WaterLevel + 4f, 85f), new Vector3(280f, 10f, 50f), bankFar);
            B.Volume(root, "Mist Beach L", new Vector3(-24f, 0.9f, -2f), new Vector3(26f, 2.6f, 30f), bank);
            B.Volume(root, "Mist Beach R", new Vector3(25f, 0.9f, -4f), new Vector3(26f, 2.6f, 30f), bank);
            B.Motes(root, "Spray", new Vector3(0f, 0.9f, 3f), new Vector3(26f, 2.2f, 12f), 110, new Color(1f, 0.74f, 0.55f, 0.75f), 0.008f, 0.024f);

            B.GlobalVolume(lights, "Global Volume", "Shore", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.95f);
                bloom.threshold.Override(0.9f);
                bloom.scatter.Override(0.8f);
                bloom.highQualityFiltering.Override(true);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.3f);
                color.contrast.Override(12f);
                color.saturation.Override(8f);
                B.Fx<WhiteBalance>(p).temperature.Override(-4f);
                var split = B.Fx<SplitToning>(p);
                split.shadows.Override(B.Hex("4C5A9A"));
                split.highlights.Override(B.Hex("D0A07C"));
                split.balance.Override(0f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.34f);
                vig.smoothness.Override(0.55f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Medium1);
                grain.intensity.Override(0.22f);
            });
            B.Probe(lights, "Probe", new Vector3(0f, 2f, 0f), new Vector3(60f, 12f, 40f));

            // ---- the writing
            const float boardZ = 4.6f;
            var anchor = B.Group(root, "Sand Writing", new Vector3(0f, SandY(boardZ) + 0.02f, boardZ));
            anchor.localRotation = Quaternion.Euler(90f + SlopeDegrees, 0f, 0f);   // +Y runs toward the sea, +Z into the sand
            var board = anchor.gameObject.AddComponent<ShoreBoard>();
            var hit = anchor.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 0f, -0.1f);
            hit.size = new Vector3(3.4f, 2.2f, 0.3f);
            hit.isTrigger = true;
            var it = anchor.gameObject.AddComponent<Interactable>();
            it.verb = "Read";
            it.label = "the sand";
            it.range = 3.4f;
            it.available = false;
            level.writing = it;
            level.board = board;

            // what can be made out before she kneels: a line, half gone already
            var teaser = B.Text(anchor, "Teaser", "we were ——— here in ———", new Vector3(0f, 0.05f, -0.004f), Vector3.zero, 1.7f,
                new Color(0.16f, 0.11f, 0.08f, 0.8f), FontKind.SansItalic, 3.2f, 0.5f);
            board.teaser = teaser.gameObject;

            var foamMat = B.Custom("S_Foam", "CleanInstall/Foam");
            foamMat.SetColor("_Color", B.Hex("F2F6FF"));
            foamMat.SetColor("_Water", B.Hex("A9CBD4"));
            foamMat.SetFloat("_Scale", 8f);
            var foam = B.Quad(anchor, "Foam Sheet", new Vector3(0f, 3f, -0.03f), new Vector2(5.2f, 3.6f), foamMat);
            foam.GetComponent<Renderer>().enabled = false;
            board.foam = foam.transform;
            board.foamRenderer = foam.GetComponent<Renderer>();

            var view = B.Point(root, "Board View", new Vector3(0f, 2.75f, 2.7f));
            view.LookAt(new Vector3(0f, SandY(boardZ), boardZ + 0.1f));
            level.boardView = view;
            level.writingPoint = B.Point(root, "Writing Point", new Vector3(0f, 0f, 3.2f));
            level.deepLights = new Renderer[0];

            level.spawn = B.Point(root, "Spawn", new Vector3(0f, 0f, -12f), 0f);
            B.MarkStatic(env);
            GameObjectUtility.SetStaticEditorFlags(sea, 0);
            var player = B.PlacePlayer(level.spawn.position, 0f);
            player.transform.SetAsFirstSibling();
            Shape.End();
            B.SaveScene(scene, "Shore");
            return "Shore built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers";
        }

        /// <summary>A flat grid in the XZ plane, dense enough for the water shader to bend.</summary>
        static Mesh GridMesh(string name, int cells, float width, float length)
        {
            B.EnsureDir("Assets/Meshes");
            string path = "Assets/Meshes/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = name };
            int n = cells + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)cells, v = z / (float)cells;
                    verts[z * n + x] = new Vector3((u - 0.5f) * width, 0f, (v - 0.5f) * length);
                    uvs[z * n + x] = new Vector2(u, v);
                }
            var tris = new int[cells * cells * 6];
            int t = 0;
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                {
                    int i = z * n + x;
                    tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                    tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
                }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(width, 4f, length));
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
