// Builds Assets/Scenes/Facility.unity: intake room, the hall with three memory doors, the release hall,
// the city outside the windows, and the hidden way out.
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Facility
    {
        // palette
        static Material floor, wall, ceiling, trim, metal, soft, accent, lightPanel, cove, glass, doorPanel, frameLight, screen, screenGlow, white,
            tower, towerGlow, ground, concrete, pipe, warm, gateGlow, dawnSky, dawnGround, mirrorMat, shutterMat, hiddenPanel, leafA, leafB, soil,
            beamMat, sunBeamMat, oculusBeamMat, gateBeamMat, warmBeamMat;

        const float HallHalf = 3f, HallTop = 4.2f, HallZ0 = 9.2f, HallZ1 = 63f;
        static readonly float[] DoorZ = { 21f, 37f, 53f };
        static readonly float[] PartitionZ = { 27f, 43f, 59f };
        static readonly float[] WindowZ0 = { 13f, 29f, 45f }, WindowZ1 = { 19f, 35f, 51f };

        /// <summary>The way sunlight travels: in through the hall's windows (from +X), down, and a little along the hall.</summary>
        static readonly Vector3 SunTravel = new Vector3(-0.75f, -0.52f, 0.4f).normalized;

        public static string Build()
        {
            var scene = B.NewScene();
            Shape.Begin("Facility");
            Materials();

            var sky = B.Custom("Sky_Facility", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("7FB0DC"));
            sky.SetColor("_Horizon", B.Hex("EAF3F7"));
            sky.SetColor("_Bottom", B.Hex("DDE8EC"));
            sky.SetFloat("_Exponent", 0.6f);
            sky.SetVector("_SunDir", -SunTravel);
            sky.SetColor("_SunColor", B.Hex("FFF3DE"));
            sky.SetFloat("_SunGlow", 5f);
            sky.SetFloat("_SunStrength", 0.5f);
            B.Environment(B.Hex("B4C3CC"), B.Hex("9FB0BA"), B.Hex("8A9AA4"), sky);

            var root = new GameObject("Facility").transform;
            var level = root.gameObject.AddComponent<FacilityLevel>();
            level.music = "mus_facility";
            level.ambience = "amb_facility";
            level.surface = "hard";

            var env = B.Group(root, "Environment");
            var lights = B.Group(root, "Lighting");
            var hallLights = new List<Light>();
            var strips = new List<Renderer>();
            var shutters = new List<Transform>();
            var displays = new List<WallDisplay>();
            var windowBeams = new List<Transform>();

            // The sun stands over the city and comes in through the hall's windows, low enough to cross the floor.
            var sun = B.Sun(lights, "Sun", Quaternion.LookRotation(SunTravel).eulerAngles, B.Hex("FFF0DA"), 2.3f, true);
            sun.shadowStrength = 0.94f;
            level.sun = sun;

            // Bright, pale, hazy: the far end of the hall is mostly air.
            level.air = B.Air(lights, s =>
            {
                s.hazeColor = new Color(0.8f, 0.885f, 0.925f);
                s.hazeDensity = 0.022f;
                s.hazeMax = 0.72f;
                s.hazeStart = 2f;
                s.farColor = new Color(0.86f, 0.92f, 0.96f);
                s.farDensity = 0.004f;
                // the city stands in cloud: thick at the ground far below, gone by the height of the hall
                s.mistColor = new Color(0.93f, 0.96f, 0.985f);
                s.mistDensity = 0.08f;
                s.mistBase = -26f;
                s.mistFalloff = 0.12f;
                s.mistNoise = 0f;
                s.sunColor = new Color(0.3f, 0.25f, 0.16f);
                s.sunTightness = 5f;
                s.skyAmount = 0.8f;
                s.skyFalloff = 2.6f;
                s.lampScatter = 0.006f;
            }, sun);
            level.air.lampReach = 0.36f;

            B.GlobalVolume(lights, "Global Volume", "Facility", p =>
            {
                var tone = B.Fx<Tonemapping>(p);
                tone.mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.7f);
                bloom.threshold.Override(1.05f);
                bloom.scatter.Override(0.76f);
                bloom.highQualityFiltering.Override(true);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0f);
                color.contrast.Override(14f);
                color.saturation.Override(-2f);
                var wb = B.Fx<WhiteBalance>(p);
                wb.temperature.Override(-6f);
                // cool shade, faintly warm light
                var split = B.Fx<SplitToning>(p);
                split.shadows.Override(B.Hex("7FA4B8"));
                split.highlights.Override(B.Hex("C0B49C"));
                split.balance.Override(-10f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.24f);
                vig.smoothness.Override(0.55f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(0.16f);
                grain.response.Override(0.7f);
            });

            Intake(level, env, lights);
            Hall(level, env, lights, hallLights, strips, shutters, displays, windowBeams);
            Release(level, env, lights);
            City(B.Group(root, "City"));

            level.hallLights = hallLights.ToArray();
            level.accentStrips = strips.ToArray();
            level.shutters = shutters.ToArray();
            level.displays = displays.ToArray();
            level.windowBeams = windowBeams.ToArray();

            B.Probe(lights, "Probe Intake", new Vector3(0f, 1.8f, 4.5f), new Vector3(8f, 3.6f, 9f));
            B.Probe(lights, "Probe Hall A", new Vector3(0f, 2.1f, 18f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Hall B", new Vector3(0f, 2.1f, 36f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Hall C", new Vector3(0f, 2.1f, 54f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Release", new Vector3(0f, 3f, 71f), new Vector3(12f, 6f, 16f));

            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawnIntake.position, 0f);
            player.transform.SetAsFirstSibling();

            Shape.End();
            B.SaveScene(scene, "Facility");
            return "Facility built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers, " + root.GetComponentsInChildren<Light>(true).Length + " lights";
        }

        static void Materials()
        {
            // polished tiles, tall wall panels, a fine ceiling grid: all drawn by the Surface shader
            floor = B.Surface("F_Floor", B.Hex("D9E0E5"), 0.8f, B.Pattern.Panels, new Vector2(1.5f, 1.5f), 0.008f, 0.32f, 0.3f, 0.016f, 0.006f, 0.05f, 2.5f, 0.04f);
            wall = B.Surface("F_Wall", B.Hex("E2E7EA"), 0.32f, B.Pattern.Panels, new Vector2(1.5f, 1.2f), 0.006f, 0.28f, 0.35f, 0.014f, 0.003f, 0.04f, 2f, 0.05f);
            ceiling = B.Surface("F_Ceiling", B.Hex("EAEFF1"), 0.12f, B.Pattern.Panels, new Vector2(0.75f, 0.75f), 0.006f, 0.22f, 0.2f, 0.012f, 0.002f, 0.03f, 3f, 0.02f);
            // the hidden exit wears the wall's own panels, laid out in world space so the seams run straight across it
            hiddenPanel = B.Surface("F_HiddenPanel", B.Hex("E2E7EA"), 0.32f, B.Pattern.Panels, new Vector2(1.5f, 1.2f), 0.006f, 0.28f, 0.35f, 0.014f, 0.003f, 0.04f, 2f, 0.05f);
            doorPanel = B.ObjectSpace(B.Surface("F_DoorPanel", B.Hex("D8DFE4"), 0.7f, B.Pattern.Plain, Vector2.one, 0f, 0f, 0f, 0f, 0f, 0.05f, 2.5f, 0.06f, 0.1f));
            shutterMat = B.ObjectSpace(B.Surface("F_Shutter", B.Hex("C9D1D7"), 0.5f, B.Pattern.Panels, new Vector2(20f, 0.14f), 0.012f, 0.45f, 0.5f, 0.01f, 0f, 0.03f, 3f, 0.03f, 0.3f));

            trim = B.Lit("F_Trim", B.Hex("232D36"), 0.45f);
            metal = B.Lit("F_Metal", B.Hex("C6CED4"), 0.82f, 0.85f);
            soft = B.Lit("F_Soft", B.Hex("EEF2F4"), 0.55f);
            accent = B.Glow("F_Accent", B.Hex("45DCCB"), 2.6f);
            lightPanel = B.Glow("F_LightPanel", B.Hex("EAFBF8"), 2.6f);
            cove = B.Glow("F_Cove", B.Hex("E3F8F6"), 1.5f);
            glass = B.Glass("F_Glass", B.Hex("CFF1EE", 0.1f), 0.96f);
            frameLight = B.Glow("F_DoorFrameLight", B.Hex("45DCCB"), 1.5f);
            screen = B.Lit("F_Screen", B.Hex("0B1016"), 0.5f);
            screenGlow = B.Glow("F_ScreenGlow", B.Hex("2FAFA2"), 0.55f);
            white = B.Glow("F_White", Color.white, 3.2f);
            leafA = B.Lit("F_LeafA", B.Hex("5E9C74"), 0.4f);
            leafB = B.Lit("F_LeafB", B.Hex("83BC8E"), 0.4f);
            soil = B.Lit("F_Soil", B.Hex("2A2F2E"), 0.15f);

            tower = B.Surface("C_Tower", B.Hex("A6BACA"), 0.5f, B.Pattern.Panels, new Vector2(3.4f, 3.6f), 0.35f, 0.3f, 0f, 0.035f, 0f, 0.04f, 0.2f, 0.05f);
            towerGlow = B.Glow("C_TowerGlow", B.Hex("8FE9DF"), 1.6f);
            ground = B.Lit("C_Ground", B.Hex("C9DBD3"), 0.2f);

            concrete = B.Surface("X_Concrete", B.Hex("4A4744"), 0.14f, B.Pattern.Plain, Vector2.one, 0f, 0f, 0f, 0f, 0f, 0.55f, 0.8f, 0.12f);
            pipe = B.Lit("X_Pipe", B.Hex("6A5846"), 0.55f, 0.7f);
            warm = B.Glow("X_Warm", B.Hex("FFC98A"), 5f);
            // the light at each way out: the gate's, and the morning's. The morning's sky is far off and has the
            // facility's own haze to shine through, so it is set much brighter than the ground under her feet.
            gateGlow = B.Glow("F_GateLight", Color.white, 4f);
            dawnSky = B.Glow("X_DawnSky", B.Hex("FFE3BE"), 9f);
            dawnGround = B.Glow("X_DawnGround", B.Hex("FFE3BE"), 4.2f);   // seen from down the passage it comes out as bright as the sky, so no edge shows between them

            mirrorMat = B.Custom("F_Mirror", "CleanInstall/Mirror");
            var portraitMat = B.Custom("F_Portrait", "Universal Render Pipeline/Unlit");
            portraitMat.SetColor("_BaseColor", Color.white);
            var barMat = B.Custom("F_Bar", "Universal Render Pipeline/Unlit");
            barMat.SetColor("_BaseColor", B.Hex("45DCCB"));

            // light in the air
            beamMat = B.BeamMat("F_Beam", new Color(0.85f, 0.97f, 1f) * 0.55f, 0.2f, 0.6f, 0.55f, 1.3f, 0.35f, 0.3f);
            sunBeamMat = B.BeamMat("F_SunBeam", new Color(1f, 0.93f, 0.8f) * 0.8f, 0.15f, 1f, 0.4f, 0.5f, 0.45f, 0.22f);
            oculusBeamMat = B.BeamMat("F_OculusBeam", new Color(0.9f, 0.98f, 1f) * 0.9f, 0.32f, 0.7f, 0.5f, 0.8f, 0.4f, 0.25f);
            gateBeamMat = B.BeamMat("F_GateBeam", Color.white * 1.6f, 0.3f, 0.95f, 0.35f, 1.1f, 0.3f, 0.2f);
            warmBeamMat = B.BeamMat("X_Beam", new Color(1f, 0.82f, 0.56f) * 1.1f, 0.4f, 0.9f, 0.4f, 1f, 0.55f, 0.5f);
        }

        // ------------------------------------------------------------------ shell helpers
        /// <summary>Wall on a plane of constant Z.</summary>
        static GameObject WallZ(Transform p, string n, float z, float x0, float x1, float y0, float y1, Material m, float thick = 0.2f) =>
            B.Box(p, n, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), thick), m);

        /// <summary>Wall on a plane of constant X.</summary>
        static GameObject WallX(Transform p, string n, float x, float z0, float z1, float y0, float y1, Material m, float thick = 0.2f) =>
            B.Box(p, n, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(thick, Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), m);

        static SlidingDoor MakeDoor(Transform parent, string name, Vector3 center, float yaw, float width, float height, Material m, bool blocker, float thickness = 0.06f, float radius = 0.006f)
        {
            var root = B.Group(parent, name, center);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var l = B.RBox(root, "Left", new Vector3(-width * 0.25f, 0f, 0f), new Vector3(width * 0.5f, height, thickness), m, radius: radius);
            var r = B.RBox(root, "Right", new Vector3(width * 0.25f, 0f, 0f), new Vector3(width * 0.5f, height, thickness), m, radius: radius);
            var d = B.Dynamic(root.gameObject.AddComponent<SlidingDoor>());
            d.left = l.transform;
            d.right = r.transform;
            d.travel = width * 0.5f - 0.02f;
            if (blocker)
            {
                var c = root.gameObject.AddComponent<BoxCollider>();
                c.size = new Vector3(width, height, 0.4f);
                d.blocker = c;
            }
            return d;
        }

        /// <summary>
        /// A recessed ceiling light: a dark tray, a glowing plate set into it, the lamp itself, and the shaft of
        /// light under it. <paramref name="at"/> is the point on the ceiling; the plate is x wide and y long (along Z).
        /// </summary>
        static Light Fixture(Transform parent, Transform lights, string name, Vector3 at, Vector2 size, float intensity, float range, float drop)
        {
            B.RBox(parent, name + " Tray", at + new Vector3(0f, -0.03f, 0f), new Vector3(size.x + 0.16f, 0.06f, size.y + 0.16f), trim, false, false, radius: 0.012f);
            B.Slab(parent, name + " Plate", at + new Vector3(0f, -0.066f, 0f), size, 0.012f, Mathf.Min(size.x, size.y) * 0.18f, lightPanel, false, false, new Vector3(90f, 0f, 0f));
            var l = B.PointLight(lights, name, at + new Vector3(0f, -0.5f, 0f), B.Hex("EFFBFA"), intensity, range);
            if (drop > 0f)
                B.Volume(parent, name + " Beam", at + new Vector3(0f, -0.08f - drop * 0.5f, 0f), new Vector3(size.x * 1.7f, drop, size.y * 2.4f), beamMat, default, l);
            return l;
        }

        /// <summary>A low white bench on two dark feet, its length along Z.</summary>
        static void Bench(Transform parent, Vector3 pos, float length)
        {
            var g = B.Group(parent, "Bench", pos);
            B.RBox(g, "Seat", new Vector3(0f, 0.43f, 0f), new Vector3(0.44f, 0.08f, length), soft, radius: 0.03f);
            foreach (float z in new[] { -length * 0.5f + 0.35f, length * 0.5f - 0.35f })
                B.RBox(g, "Foot", new Vector3(0f, 0.195f, z), new Vector3(0.34f, 0.39f, 0.07f), trim, false, radius: 0.012f);
        }

        /// <summary>A trough of tall leaves: the one living thing the facility has put on show.</summary>
        static void Planter(Transform parent, Vector3 pos, int seed)
        {
            var g = B.Group(parent, "Planter", pos);
            B.RBox(g, "Trough", new Vector3(0f, 0.26f, 0f), new Vector3(0.46f, 0.52f, 1.5f), soft, radius: 0.05f);
            B.RBox(g, "Soil", new Vector3(0f, 0.512f, 0f), new Vector3(0.38f, 0.02f, 1.42f), soil, false, false, radius: 0.004f);
            var rng = new System.Random(seed);
            for (int i = 0; i < 12; i++)
            {
                float z = -0.62f + i * 0.113f + ((float)rng.NextDouble() - 0.5f) * 0.05f;
                float x = ((float)rng.NextDouble() - 0.5f) * 0.18f;
                float h = 0.5f + (float)rng.NextDouble() * 0.65f;
                float leanX = ((float)rng.NextDouble() - 0.5f) * 0.36f, leanZ = ((float)rng.NextDouble() - 0.5f) * 0.3f;
                var path = Shape.Smooth(new[] { Vector3.zero, new Vector3(leanX * 0.25f, h * 0.55f, leanZ * 0.3f), new Vector3(leanX, h, leanZ) }, 4);
                var radii = new float[path.Count];
                for (int k = 0; k < radii.Length; k++)
                {
                    float t = k / (float)(radii.Length - 1);
                    radii[k] = Mathf.Lerp(0.03f, 0.045f, Mathf.Sin(t * Mathf.PI)) * (1f - t * t * 0.9f);
                }
                var leaf = B.Limb(g, "Leaf", new Vector3(x, 0.52f, z), path, radii, i % 3 == 0 ? leafB : leafA, 7, true, new Vector3(0f, (float)rng.NextDouble() * 180f, 0f));
                leaf.transform.localScale = new Vector3(1f, 1f, 0.32f);   // a blade, not a stalk
            }
        }

        // ------------------------------------------------------------------ intake
        static void Intake(FacilityLevel level, Transform env, Transform lights)
        {
            var r = B.Group(env, "Intake Room");
            const float h = 3.6f;
            B.Box(r, "Floor", new Vector3(0f, -0.1f, 4.6f), new Vector3(8.4f, 0.2f, 9.4f), floor);
            B.Box(r, "Ceiling", new Vector3(0f, h + 0.1f, 4.6f), new Vector3(8.4f, 0.2f, 9.4f), ceiling, true, true);
            WallZ(r, "Wall Back", -0.1f, -4.2f, 4.2f, 0f, h, wall);
            WallX(r, "Wall Left", -4.1f, 0f, 9.2f, 0f, h, wall);
            WallX(r, "Wall Right", 4.1f, 0f, 9.2f, 0f, h, wall);
            WallZ(r, "Wall Front L", 9.1f, -4.2f, -0.9f, 0f, h, wall);
            WallZ(r, "Wall Front R", 9.1f, 0.9f, 4.2f, 0f, h, wall);
            WallZ(r, "Wall Front Top", 9.1f, -0.9f, 0.9f, 2.5f, h, wall);
            B.RBox(r, "Door Frame L", new Vector3(-0.95f, 1.25f, 8.98f), new Vector3(0.1f, 2.5f, 0.06f), trim, false, radius: 0.012f);
            B.RBox(r, "Door Frame R", new Vector3(0.95f, 1.25f, 8.98f), new Vector3(0.1f, 2.5f, 0.06f), trim, false, radius: 0.012f);
            B.RBox(r, "Door Frame T", new Vector3(0f, 2.55f, 8.98f), new Vector3(2f, 0.1f, 0.06f), trim, false, radius: 0.012f);
            B.Box(r, "Door Light", new Vector3(0f, 2.64f, 8.97f), new Vector3(1.8f, 0.03f, 0.03f), accent, false, false);
            level.intakeDoor = MakeDoor(r, "Intake Door", new Vector3(0f, 1.25f, 9.1f), 0f, 1.8f, 2.5f, doorPanel, true);
            B.Text(r, "Door Sign", "TO RELEASE", new Vector3(0f, 2.95f, 8.98f), new Vector3(0f, 0f, 0f), 1.5f, B.Hex("5A6A75"), FontKind.Mono, 3f, 0.4f, TextAlignmentOptions.Center, 22f);

            // light: two ceiling fixtures, a line of light where the walls meet the ceiling, a line along the floor
            for (int i = 0; i < 2; i++)
                Fixture(r, lights, "Intake Light " + i, new Vector3(0f, h, 2.6f + i * 3.8f), new Vector2(2.6f, 1.1f), 3.8f, 8.5f, 3.2f);
            foreach (float x in new[] { -3.975f, 3.975f })
            {
                B.Box(r, "Cove", new Vector3(x, h - 0.04f, 4.5f), new Vector3(0.03f, 0.035f, 8.96f), cove, false, false);
                B.Box(r, "Skirting", new Vector3(x * 1.0025f, 0.05f, 4.5f), new Vector3(0.03f, 0.04f, 9f), accent, false, false);
                if (x > 0f)
                {
                    B.Box(r, "Datum", new Vector3(x, 1.02f, 4.5f), new Vector3(0.012f, 0.03f, 8.96f), trim, false, false);
                    continue;
                }
                // on the left wall the line stops either side of the mirror's frame (1.64 m wide, centred on z = 4.5)
                const float before = 4.5f - 0.83f, after = 4.5f + 0.83f;
                B.Box(r, "Datum A", new Vector3(x, 1.02f, (0.02f + before) * 0.5f), new Vector3(0.012f, 0.03f, before - 0.02f), trim, false, false);
                B.Box(r, "Datum B", new Vector3(x, 1.02f, (after + 8.98f) * 0.5f), new Vector3(0.012f, 0.03f, 8.98f - after), trim, false, false);
            }
            B.Motes(r, "Motes", new Vector3(0f, 1.9f, 4.5f), new Vector3(7f, 3.2f, 8f), 60, new Color(0.9f, 1f, 1f, 0.5f));

            // the pod she wakes in: a dais, an arch with a line of light inside it, a dark panel behind
            var pod = B.Group(r, "Pod", new Vector3(0f, 0f, 1.25f));
            B.Solid(B.Turned(pod, "Platform", Vector3.zero, new[] { B.P(0f, 0f), B.P(1.14f, 0f), B.P(1.14f, 0f), B.P(1.14f, 0.06f), B.P(1.08f, 0.1f), B.P(1.08f, 0.1f), B.P(0f, 0.1f) }, metal, 48));
            B.Ring(pod, "Platform Ring", new Vector3(0f, 0.1f, 0f), 1.0f, 0.014f, accent);
            var archPath = Shape.Smooth(new[]
            {
                new Vector3(-0.98f, 0.1f, 0f), new Vector3(-0.98f, 1.5f, 0f), new Vector3(-0.84f, 2.24f, 0f), new Vector3(-0.47f, 2.66f, 0f),
                new Vector3(0f, 2.8f, 0f),
                new Vector3(0.47f, 2.66f, 0f), new Vector3(0.84f, 2.24f, 0f), new Vector3(0.98f, 1.5f, 0f), new Vector3(0.98f, 0.1f, 0f),
            }, 6);
            B.Pipe(pod, "Arch", new Vector3(0f, 0f, -0.75f), archPath, 0.075f, trim, 12);
            var innerPath = new List<Vector3>();
            foreach (var p in archPath) innerPath.Add(new Vector3(p.x * 0.925f, 0.1f + (p.y - 0.1f) * 0.972f, 0f));
            B.Pipe(pod, "Arch Light", new Vector3(0f, 0f, -0.7f), innerPath, 0.014f, accent, 6, false);
            B.Slab(pod, "Back Panel", new Vector3(0f, 1.36f, -0.9f), new Vector2(1.7f, 2.5f), 0.05f, 0.55f, screen, false, true);
            B.Ring(pod, "Halo", new Vector3(0f, 1.66f, -0.868f), 0.25f, 0.011f, accent, false, new Vector3(90f, 0f, 0f));
            B.Box(pod, "Spine", new Vector3(0f, 0.75f, -0.868f), new Vector3(0.016f, 1.25f, 0.012f), accent, false, false);
            foreach (float x in new[] { -0.98f, 0.98f })
                B.Turned(pod, "Arch Foot", new Vector3(x, 0.1f, -0.75f), new[] { B.P(0f, 0f), B.P(0.13f, 0f), B.P(0.13f, 0f), B.P(0.13f, 0.03f), B.P(0.09f, 0.07f), B.P(0f, 0.07f) }, metal, 20);
            B.Blocker(pod, "Arch Blocker L", new Vector3(-0.98f, 1.3f, -0.75f), new Vector3(0.18f, 2.6f, 0.18f));
            B.Blocker(pod, "Arch Blocker R", new Vector3(0.98f, 1.3f, -0.75f), new Vector3(0.18f, 2.6f, 0.18f));
            B.Text(pod, "Pod Label", Story.Designation, new Vector3(0f, 3.02f, -0.66f), new Vector3(0f, 180f, 0f), 1.3f, B.Hex("5A6A75"), FontKind.Mono, 3f, 0.4f, TextAlignmentOptions.Center, 20f);
            level.spawnIntake = B.Point(level.transform, "Spawn Intake", new Vector3(0f, 0.12f, 1.25f), 0f);
            // a key light with a shadow, so the arch and the console stand on the floor
            var key = B.SpotLight(lights, "Pod Key", new Vector3(0f, h - 0.15f, 3.3f), Vector3.zero, B.Hex("F2FCFF"), 14f, 9f, 86f, true);
            key.transform.LookAt(new Vector3(0f, 0.6f, 1.4f));
            B.Scatter(key, 0f);

            // mirror on the left wall
            var mirror = B.Group(r, "Mirror", new Vector3(-3.955f, 1.32f, 4.5f));
            mirror.localRotation = Quaternion.Euler(0f, 90f, 0f);   // +Z (the reflecting side) faces into the room
            var glassQuad = B.Quad(mirror, "Surface", Vector3.zero, new Vector2(1.5f, 2.3f), mirrorMat, new Vector3(0f, 180f, 0f));
            var pm = mirror.gameObject.AddComponent<PlanarMirror>();
            pm.surface = glassQuad.GetComponent<Renderer>();
            B.Slab(r, "Mirror Frame", new Vector3(-3.985f, 1.32f, 4.5f), new Vector2(1.64f, 2.44f), 0.03f, 0.07f, trim, false, false, new Vector3(0f, 90f, 0f));
            B.Box(r, "Mirror Light", new Vector3(-3.95f, 2.6f, 4.5f), new Vector3(0.04f, 0.04f, 1.6f), accent, false, false);
            B.Scatter(B.PointLight(lights, "Mirror Light", new Vector3(-2.9f, 2.5f, 4.5f), B.Hex("EFFBFA"), 3f, 4.5f), 0f);
            level.mirrorPoint = B.Point(level.transform, "Mirror Point", new Vector3(-2.4f, 0f, 4.5f));
            level.mirrorLook = B.Point(level.transform, "Mirror Look", new Vector3(-3.95f, 1.45f, 4.5f));

            // a bench along the right wall
            Bench(r, new Vector3(3.62f, 0f, 3.2f), 2.2f);

            // intake console by the door
            var console = B.Group(r, "Intake Console", new Vector3(2.35f, 0f, 7.35f));
            B.RBox(console, "Base", new Vector3(0f, 0.03f, 0.05f), new Vector3(0.9f, 0.06f, 0.7f), metal, false, radius: 0.02f);
            B.RBox(console, "Pedestal", new Vector3(0f, 0.53f, 0.07f), new Vector3(0.46f, 0.96f, 0.3f), trim, radius: 0.06f);
            B.Box(console, "Pedestal Line", new Vector3(0f, 0.55f, -0.082f), new Vector3(0.012f, 0.8f, 0.006f), accent, false, false);
            var head = B.Group(console, "Head", new Vector3(0f, 1.24f, -0.02f));
            head.localRotation = Quaternion.Euler(18f, 0f, 0f);
            B.Slab(head, "Screen Body", Vector3.zero, new Vector2(1.07f, 0.7f), 0.055f, 0.07f, trim, false, true);
            B.Quad(head, "Screen", new Vector3(0f, 0f, -0.032f), new Vector2(0.97f, 0.6f), screenGlow);
            level.intakeConsoleText = B.Text(head, "Screen Text", "MEMORY 00\n<size=60%>FRAGMENTED</size>", new Vector3(0f, 0f, -0.036f), Vector3.zero, 0.9f, B.Hex("DFFFFA"), FontKind.Mono, 0.95f, 0.5f, TextAlignmentOptions.Center, 12f);
            var hit = console.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 0.8f, 0f);
            hit.size = new Vector3(1.1f, 1.7f, 0.6f);
            var it = console.gameObject.AddComponent<Interactable>();
            it.verb = "Use";
            it.label = "intake console";
            it.range = 2.6f;
            it.available = false;
            level.intakeConsole = it;
            level.intakePuzzle = console.gameObject.AddComponent<IntakePuzzle>();
            var view = B.Point(level.transform, "Intake Console View", new Vector3(2.35f, 1.46f, 6.2f));
            view.LookAt(new Vector3(2.35f, 1.22f, 7.33f));
            level.intakeConsoleView = view;
            B.PointLight(lights, "Console Light", new Vector3(2.35f, 1.5f, 6.7f), B.Hex("8FE9DF"), 1.2f, 2.5f);
        }

        // ------------------------------------------------------------------ hall
        static void Hall(FacilityLevel level, Transform env, Transform lights, List<Light> hallLights, List<Renderer> strips, List<Transform> shutters, List<WallDisplay> displays, List<Transform> windowBeams)
        {
            var hgroup = B.Group(env, "Hall");
            float len = HallZ1 - HallZ0, mid = (HallZ0 + HallZ1) * 0.5f;
            B.Box(hgroup, "Floor", new Vector3(0f, -0.1f, mid), new Vector3(6.4f, 0.2f, len), floor);
            B.Box(hgroup, "Ceiling", new Vector3(0f, HallTop + 0.1f, mid), new Vector3(6.4f, 0.2f, len), ceiling, true, true);
            // the intake room behind is lower than the hall: close the strip between its ceiling and this one
            WallZ(hgroup, "Wall Start Top", HallZ0, -3.2f, 3.2f, 3.8f, HallTop + 0.1f, wall);

            // left wall, broken by the three memory doors
            float zPrev = HallZ0;
            for (int i = 0; i < 3; i++)
            {
                float z0 = DoorZ[i] - 0.8f, z1 = DoorZ[i] + 0.8f;
                WallX(hgroup, "Wall L " + i, -3.1f, zPrev, z0, 0f, HallTop, wall);
                WallX(hgroup, "Wall L Top " + i, -3.1f, z0, z1, 2.4f, HallTop, wall);
                B.Box(hgroup, "Datum L " + i, new Vector3(-2.994f, 0.98f, (zPrev + z0 - 0.08f) * 0.5f), new Vector3(0.012f, 0.03f, z0 - 0.08f - zPrev), trim, false, false);
                zPrev = z1;
            }
            WallX(hgroup, "Wall L End", -3.1f, zPrev, HallZ1, 0f, HallTop, wall);
            B.Box(hgroup, "Datum L End", new Vector3(-2.994f, 0.98f, (zPrev + 0.08f + HallZ1) * 0.5f), new Vector3(0.012f, 0.03f, HallZ1 - zPrev - 0.08f), trim, false, false);

            // right wall: a long band of windows onto the city
            WallX(hgroup, "Wall R Sill", 3.1f, HallZ0, HallZ1, 0f, 0.9f, wall);
            WallX(hgroup, "Wall R Header", 3.1f, HallZ0, HallZ1, 3.3f, HallTop, wall);
            float zp = HallZ0;
            for (int i = 0; i < 3; i++)
            {
                float zc = (WindowZ0[i] + WindowZ1[i]) * 0.5f;
                WallX(hgroup, "Wall R Pier " + i, 3.1f, zp, WindowZ0[i], 0.9f, 3.3f, wall);
                zp = WindowZ1[i];
                var win = B.Group(hgroup, "Window " + i, new Vector3(3.1f, 2.1f, zc));
                B.Box(win, "Glass", Vector3.zero, new Vector3(0.04f, 2.4f, 6f), glass, true, false);
                B.RBox(win, "Mullion A", new Vector3(0f, 0f, -1f), new Vector3(0.09f, 2.4f, 0.05f), trim, false, radius: 0.01f);
                B.RBox(win, "Mullion B", new Vector3(0f, 0f, 1f), new Vector3(0.09f, 2.4f, 0.05f), trim, false, radius: 0.01f);
                B.RBox(win, "Head", new Vector3(-0.06f, 1.215f, 0f), new Vector3(0.1f, 0.05f, 6.04f), trim, false, false, radius: 0.01f);
                B.RBox(win, "Ledge", new Vector3(-0.17f, -1.2f, 0f), new Vector3(0.22f, 0.05f, 6.04f), soft, false, radius: 0.015f);
                // roll-down shutter, outside the glass; it lowers as her standing falls, and takes the sunlight with it
                var shutter = B.RBox(hgroup, "Shutter " + i, new Vector3(3.3f, 4.55f, zc), new Vector3(0.06f, 2.5f, 6.1f), shutterMat, false, true, radius: 0.004f);
                shutters.Add(B.Dynamic(shutter.transform));
                windowBeams.Add(WindowBeam(hgroup, new Vector3(3.1f, 2.1f, zc), 6f, 2.4f));
                Bench(hgroup, new Vector3(2.66f, 0f, zc), 2.6f);
            }
            WallX(hgroup, "Wall R Pier End", 3.1f, zp, HallZ1, 0.9f, 3.3f, wall);

            // floor-level light lines along both walls, and a white line where the walls meet the ceiling
            // (the left one stops inside each door's frame instead of running across the threshold)
            float stripFrom = HallZ0;
            for (int i = 0; i <= 3; i++)
            {
                float stripTo = i < 3 ? DoorZ[i] - 0.84f : HallZ1;
                strips.Add(B.Box(hgroup, "Strip L " + i, new Vector3(-2.985f, 0.05f, (stripFrom + stripTo) * 0.5f), new Vector3(0.03f, 0.04f, stripTo - stripFrom), accent, false, false).GetComponent<Renderer>());
                if (i < 3) stripFrom = DoorZ[i] + 0.84f;
            }
            strips.Add(B.Box(hgroup, "Strip R", new Vector3(2.985f, 0.05f, mid), new Vector3(0.03f, 0.04f, len), accent, false, false).GetComponent<Renderer>());
            B.Box(hgroup, "Cove L", new Vector3(-2.975f, HallTop - 0.04f, mid), new Vector3(0.03f, 0.035f, len), cove, false, false);
            B.Box(hgroup, "Cove R", new Vector3(2.975f, HallTop - 0.04f, mid), new Vector3(0.03f, 0.035f, len), cove, false, false);

            // ceiling: a light every six metres, a rib between each pair, and a pilaster under the rib where the wall is clear
            for (float z = 12f; z <= 60.5f; z += 6f)
                hallLights.Add(Fixture(hgroup, lights, "Hall Light", new Vector3(0f, HallTop, z), new Vector2(3.2f, 0.5f), 4.6f, 9.5f, 3.7f));
            for (float z = 15f; z <= 57.5f; z += 6f)
            {
                B.RBox(hgroup, "Rib", new Vector3(0f, HallTop - 0.13f, z), new Vector3(6f, 0.26f, 0.3f), soft, false, true, radius: 0.03f);
                bool door = false, window = false, plaque = false;
                foreach (float d in DoorZ)
                {
                    door |= Mathf.Abs(d - z) < 1.2f;
                    plaque |= z > d + 0.9f && z < d + 2.6f;   // each door's plaque hangs on the wall just past it
                }
                for (int i = 0; i < 3; i++) window |= z > WindowZ0[i] - 0.3f && z < WindowZ1[i] + 0.3f;
                if (!door && !plaque) B.RBox(hgroup, "Pilaster L", new Vector3(-2.95f, HallTop * 0.5f, z), new Vector3(0.1f, HallTop, 0.3f), soft, false, true, radius: 0.03f);
                if (!window && !door) B.RBox(hgroup, "Pilaster R", new Vector3(2.95f, HallTop * 0.5f, z), new Vector3(0.1f, HallTop, 0.3f), soft, false, true, radius: 0.03f);
            }

            // green things between the windows, and dust in the light
            Planter(hgroup, new Vector3(2.72f, 0f, 24.4f), 11);
            Planter(hgroup, new Vector3(2.72f, 0f, 40.4f), 23);
            Planter(hgroup, new Vector3(2.72f, 0f, 55.6f), 37);   // clear of the last screen on one side and the last pilaster on the other
            for (int i = 0; i < 3; i++)
                B.Motes(hgroup, "Motes " + i, new Vector3(0.4f, 1.8f, 18f + i * 18f), new Vector3(5.2f, 3.4f, 17f), 90, new Color(1f, 0.97f, 0.9f, 0.55f));

            // memory doors + the screens facing them
            for (int i = 0; i < 3; i++)
            {
                level.doors[i] = MemoryDoorAt(hgroup, lights, (MemoryId)(i + 1), DoorZ[i]);
                displays.Add(DisplayAt(hgroup, DoorZ[i]));
            }

            // glass partitions that open as she progresses
            for (int i = 0; i < 3; i++) level.partitions[i] = PartitionAt(hgroup, PartitionZ[i], strips);

            level.spawnHall = B.Point(level.transform, "Spawn Hall", new Vector3(0f, 0f, 10f), 0f);
            level.titleView = B.Point(level.transform, "Title View", new Vector3(0.9f, 0f, 10.4f), -4f);
            level.hallStart = B.Point(level.transform, "Hall Start", new Vector3(0f, 0f, 10.6f));
            level.windowPoint = B.Point(level.transform, "Window Point", new Vector3(1.7f, 0f, 16f));
        }

        /// <summary>
        /// The shaft of sunlight inside one window: a Volume cube laid along the sun's direction. It hangs from a
        /// pivot on the window's lower edge, so scaling the pivot along its local X closes the shaft from the top,
        /// the way the shutter does.
        /// </summary>
        static Transform WindowBeam(Transform parent, Vector3 windowCentre, float width, float height)
        {
            Vector3 up = -SunTravel;                                                             // the beam's +Y points back at the sun
            Vector3 along = (Vector3.forward - up * Vector3.Dot(Vector3.forward, up)).normalized; // the hall's length, squared up to the beam
            Vector3 across = Vector3.Cross(up, along).normalized;                                 // what is left: mostly the window's height
            float sizeX = height * Mathf.Abs(Vector3.Dot(Vector3.up, across));
            float sizeZ = width * Mathf.Abs(Vector3.Dot(Vector3.forward, along));
            float top = Mathf.Sign(Vector3.Dot(Vector3.up, across));                              // which way along X is the top of the window
            const float length = 9f;
            Vector3 centre = windowCentre + SunTravel * (length * 0.5f - 0.5f);

            var pivot = B.Dynamic(B.Group(parent, "Window Beam", centre - across * (top * sizeX * 0.5f)));
            pivot.localRotation = Quaternion.LookRotation(along, up);
            // one shaft for each of the three panes, with the mullions' shadows between them
            float pane = sizeZ / 3f;
            for (int k = -1; k <= 1; k++)
                B.Volume(pivot, "Shaft", new Vector3(top * sizeX * 0.5f, 0f, k * pane), new Vector3(sizeX, length, pane - 0.16f), sunBeamMat);
            return pivot;
        }

        static MemoryDoor MemoryDoorAt(Transform parent, Transform lights, MemoryId memory, float z)
        {
            var root = B.Group(parent, "Memory Door " + Memories.Title(memory), new Vector3(-3.1f, 0f, z));
            var md = root.gameObject.AddComponent<MemoryDoor>();
            md.memory = memory;
            md.door = MakeDoor(root, "Panels", new Vector3(0.02f, 1.2f, 0f), -90f, 1.6f, 2.4f, doorPanel, false);

            // the bright space behind the panels
            var well = B.Group(root, "Light Well");
            B.Box(well, "Back", new Vector3(-0.75f, 1.2f, 0f), new Vector3(0.05f, 2.4f, 1.6f), white, false, false);
            B.Box(well, "Side A", new Vector3(-0.4f, 1.2f, -0.82f), new Vector3(0.7f, 2.4f, 0.04f), white, false, false);
            B.Box(well, "Side B", new Vector3(-0.4f, 1.2f, 0.82f), new Vector3(0.7f, 2.4f, 0.04f), white, false, false);
            B.Box(well, "Top", new Vector3(-0.4f, 2.42f, 0f), new Vector3(0.7f, 0.04f, 1.6f), white, false, false);
            B.PointLight(well, "Well Light", new Vector3(0.5f, 1.4f, 0f), Color.white, 14f, 7f);
            md.lightWell = well.gameObject;
            well.gameObject.SetActive(false);

            // frame with status light
            var frame = new List<Renderer>();
            B.RBox(root, "Frame L", new Vector3(0.11f, 1.2f, -0.86f), new Vector3(0.07f, 2.52f, 0.12f), trim, false, radius: 0.015f);
            B.RBox(root, "Frame R", new Vector3(0.11f, 1.2f, 0.86f), new Vector3(0.07f, 2.52f, 0.12f), trim, false, radius: 0.015f);
            B.RBox(root, "Frame T", new Vector3(0.11f, 2.46f, 0f), new Vector3(0.07f, 0.12f, 1.84f), trim, false, radius: 0.015f);
            frame.Add(B.Box(root, "Frame Light L", new Vector3(0.15f, 1.2f, -0.86f), new Vector3(0.02f, 2.4f, 0.03f), frameLight, false, false).GetComponent<Renderer>());
            frame.Add(B.Box(root, "Frame Light R", new Vector3(0.15f, 1.2f, 0.86f), new Vector3(0.02f, 2.4f, 0.03f), frameLight, false, false).GetComponent<Renderer>());
            frame.Add(B.Box(root, "Frame Light T", new Vector3(0.15f, 2.46f, 0f), new Vector3(0.02f, 0.03f, 1.75f), frameLight, false, false).GetComponent<Renderer>());
            // a line across the floor in front of the door, the same colour as its frame
            frame.Add(B.Box(root, "Threshold Light", new Vector3(0.62f, 0.004f, 0f), new Vector3(0.03f, 0.008f, 1.6f), frameLight, false, false).GetComponent<Renderer>());
            md.frameLights = frame.ToArray();
            md.glow = B.PointLight(root, "Door Glow", new Vector3(0.9f, 2.1f, 0f), B.Hex("45DCCB"), 1.2f, 4f);

            // plaque: text on a wall facing +X reads with euler (0, -90, 0)
            var e = new Vector3(0f, -90f, 0f);
            B.Slab(root, "Plaque", new Vector3(0.115f, 1.62f, 1.75f), new Vector2(1.34f, 1.08f), 0.03f, 0.06f, screen, false, true, new Vector3(0f, 90f, 0f));
            md.indexText = B.Text(root, "Index", Memories.Index(memory), new Vector3(0.135f, 2.0f, 1.75f), e, 0.62f, B.Hex("45DCCB"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 14f);
            md.titleText = B.Text(root, "Title", Memories.Title(memory), new Vector3(0.135f, 1.72f, 1.75f), e, 1.55f, Color.white, FontKind.Sans, 1.1f, 0.34f, TextAlignmentOptions.Left, 4f);
            md.flagText = B.Text(root, "Flag", Memories.Flag(memory), new Vector3(0.135f, 1.44f, 1.75f), e, 0.56f, B.Hex("FFB24D"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 6f);
            md.statusText = B.Text(root, "Status", "QUEUED", new Vector3(0.135f, 1.22f, 1.75f), e, 0.56f, B.Hex("8C98A2"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 14f);
            B.Text(root, "Numeral", "0" + (int)memory, new Vector3(0.115f, 3.2f, 0f), e, 5.2f, B.Hex("AEBBC4"), FontKind.Sans, 2f, 0.9f, TextAlignmentOptions.Center, 6f);

            var it = root.gameObject.AddComponent<Interactable>();
            it.verb = "Enter";
            it.label = Memories.Title(memory);
            it.range = 2.6f;
            it.available = false;
            md.interactable = it;
            md.arrivePoint = B.Point(root, "Arrive", new Vector3(1.75f, 0f, 0f), 90f);
            return md;
        }

        static WallDisplay DisplayAt(Transform parent, float z)
        {
            var root = B.Group(parent, "Wall Display", new Vector3(2.99f, 1.9f, z));
            var d = root.gameObject.AddComponent<WallDisplay>();
            B.Slab(root, "Body", new Vector3(-0.005f, 0f, 0f), new Vector2(2.54f, 1.44f), 0.05f, 0.08f, trim, false, true, new Vector3(0f, 90f, 0f));
            B.Slab(root, "Screen", new Vector3(-0.035f, 0f, 0f), new Vector2(2.4f, 1.3f), 0.012f, 0.04f, screen, false, false, new Vector3(0f, 90f, 0f));
            var e = new Vector3(0f, 90f, 0f);   // faces -X (into the hall); its right-hand side points toward -Z
            const float fx = -0.046f;
            var portrait = B.Quad(root, "Portrait", new Vector3(fx, 0f, 0.68f), new Vector2(0.94f, 0.94f), null, e);
            portrait.GetComponent<Renderer>().sharedMaterial = B.Custom("F_Portrait", "Universal Render Pipeline/Unlit");
            d.portrait = portrait.GetComponent<Renderer>();
            d.idText = B.Text(root, "Id", Story.Designation, new Vector3(fx, 0.44f, -0.52f), e, 0.5f, B.Hex("8C98A2"), FontKind.Mono, 1.3f, 0.16f, TextAlignmentOptions.Left, 12f);
            B.Text(root, "Label", "RELEASE ELIGIBILITY", new Vector3(fx, 0.27f, -0.52f), e, 0.36f, B.Hex("8C98A2"), FontKind.Mono, 1.3f, 0.12f, TextAlignmentOptions.Left, 12f);
            d.percentText = B.Text(root, "Percent", "100%", new Vector3(fx, 0.04f, -0.52f), e, 3.2f, B.Hex("45DCCB"), FontKind.SansBold, 1.3f, 0.42f, TextAlignmentOptions.Left);
            B.Box(root, "Bar Track", new Vector3(fx + 0.004f, -0.21f, -0.52f), new Vector3(0.006f, 0.03f, 1.3f), B.Lit("F_BarTrack", B.Hex("27313B"), 0.3f), false, false);
            // the bar scales from its left end: parent it to a pivot placed there
            var pivot = B.Dynamic(B.Group(root, "Bar Pivot", new Vector3(fx, -0.21f, 0.13f)));
            var bar = B.Box(pivot, "Bar", new Vector3(0f, 0f, -0.65f), new Vector3(0.008f, 0.032f, 1.3f), null, false, false);
            bar.GetComponent<Renderer>().sharedMaterial = B.Custom("F_Bar", "Universal Render Pipeline/Unlit");
            d.bar = bar.GetComponent<Renderer>();
            d.barPivot = pivot;
            d.statusText = B.Text(root, "Status", "CLEARED FOR RELEASE", new Vector3(fx, -0.33f, -0.52f), e, 0.42f, B.Hex("45DCCB"), FontKind.Mono, 1.3f, 0.14f, TextAlignmentOptions.Left, 12f);
            d.messageText = B.Text(root, "Message", "A place has been reserved for you.", new Vector3(fx, -0.52f, -0.52f), e, 0.62f, Color.white, FontKind.SansItalic, 1.3f, 0.2f, TextAlignmentOptions.Left);
            return d;
        }

        static SlidingDoor PartitionAt(Transform parent, float z, List<Renderer> strips)
        {
            var root = B.Group(parent, "Partition", new Vector3(0f, 0f, z));
            B.Box(root, "Glass L", new Vector3(-2f, HallTop * 0.5f, 0f), new Vector3(2f, HallTop, 0.05f), glass, true, false);
            B.Box(root, "Glass R", new Vector3(2f, HallTop * 0.5f, 0f), new Vector3(2f, HallTop, 0.05f), glass, true, false);
            B.Box(root, "Glass Top", new Vector3(0f, (2.7f + HallTop) * 0.5f, 0f), new Vector3(2f, HallTop - 2.7f, 0.05f), glass, true, false);
            B.RBox(root, "Post L", new Vector3(-1.03f, HallTop * 0.5f, 0f), new Vector3(0.06f, HallTop, 0.1f), trim, false, radius: 0.012f);
            B.RBox(root, "Post R", new Vector3(1.03f, HallTop * 0.5f, 0f), new Vector3(0.06f, HallTop, 0.1f), trim, false, radius: 0.012f);
            B.RBox(root, "Header", new Vector3(0f, 2.68f, 0f), new Vector3(2.12f, 0.06f, 0.1f), trim, false, radius: 0.012f);
            strips.Add(B.Box(root, "Header Light", new Vector3(0f, 2.62f, 0f), new Vector3(2f, 0.025f, 0.11f), accent, false, false).GetComponent<Renderer>());
            return MakeDoor(root, "Glass Door", new Vector3(0f, 1.325f, 0f), 0f, 2f, 2.65f, glass, true, 0.04f);
        }

        // ------------------------------------------------------------------ release hall
        static void Release(FacilityLevel level, Transform env, Transform lights)
        {
            var r = B.Group(env, "Release Hall");
            const float h = 6f, z0 = HallZ1, z1 = 79f;
            float mid = (z0 + z1) * 0.5f, len = z1 - z0;
            B.Box(r, "Floor", new Vector3(0f, -0.1f, mid), new Vector3(12.4f, 0.2f, len + 0.4f), floor);
            B.Box(r, "Ceiling", new Vector3(0f, h + 0.1f, mid), new Vector3(12.4f, 0.2f, len + 0.4f), ceiling, true, true);
            WallZ(r, "Wall Front L", z0 - 0.1f, -6.2f, -3.2f, 0f, h, wall);
            WallZ(r, "Wall Front R", z0 - 0.1f, 3.2f, 6.2f, 0f, h, wall);
            WallZ(r, "Wall Front Top", z0 - 0.1f, -3.2f, 3.2f, HallTop + 0.2f, h, wall);
            WallX(r, "Wall Right", 6.1f, z0, z1, 0f, h, wall);
            // left wall, with the opening that nobody is supposed to notice
            const float ez = 74f;
            WallX(r, "Wall Left A", -6.1f, z0, ez - 0.9f, 0f, h, wall);
            WallX(r, "Wall Left B", -6.1f, ez + 0.9f, z1, 0f, h, wall);
            WallX(r, "Wall Left Top", -6.1f, ez - 0.9f, ez + 0.9f, 2.4f, h, wall);
            level.hiddenExit = MakeDoor(r, "Hidden Exit", new Vector3(-6.025f, 1.2f, ez), -90f, 1.8f, 2.4f, hiddenPanel, true, 0.05f, 0f);   // square-edged and flush: it must not read as a door
            // back wall with the gate
            WallZ(r, "Wall Back L", z1 + 0.1f, -6.2f, -2f, 0f, h, wall);
            WallZ(r, "Wall Back R", z1 + 0.1f, 2f, 6.2f, 0f, h, wall);
            WallZ(r, "Wall Back Top", z1 + 0.1f, -2f, 2f, 5f, h, wall);
            level.releaseGate = MakeDoor(r, "Release Gate", new Vector3(0f, 2.5f, z1 + 0.1f), 0f, 4f, 5f, doorPanel, true, 0.1f);
            B.RBox(r, "Gate Frame L", new Vector3(-2.06f, 2.5f, z1 - 0.03f), new Vector3(0.14f, 5.1f, 0.1f), trim, false, radius: 0.02f);
            B.RBox(r, "Gate Frame R", new Vector3(2.06f, 2.5f, z1 - 0.03f), new Vector3(0.14f, 5.1f, 0.1f), trim, false, radius: 0.02f);
            B.RBox(r, "Gate Frame T", new Vector3(0f, 5.06f, z1 - 0.03f), new Vector3(4.26f, 0.14f, 0.1f), trim, false, radius: 0.02f);
            B.Box(r, "Gate Line L", new Vector3(-2.06f, 2.5f, z1 - 0.09f), new Vector3(0.03f, 5f, 0.02f), accent, false, false);
            B.Box(r, "Gate Line R", new Vector3(2.06f, 2.5f, z1 - 0.09f), new Vector3(0.03f, 5f, 0.02f), accent, false, false);
            B.Box(r, "Gate Line T", new Vector3(0f, 5.06f, z1 - 0.09f), new Vector3(4.15f, 0.03f, 0.02f), accent, false, false);
            level.gateText = B.Text(r, "Gate Text", "RELEASE", new Vector3(0f, 5.52f, z1 - 0.02f), Vector3.zero, 4.2f, B.Hex("5A6A75"), FontKind.Sans, 8f, 0.7f, TextAlignmentOptions.Center, 60f);

            // what waits beyond the gate: only light. It pours out into the hall, and she can walk on into it
            var beyond = B.Group(r, "Beyond", new Vector3(0f, 0f, z1 + 0.3f));
            LightRoom(beyond, gateGlow, gateGlow, 20f, 22f, 14f, 4.3f, 5.05f, 0.1f);
            B.PointLight(beyond, "Beyond Light", new Vector3(0f, 2.6f, 1.2f), Color.white, 40f, 22f);
            B.Volume(beyond, "Gate Beam", new Vector3(0f, 2.55f, -4.2f), new Vector3(4.6f, 11f, 5.3f), gateBeamMat, new Vector3(90f, 0f, 0f));
            // in there the air itself is white, and it reaches back into the hall: the last few metres to the gate
            // whiten as she walks them, and by the gate there is nothing left to see but light
            B.AirZone(beyond, "Beyond Air", new Vector3(0f, 7f, 11f), new Vector3(40f, 14f, 22f), 6f, level.air.settings, s =>
            {
                s.hazeColor = new Color(4f, 4f, 4f);   // (bright enough to come out of the tone curve as plain white, which is what the screen then fades to)
                s.hazeDensity = 0.5f;
                s.hazeMax = 1f;
                s.hazeStart = 0f;
                s.farColor = s.hazeColor;
                s.farDensity = 0.05f;
                s.mistDensity = 0f;
                s.sunColor = Color.black;
                s.skyAmount = 1f;
                s.skyFalloff = 0f;
                s.lampScatter = 0f;
            });
            level.gateLight = beyond.gameObject;
            beyond.gameObject.SetActive(false);
            level.gateThreshold = B.Point(level.transform, "Gate Threshold", new Vector3(0f, 0f, z1 + 0.3f));

            // the terminal, on a stepped dais under the oculus
            var term = B.Group(r, "Release Terminal", new Vector3(0f, 0f, 71.2f));
            B.Solid(B.Turned(term, "Dais", Vector3.zero, new[]
            {
                B.P(0f, 0f), B.P(2.3f, 0f), B.P(2.3f, 0f), B.P(2.3f, 0.03f), B.P(2.26f, 0.05f), B.P(2.26f, 0.05f),
                B.P(1.9f, 0.05f), B.P(1.9f, 0.05f), B.P(1.9f, 0.075f), B.P(1.86f, 0.095f), B.P(1.86f, 0.095f), B.P(0f, 0.095f),
            }, metal, 64));
            B.Ring(term, "Dais Ring", new Vector3(0f, 0.05f, 0f), 2.08f, 0.014f, accent);
            B.RBox(term, "Pedestal", new Vector3(0f, 0.62f, 0.12f), new Vector3(0.7f, 1.05f, 0.36f), trim, radius: 0.08f);
            B.Box(term, "Pedestal Line", new Vector3(0f, 0.62f, -0.062f), new Vector3(0.014f, 0.86f, 0.006f), accent, false, false);
            var head = B.Group(term, "Head", new Vector3(0f, 1.5f, 0f));
            head.localRotation = Quaternion.Euler(12f, 0f, 0f);
            B.Slab(head, "Screen Body", Vector3.zero, new Vector2(1.92f, 1.14f), 0.07f, 0.09f, trim, false, true);
            B.Quad(head, "Screen", new Vector3(0f, 0f, -0.037f), new Vector2(1.8f, 1.02f), B.Glow("F_TerminalGlow", B.Hex("EAF6F4"), 0.72f));
            B.Text(head, "Screen Text", "<size=55%>STEP 5 OF 5</size>\nRELEASE", new Vector3(0f, 0f, -0.04f), Vector3.zero, 1.9f, B.Hex("0A6C65"), FontKind.Mono, 1.7f, 0.8f, TextAlignmentOptions.Center, 16f);
            var hit = term.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 1f, 0.05f);
            hit.size = new Vector3(2f, 2.1f, 0.6f);
            var it = term.gameObject.AddComponent<Interactable>();
            it.verb = "Use";
            it.label = "release terminal";
            it.range = 2.8f;
            it.available = false;
            level.terminal = it;
            level.releaseTerminal = term.gameObject.AddComponent<ReleaseTerminal>();
            var view = B.Point(level.transform, "Terminal View", new Vector3(0f, 1.62f, 69.7f));
            view.LookAt(new Vector3(0f, 1.5f, 71.2f));
            level.terminalView = view;

            // the oculus: a ring of light in the ceiling over the terminal, and the shaft that comes down from it
            var relLights = new List<Light>();
            var oculus = B.Group(r, "Oculus", new Vector3(0f, h, 71.2f));
            B.Turned(oculus, "Collar", new Vector3(0f, -0.12f, 0f), new[] { B.P(1.62f, 0f), B.P(1.86f, 0f), B.P(1.86f, 0f), B.P(1.86f, 0.12f), B.P(1.86f, 0.12f), B.P(1.62f, 0.12f), B.P(1.62f, 0.12f), B.P(1.62f, 0f) }, trim, 64, false);
            B.Turned(oculus, "Lens", new Vector3(0f, -0.05f, 0f), new[] { B.P(0f, 0f), B.P(1.62f, 0f) }, lightPanel, 64, false);
            var down = B.SpotLight(lights, "Oculus Light", new Vector3(0f, h - 0.2f, 71.2f), new Vector3(90f, 0f, 0f), B.Hex("F2FCFF"), 46f, 9f, 64f, true);
            relLights.Add(down);
            B.Volume(oculus, "Oculus Beam", new Vector3(0f, -3.02f, 0f), new Vector3(4.6f, 5.9f, 4.6f), oculusBeamMat, default, down);
            B.Motes(r, "Oculus Motes", new Vector3(0f, 3f, 71.2f), new Vector3(3.4f, 5.4f, 3.4f), 110, new Color(0.92f, 1f, 1f, 0.7f));

            // columns, and upright slots of light in the side walls (one is missing, where the wall is not a wall)
            foreach (float x in new[] { -4.8f, 4.8f })
                foreach (float z in new[] { 65.5f, 76.5f })
                {
                    var col = B.Turned(r, "Column", new Vector3(x, 0f, z), new[]
                    {
                        B.P(0f, 0f), B.P(0.38f, 0f), B.P(0.38f, 0f), B.P(0.38f, 0.1f), B.P(0.3f, 0.2f), B.P(0.3f, h - 0.2f), B.P(0.38f, h - 0.1f), B.P(0.38f, h),
                    }, soft, 40);
                    var cc = col.AddComponent<CapsuleCollider>();
                    cc.center = new Vector3(0f, h * 0.5f, 0f);
                    cc.radius = 0.32f;
                    cc.height = h;
                    B.Ring(r, "Column Ring", new Vector3(x, 0.55f, z), 0.305f, 0.012f, accent);
                    B.Ring(r, "Column Ring", new Vector3(x, h - 0.55f, z), 0.305f, 0.012f, accent);
                }
            foreach (float z in new[] { 67.6f, 70.8f, 74f })
            {
                B.Box(r, "Slot R", new Vector3(5.99f, 2.7f, z), new Vector3(0.02f, 4.4f, 0.07f), cove, false, false);
                if (z < 73f) B.Box(r, "Slot L", new Vector3(-5.99f, 2.7f, z), new Vector3(0.02f, 4.4f, 0.07f), cove, false, false);
            }
            foreach (float x in new[] { -5.975f, 5.975f })
                B.Box(r, "Cove", new Vector3(x, h - 0.04f, mid), new Vector3(0.03f, 0.035f, len - 0.1f), cove, false, false);
            foreach (var p in new[] { new Vector3(-3.4f, h, 66.2f), new Vector3(3.4f, h, 66.2f), new Vector3(-3.4f, h, 76.2f), new Vector3(3.4f, h, 76.2f) })
                relLights.Add(Fixture(r, lights, "Release Light", p, new Vector2(1.5f, 1.5f), 6f, 12f, 0f));
            level.releaseLights = relLights.ToArray();

            // the way out that is not on the floor plan: raw concrete, pipes, bare bulbs, daylight at the end
            var pass = B.Group(r, "Exit Passage", new Vector3(-6.2f, 0f, ez));
            const float pl = 12f;
            B.Box(pass, "Floor", new Vector3(-pl * 0.5f, -0.1f, 0f), new Vector3(pl, 0.2f, 2.2f), concrete);
            B.Box(pass, "Ceiling", new Vector3(-pl * 0.5f, 2.7f, 0f), new Vector3(pl, 0.2f, 2.2f), concrete, true, false);
            B.Box(pass, "Wall A", new Vector3(-pl * 0.5f, 1.3f, -1.15f), new Vector3(pl, 2.8f, 0.2f), concrete);
            B.Box(pass, "Wall B", new Vector3(-pl * 0.5f, 1.3f, 1.15f), new Vector3(pl, 2.8f, 0.2f), concrete);
            // it has no end wall. Where the concrete stops there is morning, and room to keep walking into it
            var dawn = B.Group(pass, "Dawn", new Vector3(-pl, 0f, 0f));
            dawn.localRotation = Quaternion.Euler(0f, -90f, 0f);   // its +Z runs on out of the passage
            LightRoom(dawn, dawnSky, dawnGround, 150f, 220f, 60f, 2.5f, 2.8f);
            // The morning reaches back down the passage: its air thickens into light over the last ten metres, so
            // the concrete is already going gold before she is out of it. The colour is the one the screen fades
            // to at the end. (The level greys all the air when the facility goes dark: it is set against that.)
            Color grey = FacilityLevel.DarkAir;
            var morning = new Color(2.6f / grey.r, 1.55f / grey.g, 0.7f / grey.b);
            B.AirZone(dawn, "Dawn Air", new Vector3(0f, 30f, 110f), new Vector3(300f, 60f, 220f), 10f, level.air.settings, s =>
            {
                s.hazeColor = morning;
                s.hazeDensity = 0.4f;
                s.hazeMax = 1f;
                s.hazeStart = 0f;
                s.farColor = morning;
                s.farDensity = 0.05f;
                s.mistDensity = 0f;
                s.sunColor = Color.black;
                s.skyAmount = 1f;
                s.skyFalloff = 0f;
                s.lampScatter = 0.004f;
            }, 1);   // over the passage's own air, where the two overlap
            B.Pipe(pass, "Pipe A", new Vector3(0f, 2.4f, -0.8f), new[] { new Vector3(-0.1f, 0f, 0f), new Vector3(-pl + 0.1f, 0f, 0f) }, 0.06f, pipe, 10);
            B.Pipe(pass, "Pipe B", new Vector3(0f, 2.25f, 0.85f), new[] { new Vector3(-0.1f, 0f, 0f), new Vector3(-pl + 0.1f, 0f, 0f) }, 0.035f, pipe, 8);
            // a third pipe that drops down the wall and runs along the floor edge
            B.Pipe(pass, "Pipe C", new Vector3(0f, 0f, 0.92f), Shape.Smooth(new[]
            {
                new Vector3(-1.2f, 2.5f, 0f), new Vector3(-1.2f, 1.2f, 0f), new Vector3(-1.2f, 0.25f, 0f), new Vector3(-1.5f, 0.1f, 0f), new Vector3(-4f, 0.1f, 0f), new Vector3(-pl + 0.2f, 0.1f, 0f),
            }, 5), 0.045f, pipe, 8);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.6f - i * 3f;
                B.Turned(pass, "Flange", new Vector3(x, 2.4f, -0.8f), new[] { B.P(0.06f, -0.03f), B.P(0.09f, -0.03f), B.P(0.09f, -0.03f), B.P(0.09f, 0.03f), B.P(0.09f, 0.03f), B.P(0.06f, 0.03f) }, pipe, 14, true, new Vector3(0f, 0f, 90f));
                B.RBox(pass, "Bracket", new Vector3(x + 0.4f, 2.5f, -0.8f), new Vector3(0.04f, 0.2f, 0.16f), pipe, false, false, radius: 0.006f);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = -2.5f - i * 3.4f;
                // a bare bulb in a wire cage
                B.Turned(pass, "Lamp Holder " + i, new Vector3(x, 2.52f, 0f), new[] { B.P(0f, -0.03f), B.P(0.03f, -0.03f), B.P(0.05f, 0f), B.P(0.05f, 0.08f), B.P(0.05f, 0.08f), B.P(0f, 0.08f) }, pipe, 14);
                B.Orb(pass, "Bulb " + i, new Vector3(x, 2.42f, 0f), new Vector3(0.09f, 0.12f, 0.09f), warm, false);
                B.Ring(pass, "Cage " + i, new Vector3(x, 2.42f, 0f), 0.075f, 0.004f, pipe);
                B.Ring(pass, "Cage " + i, new Vector3(x, 2.42f, 0f), 0.075f, 0.004f, pipe, false, new Vector3(90f, 0f, 0f));
                B.Ring(pass, "Cage " + i, new Vector3(x, 2.42f, 0f), 0.075f, 0.004f, pipe, false, new Vector3(90f, 90f, 0f));
                B.PointLight(pass, "Bulb Light " + i, new Vector3(x, 2.2f, 0f), B.Hex("FFC98A"), 1.6f, 4.5f);
            }
            level.exitLight = B.PointLight(pass, "Daylight", new Vector3(-pl + 1.2f, 1.5f, 0f), B.Hex("FFE2B8"), 0f, 12f);
            // daylight reaching in from the far end, bright only once the exit light is raised
            var daylight = B.Volume(pass, "Daylight Beam", new Vector3(-pl * 0.5f - 1f, 1.3f, 0f), new Vector3(2.5f, pl - 1f, 2f), warmBeamMat, new Vector3(0f, 0f, 90f), level.exitLight);
            daylight.GetComponent<LightBeam>().baseIntensity = 5f;   // what the level raises the exit light to
            B.Motes(pass, "Dust", new Vector3(-pl * 0.5f, 1.3f, 0f), new Vector3(pl - 1f, 2.2f, 1.8f), 120, new Color(1f, 0.85f, 0.6f, 0.8f), 0.006f, 0.02f);
            // the air in here is not the facility's: dim, warm, dusty
            B.AirZone(pass, "Passage Air", new Vector3(-pl * 0.5f - 0.6f, 1.3f, 0f), new Vector3(pl + 0.6f, 3f, 2.4f), 1.6f, level.air.settings, s =>
            {
                s.hazeColor = new Color(0.42f, 0.3f, 0.2f);
                s.hazeDensity = 0.07f;
                s.hazeMax = 0.6f;
                s.hazeStart = 0.5f;
                s.farColor = new Color(0.6f, 0.45f, 0.3f);
                s.farDensity = 0.002f;
                s.mistDensity = 0f;
                s.sunColor = Color.black;
                s.lampScatter = 0.013f;
            });
            level.exitPassage = pass.gameObject;
            pass.gameObject.SetActive(false);
            level.exitEntrance = B.Point(level.transform, "Exit Entrance", new Vector3(-6.9f, 0f, ez));
            level.exitThreshold = B.Point(level.transform, "Exit Threshold", new Vector3(-6.2f - pl, 0f, ez), -90f);
        }

        /// <summary>
        /// A space of nothing but light, entered through an opening at the group's origin and running on along its
        /// +Z. The walls glow and are drawn from the inside only, so none of it shows from anywhere else; they stand
        /// further off than she can walk before the screen has gone the same colour, so there is nothing in it to
        /// walk into. <paramref name="sill"/> carries the ground back under the opening itself.
        /// </summary>
        static void LightRoom(Transform room, Material glow, Material groundGlow, float halfWidth, float depth, float height, float mouthWidth, float mouthHeight, float sill = 0f)
        {
            float w = halfWidth, mw = mouthWidth * 0.5f, mid = (depth - sill) * 0.5f;
            B.Quad(room, "Ground", new Vector3(0f, 0f, mid), new Vector2(w * 2f, depth + sill), groundGlow, new Vector3(90f, 0f, 0f));
            B.Quad(room, "Far", new Vector3(0f, height * 0.5f, depth), new Vector2(w * 2f, height), glow);
            B.Quad(room, "Left", new Vector3(-w, height * 0.5f, depth * 0.5f), new Vector2(depth, height), glow, new Vector3(0f, -90f, 0f));
            B.Quad(room, "Right", new Vector3(w, height * 0.5f, depth * 0.5f), new Vector2(depth, height), glow, new Vector3(0f, 90f, 0f));
            B.Quad(room, "Top", new Vector3(0f, height, depth * 0.5f), new Vector2(w * 2f, depth), glow, new Vector3(-90f, 0f, 0f));
            // the wall she came through, lost in the same light
            B.Quad(room, "Near L", new Vector3(-(w + mw) * 0.5f, height * 0.5f, 0f), new Vector2(w - mw, height), glow, new Vector3(0f, 180f, 0f));
            B.Quad(room, "Near R", new Vector3((w + mw) * 0.5f, height * 0.5f, 0f), new Vector2(w - mw, height), glow, new Vector3(0f, 180f, 0f));
            B.Quad(room, "Near Top", new Vector3(0f, (height + mouthHeight) * 0.5f, 0f), new Vector2(mouthWidth, height - mouthHeight), glow, new Vector3(0f, 180f, 0f));

            B.Blocker(room, "Ground Collider", new Vector3(0f, -0.5f, mid), new Vector3(w * 2f, 1f, depth + sill));
            B.Blocker(room, "Far Collider", new Vector3(0f, height * 0.5f, depth + 0.5f), new Vector3(w * 2f, height, 1f));
            B.Blocker(room, "Left Collider", new Vector3(-w - 0.5f, height * 0.5f, depth * 0.5f), new Vector3(1f, height, depth));
            B.Blocker(room, "Right Collider", new Vector3(w + 0.5f, height * 0.5f, depth * 0.5f), new Vector3(1f, height, depth));
            B.Blocker(room, "Near L Collider", new Vector3(-(w + mw) * 0.5f, height * 0.5f, -0.5f), new Vector3(w - mw, height, 1f));
            B.Blocker(room, "Near R Collider", new Vector3((w + mw) * 0.5f, height * 0.5f, -0.5f), new Vector3(w - mw, height, 1f));
        }

        // ------------------------------------------------------------------ the city outside
        static void City(Transform city)
        {
            B.Box(city, "Ground", new Vector3(120f, -26f, 40f), new Vector3(500f, 1f, 500f), ground, false, false);
            var rng = new System.Random(2077);
            for (int i = 0; i < 54; i++)
            {
                float x = 24f + (float)rng.NextDouble() * 190f;
                float z = -70f + (float)rng.NextDouble() * 230f;
                float w = 8f + (float)rng.NextDouble() * 12f;
                float d = 8f + (float)rng.NextDouble() * 12f;
                float hgt = 34f + (float)rng.NextDouble() * 96f * Mathf.Clamp01(x / 120f + 0.3f);
                // each tower steps in once or twice on the way up, and some carry a mast
                int tiers = 1 + rng.Next(3);
                // nothing stands where the light beyond the gate is (see Release): a tower there would show inside it
                bool inTheLight = x - w * 0.5f < 22f && z + d * 0.5f > 77f && z - d * 0.5f < 104f;
                float baseY = -25.5f, remaining = hgt;
                for (int t = 0; t < tiers; t++)
                {
                    float part = t == tiers - 1 ? remaining : remaining * (0.5f + (float)rng.NextDouble() * 0.2f);
                    float shrink = 1f - t * 0.22f;
                    if (!inTheLight) B.Box(city, "Tower " + i + "." + t, new Vector3(x, baseY + part * 0.5f, z), new Vector3(w * shrink, part, d * shrink), tower, false, false);
                    baseY += part;
                    remaining -= part;
                }
                if (inTheLight) continue;
                if (i % 4 == 0) B.Box(city, "Mast " + i, new Vector3(x, baseY + 6f, z), new Vector3(0.5f, 12f, 0.5f), tower, false, false);
                if (i % 3 == 0)
                    B.Box(city, "Tower Line " + i, new Vector3(x - w * 0.5f - 0.05f, -25.5f + hgt * 0.45f, z), new Vector3(0.12f, hgt * 0.85f, 0.5f), towerGlow, false, false);
            }
            for (int i = 0; i < 14; i++)
            {
                float x = 14f + (float)rng.NextDouble() * 60f;
                float z = -20f + (float)rng.NextDouble() * 110f;
                B.Cyl(city, "Garden " + i, new Vector3(x, -25.3f, z), 6f + (float)rng.NextDouble() * 10f, 0.4f, B.Lit("C_Garden", B.Hex("A9D4B6"), 0.15f), false, false);
            }
        }
    }
}
