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
        static Material floor, wall, ceiling, cabinet, counter, metal, potMat, fridge, cloth, curtain, windowGlow, table, chair, rug,
            presence, bowl, board, bulb, frame;

        public static string Build()
        {
            var scene = B.NewScene();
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
            B.Environment(B.Hex("6B5238"), B.Hex("54402C"), B.Hex("2E2218"), sky, false, Color.black, 0f);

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
            var sun = B.SpotLight(lights, "Window Sun", new Vector3(-2.4f, 2.0f, 3.25f), Vector3.zero, B.Hex("FFB56B"), 13f, 11f, 96f, true);
            sun.transform.LookAt(new Vector3(0.6f, 0.2f, -1.2f));
            warm.Add(sun);
            warm.Add(B.PointLight(lights, "Pendant", new Vector3(-1.3f, 1.95f, -0.7f), B.Hex("FFD2A0"), 2.4f, 5.5f));
            warm.Add(B.PointLight(lights, "Fill", new Vector3(1.0f, 2.0f, 0.2f), B.Hex("FFE8CF"), 1.0f, 7f));
            warm.Add(B.PointLight(lights, "Stove Light", new Vector3(0f, 1.85f, 3.0f), B.Hex("FFE0B0"), 1.1f, 3.5f));
            warm.Add(B.PointLight(lights, "Counter Light", new Vector3(3.15f, 1.55f, -0.1f), B.Hex("FFE6C8"), 1.5f, 3.6f));
            level.warmLights = warm.ToArray();

            B.GlobalVolume(lights, "Global Volume", "Home", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.65f);
                bloom.threshold.Override(0.95f);
                bloom.scatter.Override(0.75f);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.15f);
                color.contrast.Override(10f);
                color.saturation.Override(6f);
                B.Fx<WhiteBalance>(p).temperature.Override(4f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.3f);
                vig.smoothness.Override(0.55f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Medium1);
                grain.intensity.Override(0.22f);
            });
            B.Probe(lights, "Probe", new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3f, 7.2f));

            People(root, level);
            Ingredients(root, level);

            level.spawn = B.Point(root, "Spawn", new Vector3(0.7f, 0f, -2.9f), 0f);
            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawn.position, 0f);
            player.transform.SetAsFirstSibling();
            B.SaveScene(scene, "Home");
            return "Home built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers";
        }

        static void Materials()
        {
            floor = B.Lit("K_Floor", B.Hex("8B5E3C"), 0.38f);
            wall = B.Lit("K_Wall", B.Hex("EFE3C6"), 0.12f);
            ceiling = B.Lit("K_Ceiling", B.Hex("F5EDDA"), 0.08f);
            cabinet = B.Lit("K_Cabinet", B.Hex("6F9686"), 0.42f);
            counter = B.Lit("K_Counter", B.Hex("5A3927"), 0.5f);
            metal = B.Lit("K_Metal", B.Hex("A3A8AC"), 0.62f, 0.8f);
            potMat = B.Lit("K_Pot", B.Hex("2C2F34"), 0.55f, 0.6f);
            fridge = B.Lit("K_Fridge", B.Hex("EEE6D6"), 0.62f);
            cloth = B.Lit("K_Cloth", B.Hex("C24F38"), 0.1f);
            curtain = B.Lit("K_Curtain", B.Hex("F0C568"), 0.1f, 0f, B.Hex("F0C568") * 0.25f);
            windowGlow = B.Glow("K_WindowGlow", B.Hex("FFC27A"), 3.4f);
            table = B.Lit("K_Table", B.Hex("7A4E2F"), 0.45f);
            chair = B.Lit("K_Chair", B.Hex("5A3927"), 0.35f);
            rug = B.Lit("K_Rug", B.Hex("A8553A"), 0.05f);
            bowl = B.Lit("K_Bowl", B.Hex("DCCBAC"), 0.5f);
            board = B.Lit("K_Board", B.Hex("A8794F"), 0.3f);
            bulb = B.Glow("K_Bulb", B.Hex("FFD9A0"), 4f);
            frame = B.Lit("K_Frame", B.Hex("3B2A1E"), 0.3f);
            presence = B.Custom("K_Presence", "CleanInstall/Presence");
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
            // chair rail
            B.Box(r, "Rail Front", new Vector3(0f, 1.02f, -3.585f), new Vector3(8f, 0.06f, 0.03f), counter, false, false);
            B.Box(r, "Rail Left", new Vector3(-3.985f, 1.02f, 0f), new Vector3(0.03f, 0.06f, 7.2f), counter, false, false);
            B.Box(r, "Rug", new Vector3(-1.3f, 0.01f, -0.7f), new Vector3(2.9f, 0.02f, 2.2f), rug, false, false);

            // window over the left counter: all light, no view
            var w = B.Group(r, "Window", new Vector3(-2.3f, 1.78f, 3.58f));
            B.Box(w, "Glow", Vector3.zero, new Vector3(1.8f, 1.15f, 0.04f), windowGlow, false, false);
            B.Box(w, "Frame T", new Vector3(0f, 0.6f, -0.02f), new Vector3(1.96f, 0.08f, 0.08f), fridge, false, false);
            B.Box(w, "Frame B", new Vector3(0f, -0.6f, -0.04f), new Vector3(2.06f, 0.08f, 0.14f), fridge, false, false);
            B.Box(w, "Frame L", new Vector3(-0.94f, 0f, -0.02f), new Vector3(0.08f, 1.2f, 0.08f), fridge, false, false);
            B.Box(w, "Frame R", new Vector3(0.94f, 0f, -0.02f), new Vector3(0.08f, 1.2f, 0.08f), fridge, false, false);
            B.Box(w, "Mullion V", new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, 1.15f, 0.05f), fridge, false, false);
            B.Box(w, "Mullion H", new Vector3(0f, 0.05f, -0.02f), new Vector3(1.8f, 0.04f, 0.05f), fridge, false, false);
            B.Box(w, "Curtain L", new Vector3(-0.82f, 0.02f, -0.09f), new Vector3(0.34f, 1.3f, 0.05f), curtain, false, false);
            B.Box(w, "Curtain R", new Vector3(0.82f, 0.02f, -0.09f), new Vector3(0.34f, 1.3f, 0.05f), curtain, false, false);
            B.Box(w, "Curtain Rod", new Vector3(0f, 0.7f, -0.1f), new Vector3(2.2f, 0.03f, 0.03f), counter, false, false);

            // a door she will not be going through, and the family on the wall
            B.Box(r, "Door", new Vector3(-2.2f, 1.05f, -3.59f), new Vector3(0.95f, 2.1f, 0.05f), cabinet, false, false);
            B.Ball(r, "Door Knob", new Vector3(-1.85f, 1.02f, -3.54f), Vector3.one * 0.07f, metal);
            float[] fx = { 0.5f, 1.25f, 2.05f };
            float[] fw = { 0.42f, 0.56f, 0.38f };
            string[] tones = { "C98B5E", "8A5A3C", "E0A66F" };
            for (int i = 0; i < 3; i++)
            {
                B.Box(r, "Photo Frame " + i, new Vector3(fx[i], 1.75f + (i % 2) * 0.12f, -3.585f), new Vector3(fw[i], fw[i] * 1.2f, 0.03f), frame, false, false);
                B.Box(r, "Photo " + i, new Vector3(fx[i], 1.75f + (i % 2) * 0.12f, -3.565f), new Vector3(fw[i] - 0.08f, fw[i] * 1.2f - 0.08f, 0.01f),
                    B.Lit("K_Photo" + i, B.Hex(tones[i]), 0.2f), false, false);
            }
            // clock
            B.Prim(PrimitiveType.Cylinder, r, "Clock", new Vector3(3.97f, 2.2f, -2.9f), new Vector3(0.42f, 0.015f, 0.42f), fridge, false, false, new Vector3(0f, 0f, 90f));
            B.Box(r, "Clock Hand A", new Vector3(3.95f, 2.26f, -2.9f), new Vector3(0.01f, 0.13f, 0.015f), frame, false, false);
            B.Box(r, "Clock Hand B", new Vector3(3.95f, 2.2f, -2.85f), new Vector3(0.01f, 0.015f, 0.1f), frame, false, false);
        }

        static void Furniture(Transform env, HomeLevel level)
        {
            var f = B.Group(env, "Furniture");

            // back run: counter, stove, counter
            B.Box(f, "Cabinet Back L", new Vector3(-2.33f, 0.45f, 3.28f), new Vector3(3.14f, 0.9f, 0.64f), cabinet);
            B.Box(f, "Top Back L", new Vector3(-2.33f, 0.925f, 3.26f), new Vector3(3.18f, 0.05f, 0.7f), counter, false);
            B.Box(f, "Cabinet Back R", new Vector3(1.5f, 0.45f, 3.28f), new Vector3(1.5f, 0.9f, 0.64f), cabinet);
            B.Box(f, "Top Back R", new Vector3(1.5f, 0.925f, 3.26f), new Vector3(1.54f, 0.05f, 0.7f), counter, false);
            B.Box(f, "Upper Cabinet R", new Vector3(1.5f, 2.2f, 3.4f), new Vector3(1.5f, 0.75f, 0.4f), cabinet, false);
            B.Box(f, "Upper Cabinet L", new Vector3(-3.55f, 2.2f, 3.4f), new Vector3(0.7f, 0.75f, 0.4f), cabinet, false);
            for (int i = 0; i < 3; i++) B.Ball(f, "Knob", new Vector3(-3.2f + i * 0.85f, 0.62f, 2.94f), Vector3.one * 0.045f, metal);
            for (int i = 0; i < 2; i++) B.Ball(f, "Knob", new Vector3(1.15f + i * 0.7f, 0.62f, 2.94f), Vector3.one * 0.045f, metal);

            var stove = B.Group(f, "Stove", new Vector3(0f, 0f, 3.26f));
            B.Box(stove, "Body", new Vector3(0f, 0.46f, 0f), new Vector3(1.28f, 0.92f, 0.68f), metal);
            B.Box(stove, "Oven Door", new Vector3(0f, 0.42f, -0.345f), new Vector3(1.05f, 0.55f, 0.02f), potMat, false, false);
            B.Box(stove, "Handle", new Vector3(0f, 0.74f, -0.38f), new Vector3(0.95f, 0.03f, 0.03f), metal, false, false);
            B.Box(stove, "Back Panel", new Vector3(0f, 1.02f, 0.3f), new Vector3(1.28f, 0.2f, 0.06f), metal, false);
            foreach (var p in new[] { new Vector2(-0.32f, -0.14f), new Vector2(0.32f, -0.14f), new Vector2(-0.32f, 0.16f), new Vector2(0.32f, 0.16f) })
                B.Prim(PrimitiveType.Cylinder, stove, "Burner", new Vector3(p.x, 0.925f, p.y), new Vector3(0.26f, 0.008f, 0.26f), potMat, false, false);
            B.Box(f, "Hood", new Vector3(0f, 2.15f, 3.35f), new Vector3(1.3f, 0.36f, 0.5f), metal, false);
            B.Box(f, "Hood Light", new Vector3(0f, 1.965f, 3.3f), new Vector3(0.8f, 0.01f, 0.2f), bulb, false, false);

            // the pot
            var pot = B.Group(f, "Pot", new Vector3(-0.05f, 0.935f, 3.2f));
            B.Cyl(pot, "Body", new Vector3(0f, 0.17f, 0f), 0.56f, 0.34f, potMat, false);
            B.Prim(PrimitiveType.Cylinder, pot, "Rim", new Vector3(0f, 0.345f, 0f), new Vector3(0.6f, 0.012f, 0.6f), metal, false, false);
            var simmer = B.Prim(PrimitiveType.Cylinder, pot, "Simmer", new Vector3(0f, 0.325f, 0f), new Vector3(0.52f, 0.008f, 0.52f),
                B.Lit("K_Simmer", B.Hex("6A3A1C"), 0.7f, 0f, B.Hex("C8642A") * 0.9f), false, false);
            B.Box(pot, "Handle L", new Vector3(-0.32f, 0.27f, 0f), new Vector3(0.1f, 0.03f, 0.12f), metal, false, false);
            B.Box(pot, "Handle R", new Vector3(0.32f, 0.27f, 0f), new Vector3(0.1f, 0.03f, 0.12f), metal, false, false);
            B.Box(pot, "Spoon", new Vector3(0.14f, 0.42f, -0.06f), new Vector3(0.03f, 0.5f, 0.03f), table, false, false, new Vector3(18f, 0f, -24f));
            level.pot = B.Point(pot, "Pot Mouth", new Vector3(0f, 0.42f, 0f));
            level.simmer = simmer.GetComponent<Renderer>();
            level.potLight = B.PointLight(pot, "Pot Light", new Vector3(0f, 0.7f, -0.1f), B.Hex("FFA65A"), 0.8f, 2.6f);
            level.steam = B.Puffs(pot, "Steam", new Vector3(0f, 0.4f, 0f), B.ParticleMat("K_Steam", new Color(1f, 0.95f, 0.88f, 0.2f), false), 3f, 3.4f, 0.55f, 0.32f, 0.16f, new Color(1f, 0.96f, 0.9f, 0.5f));

            // things on the back counters
            var radio = B.Group(f, "Radio", new Vector3(1.75f, 0.95f, 3.3f));
            B.Box(radio, "Body", new Vector3(0f, 0.11f, 0f), new Vector3(0.36f, 0.22f, 0.12f), B.Lit("K_Radio", B.Hex("B5533B"), 0.5f), false);
            B.Prim(PrimitiveType.Cylinder, radio, "Speaker", new Vector3(-0.08f, 0.11f, -0.062f), new Vector3(0.14f, 0.004f, 0.14f), potMat, false, false, new Vector3(90f, 0f, 0f));
            B.Box(radio, "Dial", new Vector3(0.1f, 0.13f, -0.062f), new Vector3(0.1f, 0.05f, 0.004f), bulb, false, false);
            B.Box(radio, "Antenna", new Vector3(0.15f, 0.42f, 0.03f), new Vector3(0.008f, 0.42f, 0.008f), metal, false, false, new Vector3(0f, 0f, -14f));
            B.Box(f, "Towel", new Vector3(0.95f, 0.72f, 2.935f), new Vector3(0.26f, 0.36f, 0.015f), cloth, false, false);
            B.Box(f, "Cutting Board", new Vector3(-2.2f, 0.96f, 3.15f), new Vector3(0.5f, 0.025f, 0.32f), board, false, false);
            B.Box(f, "Knife", new Vector3(-1.82f, 0.975f, 3.12f), new Vector3(0.03f, 0.008f, 0.26f), metal, false, false, new Vector3(0f, 20f, 0f));

            // fridge on the left wall
            B.Box(f, "Fridge", new Vector3(-3.58f, 0.98f, 1.5f), new Vector3(0.82f, 1.96f, 0.8f), fridge);
            B.Box(f, "Fridge Handle", new Vector3(-3.15f, 1.2f, 1.2f), new Vector3(0.03f, 0.5f, 0.03f), metal, false, false);
            B.Box(f, "Fridge Note", new Vector3(-3.165f, 1.5f, 1.6f), new Vector3(0.005f, 0.18f, 0.14f), B.Lit("K_Note", B.Hex("FFE9A8"), 0.1f), false, false);

            // right wall: the counter where the ingredients wait
            B.Box(f, "Cabinet Right", new Vector3(3.68f, 0.45f, -0.1f), new Vector3(0.64f, 0.9f, 4.4f), cabinet);
            B.Box(f, "Top Right", new Vector3(3.66f, 0.925f, -0.1f), new Vector3(0.7f, 0.05f, 4.44f), counter, false);
            for (int i = 0; i < 5; i++) B.Ball(f, "Knob", new Vector3(3.34f, 0.62f, -1.9f + i * 0.9f), Vector3.one * 0.045f, metal);
            B.Box(f, "Shelf", new Vector3(3.82f, 1.85f, -0.1f), new Vector3(0.3f, 0.04f, 3.4f), counter, false);
            B.Box(f, "Shelf Light", new Vector3(3.8f, 1.822f, -0.1f), new Vector3(0.04f, 0.012f, 3.2f), bulb, false, false);
            for (int i = 0; i < 6; i++)
                B.Cyl(f, "Jar " + i, new Vector3(3.82f, 1.98f, -1.5f + i * 0.56f), 0.14f, 0.22f, B.Lit("K_Jar" + (i % 3), B.Hex(new[] { "C7A46B", "8F5B3A", "D9C7A8" }[i % 3]), 0.6f), false);

            // table, chairs, a pendant lamp
            var t = B.Group(f, "Table", new Vector3(-1.3f, 0f, -0.7f));
            B.Box(t, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(1.7f, 0.06f, 1.0f), table);
            foreach (var p in new[] { new Vector2(-0.75f, -0.42f), new Vector2(0.75f, -0.42f), new Vector2(-0.75f, 0.42f), new Vector2(0.75f, 0.42f) })
                B.Box(t, "Leg", new Vector3(p.x, 0.37f, p.y), new Vector3(0.07f, 0.74f, 0.07f), table, false);
            B.Prim(PrimitiveType.Cylinder, t, "Fruit Bowl", new Vector3(0.1f, 0.82f, 0.05f), new Vector3(0.34f, 0.03f, 0.34f), bowl, false, false);
            B.Ball(t, "Orange", new Vector3(0.05f, 0.9f, 0.02f), Vector3.one * 0.1f, B.Lit("K_Orange", B.Hex("E98A2B"), 0.4f));
            B.Ball(t, "Lemon", new Vector3(0.17f, 0.89f, 0.1f), new Vector3(0.1f, 0.085f, 0.085f), B.Lit("K_Lemon", B.Hex("E9CF4A"), 0.4f));
            B.Ball(t, "Plum", new Vector3(0.12f, 0.9f, -0.07f), Vector3.one * 0.085f, B.Lit("K_Plum", B.Hex("6A3A5C"), 0.5f));
            Chair(f, new Vector3(-2.45f, 0f, -0.7f), 90f);
            Chair(f, new Vector3(-1.3f, 0f, 0.15f), 180f);
            Chair(f, new Vector3(-1.75f, 0f, -1.55f), 0f);
            // stool for the smallest cook
            B.Cyl(f, "Stool", new Vector3(-0.15f, 0.2f, -0.95f), 0.36f, 0.4f, chair);
            B.Box(f, "Lamp Cord", new Vector3(-1.3f, 2.55f, -0.7f), new Vector3(0.015f, 0.9f, 0.015f), frame, false, false);
            B.Cyl(f, "Lamp Shade", new Vector3(-1.3f, 2.08f, -0.7f), 0.5f, 0.18f, cloth, false, false);
            B.Ball(f, "Lamp Bulb", new Vector3(-1.3f, 2.0f, -0.7f), Vector3.one * 0.13f, bulb);
        }

        static void Chair(Transform parent, Vector3 pos, float yaw)
        {
            var c = B.Group(parent, "Chair", pos);
            c.localRotation = Quaternion.Euler(0f, yaw, 0f);
            B.Box(c, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.44f, 0.05f, 0.44f), chair);
            B.Box(c, "Back", new Vector3(0f, 0.8f, -0.2f), new Vector3(0.44f, 0.6f, 0.04f), chair, false);
            foreach (var p in new[] { new Vector2(-0.19f, -0.19f), new Vector2(0.19f, -0.19f), new Vector2(-0.19f, 0.19f), new Vector2(0.19f, 0.19f) })
                B.Box(c, "Leg", new Vector3(p.x, 0.22f, p.y), new Vector3(0.04f, 0.44f, 0.04f), chair, false);
        }

        // ------------------------------------------------------------------ people
        static void People(Transform root, HomeLevel level)
        {
            var group = B.Group(root, "Family");
            var list = new List<Relative>();
            list.Add(Person(group, level, "Grandma Pearl", "grandma", "flour", "FFB04A", new Vector3(0.95f, 0f, 2.45f), 200f, 1.5f, 0.52f, false,
                "Low and slow, baby. You stir my [[flour]] in that oil till it goes from white to the colour of an old penny — and you do <i>not</i> walk away from it.",
                "<b>Flour.</b> There it is. Now watch the pot, not the clock.",
                "…I had a word for it, baby. It was right here."));
            list.Add(Person(group, level, "Mama", "mama", "trinity", "FF7F6E", new Vector3(-2.2f, 0f, 2.45f), 150f, 1.62f, 0.44f, false,
                "Always three. [[Onion, celery, bell pepper]] — chop all three or don't bother. That's the church of it.",
                "<b>Onion, celery, bell pepper.</b> The trinity. You remembered.",
                "Three of them. There were three, and I can't—"));
            list.Add(Person(group, level, "Aunt Vee", "vee", "okra", "F29AD8", new Vector3(-2.45f, 0f, -0.7f), 90f, 1.22f, 0.44f, true,
                "This pot is <i>named</i> for mine. [[Okra]]. That word crossed the water with us, little green pods and all.",
                "<b>Okra.</b> Say it with me. They can't take a word you still cook with.",
                "It had a name. It came all that way with a name."));
            list.Add(Person(group, level, "Uncle Ray", "ray", "file", "9FE08A", new Vector3(-3.0f, 0f, 0.35f), 80f, 1.76f, 0.46f, false,
                "Mine goes in last, after the fire's off. [[Filé]] — ground leaves, fine as dust. My daddy's people taught us that.",
                "<b>Filé.</b> Off the fire, then in. That's my girl.",
                "Goes in last. Something goes in last. Lord, what was it."));
            list.Add(Person(group, level, "Junie", "junie", "bay", "FFE672", new Vector3(-0.15f, 0.4f, -0.95f), 250f, 0.98f, 0.32f, false,
                "Just one [[bay leaf]]! And whoever finds it in their bowl has to do the dishes. That's the rule!",
                "<b>Bay leaf!</b> I hope YOU get it.",
                "I forgot what I was gonna say."));
            level.relatives = list.ToArray();
        }

        /// <summary>A figure of light. headHeight is the top of the head above the figure's feet.</summary>
        static Relative Person(Transform parent, HomeLevel level, string name, string speaker, string ingredient, string hex, Vector3 pos, float yaw,
            float headHeight, float width, bool seated, string clue, string thanks, string lostWord)
        {
            var root = B.Group(parent, name, pos);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var parts = new List<Renderer>();
            float head = width * 0.62f;
            float headY = headHeight - head * 0.5f;
            float bodyTop = headY - head * 0.42f;
            float bodyBottom = seated ? 0.45f : 0.02f;
            float bodyH = bodyTop - bodyBottom;
            parts.Add(B.Prim(PrimitiveType.Capsule, root, "Body", new Vector3(0f, bodyBottom + bodyH * 0.5f, 0f), new Vector3(width, bodyH * 0.5f, width * 0.72f), presence, false, false).GetComponent<Renderer>());
            parts.Add(B.Ball(root, "Head", new Vector3(0f, headY, 0f), new Vector3(head, head * 1.12f, head), presence, false, false).GetComponent<Renderer>());
            parts.Add(B.Ball(root, "Hand L", new Vector3(-width * 0.42f, bodyBottom + bodyH * 0.52f, width * 0.36f), Vector3.one * (width * 0.24f), presence, false, false).GetComponent<Renderer>());
            parts.Add(B.Ball(root, "Hand R", new Vector3(width * 0.42f, bodyBottom + bodyH * 0.52f, width * 0.36f), Vector3.one * (width * 0.24f), presence, false, false).GetComponent<Renderer>());
            if (seated) parts.Add(B.Prim(PrimitiveType.Capsule, root, "Lap", new Vector3(0f, 0.5f, 0.22f), new Vector3(width * 0.8f, 0.24f, width * 0.5f), presence, false, false, new Vector3(90f, 0f, 0f)).GetComponent<Renderer>());

            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, headHeight * 0.5f, 0f);
            col.height = headHeight;
            col.radius = width * 0.6f;

            var r = root.gameObject.AddComponent<Relative>();
            r.displayName = name;
            r.speakerId = speaker;
            r.ingredientId = ingredient;
            r.color = B.Hex(hex);
            r.clue = clue;
            r.thanks = thanks;
            r.lostWord = lostWord;
            r.body = parts.ToArray();
            r.range = 2.6f;
            r.level = level;
            r.hands = B.Point(root, "Hands", new Vector3(0f, bodyBottom + bodyH * 0.55f, width * 0.5f));
            r.glow = B.PointLight(root, "Glow", new Vector3(0f, headHeight * 0.7f, 0.25f), B.Hex(hex), 0.5f, 2.6f);

            var text = B.Text(root, "Name", name, new Vector3(0f, headHeight + 0.24f, 0f), Vector3.zero, 1.05f, Color.white, FontKind.SansItalic, 2.4f, 0.3f);
            var label = text.gameObject.AddComponent<WorldLabel>();
            label.text = text;
            label.near = 3.2f;
            label.far = 5.5f;
            r.nameLabel = label;
            return r;
        }

        // ------------------------------------------------------------------ ingredients
        static void Ingredients(Transform root, HomeLevel level)
        {
            var group = B.Group(root, "Ingredients");
            var list = new List<Ingredient>();
            const float x = 3.5f, y = 0.955f;

            // flour: a paper sack
            var flour = Item(group, "flour", "the flour", "Flour", "FLOUR", "white and soft, in a paper sack", new Vector3(x, y, -1.75f), new Vector3(0.3f, 0.34f, 0.24f));
            var sack = B.Lit("K_Sack", B.Hex("F1E8D8"), 0.15f);
            B.Box(flour.hoverPop, "Sack", new Vector3(0f, 0.14f, 0f), new Vector3(0.2f, 0.28f, 0.13f), sack, false);
            B.Box(flour.hoverPop, "Fold", new Vector3(0f, 0.29f, 0f), new Vector3(0.2f, 0.04f, 0.05f), sack, false);
            B.Box(flour.hoverPop, "Band", new Vector3(0f, 0.13f, -0.066f), new Vector3(0.2f, 0.09f, 0.004f), B.Lit("K_SackBand", B.Hex("B5533B"), 0.2f), false, false);
            list.Add(flour);

            // the trinity: three piles on one board
            var trinity = Item(group, "trinity", "the three vegetables", "Onion, celery, bell pepper", "ONION · CELERY · BELL PEPPER", "three, chopped together on one board", new Vector3(x, y, -0.9f), new Vector3(0.36f, 0.2f, 0.46f));
            B.Box(trinity.hoverPop, "Board", new Vector3(0f, 0.012f, 0f), new Vector3(0.3f, 0.024f, 0.42f), board, false);
            B.Ball(trinity.hoverPop, "Onion", new Vector3(0f, 0.07f, -0.13f), new Vector3(0.1f, 0.09f, 0.1f), B.Lit("K_Onion", B.Hex("EAD9E4"), 0.5f));
            for (int i = 0; i < 3; i++)
                B.Box(trinity.hoverPop, "Celery " + i, new Vector3(-0.04f + i * 0.04f, 0.04f, 0.0f), new Vector3(0.025f, 0.025f, 0.12f), B.Lit("K_Celery", B.Hex("A6CC6E"), 0.3f), false, true, new Vector3(0f, i * 12f - 12f, 0f));
            B.Ball(trinity.hoverPop, "Pepper", new Vector3(0f, 0.075f, 0.14f), new Vector3(0.1f, 0.11f, 0.1f), B.Lit("K_Pepper", B.Hex("3F9A4F"), 0.6f));
            list.Add(trinity);

            // okra: green pods in a bowl
            var okra = Item(group, "okra", "the okra", "Okra", "OKRA", "little green pods", new Vector3(x, y, -0.05f), new Vector3(0.32f, 0.2f, 0.32f));
            B.Cyl(okra.hoverPop, "Bowl", new Vector3(0f, 0.035f, 0f), 0.28f, 0.07f, bowl, false);
            var pod = B.Lit("K_Okra", B.Hex("5F9E43"), 0.35f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                B.Prim(PrimitiveType.Capsule, okra.hoverPop, "Pod " + i, new Vector3(Mathf.Cos(a) * 0.05f, 0.085f + (i % 2) * 0.015f, Mathf.Sin(a) * 0.05f), new Vector3(0.032f, 0.07f, 0.032f), pod, false, true, new Vector3(82f, i * 60f + 20f, 0f));
            }
            list.Add(okra);

            // file: a little jar of green powder
            var file = Item(group, "file", "the filé", "Filé", "FILÉ", "ground sassafras leaves, fine as dust", new Vector3(x, y, 0.8f), new Vector3(0.2f, 0.3f, 0.2f));
            B.Cyl(file.hoverPop, "Powder", new Vector3(0f, 0.07f, 0f), 0.105f, 0.14f, B.Lit("K_File", B.Hex("8B9A47"), 0.2f), false);
            B.Cyl(file.hoverPop, "Jar", new Vector3(0f, 0.09f, 0f), 0.125f, 0.18f, B.Glass("K_JarGlass", B.Hex("DDEEE6", 0.22f), 0.95f), false, false);
            B.Cyl(file.hoverPop, "Lid", new Vector3(0f, 0.19f, 0f), 0.13f, 0.03f, metal, false);
            list.Add(file);

            // bay leaf: a single leaf on a saucer
            var bay = Item(group, "bay", "the bay leaf", "Bay leaf", "BAY LEAF", "a single dry leaf", new Vector3(x, y, 1.65f), new Vector3(0.28f, 0.16f, 0.28f));
            B.Cyl(bay.hoverPop, "Saucer", new Vector3(0f, 0.012f, 0f), 0.24f, 0.024f, bowl, false);
            B.Ball(bay.hoverPop, "Leaf", new Vector3(0f, 0.034f, 0f), new Vector3(0.06f, 0.008f, 0.17f), B.Lit("K_Bay", B.Hex("6F8F3E"), 0.25f));
            B.Box(bay.hoverPop, "Stem", new Vector3(0f, 0.034f, -0.1f), new Vector3(0.006f, 0.004f, 0.05f), board, false, false);
            list.Add(bay);

            level.ingredients = list.ToArray();
        }

        static Ingredient Item(Transform parent, string id, string label, string spoken, string title, string detail, Vector3 pos, Vector3 hitSize)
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
            var text = B.Text(root, "Label", "<b>" + title + "</b>\n<size=68%><i>" + detail + "</i></size>", new Vector3(-0.1f, hitSize.y + 0.2f, 0f), Vector3.zero, 0.62f, B.Hex("FFF1DC"), FontKind.Sans, 1.8f, 0.3f);
            text.characterSpacing = 3f;
            var wl = text.gameObject.AddComponent<WorldLabel>();
            wl.text = text;
            wl.near = 2.0f;
            wl.far = 3.4f;
            it.nameLabel = wl;
            return it;
        }
    }
}
