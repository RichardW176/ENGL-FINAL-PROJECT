// Builds Assets/Scenes/Home.unity: the kitchen memory.
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Home
    {
        static Material floor, wall, ceiling, tile, cabinet, counter, metal, potMat, fridge, cloth, curtain, windowGlow, table, chair, rug,
            presence, bowl, board, bulb, frame, shaftMat, boards;

        /// <summary>Where the low sun stands in the window, and what it is aimed at across the room.</summary>
        static readonly Vector3 SunFrom = new Vector3(-2.4f, 2.0f, 3.25f), SunAt = new Vector3(0.6f, 0.2f, -1.2f);

        public static string Build()
        {
            var scene = B.NewScene();
            Shape.Begin("Home");
            Materials();

            var sky = B.Custom("Sky_Home", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("3A456B"));
            sky.SetColor("_Horizon", B.Hex("FFB877"));
            sky.SetColor("_Bottom", B.Hex("5A3B2E"));
            sky.SetFloat("_Exponent", 0.6f);
            sky.SetVector("_SunDir", new Vector4(-0.4f, 0.15f, 0.9f, 0f));
            sky.SetColor("_SunColor", B.Hex("FFD9A0"));
            sky.SetFloat("_SunGlow", 5f);
            sky.SetFloat("_SunStrength", 0.6f);
            // warm light, cooler shade: the fill comes from the sky side of the room
            B.Environment(B.Hex("5A5560"), B.Hex("4A3F3A"), B.Hex("2A211C"), sky);

            var root = new GameObject("Home").transform;
            var level = root.gameObject.AddComponent<HomeLevel>();
            level.music = "mus_home";
            level.ambience = "amb_kitchen";
            level.surface = "wood";

            var env = B.Group(root, "Environment");
            var lights = B.Group(root, "Lighting");
            Room(env);
            Furniture(env, level);

            // light: low sun through the window, a pendant over the table, a soft fill
            var warm = new List<Light>();
            var sun = B.SpotLight(lights, "Window Sun", SunFrom, Vector3.zero, B.Hex("FFB56B"), 15f, 11f, 96f, true);
            sun.transform.LookAt(SunAt);
            B.Scatter(sun, 0f);   // its light in the air is drawn by the shafts, not as a glow where Mama stands
            warm.Add(sun);
            warm.Add(B.PointLight(lights, "Pendant", new Vector3(-1.3f, 1.9f, -0.7f), B.Hex("FFD2A0"), 2.6f, 5.5f, true));
            warm.Add(B.Scatter(B.PointLight(lights, "Fill", new Vector3(1.0f, 2.0f, 0.2f), B.Hex("FFE8CF"), 0.9f, 7f), 0f));
            warm.Add(B.PointLight(lights, "Stove Light", new Vector3(0f, 1.85f, 3.0f), B.Hex("FFE0B0"), 1.2f, 3.5f));
            warm.Add(B.PointLight(lights, "Counter Light", new Vector3(3.15f, 1.55f, -0.1f), B.Hex("FFE6C8"), 1.2f, 3.6f));
            level.warmLights = warm.ToArray();
            SunShafts(root, sun);

            // the air is thick with late light: gold haze, and a glow round every lamp and every person
            var air = B.Air(lights, s =>
            {
                s.hazeColor = new Color(0.62f, 0.4f, 0.2f);
                s.hazeDensity = 0.05f;
                s.hazeMax = 0.42f;
                s.hazeStart = 0.6f;
                s.farColor = new Color(0.8f, 0.55f, 0.3f);
                s.farDensity = 0.004f;
                s.mistDensity = 0f;
                s.sunColor = new Color(0.55f, 0.32f, 0.12f);
                s.sunTightness = 5f;
                s.skyAmount = 0.5f;
                s.skyFalloff = 2f;
                s.lampScatter = 0.02f;
            }, null, SunFrom - SunAt);
            air.lampReach = 0.5f;
            air.lampCore = 0.16f;

            B.GlobalVolume(lights, "Global Volume", "Home", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.8f);
                bloom.threshold.Override(0.95f);
                bloom.scatter.Override(0.78f);
                bloom.highQualityFiltering.Override(true);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.1f);
                color.contrast.Override(14f);
                color.saturation.Override(8f);
                B.Fx<WhiteBalance>(p).temperature.Override(5f);
                var split = B.Fx<SplitToning>(p);
                split.shadows.Override(B.Hex("5C6E86"));
                split.highlights.Override(B.Hex("C8A27A"));
                split.balance.Override(10f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.34f);
                vig.smoothness.Override(0.55f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Medium1);
                grain.intensity.Override(0.24f);
            });
            B.Probe(lights, "Probe", new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3f, 7.2f));

            People(root, level);
            Ingredients(root, level);

            level.spawn = B.Point(root, "Spawn", new Vector3(0.7f, 0f, -2.9f), 0f);
            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawn.position, 0f);
            player.transform.SetAsFirstSibling();
            Shape.End();
            B.SaveScene(scene, "Home");
            return "Home built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers";
        }

        static void Materials()
        {
            // boards on the floor, plaster on the walls, small glazed tiles behind the counters
            floor = B.Surface("K_Floor", B.Hex("8B5E3C"), 0.42f, B.Pattern.Planks, new Vector2(1.7f, 0.15f), 0.005f, 0.5f, 0.3f, 0.07f, 0.004f, 0.4f, 3f, 0.12f);
            floor.SetColor("_Tint2", B.Hex("A4703F"));
            wall = B.Surface("K_Wall", B.Hex("EFE3C6"), 0.12f, B.Pattern.Plain, Vector2.one, 0f, 0f, 0f, 0f, 0f, 0.1f, 1.6f, 0.04f);
            ceiling = B.Surface("K_Ceiling", B.Hex("F5EDDA"), 0.08f, B.Pattern.Plain, Vector2.one, 0f, 0f, 0f, 0f, 0f, 0.06f, 1.2f, 0.02f);
            tile = B.Surface("K_Tile", B.Hex("F2EBDA"), 0.78f, B.Pattern.Panels, new Vector2(0.15f, 0.15f), 0.008f, 0.4f, 0.5f, 0.04f, 0.012f, 0.03f, 6f, 0.06f);
            tile.SetFloat("_RowShift", 0.5f);
            table = B.ObjectSpace(B.Surface("K_Table", B.Hex("7A4E2F"), 0.5f, B.Pattern.Planks, new Vector2(2.4f, 0.21f), 0.003f, 0.4f, 0.2f, 0.05f, 0.002f, 0.35f, 3f, 0.1f));
            table.SetColor("_Tint2", B.Hex("8C5A36"));
            boards = B.Surface("K_Boards", B.Hex("7C5333"), 0.3f, B.Pattern.Planks, new Vector2(2.2f, 0.13f), 0.006f, 0.55f, 0.35f, 0.06f, 0.003f, 0.35f, 3f, 0.08f);
            boards.SetColor("_Tint2", B.Hex("8E6039"));
            rug = B.Surface("K_Rug", B.Hex("A8553A"), 0.05f, B.Pattern.Panels, new Vector2(4f, 0.22f), 0.05f, 0.45f, 0f, 0.1f, 0f, 0.25f, 9f, 0.02f);

            cabinet = B.Lit("K_Cabinet", B.Hex("6F9686"), 0.42f);
            counter = B.Lit("K_Counter", B.Hex("5A3927"), 0.5f);
            metal = B.Lit("K_Metal", B.Hex("A3A8AC"), 0.62f, 0.8f);
            potMat = B.Lit("K_Pot", B.Hex("2C2F34"), 0.55f, 0.6f);
            fridge = B.Lit("K_Fridge", B.Hex("EEE6D6"), 0.62f);
            cloth = B.Lit("K_Cloth", B.Hex("C24F38"), 0.1f);
            curtain = B.Lit("K_Curtain", B.Hex("F0C568"), 0.1f, 0f, B.Hex("F0C568") * 0.3f);
            windowGlow = B.Glow("K_WindowGlow", B.Hex("FFC27A"), 3.6f);
            chair = B.Lit("K_Chair", B.Hex("5A3927"), 0.35f);
            bowl = B.Lit("K_Bowl", B.Hex("DCCBAC"), 0.5f);
            board = B.Lit("K_Board", B.Hex("A8794F"), 0.3f);
            bulb = B.Glow("K_Bulb", B.Hex("FFD9A0"), 4f);
            frame = B.Lit("K_Frame", B.Hex("3B2A1E"), 0.3f);
            presence = B.Custom("K_Presence", "CleanInstall/Presence");
            shaftMat = B.BeamMat("K_Shaft", new Color(1f, 0.74f, 0.44f) * 0.95f, 0.3f, 1f, 0.5f, 0.6f, 0.55f, 0.6f);
            shaftMat.SetVector("_Drift", new Vector4(0.02f, 0.012f, 0.015f, 0f));
        }

        /// <summary>Four shafts of sun, one for each pane of the window, lying along the window light's own direction.</summary>
        static void SunShafts(Transform parent, Light sun)
        {
            Vector3 travel = (SunAt - SunFrom).normalized;
            Vector3 up = -travel;
            Vector3 along = (Vector3.right - up * Vector3.Dot(Vector3.right, up)).normalized;   // across the window
            Vector3 across = Vector3.Cross(up, along).normalized;                               // up the window, more or less
            const float length = 6.4f;
            var pivot = B.Group(parent, "Sun Shafts", new Vector3(-2.3f, 1.78f, 3.5f) + travel * (length * 0.5f - 0.25f));
            pivot.localRotation = Quaternion.LookRotation(along, up);
            float kx = Mathf.Abs(Vector3.Dot(Vector3.up, across)), kz = Mathf.Abs(Vector3.Dot(Vector3.right, along));
            float sx = Mathf.Sign(Vector3.Dot(Vector3.up, across));
            foreach (float col in new[] { -0.34f, 0.34f })
                foreach (float row in new[] { -0.26f, 0.33f })
                    B.Volume(pivot, "Shaft", new Vector3(sx * row * kx, 0f, col * kz), new Vector3(0.5f * kx, length, 0.6f * kz), shaftMat, default, sun);
            B.Motes(parent, "Dust", new Vector3(-0.9f, 1.15f, 1.3f), new Vector3(3.2f, 1.9f, 4.2f), 160, new Color(1f, 0.82f, 0.55f, 0.9f), 0.006f, 0.02f);
        }

        static void Room(Transform env)
        {
            var r = B.Group(env, "Room");
            const float h = 3f;
            B.Box(r, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(8.4f, 0.2f, 7.6f), floor);
            B.Box(r, "Ceiling", new Vector3(0f, h + 0.1f, 0f), new Vector3(8.4f, 0.2f, 7.6f), ceiling, true, false);
            B.Box(r, "Wall Back", new Vector3(0f, h * 0.5f, 3.7f), new Vector3(8.4f, h, 0.2f), wall);
            B.Box(r, "Wall Front", new Vector3(0f, h * 0.5f, -3.7f), new Vector3(8.4f, h, 0.2f), wall);
            B.Box(r, "Wall Left", new Vector3(-4.1f, h * 0.5f, 0f), new Vector3(0.2f, h, 7.6f), wall);
            B.Box(r, "Wall Right", new Vector3(4.1f, h * 0.5f, 0f), new Vector3(0.2f, h, 7.6f), wall);
            // skirting, chair rail, a strip of tile behind the counters
            B.RBox(r, "Skirting Front", new Vector3(0f, 0.06f, -3.585f), new Vector3(8f, 0.12f, 0.03f), counter, false, false, radius: 0.008f);
            B.RBox(r, "Skirting Left", new Vector3(-3.985f, 0.06f, -1.1f), new Vector3(0.03f, 0.12f, 5f), counter, false, false, radius: 0.008f);
            B.RBox(r, "Skirting Right", new Vector3(3.985f, 0.06f, 2.9f), new Vector3(0.03f, 0.12f, 1.4f), counter, false, false, radius: 0.008f);
            B.RBox(r, "Rail Front", new Vector3(0f, 1.02f, -3.585f), new Vector3(8f, 0.06f, 0.03f), counter, false, false, radius: 0.01f);
            B.RBox(r, "Rail Left", new Vector3(-3.985f, 1.02f, -1.1f), new Vector3(0.03f, 0.06f, 5f), counter, false, false, radius: 0.01f);
            B.Box(r, "Tiles Back", new Vector3(-0.42f, 1.4f, 3.594f), new Vector3(6.96f, 0.9f, 0.012f), tile, false, false);
            // boards, not tiles, behind the ingredients: their labels are pale and need something darker behind them
            B.Box(r, "Boards Right", new Vector3(3.994f, 1.4f, -0.1f), new Vector3(0.012f, 0.9f, 4.44f), boards, false, false);
            B.Box(r, "Rug", new Vector3(-1.3f, 0.008f, -0.7f), new Vector3(2.9f, 0.016f, 2.2f), rug, false, false);

            // window over the left counter: all light, no view
            var w = B.Group(r, "Window", new Vector3(-2.3f, 1.78f, 3.58f));
            B.Box(w, "Glow", Vector3.zero, new Vector3(1.8f, 1.15f, 0.04f), windowGlow, false, false);
            B.RBox(w, "Frame T", new Vector3(0f, 0.6f, -0.02f), new Vector3(1.98f, 0.09f, 0.09f), fridge, false, false, radius: 0.015f);
            B.RBox(w, "Sill", new Vector3(0f, -0.61f, -0.06f), new Vector3(2.1f, 0.07f, 0.2f), fridge, false, false, radius: 0.02f);
            B.RBox(w, "Frame L", new Vector3(-0.94f, 0f, -0.02f), new Vector3(0.09f, 1.2f, 0.09f), fridge, false, false, radius: 0.015f);
            B.RBox(w, "Frame R", new Vector3(0.94f, 0f, -0.02f), new Vector3(0.09f, 1.2f, 0.09f), fridge, false, false, radius: 0.015f);
            B.RBox(w, "Mullion V", new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, 1.15f, 0.05f), fridge, false, false, radius: 0.008f);
            B.RBox(w, "Mullion H", new Vector3(0f, 0.05f, -0.02f), new Vector3(1.8f, 0.04f, 0.05f), fridge, false, false, radius: 0.008f);
            // curtains: a few soft folds each side, gathered on a rod
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (0.66f + i * 0.075f);
                    float sway = Mathf.Sin(i * 1.7f) * 0.012f;
                    var fold = B.Limb(w, "Curtain Fold", new Vector3(x, 0f, -0.1f + (i % 2) * 0.022f),
                        new[] { new Vector3(0f, 0.68f, 0f), new Vector3(sway, 0.1f, 0.004f), new Vector3(-sway, -0.62f, 0f) },
                        new[] { 0.036f, 0.044f, 0.05f }, curtain, 8, false);
                    fold.transform.localScale = new Vector3(1f, 1f, 0.6f);
                }
            B.Pipe(w, "Curtain Rod", new Vector3(0f, 0.72f, -0.1f), new[] { new Vector3(-1.08f, 0f, 0f), new Vector3(1.08f, 0f, 0f) }, 0.014f, counter, 8, false);
            foreach (float x in new[] { -1.08f, 1.08f }) B.Orb(w, "Rod End", new Vector3(x, 0.72f, -0.1f), Vector3.one * 0.05f, counter, false);
            // a plant on the sill, catching the light
            var potted = B.Group(w, "Sill Plant", new Vector3(0.52f, -0.575f, -0.09f));
            B.Turned(potted, "Pot", Vector3.zero, new[] { B.P(0f, 0f), B.P(0.045f, 0f), B.P(0.045f, 0f), B.P(0.06f, 0.09f), B.P(0.066f, 0.09f), B.P(0.066f, 0.105f), B.P(0f, 0.105f) }, cloth, 16, false);
            var leaf = B.Lit("K_Leaf", B.Hex("5E8C4A"), 0.35f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad, reach = 0.05f + (i % 3) * 0.02f;
                var stem = B.Limb(potted, "Leaf", new Vector3(0f, 0.1f, 0f),
                    Shape.Smooth(new[] { Vector3.zero, new Vector3(Mathf.Cos(a) * reach * 0.4f, 0.1f, Mathf.Sin(a) * reach * 0.4f), new Vector3(Mathf.Cos(a) * reach, 0.16f + (i % 2) * 0.05f, Mathf.Sin(a) * reach) }, 3),
                    new[] { 0.008f, 0.014f, 0.018f, 0.02f, 0.016f, 0.01f, 0.003f }, leaf, 6, false);
                stem.transform.localScale = new Vector3(1f, 1f, 1f);
            }

            // a door she will not be going through, and the family on the wall
            var door = B.Group(r, "Door", new Vector3(-2.2f, 1.05f, -3.59f));
            B.RBox(door, "Leaf", Vector3.zero, new Vector3(0.95f, 2.1f, 0.05f), cabinet, false, false, radius: 0.012f);
            B.RBox(door, "Panel Top", new Vector3(0f, 0.48f, 0.028f), new Vector3(0.68f, 0.86f, 0.012f), cabinet, false, false, radius: 0.006f);
            B.RBox(door, "Panel Bottom", new Vector3(0f, -0.5f, 0.028f), new Vector3(0.68f, 0.82f, 0.012f), cabinet, false, false, radius: 0.006f);
            B.RBox(door, "Architrave L", new Vector3(-0.52f, 0.02f, 0.01f), new Vector3(0.08f, 2.18f, 0.05f), fridge, false, false, radius: 0.012f);
            B.RBox(door, "Architrave R", new Vector3(0.52f, 0.02f, 0.01f), new Vector3(0.08f, 2.18f, 0.05f), fridge, false, false, radius: 0.012f);
            B.RBox(door, "Architrave T", new Vector3(0f, 1.1f, 0.01f), new Vector3(1.12f, 0.08f, 0.05f), fridge, false, false, radius: 0.012f);
            B.Turned(door, "Knob", new Vector3(0.36f, -0.03f, 0.03f), new[] { B.P(0f, 0f), B.P(0.014f, 0f), B.P(0.014f, 0.03f), B.P(0.034f, 0.045f), B.P(0.034f, 0.06f), B.P(0.02f, 0.072f), B.P(0f, 0.074f) }, metal, 16, false, new Vector3(90f, 0f, 0f));
            float[] fx = { 0.5f, 1.25f, 2.05f };
            float[] fw = { 0.42f, 0.56f, 0.38f };
            string[] tones = { "C98B5E", "8A5A3C", "E0A66F" };
            for (int i = 0; i < 3; i++)
            {
                float y = 1.75f + (i % 2) * 0.12f;
                B.Slab(r, "Photo Frame " + i, new Vector3(fx[i], y, -3.582f), new Vector2(fw[i], fw[i] * 1.2f), 0.03f, 0.02f, frame, false, false);
                B.Slab(r, "Photo " + i, new Vector3(fx[i], y, -3.564f), new Vector2(fw[i] - 0.09f, fw[i] * 1.2f - 0.09f), 0.008f, 0.01f, B.Lit("K_Photo" + i, B.Hex(tones[i]), 0.2f), false, false);
                // the people in it: a head and shoulders, no more than that
                var who = B.Lit("K_PhotoFigure", B.Hex("4A2F20"), 0.15f);
                B.Slab(r, "Sitter " + i, new Vector3(fx[i], y - fw[i] * 0.22f, -3.558f), new Vector2(fw[i] * 0.42f, fw[i] * 0.4f), 0.004f, fw[i] * 0.16f, who, false, false);
                B.Slab(r, "Sitter Head " + i, new Vector3(fx[i], y + fw[i] * 0.12f, -3.558f), new Vector2(fw[i] * 0.22f, fw[i] * 0.26f), 0.004f, fw[i] * 0.11f, who, false, false);
            }
            // clock
            var clock = B.Group(r, "Clock", new Vector3(3.975f, 2.2f, -2.9f));
            clock.localRotation = Quaternion.Euler(0f, 0f, 90f);   // its face looks along -X, into the room
            B.Turned(clock, "Case", Vector3.zero, new[] { B.P(0f, 0f), B.P(0.2f, 0f), B.P(0.22f, 0.01f), B.P(0.22f, 0.03f), B.P(0.2f, 0.04f), B.P(0.19f, 0.03f), B.P(0.19f, 0.03f), B.P(0f, 0.03f) }, frame, 32, false);
            B.Turned(clock, "Face", new Vector3(0f, 0.031f, 0f), new[] { B.P(0f, 0f), B.P(0.19f, 0f), B.P(0.19f, 0f), B.P(0f, 0.002f) }, fridge, 32, false);
            B.Box(r, "Clock Hand A", new Vector3(3.938f, 2.26f, -2.9f), new Vector3(0.006f, 0.13f, 0.014f), frame, false, false);
            B.Box(r, "Clock Hand B", new Vector3(3.938f, 2.2f, -2.85f), new Vector3(0.006f, 0.014f, 0.1f), frame, false, false);
        }

        /// <summary>A run of base cabinets: the carcass, a recessed plinth, and a door front with a knob for each bay.</summary>
        static void Cabinets(Transform parent, string name, Vector3 center, Vector3 size, bool alongZ, int bays, float frontSign)
        {
            B.Box(parent, name, center, size, cabinet);
            float run = alongZ ? size.z : size.x;
            for (int i = 0; i < bays; i++)
            {
                float t = (i + 0.5f) / bays - 0.5f;
                Vector3 offset = alongZ ? new Vector3(frontSign * (size.x * 0.5f + 0.008f), 0.02f, t * run) : new Vector3(t * run, 0.02f, frontSign * (size.z * 0.5f + 0.008f));
                Vector3 doorSize = alongZ ? new Vector3(0.016f, size.y - 0.14f, run / bays - 0.04f) : new Vector3(run / bays - 0.04f, size.y - 0.14f, 0.016f);
                B.RBox(parent, name + " Door", center + offset, doorSize, cabinet, false, false, radius: 0.006f);
                Vector3 knob = alongZ ? new Vector3(frontSign * (size.x * 0.5f + 0.03f), size.y * 0.5f - 0.2f, t * run) : new Vector3(t * run, size.y * 0.5f - 0.2f, frontSign * (size.z * 0.5f + 0.03f));
                B.Orb(parent, "Knob", center + knob, Vector3.one * 0.04f, metal, false);
            }
        }

        static void Furniture(Transform env, HomeLevel level)
        {
            var f = B.Group(env, "Furniture");

            // back run: counter and sink under the window, stove, counter
            Cabinets(f, "Cabinet Back L", new Vector3(-2.33f, 0.45f, 3.28f), new Vector3(3.14f, 0.9f, 0.64f), false, 4, -1f);
            B.RBox(f, "Top Back L", new Vector3(-2.33f, 0.925f, 3.26f), new Vector3(3.18f, 0.05f, 0.7f), counter, false, radius: 0.012f);
            Cabinets(f, "Cabinet Back R", new Vector3(1.5f, 0.45f, 3.28f), new Vector3(1.5f, 0.9f, 0.64f), false, 2, -1f);
            B.RBox(f, "Top Back R", new Vector3(1.5f, 0.925f, 3.26f), new Vector3(1.54f, 0.05f, 0.7f), counter, false, radius: 0.012f);
            B.RBox(f, "Upper Cabinet R", new Vector3(1.5f, 2.2f, 3.4f), new Vector3(1.5f, 0.75f, 0.4f), cabinet, false, radius: 0.012f);
            B.RBox(f, "Upper Door A", new Vector3(1.14f, 2.2f, 3.19f), new Vector3(0.68f, 0.68f, 0.016f), cabinet, false, false, radius: 0.006f);
            B.RBox(f, "Upper Door B", new Vector3(1.86f, 2.2f, 3.19f), new Vector3(0.68f, 0.68f, 0.016f), cabinet, false, false, radius: 0.006f);
            // a narrow one in the corner: it has to stop short of the window's curtain rod
            B.RBox(f, "Upper Cabinet L", new Vector3(-3.73f, 2.2f, 3.4f), new Vector3(0.5f, 0.75f, 0.4f), cabinet, false, radius: 0.012f);
            B.RBox(f, "Upper Door C", new Vector3(-3.73f, 2.2f, 3.19f), new Vector3(0.43f, 0.68f, 0.016f), cabinet, false, false, radius: 0.006f);
            // sink, with the tap standing on its rim in front of the window sill (not up through it)
            B.RBox(f, "Sink Rim", new Vector3(-2.9f, 0.952f, 3.19f), new Vector3(0.72f, 0.012f, 0.46f), metal, false, false, radius: 0.005f);
            B.RBox(f, "Sink Basin", new Vector3(-2.9f, 0.956f, 3.17f), new Vector3(0.62f, 0.008f, 0.34f), potMat, false, false, radius: 0.004f);
            B.Pipe(f, "Tap", new Vector3(-2.9f, 0.95f, 3.385f), Shape.Smooth(new[] { Vector3.zero, new Vector3(0f, 0.24f, 0f), new Vector3(0f, 0.32f, -0.07f), new Vector3(0f, 0.3f, -0.17f), new Vector3(0f, 0.24f, -0.2f) }, 5), 0.014f, metal, 8, false);
            B.Orb(f, "Tap Handle", new Vector3(-2.78f, 0.99f, 3.385f), new Vector3(0.05f, 0.03f, 0.03f), metal, false);

            var stove = B.Group(f, "Stove", new Vector3(0f, 0f, 3.26f));
            B.RBox(stove, "Body", new Vector3(0f, 0.46f, 0f), new Vector3(1.28f, 0.92f, 0.68f), metal, radius: 0.02f);
            B.Slab(stove, "Oven Door", new Vector3(0f, 0.42f, -0.345f), new Vector2(1.06f, 0.56f), 0.02f, 0.03f, potMat, false, false);
            B.Slab(stove, "Oven Window", new Vector3(0f, 0.44f, -0.357f), new Vector2(0.74f, 0.3f), 0.006f, 0.03f, B.Lit("K_OvenGlass", B.Hex("120B08"), 0.85f, 0f, B.Hex("FF8A3C") * 0.25f), false, false);
            B.Pipe(stove, "Handle", new Vector3(0f, 0.74f, -0.39f), new[] { new Vector3(-0.47f, 0f, 0f), new Vector3(0.47f, 0f, 0f) }, 0.014f, metal, 8, false);
            B.RBox(stove, "Back Panel", new Vector3(0f, 1.02f, 0.3f), new Vector3(1.28f, 0.2f, 0.06f), metal, false, radius: 0.015f);
            for (int i = 0; i < 4; i++)
                B.Turned(stove, "Dial", new Vector3(-0.42f + i * 0.28f, 1.02f, 0.268f), new[] { B.P(0f, 0f), B.P(0.03f, 0f), B.P(0.03f, 0f), B.P(0.026f, 0.024f), B.P(0f, 0.026f) }, potMat, 14, false, new Vector3(-90f, 0f, 0f));
            foreach (var p in new[] { new Vector2(-0.32f, -0.14f), new Vector2(0.32f, -0.14f), new Vector2(-0.32f, 0.16f), new Vector2(0.32f, 0.16f) })
            {
                B.Turned(stove, "Burner", new Vector3(p.x, 0.921f, p.y), new[] { B.P(0f, 0f), B.P(0.13f, 0f), B.P(0.13f, 0f), B.P(0.13f, 0.008f), B.P(0f, 0.008f) }, potMat, 20, false);
                B.Ring(stove, "Burner Ring", new Vector3(p.x, 0.932f, p.y), 0.085f, 0.007f, potMat);
                B.Ring(stove, "Burner Ring", new Vector3(p.x, 0.932f, p.y), 0.05f, 0.006f, potMat);
            }
            // hood: a canopy that narrows up to the flue
            B.RBox(f, "Hood", new Vector3(0f, 2.07f, 3.35f), new Vector3(1.3f, 0.2f, 0.52f), metal, false, radius: 0.035f);
            B.RBox(f, "Hood Flue", new Vector3(0f, 2.58f, 3.46f), new Vector3(0.44f, 0.84f, 0.28f), metal, false, radius: 0.02f);
            B.Slab(f, "Hood Light", new Vector3(0f, 1.965f, 3.3f), new Vector2(0.8f, 0.2f), 0.01f, 0.04f, bulb, false, false, new Vector3(90f, 0f, 0f));

            // the pot: a heavy round one, with loop handles and a wooden spoon
            var pot = B.Group(f, "Pot", new Vector3(-0.05f, 0.935f, 3.2f));
            B.Turned(pot, "Body", Vector3.zero, Shape.Smooth(new[]
            {
                B.P(0f, 0f), B.P(0.2f, 0f), B.P(0.265f, 0.05f), B.P(0.285f, 0.2f), B.P(0.28f, 0.33f), B.P(0.295f, 0.345f), B.P(0.295f, 0.345f),
                B.P(0.27f, 0.345f), B.P(0.27f, 0.345f), B.P(0.262f, 0.2f), B.P(0.245f, 0.06f), B.P(0f, 0.03f),
            }, 3), potMat, 32);
            var simmer = B.Turned(pot, "Simmer", new Vector3(0f, 0.3f, 0f), new[] { B.P(0f, 0f), B.P(0.265f, 0f), B.P(0.265f, 0f), B.P(0f, 0.004f) },
                B.Lit("K_Simmer", B.Hex("6A3A1C"), 0.7f, 0f, B.Hex("C8642A") * 0.9f), 24, false);
            foreach (float side in new[] { -1f, 1f })
                B.Pipe(pot, "Handle", new Vector3(side * 0.29f, 0.27f, 0f),
                    Shape.Smooth(new[] { new Vector3(0f, 0f, -0.06f), new Vector3(side * 0.06f, 0f, -0.045f), new Vector3(side * 0.075f, 0f, 0f), new Vector3(side * 0.06f, 0f, 0.045f), new Vector3(0f, 0f, 0.06f) }, 4), 0.013f, metal, 8, false);
            B.Limb(pot, "Spoon", new Vector3(0.12f, 0.3f, -0.05f), new[] { new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(0f, 0.3f, 0f) }, new[] { 0.03f, 0.012f, 0.013f }, B.Lit("K_Spoon", B.Hex("B78A56"), 0.3f), 8, false, new Vector3(20f, 0f, -26f));
            level.pot = B.Point(pot, "Pot Mouth", new Vector3(0f, 0.42f, 0f));
            level.simmer = simmer.GetComponent<Renderer>();
            level.potLight = B.PointLight(pot, "Pot Light", new Vector3(0f, 0.7f, -0.1f), B.Hex("FFA65A"), 0.8f, 2.6f);
            level.steam = B.Puffs(pot, "Steam", new Vector3(0f, 0.4f, 0f), B.ParticleMat("K_Steam", new Color(1f, 0.95f, 0.88f, 0.2f), false), 3f, 3.4f, 0.55f, 0.32f, 0.16f, new Color(1f, 0.96f, 0.9f, 0.5f));

            // things on the back counters
            var radio = B.Group(f, "Radio", new Vector3(1.75f, 0.95f, 3.3f));
            var radioMat = B.Lit("K_Radio", B.Hex("B5533B"), 0.5f);
            B.RBox(radio, "Body", new Vector3(0f, 0.115f, 0f), new Vector3(0.38f, 0.23f, 0.13f), radioMat, false, radius: 0.04f);
            B.Turned(radio, "Speaker", new Vector3(-0.08f, 0.115f, -0.066f), new[] { B.P(0f, 0f), B.P(0.075f, 0f), B.P(0.075f, 0f), B.P(0.07f, 0.006f), B.P(0f, 0.004f) }, potMat, 20, false, new Vector3(-90f, 0f, 0f));
            B.Ring(radio, "Speaker Rim", new Vector3(-0.08f, 0.115f, -0.068f), 0.076f, 0.006f, metal, false, new Vector3(90f, 0f, 0f));
            B.Slab(radio, "Dial", new Vector3(0.1f, 0.145f, -0.067f), new Vector2(0.11f, 0.05f), 0.004f, 0.012f, bulb, false, false);
            foreach (float x in new[] { 0.07f, 0.13f })
                B.Turned(radio, "Knob", new Vector3(x, 0.075f, -0.065f), new[] { B.P(0f, 0f), B.P(0.016f, 0f), B.P(0.016f, 0f), B.P(0.014f, 0.014f), B.P(0f, 0.015f) }, metal, 12, false, new Vector3(-90f, 0f, 0f));
            B.Pipe(radio, "Antenna", new Vector3(0.15f, 0.22f, 0.03f), new[] { Vector3.zero, new Vector3(0.1f, 0.42f, 0f) }, 0.004f, metal, 6, false);
            B.RBox(f, "Towel", new Vector3(0.95f, 0.7f, 2.932f), new Vector3(0.26f, 0.4f, 0.02f), cloth, false, false, radius: 0.01f);
            B.Pipe(f, "Towel Rail", new Vector3(0.95f, 0.885f, 2.925f), new[] { new Vector3(-0.17f, 0f, 0f), new Vector3(0.17f, 0f, 0f) }, 0.008f, metal, 6, false);
            B.Slab(f, "Cutting Board", new Vector3(-1.6f, 0.962f, 3.15f), new Vector2(0.5f, 0.32f), 0.025f, 0.04f, board, false, false, new Vector3(90f, 0f, 0f));
            B.RBox(f, "Knife Blade", new Vector3(-1.22f, 0.966f, 3.13f), new Vector3(0.028f, 0.004f, 0.17f), metal, false, false, new Vector3(0f, 20f, 0f), 0.0015f);
            B.Limb(f, "Knife Handle", new Vector3(-1.255f, 0.972f, 3.035f), new[] { new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, -0.05f) }, new[] { 0.011f, 0.013f }, frame, 8, false, new Vector3(0f, 20f, 0f));

            // fridge on the left wall
            B.RBox(f, "Fridge", new Vector3(-3.58f, 0.98f, 1.5f), new Vector3(0.82f, 1.96f, 0.8f), fridge, radius: 0.05f);
            B.Box(f, "Fridge Seam", new Vector3(-3.168f, 1.36f, 1.5f), new Vector3(0.006f, 0.012f, 0.76f), potMat, false, false);
            B.Pipe(f, "Fridge Handle Top", new Vector3(-3.14f, 1.62f, 1.18f), new[] { new Vector3(0f, -0.2f, 0f), new Vector3(0f, 0.2f, 0f) }, 0.014f, metal, 8, false);
            B.Pipe(f, "Fridge Handle Bottom", new Vector3(-3.14f, 1.02f, 1.18f), new[] { new Vector3(0f, -0.26f, 0f), new Vector3(0f, 0.26f, 0f) }, 0.014f, metal, 8, false);
            B.Slab(f, "Fridge Note", new Vector3(-3.166f, 1.62f, 1.62f), new Vector2(0.14f, 0.18f), 0.004f, 0.008f, B.Lit("K_Note", B.Hex("FFE9A8"), 0.1f), false, false, new Vector3(0f, 90f, 4f));
            B.Orb(f, "Fridge Magnet", new Vector3(-3.162f, 1.7f, 1.62f), new Vector3(0.012f, 0.028f, 0.028f), cloth, false);

            // right wall: the counter where the ingredients wait
            Cabinets(f, "Cabinet Right", new Vector3(3.68f, 0.45f, -0.1f), new Vector3(0.64f, 0.9f, 4.4f), true, 5, -1f);
            B.RBox(f, "Top Right", new Vector3(3.66f, 0.925f, -0.1f), new Vector3(0.7f, 0.05f, 4.44f), counter, false, radius: 0.012f);
            B.RBox(f, "Shelf", new Vector3(3.82f, 1.85f, -0.1f), new Vector3(0.3f, 0.04f, 3.4f), counter, false, radius: 0.01f);
            foreach (float z in new[] { -1.6f, 1.4f })
                B.RBox(f, "Shelf Bracket", new Vector3(3.9f, 1.77f, z), new Vector3(0.14f, 0.12f, 0.03f), frame, false, false, radius: 0.008f);
            B.Box(f, "Shelf Light", new Vector3(3.8f, 1.822f, -0.1f), new Vector3(0.04f, 0.012f, 3.2f), bulb, false, false);
            Vector2[][] jars =
            {
                new[] { B.P(0f, 0f), B.P(0.06f, 0f), B.P(0.072f, 0.02f), B.P(0.072f, 0.15f), B.P(0.05f, 0.19f), B.P(0.05f, 0.21f), B.P(0.058f, 0.21f), B.P(0.058f, 0.24f), B.P(0f, 0.245f) },
                new[] { B.P(0f, 0f), B.P(0.05f, 0f), B.P(0.085f, 0.07f), B.P(0.06f, 0.16f), B.P(0.04f, 0.2f), B.P(0.046f, 0.2f), B.P(0.046f, 0.225f), B.P(0f, 0.23f) },
                new[] { B.P(0f, 0f), B.P(0.066f, 0f), B.P(0.066f, 0f), B.P(0.066f, 0.2f), B.P(0.07f, 0.2f), B.P(0.07f, 0.235f), B.P(0f, 0.24f) },
            };
            for (int i = 0; i < 6; i++)
                B.Turned(f, "Jar " + i, new Vector3(3.82f, 1.87f, -1.5f + i * 0.56f), jars[i % 3], B.Lit("K_Jar" + (i % 3), B.Hex(new[] { "C7A46B", "8F5B3A", "D9C7A8" }[i % 3]), 0.6f), 18, false);

            // table, chairs, a pendant lamp
            var t = B.Group(f, "Table", new Vector3(-1.3f, 0f, -0.7f));
            B.Slab(t, "Top", new Vector3(0f, 0.76f, 0f), new Vector2(1.72f, 1.02f), 0.05f, 0.09f, table, true, true, new Vector3(90f, 0f, 0f));
            B.RBox(t, "Apron", new Vector3(0f, 0.685f, 0f), new Vector3(1.46f, 0.1f, 0.78f), table, false, radius: 0.01f);
            foreach (var p in new[] { new Vector2(-0.72f, -0.38f), new Vector2(0.72f, -0.38f), new Vector2(-0.72f, 0.38f), new Vector2(0.72f, 0.38f) })
                B.Limb(t, "Leg", new Vector3(p.x, 0f, p.y), new[] { new Vector3(0f, 0.01f, 0f), new Vector3(0f, 0.74f, 0f) }, new[] { 0.024f, 0.04f }, table, 10);
            // a fruit bowl
            var chairWood = chair;
            B.Turned(t, "Fruit Bowl", new Vector3(0.1f, 0.785f, 0.05f), Shape.Smooth(new[]
            {
                B.P(0f, 0f), B.P(0.07f, 0f), B.P(0.14f, 0.03f), B.P(0.185f, 0.075f), B.P(0.185f, 0.075f),
                B.P(0.172f, 0.075f), B.P(0.172f, 0.075f), B.P(0.13f, 0.036f), B.P(0.06f, 0.014f), B.P(0f, 0.012f),
            }, 3), bowl, 24, false);
            B.Orb(t, "Orange", new Vector3(0.05f, 0.86f, 0.02f), Vector3.one * 0.1f, B.Lit("K_Orange", B.Hex("E98A2B"), 0.4f));
            B.Orb(t, "Lemon", new Vector3(0.17f, 0.85f, 0.1f), new Vector3(0.1f, 0.082f, 0.082f), B.Lit("K_Lemon", B.Hex("E9CF4A"), 0.4f), true, new Vector3(0f, 30f, 0f));
            B.Orb(t, "Plum", new Vector3(0.12f, 0.855f, -0.07f), Vector3.one * 0.085f, B.Lit("K_Plum", B.Hex("6A3A5C"), 0.5f));
            Chair(f, new Vector3(-2.45f, 0f, -0.7f), 90f);
            Chair(f, new Vector3(-1.3f, 0f, 0.15f), 180f);
            Chair(f, new Vector3(-1.75f, 0f, -1.55f), 0f);
            // stool for the smallest cook
            var stool = B.Group(f, "Stool", new Vector3(-0.15f, 0f, -0.95f));
            B.Solid(B.Turned(stool, "Seat", Vector3.zero, new[] { B.P(0f, 0.34f), B.P(0.17f, 0.34f), B.P(0.185f, 0.36f), B.P(0.185f, 0.385f), B.P(0.17f, 0.4f), B.P(0f, 0.4f) }, chairWood, 24));
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                B.Limb(stool, "Leg", Vector3.zero, new[] { new Vector3(Mathf.Cos(a) * 0.17f, 0.01f, Mathf.Sin(a) * 0.17f), new Vector3(Mathf.Cos(a) * 0.1f, 0.35f, Mathf.Sin(a) * 0.1f) }, new[] { 0.016f, 0.022f }, chairWood, 8);
            }
            B.Blocker(stool, "Stool Blocker", new Vector3(0f, 0.2f, 0f), new Vector3(0.36f, 0.4f, 0.36f));
            // pendant: a cord, a shade with an inside, the bulb
            B.Pipe(f, "Lamp Cord", new Vector3(-1.3f, 2.2f, -0.7f), new[] { Vector3.zero, new Vector3(0f, 0.8f, 0f) }, 0.006f, frame, 6, false);
            B.Turned(f, "Lamp Shade", new Vector3(-1.3f, 1.98f, -0.7f), new[]
            {
                B.P(0.25f, 0f), B.P(0.262f, 0f), B.P(0.262f, 0f), B.P(0.215f, 0.1f), B.P(0.11f, 0.19f), B.P(0.03f, 0.225f), B.P(0.03f, 0.24f),
                B.P(0.018f, 0.24f), B.P(0.018f, 0.24f), B.P(0.018f, 0.215f), B.P(0.1f, 0.178f), B.P(0.2f, 0.094f), B.P(0.25f, 0f),
            }, cloth, 28, false);
            B.Orb(f, "Lamp Bulb", new Vector3(-1.3f, 2.0f, -0.7f), Vector3.one * 0.12f, bulb, false);
        }

        static void Chair(Transform parent, Vector3 pos, float yaw)
        {
            var c = B.Group(parent, "Chair", pos);
            c.localRotation = Quaternion.Euler(0f, yaw, 0f);
            B.Slab(c, "Seat", new Vector3(0f, 0.45f, 0f), new Vector2(0.44f, 0.44f), 0.045f, 0.07f, chair, true, true, new Vector3(90f, 0f, 0f));
            // back posts lean and run on up from the back legs; three curved rails between them
            foreach (float x in new[] { -0.19f, 0.19f })
            {
                B.Limb(c, "Back Post", Vector3.zero, new[] { new Vector3(x, 0.01f, -0.19f), new Vector3(x, 0.45f, -0.2f), new Vector3(x * 0.98f, 0.98f, -0.25f) }, new[] { 0.017f, 0.022f, 0.016f }, chair, 8);
                B.Limb(c, "Front Leg", Vector3.zero, new[] { new Vector3(x, 0.01f, 0.19f), new Vector3(x, 0.44f, 0.19f) }, new[] { 0.016f, 0.022f }, chair, 8);
            }
            for (int i = 0; i < 3; i++)
            {
                float y = 0.62f + i * 0.14f, z = -0.215f - i * 0.013f;
                B.Pipe(c, "Rail", Vector3.zero, Shape.Smooth(new[] { new Vector3(-0.19f, y, z), new Vector3(0f, y, z - 0.03f), new Vector3(0.19f, y, z) }, 4), i == 2 ? 0.02f : 0.012f, chair, 8);
            }
            B.Pipe(c, "Stretcher", Vector3.zero, new[] { new Vector3(-0.19f, 0.2f, 0.19f), new Vector3(0.19f, 0.2f, 0.19f) }, 0.01f, chair, 6);
        }

        // ------------------------------------------------------------------ people
        static void People(Transform root, HomeLevel level)
        {
            var group = B.Group(root, "Family");
            var list = new List<Relative>();
            // What each of them says is a passage from the course readings, retold in the game's own words, with
            // one cooking cue added so that the ingredient can be told from the line. The cue is the only part that
            // is not from a reading: none of them has a recipe in it. The recipe itself stands for the Text in
            // Ishmael Reed's Mumbo Jumbo as Alondra Nelson tells it ("Future Texts", pp. 6-8): a culture that "jes
            // grew", passed from carrier to carrier, whose one written copy has been destroyed.

            // Grandma Pearl: PaPa LaBas at the end of Mumbo Jumbo. The Text is destroyed; he does not despair; they will
            // make their own, and a younger generation will finish it (Nelson, pp. 7-8).
            list.Add(Person(group, level, 0, "Grandma Pearl", "grandma", "flour", "FFB04A", new Vector3(0.95f, 0f, 2.45f), 200f, 1.5f, 0.52f, false,
                "The one book this was ever written in is gone, baby. So we make our own, and you young ones finish it. Start with my [[flour]]: stir it in the oil till white turns the colour of an old penny.",
                "<b>Flour.</b> There it is. That's page one of ours.",
                "…It was written down somewhere once. I had the word right here."));
            // Mama: the narrator's mother in Thaddeus Howze, "Bludgeon" (p. 43), whose saying is that asking pardon
            // afterwards beats asking leave first; said in a kitchen because of Angela Davis, as Musser reads her
            // (pp. 27-28): home was the one place out of the overseer's sight where freedom could be practised.
            list.Add(Person(group, level, 1, "Mama", "mama", "trinity", "FF7F6E", new Vector3(-2.2f, 0f, 2.45f), 150f, 1.62f, 0.44f, false,
                "In this kitchen nobody is watching my hands. And my mama always said: do it first, say sorry after if you must. So. Three, always, chopped on one board: [[onion, celery, bell pepper]]. I never asked.",
                "<b>Onion, celery, bell pepper.</b> All three. And you didn't ask anybody either.",
                "Three of them. There were three, and I can't—"));
            // Aunt Vee: "jes grew" itself. A culture that lives in gesture, music and language and crosses places and
            // generations from carrier to carrier, its words held captive by the Order (Nelson, p. 7).
            list.Add(Person(group, level, 2, "Aunt Vee", "vee", "okra", "F29AD8", new Vector3(-2.45f, 0f, -0.7f), 90f, 1.22f, 0.44f, true,
                "Nobody handed this down on paper. It jes grew: hand to hand, mouth to mouth, over the water and down to me. Same as my [[okra]]. Little green pods, and a name they never managed to lock up.",
                "<b>Okra.</b> Say it with me. Now you're a carrier too.",
                "It had a name. It came all that way with a name."));
            // Uncle Ray: the Reverend Justin Jasper in Derrick Bell, "The Space Traders" (p. 341). He will not go, not
            // even to a land of milk and honey; his people were brought here by force and force is the only way he leaves.
            list.Add(Person(group, level, 3, "Uncle Ray", "ray", "file", "9FE08A", new Vector3(-3.0f, 0f, 0.35f), 80f, 1.76f, 0.46f, false,
                "Let them promise milk and honey someplace else. My people were carried here, and carrying is the only way anybody gets me out of this kitchen. Now. Mine goes in last, fire off: [[filé]], ground leaves, fine as dust.",
                "<b>Filé.</b> Off the fire, then in. And I am still not going anywhere.",
                "Goes in last. Something goes in last. Lord, what was it."));
            // Junie: the bargain in "Bludgeon" (pp. 43-50). Earth is played for at baseball and kept by a single run,
            // and games become what humanity trades on. Her own rule about the bay leaf is the cue.
            list.Add(Person(group, level, 4, "Junie", "junie", "bay", "FFE672", new Vector3(-0.15f, 0.4f, -0.95f), 250f, 0.98f, 0.32f, false,
                "If aliens ever land, I'm gonna make them play us for the whole planet. Baseball! We win by one. And just one [[bay leaf]] goes in. Whoever finds it in their bowl does the dishes. That's the rule!",
                "<b>Bay leaf!</b> I hope YOU get it. Rules are rules.",
                "I forgot the rule. I made it up myself and I forgot it."));
            level.relatives = list.ToArray();
        }

        /// <summary>
        /// A figure of light. headHeight is the top of the head above the figure's feet. Each of the five has a
        /// silhouette of their own (style 0..4): a bun and a shawl, a headwrap, hoops and a round crop of hair,
        /// a flat cap, two puffs.
        /// </summary>
        static Relative Person(Transform parent, HomeLevel level, int style, string name, string speaker, string ingredient, string hex, Vector3 pos, float yaw,
            float headHeight, float width, bool seated, string clue, string thanks, string lostWord)
        {
            var root = B.Group(parent, name, pos);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var parts = new List<Renderer>();
            GameObject Add(GameObject go)
            {
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                parts.Add(r);
                return go;
            }

            float head = width * 0.5f;                       // head height
            float headY = headHeight - head * 0.54f;         // head centre
            float neckY = headY - head * 0.5f;
            float shoulderY = neckY - head * 0.2f;
            float bottom = seated ? 0.46f : 0.02f;
            float w = width * 0.5f * (style == 3 ? 1.08f : 1f);   // half the width across the shoulders
            float hem = style == 0 ? 1.3f : style == 3 ? 0.78f : style == 4 ? 1.2f : 1.02f;   // a full skirt, trousers, a child's dress

            // body: one turned shape, shoulders to hem, flattened front to back
            Vector2[] profile = seated
                ? new[] { B.P(0f, bottom), B.P(w * 0.98f, bottom + 0.01f), B.P(w * 1.02f, bottom + 0.1f), B.P(w * 0.8f, Mathf.Lerp(bottom, shoulderY, 0.5f)), B.P(w * 0.94f, shoulderY - head * 0.25f), B.P(w * 0.86f, shoulderY), B.P(w * 0.3f, neckY), B.P(0f, neckY + 0.012f) }
                : new[] { B.P(0f, bottom), B.P(w * hem, bottom + 0.01f), B.P(w * hem * 0.97f, bottom + 0.22f), B.P(w * 0.76f, Mathf.Lerp(bottom, shoulderY, 0.62f)), B.P(w * 0.94f, shoulderY - head * 0.28f), B.P(w * 0.86f, shoulderY), B.P(w * 0.3f, neckY), B.P(0f, neckY + 0.012f) };
            Add(B.Turned(root, "Body", Vector3.zero, Shape.Smooth(profile, 4), presence, 24, false)).transform.localScale = new Vector3(1f, 1f, 0.7f);
            Add(B.Orb(root, "Head", new Vector3(0f, headY, 0f), new Vector3(head * 0.86f, head * 1.06f, head * 0.92f), presence, false));

            // arms: shoulder, elbow, hand. Where the hands are says what each of them is doing.
            float handY = seated ? 0.8f : Mathf.Lerp(bottom, shoulderY, 0.62f);
            Vector3 handL = new Vector3(-w * 0.55f, handY, w * 1.25f), handR = new Vector3(w * 0.55f, handY, w * 1.25f);
            if (style == 0) handR = new Vector3(w * 0.5f, handY + 0.14f, w * 1.6f);                                    // stirring
            if (style == 2) { handL = new Vector3(-w * 0.7f, 0.8f, w * 1.5f); handR = new Vector3(w * 0.7f, 0.8f, w * 1.5f); }   // on the table
            if (style == 3) { handL = new Vector3(-w * 1.05f, handY - 0.12f, w * 0.25f); handR = new Vector3(w * 0.2f, handY + 0.06f, w * 1.05f); }   // one at his side, one at his chest
            if (style == 4) handR = new Vector3(w * 1.25f, headY + head * 0.3f, w * 0.5f);                             // up in the air
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 shoulder = new Vector3(w * 0.84f * s, shoulderY - head * 0.08f, 0f);
                Vector3 hand = s < 0 ? handL : handR;
                Vector3 elbow = Vector3.Lerp(shoulder, hand, 0.5f) + new Vector3(w * 0.22f * s, -head * 0.25f, -w * 0.15f);
                var path = Shape.Smooth(new[] { shoulder, elbow, hand }, 5);
                var radii = new float[path.Count];
                for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(w * 0.26f, w * 0.17f, k / (float)(radii.Length - 1));
                Add(B.Limb(root, "Arm " + (s < 0 ? "L" : "R"), Vector3.zero, path, radii, presence, 10, false));
                Add(B.Orb(root, "Hand " + (s < 0 ? "L" : "R"), hand, Vector3.one * (w * 0.42f), presence, false));
            }
            if (seated)
                for (int s = -1; s <= 1; s += 2)
                {
                    var thigh = Shape.Smooth(new[] { new Vector3(w * 0.42f * s, 0.52f, 0.02f), new Vector3(w * 0.46f * s, 0.53f, w * 1.45f), new Vector3(w * 0.46f * s, 0.06f, w * 1.6f) }, 5);
                    var radii = new float[thigh.Count];
                    for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(w * 0.36f, w * 0.22f, k / (float)(radii.Length - 1));
                    Add(B.Limb(root, "Leg " + (s < 0 ? "L" : "R"), Vector3.zero, thigh, radii, presence, 10, false));
                }

            // what makes each of them themselves
            switch (style)
            {
                case 0:   // Grandma Pearl: a bun, and a shawl round her shoulders
                    Add(B.Orb(root, "Bun", new Vector3(0f, headY + head * 0.5f, -head * 0.22f), Vector3.one * (head * 0.5f), presence, false));
                    Add(B.Turned(root, "Shawl", new Vector3(0f, shoulderY - head * 0.5f, 0f), Shape.Smooth(new[] { B.P(w * 1.16f, 0f), B.P(w * 1.22f, head * 0.3f), B.P(w * 0.95f, head * 0.62f), B.P(w * 0.4f, head * 0.8f) }, 3), presence, 24, false)).transform.localScale = new Vector3(1f, 1f, 0.74f);
                    break;
                case 1:   // Mama: a headwrap, tied high
                    Add(B.Turned(root, "Headwrap", new Vector3(0f, headY + head * 0.12f, -head * 0.04f), Shape.Smooth(new[] { B.P(head * 0.46f, 0f), B.P(head * 0.56f, head * 0.22f), B.P(head * 0.44f, head * 0.56f), B.P(head * 0.2f, head * 0.72f), B.P(0f, head * 0.76f) }, 4), presence, 20, false, new Vector3(-12f, 0f, 0f)));
                    Add(B.Orb(root, "Knot", new Vector3(0f, headY + head * 0.74f, head * 0.2f), new Vector3(head * 0.36f, head * 0.24f, head * 0.3f), presence, false));
                    break;
                case 2:   // Aunt Vee: a round crop of hair and big hoops
                    Add(B.Orb(root, "Hair", new Vector3(0f, headY + head * 0.14f, -head * 0.06f), Vector3.one * (head * 1.34f), presence, false));
                    for (int s = -1; s <= 1; s += 2)
                        Add(B.Ring(root, "Hoop", new Vector3(head * 0.5f * s, headY - head * 0.5f, 0f), head * 0.2f, head * 0.03f, presence, false, new Vector3(90f, 0f, 0f)));
                    break;
                case 3:   // Uncle Ray: a flat cap with a short peak
                    Add(B.Turned(root, "Cap", new Vector3(0f, headY + head * 0.3f, -head * 0.03f), Shape.Smooth(new[] { B.P(head * 0.52f, 0f), B.P(head * 0.56f, head * 0.1f), B.P(head * 0.4f, head * 0.24f), B.P(0f, head * 0.28f) }, 4), presence, 20, false, new Vector3(-8f, 0f, 0f)));
                    Add(B.Orb(root, "Peak", new Vector3(0f, headY + head * 0.3f, head * 0.52f), new Vector3(head * 0.7f, head * 0.07f, head * 0.5f), presence, false));
                    break;
                default:  // Junie: two puffs
                    for (int s = -1; s <= 1; s += 2)
                        Add(B.Orb(root, "Puff", new Vector3(head * 0.44f * s, headY + head * 0.42f, -head * 0.06f), Vector3.one * (head * 0.56f), presence, false));
                    break;
            }

            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, headHeight * 0.5f, 0f);
            col.height = headHeight;
            col.radius = width * 0.6f;

            // where an ingredient is held out to them: the same place as before the remodel, so reach is unchanged
            float oldHead = width * 0.62f;
            float oldBottom = seated ? 0.45f : 0.02f;
            float oldBodyH = (headHeight - oldHead * 0.5f - oldHead * 0.42f) - oldBottom;

            var r2 = root.gameObject.AddComponent<Relative>();
            r2.displayName = name;
            r2.speakerId = speaker;
            r2.ingredientId = ingredient;
            r2.color = B.Hex(hex);
            r2.clue = clue;
            r2.thanks = thanks;
            r2.lostWord = lostWord;
            r2.body = parts.ToArray();
            r2.range = 2.6f;
            r2.level = level;
            r2.hands = B.Point(root, "Hands", new Vector3(0f, oldBottom + oldBodyH * 0.55f, width * 0.5f));
            r2.glow = B.PointLight(root, "Glow", new Vector3(0f, headHeight * 0.7f, 0.25f), B.Hex(hex), 0.5f, 2.6f);

            var text = B.Text(root, "Name", name, new Vector3(0f, headHeight + 0.24f, 0f), Vector3.zero, 1.05f, Color.white, FontKind.SansItalic, 2.4f, 0.3f);
            var label = text.gameObject.AddComponent<WorldLabel>();
            label.text = text;
            label.near = 3.2f;
            label.far = 5.5f;
            r2.nameLabel = label;
            return r2;
        }

        // ------------------------------------------------------------------ ingredients
        static void Ingredients(Transform root, HomeLevel level)
        {
            var group = B.Group(root, "Ingredients");
            var list = new List<Ingredient>();
            const float x = 3.5f, y = 0.955f;

            // flour: a paper sack, rolled at the top, with a printed band
            var flour = Item(group, "flour", "the flour", "Flour", "FLOUR", "white and soft, in a paper sack", new Vector3(x, y, -1.75f), new Vector3(0.3f, 0.34f, 0.24f), 0.27f);
            var sack = B.Lit("K_Sack", B.Hex("F1E8D8"), 0.15f);
            B.Turned(flour.hoverPop, "Sack", Vector3.zero, Shape.Smooth(new[] { B.P(0f, 0f), B.P(0.085f, 0f), B.P(0.105f, 0.03f), B.P(0.11f, 0.15f), B.P(0.095f, 0.24f), B.P(0.07f, 0.28f), B.P(0f, 0.285f) }, 3), sack, 16).transform.localScale = new Vector3(1f, 1f, 0.72f);
            B.Limb(flour.hoverPop, "Roll", new Vector3(0f, 0.292f, 0f), new[] { new Vector3(-0.075f, 0f, 0f), new Vector3(0.075f, 0f, 0f) }, new[] { 0.022f, 0.022f }, sack, 8);
            B.RBox(flour.hoverPop, "Band", new Vector3(0f, 0.14f, 0f), new Vector3(0.226f, 0.085f, 0.166f), B.Lit("K_SackBand", B.Hex("B5533B"), 0.2f), false, false, radius: 0.04f);
            list.Add(flour);

            // the trinity: three piles on one board
            var trinity = Item(group, "trinity", "the three vegetables", "Onion, celery, bell pepper", "ONION · CELERY · BELL PEPPER", "three, chopped together on one board", new Vector3(x, y, -0.9f), new Vector3(0.36f, 0.2f, 0.46f));
            B.Slab(trinity.hoverPop, "Board", new Vector3(0f, 0.012f, 0f), new Vector2(0.3f, 0.42f), 0.024f, 0.035f, board, false, true, new Vector3(90f, 0f, 0f));
            B.Turned(trinity.hoverPop, "Onion", new Vector3(0f, 0.024f, -0.13f), Shape.Smooth(new[] { B.P(0f, 0f), B.P(0.03f, 0.004f), B.P(0.052f, 0.035f), B.P(0.045f, 0.07f), B.P(0.016f, 0.092f), B.P(0.006f, 0.115f), B.P(0f, 0.118f) }, 3), B.Lit("K_Onion", B.Hex("EAD9E4"), 0.5f), 16);
            for (int i = 0; i < 3; i++)
                B.Limb(trinity.hoverPop, "Celery " + i, new Vector3(-0.04f + i * 0.04f, 0.036f, 0f), new[] { new Vector3(0f, 0f, -0.06f), new Vector3(0f, 0.004f, 0f), new Vector3(0f, 0f, 0.06f) }, new[] { 0.014f, 0.013f, 0.011f }, B.Lit("K_Celery", B.Hex("A6CC6E"), 0.3f), 8, true, new Vector3(0f, i * 12f - 12f, 0f));
            var pepper = B.Lit("K_Pepper", B.Hex("3F9A4F"), 0.6f);
            B.Turned(trinity.hoverPop, "Pepper", new Vector3(0f, 0.024f, 0.14f), Shape.Smooth(new[] { B.P(0f, 0.012f), B.P(0.03f, 0f), B.P(0.05f, 0.03f), B.P(0.056f, 0.075f), B.P(0.04f, 0.105f), B.P(0.012f, 0.1f), B.P(0f, 0.094f) }, 3), pepper, 12);
            B.Limb(trinity.hoverPop, "Pepper Stem", new Vector3(0f, 0.118f, 0.14f), new[] { Vector3.zero, new Vector3(0.006f, 0.03f, 0f) }, new[] { 0.007f, 0.005f }, B.Lit("K_Stem", B.Hex("5A7A34"), 0.3f), 6);
            list.Add(trinity);

            // okra: green pods in a bowl
            var okra = Item(group, "okra", "the okra", "Okra", "OKRA", "little green pods", new Vector3(x, y, -0.05f), new Vector3(0.32f, 0.2f, 0.32f));
            B.Turned(okra.hoverPop, "Bowl", Vector3.zero, Shape.Smooth(new[]
            {
                B.P(0f, 0f), B.P(0.06f, 0f), B.P(0.115f, 0.028f), B.P(0.14f, 0.07f), B.P(0.14f, 0.07f),
                B.P(0.128f, 0.07f), B.P(0.128f, 0.07f), B.P(0.104f, 0.034f), B.P(0.05f, 0.014f), B.P(0f, 0.012f),
            }, 3), bowl, 24);
            var pod = B.Lit("K_Okra", B.Hex("5F9E43"), 0.35f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51.4f * Mathf.Deg2Rad, rad = i == 6 ? 0f : 0.05f;
                B.Limb(okra.hoverPop, "Pod " + i, new Vector3(Mathf.Cos(a) * rad, 0.06f + (i % 2) * 0.014f, Mathf.Sin(a) * rad),
                    new[] { new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0.003f, -0.01f), new Vector3(0f, 0f, 0.055f) }, new[] { 0.007f, 0.016f, 0.003f }, pod, 5, true, new Vector3(-8f, i * 51.4f + 20f, 0f));
            }
            list.Add(okra);

            // file: a little jar of green powder
            var file = Item(group, "file", "the filé", "Filé", "FILÉ", "ground sassafras leaves, fine as dust", new Vector3(x, y, 0.8f), new Vector3(0.2f, 0.3f, 0.2f));
            B.Turned(file.hoverPop, "Powder", Vector3.zero, new[] { B.P(0f, 0.008f), B.P(0.05f, 0.008f), B.P(0.05f, 0.008f), B.P(0.05f, 0.125f), B.P(0.05f, 0.125f), B.P(0f, 0.135f) }, B.Lit("K_File", B.Hex("8B9A47"), 0.2f), 16);
            B.Turned(file.hoverPop, "Jar", Vector3.zero, Shape.Smooth(new[] { B.P(0f, 0f), B.P(0.05f, 0f), B.P(0.062f, 0.015f), B.P(0.062f, 0.14f), B.P(0.046f, 0.17f), B.P(0.046f, 0.185f) }, 3), B.Glass("K_JarGlass", B.Hex("DDEEE6", 0.22f), 0.95f), 20, false);
            B.Turned(file.hoverPop, "Lid", new Vector3(0f, 0.18f, 0f), new[] { B.P(0f, 0f), B.P(0.052f, 0f), B.P(0.052f, 0f), B.P(0.052f, 0.026f), B.P(0.046f, 0.032f), B.P(0f, 0.034f) }, metal, 20);
            list.Add(file);

            // bay leaf: a single leaf on a saucer
            var bay = Item(group, "bay", "the bay leaf", "Bay leaf", "BAY LEAF", "a single dry leaf", new Vector3(x, y, 1.65f), new Vector3(0.28f, 0.16f, 0.28f));
            B.Turned(bay.hoverPop, "Saucer", Vector3.zero, Shape.Smooth(new[] { B.P(0f, 0f), B.P(0.06f, 0f), B.P(0.105f, 0.012f), B.P(0.122f, 0.024f), B.P(0.122f, 0.024f), B.P(0.1f, 0.018f), B.P(0.05f, 0.01f), B.P(0f, 0.01f) }, 3), bowl, 24);
            var leafMat = B.Lit("K_Bay", B.Hex("6F8F3E"), 0.25f);
            var blade = B.Limb(bay.hoverPop, "Leaf", new Vector3(0f, 0.018f, 0f), new[] { new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0.004f, -0.03f), new Vector3(0f, 0.006f, 0.03f), new Vector3(0f, 0.002f, 0.085f) }, new[] { 0.004f, 0.03f, 0.03f, 0.002f }, leafMat, 8);
            blade.transform.localScale = new Vector3(1f, 0.16f, 1f);
            B.Limb(bay.hoverPop, "Stem", new Vector3(0f, 0.02f, -0.085f), new[] { Vector3.zero, new Vector3(0f, 0.002f, -0.035f) }, new[] { 0.003f, 0.002f }, board, 5, false);
            list.Add(bay);

            level.ingredients = list.ToArray();
        }

        static Ingredient Item(Transform parent, string id, string label, string spoken, string title, string detail, Vector3 pos, Vector3 hitSize, float labelLift = 0.2f)
        {
            var root = B.Group(parent, "Ingredient " + id, pos);
            var visual = B.Group(root, "Visual");
            var hit = root.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, hitSize.y * 0.5f, 0f);
            hit.size = hitSize;
            var it = root.gameObject.AddComponent<Ingredient>();
            it.itemId = id;
            it.label = label;
            it.spokenName = spoken;
            it.hoverPop = visual;
            it.range = 2.4f;
            it.heldEuler = new Vector3(8f, -25f, 0f);
            it.heldScale = 0.6f;
            // The labels stand in one flat row facing the room, like tags along a shelf. Each turning to face her on its
            // own, they ran into each other whenever she came at the counter from one end.
            var text = B.Text(root, "Label", "<b>" + title + "</b>\n<size=68%><i>" + detail + "</i></size>", new Vector3(-0.1f, hitSize.y + labelLift, 0f), new Vector3(0f, 90f, 0f), 0.62f, B.Hex("FFF1DC"), FontKind.Sans, 1.8f, 0.3f);
            text.characterSpacing = 3f;
            var wl = text.gameObject.AddComponent<WorldLabel>();
            wl.faceCamera = false;
            wl.text = text;
            wl.near = 2.0f;
            wl.far = 3.4f;
            it.nameLabel = wl;
            return it;
        }
    }
}
