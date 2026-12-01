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

        public static string Build()
        {
            var scene = B.NewScene();

            var sand = B.Lit("S_Sand", B.Hex("C9AE8C"), 0.12f);
            var wetSand = B.Lit("S_WetSand", B.Hex("A68E73"), 0.55f);
            var rock = B.Lit("S_Rock", B.Hex("3C3A44"), 0.3f);
            var wood = B.Lit("S_Driftwood", B.Hex("8C7B6B"), 0.15f);
            var print = B.Lit("S_Footprint", B.Hex("8E7860"), 0.1f);

            var sky = B.Custom("Sky_Shore", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("131A3D"));
            sky.SetColor("_Horizon", B.Hex("F0A07E"));
            sky.SetColor("_Bottom", B.Hex("1B2946"));
            sky.SetFloat("_Exponent", 0.42f);
            sky.SetVector("_SunDir", new Vector4(0f, 0.035f, 1f, 0f));
            sky.SetColor("_SunColor", B.Hex("FFC79A"));
            sky.SetFloat("_SunGlow", 9f);
            sky.SetFloat("_SunStrength", 0.9f);
            sky.SetFloat("_Stars", 0.7f);
            B.Environment(B.Hex("4A5E9C"), B.Hex("5E5C88"), B.Hex("2C2D44"), sky, true, B.Hex("746F96"), 0.0085f);

            var root = new GameObject("Shore").transform;
            var level = root.gameObject.AddComponent<ShoreLevel>();
            level.music = "mus_shore";
            level.ambience = "amb_ocean";
            level.surface = "sand";

            var env = B.Group(root, "Environment");
            var lights = B.Group(root, "Lighting");

            // ---- sand: a flat upper beach and a wet slope running down into the water
            B.Box(env, "Upper Beach", new Vector3(0f, -0.5f, -14f), new Vector3(160f, 1f, 32f), sand);
            var slope = B.Box(env, "Wet Slope", new Vector3(0f, -1.5452f, 16.929f), new Vector3(160f, 1f, 30f), wetSand, true, true, new Vector3(SlopeDegrees, 0f, 0f));

            // dunes behind and beside, to hold the eye in
            var rng = new System.Random(52);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f;
                float x = Mathf.Lerp(-46f, 46f, a) + (float)rng.NextDouble() * 4f;
                float z = -19f - (float)rng.NextDouble() * 9f;
                float s = 9f + (float)rng.NextDouble() * 9f;
                B.Ball(env, "Dune " + i, new Vector3(x, -0.6f, z), new Vector3(s * 1.6f, 2.2f + (float)rng.NextDouble() * 2.4f, s), sand, false, false);
            }
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                    B.Ball(env, "Side Dune", new Vector3(side * (24f + i * 5f), -0.7f, -12f + i * 4f), new Vector3(14f, 3f + i * 0.5f, 12f), sand, false, false);

            // rocks and driftwood near the waterline
            float[] rx = { -9.5f, -7.8f, -11.2f, 8.4f, 10.6f, 12.1f, -14f, 15f };
            float[] rz = { 6.2f, 7.6f, 8.4f, 6.8f, 8.1f, 5.6f, 9.5f, 9f };
            for (int i = 0; i < rx.Length; i++)
            {
                float s = 0.7f + (float)rng.NextDouble() * 1.3f;
                B.Ball(env, "Rock " + i, new Vector3(rx[i], SandY(rz[i]) + s * 0.12f, rz[i]), new Vector3(s * 1.3f, s * 0.7f, s), rock, true, true);
            }
            B.Prim(PrimitiveType.Capsule, env, "Driftwood", new Vector3(5.2f, 0.09f, 0.6f), new Vector3(0.2f, 1.3f, 0.2f), wood, true, true, new Vector3(88f, 34f, 0f));
            B.Prim(PrimitiveType.Capsule, env, "Driftwood Branch", new Vector3(5.7f, 0.2f, 0.9f), new Vector3(0.09f, 0.5f, 0.09f), wood, false, true, new Vector3(50f, -20f, 0f));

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

            // ---- light: the sun is just under the horizon over the water
            level.sun = B.Sun(lights, "Low Sun", new Vector3(9f, 180f, 0f), B.Hex("FFB08A"), 1.35f, true);
            level.deepGlow = B.PointLight(lights, "Deep Glow", new Vector3(0f, 2.5f, 24f), B.Hex("59D8FF"), 0f, 46f);
            B.PointLight(lights, "Sand Fill", new Vector3(0f, 3.4f, 2.6f), B.Hex("9FB0F0"), 1.5f, 16f);
            B.GlobalVolume(lights, "Global Volume", "Shore", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.8f);
                bloom.threshold.Override(0.95f);
                bloom.scatter.Override(0.78f);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.35f);
                color.contrast.Override(10f);
                color.saturation.Override(6f);
                B.Fx<WhiteBalance>(p).temperature.Override(-4f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.32f);
                vig.smoothness.Override(0.55f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Medium1);
                grain.intensity.Override(0.2f);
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
