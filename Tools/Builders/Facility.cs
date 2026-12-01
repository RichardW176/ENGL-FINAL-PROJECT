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
        static Material floor, wall, ceiling, trim, metal, accent, lightPanel, glass, doorPanel, frameLight, screen, screenGlow, white,
            tower, towerGlow, ground, concrete, pipe, warm, mirrorMat, portraitMat, barMat, shutterMat, hiddenPanel;

        const float HallHalf = 3f, HallTop = 4.2f, HallZ0 = 9.2f, HallZ1 = 63f;
        static readonly float[] DoorZ = { 21f, 37f, 53f };
        static readonly float[] PartitionZ = { 27f, 43f, 59f };

        public static string Build()
        {
            var scene = B.NewScene();
            Materials();

            var sky = B.Custom("Sky_Facility", "CleanInstall/Sky");
            sky.SetColor("_Top", B.Hex("9CC3E6"));
            sky.SetColor("_Horizon", B.Hex("EDF4F7"));
            sky.SetColor("_Bottom", B.Hex("DDE7EA"));
            sky.SetFloat("_Exponent", 0.7f);
            sky.SetVector("_SunDir", new Vector4(0.8f, 0.35f, 0.3f, 0f));
            sky.SetColor("_SunColor", B.Hex("FFF6E6"));
            sky.SetFloat("_SunGlow", 6f);
            sky.SetFloat("_SunStrength", 0.35f);
            B.Environment(B.Hex("C9D6DC"), B.Hex("B4C0C6"), B.Hex("8E989E"), sky, true, B.Hex("E6EEF2"), 0.0032f);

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

            B.Sun(lights, "Top Light", new Vector3(90f, 0f, 0f), B.Hex("F2FAFF"), 0.3f, true);
            B.GlobalVolume(lights, "Global Volume", "Facility", p =>
            {
                var tone = B.Fx<Tonemapping>(p);
                tone.mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.4f);
                bloom.threshold.Override(1.15f);
                bloom.scatter.Override(0.72f);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.05f);
                color.contrast.Override(8f);
                color.saturation.Override(-6f);
                var wb = B.Fx<WhiteBalance>(p);
                wb.temperature.Override(-7f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.2f);
                vig.smoothness.Override(0.5f);
            });

            Intake(level, env, lights);
            Hall(level, env, lights, hallLights, strips, shutters, displays);
            Release(level, env, lights, hallLights);
            City(B.Group(root, "City"));

            level.hallLights = hallLights.ToArray();
            level.accentStrips = strips.ToArray();
            level.shutters = shutters.ToArray();
            level.displays = displays.ToArray();

            B.Probe(lights, "Probe Intake", new Vector3(0f, 1.8f, 4.5f), new Vector3(8f, 3.6f, 9f));
            B.Probe(lights, "Probe Hall A", new Vector3(0f, 2.1f, 18f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Hall B", new Vector3(0f, 2.1f, 36f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Hall C", new Vector3(0f, 2.1f, 54f), new Vector3(6f, 4.2f, 18f));
            B.Probe(lights, "Probe Release", new Vector3(0f, 3f, 71f), new Vector3(12f, 6f, 16f));

            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawnIntake.position, 0f);
            player.transform.SetAsFirstSibling();

            B.SaveScene(scene, "Facility");
            return "Facility built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers, " + root.GetComponentsInChildren<Light>(true).Length + " lights";
        }

        static void Materials()
        {
            floor = B.Lit("F_Floor", B.Hex("E6ECEF"), 0.86f);
            wall = B.Lit("F_Wall", B.Hex("F1F4F5"), 0.28f);
            ceiling = B.Lit("F_Ceiling", B.Hex("F6F8F9"), 0.1f);
            trim = B.Lit("F_Trim", B.Hex("232D36"), 0.62f);
            metal = B.Lit("F_Metal", B.Hex("C6CED4"), 0.82f, 0.85f);
            accent = B.Glow("F_Accent", B.Hex("45DCCB"), 2.6f);
            lightPanel = B.Glow("F_LightPanel", B.Hex("EAFBF8"), 1.7f);
            glass = B.Glass("F_Glass", B.Hex("CFF1EE", 0.12f), 0.96f);
            doorPanel = B.Lit("F_DoorPanel", B.Hex("DCE3E7"), 0.72f, 0.1f);
            frameLight = B.Glow("F_DoorFrameLight", B.Hex("45DCCB"), 1.5f);
            screen = B.Lit("F_Screen", B.Hex("0B1016"), 0.9f);
            screenGlow = B.Glow("F_ScreenGlow", B.Hex("2FAFA2"), 0.55f);
            white = B.Glow("F_White", Color.white, 3.2f);
            tower = B.Lit("C_Tower", B.Hex("DDE6EB"), 0.45f);
            towerGlow = B.Glow("C_TowerGlow", B.Hex("8FE9DF"), 1.2f);
            ground = B.Lit("C_Ground", B.Hex("D7E4DD"), 0.2f);
            concrete = B.Lit("X_Concrete", B.Hex("3B3936"), 0.12f);
            pipe = B.Lit("X_Pipe", B.Hex("6A5846"), 0.55f, 0.7f);
            warm = B.Glow("X_Warm", B.Hex("FFC98A"), 5f);
            shutterMat = B.Lit("F_Shutter", B.Hex("D3DADF"), 0.5f, 0.3f);
            hiddenPanel = B.Lit("F_HiddenPanel", B.Hex("F1F4F5"), 0.28f);
            mirrorMat = B.Custom("F_Mirror", "CleanInstall/Mirror");
            portraitMat = B.Custom("F_Portrait", "Universal Render Pipeline/Unlit");
            portraitMat.SetColor("_BaseColor", Color.white);
            barMat = B.Custom("F_Bar", "Universal Render Pipeline/Unlit");
            barMat.SetColor("_BaseColor", B.Hex("45DCCB"));
        }

        // ------------------------------------------------------------------ shell helpers
        /// <summary>Wall on a plane of constant Z.</summary>
        static GameObject WallZ(Transform p, string n, float z, float x0, float x1, float y0, float y1, Material m, float thick = 0.2f) =>
            B.Box(p, n, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), thick), m);

        /// <summary>Wall on a plane of constant X.</summary>
        static GameObject WallX(Transform p, string n, float x, float z0, float z1, float y0, float y1, Material m, float thick = 0.2f) =>
            B.Box(p, n, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(thick, Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), m);

        static SlidingDoor MakeDoor(Transform parent, string name, Vector3 center, float yaw, float width, float height, Material m, bool blocker, float thickness = 0.06f)
        {
            var root = B.Group(parent, name, center);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var l = B.Box(root, "Left", new Vector3(-width * 0.25f, 0f, 0f), new Vector3(width * 0.5f, height, thickness), m);
            var r = B.Box(root, "Right", new Vector3(width * 0.25f, 0f, 0f), new Vector3(width * 0.5f, height, thickness), m);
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

        // ------------------------------------------------------------------ intake
        static void Intake(FacilityLevel level, Transform env, Transform lights)
        {
            var r = B.Group(env, "Intake Room");
            const float h = 3.6f;
            B.Box(r, "Floor", new Vector3(0f, -0.1f, 4.6f), new Vector3(8.4f, 0.2f, 9.4f), floor);
            B.Box(r, "Ceiling", new Vector3(0f, h + 0.1f, 4.6f), new Vector3(8.4f, 0.2f, 9.4f), ceiling, true, false);
            WallZ(r, "Wall Back", -0.1f, -4.2f, 4.2f, 0f, h, wall);
            WallX(r, "Wall Left", -4.1f, 0f, 9.2f, 0f, h, wall);
            WallX(r, "Wall Right", 4.1f, 0f, 9.2f, 0f, h, wall);
            WallZ(r, "Wall Front L", 9.1f, -4.2f, -0.9f, 0f, h, wall);
            WallZ(r, "Wall Front R", 9.1f, 0.9f, 4.2f, 0f, h, wall);
            WallZ(r, "Wall Front Top", 9.1f, -0.9f, 0.9f, 2.5f, h, wall);
            B.Box(r, "Door Frame L", new Vector3(-0.95f, 1.25f, 8.98f), new Vector3(0.1f, 2.5f, 0.06f), trim, false);
            B.Box(r, "Door Frame R", new Vector3(0.95f, 1.25f, 8.98f), new Vector3(0.1f, 2.5f, 0.06f), trim, false);
            B.Box(r, "Door Frame T", new Vector3(0f, 2.55f, 8.98f), new Vector3(2f, 0.1f, 0.06f), trim, false);
            B.Box(r, "Door Light", new Vector3(0f, 2.64f, 8.97f), new Vector3(1.8f, 0.03f, 0.03f), accent, false, false);
            level.intakeDoor = MakeDoor(r, "Intake Door", new Vector3(0f, 1.25f, 9.1f), 0f, 1.8f, 2.5f, doorPanel, true);
            B.Text(r, "Door Sign", "TO RELEASE", new Vector3(0f, 2.95f, 8.98f), new Vector3(0f, 0f, 0f), 1.5f, B.Hex("5A6A75"), FontKind.Mono, 3f, 0.4f, TextAlignmentOptions.Center, 22f);

            // light
            for (int i = 0; i < 2; i++)
            {
                float z = 2.6f + i * 3.8f;
                B.Box(r, "Light Panel " + i, new Vector3(0f, h - 0.01f, z), new Vector3(2.6f, 0.02f, 1.1f), lightPanel, false, false);
                B.PointLight(lights, "Intake Light " + i, new Vector3(0f, h - 0.55f, z), B.Hex("EFFBFA"), 4.4f, 9f);
            }
            B.Box(r, "Skirting L", new Vector3(-3.985f, 0.05f, 4.5f), new Vector3(0.03f, 0.04f, 9f), accent, false, false);
            B.Box(r, "Skirting R", new Vector3(3.985f, 0.05f, 4.5f), new Vector3(0.03f, 0.04f, 9f), accent, false, false);

            // the pod she wakes in
            var pod = B.Group(r, "Pod", new Vector3(0f, 0f, 1.25f));
            B.Cyl(pod, "Platform", new Vector3(0f, 0.05f, 0f), 2.2f, 0.1f, metal);
            B.Cyl(pod, "Platform Ring", new Vector3(0f, 0.105f, 0f), 2.05f, 0.012f, accent, false, false);
            B.Box(pod, "Pillar L", new Vector3(-0.95f, 1.3f, -0.75f), new Vector3(0.16f, 2.6f, 0.16f), trim);
            B.Box(pod, "Pillar R", new Vector3(0.95f, 1.3f, -0.75f), new Vector3(0.16f, 2.6f, 0.16f), trim);
            B.Box(pod, "Arch", new Vector3(0f, 2.6f, -0.75f), new Vector3(2.06f, 0.16f, 0.16f), trim, false);
            B.Box(pod, "Back Panel", new Vector3(0f, 1.3f, -0.9f), new Vector3(1.74f, 2.44f, 0.06f), screen, false);
            B.Box(pod, "Back Glow", new Vector3(0f, 1.3f, -0.86f), new Vector3(1.5f, 0.02f, 0.02f), accent, false, false);
            B.Box(pod, "Back Glow V", new Vector3(0f, 1.3f, -0.86f), new Vector3(0.02f, 2.2f, 0.02f), accent, false, false);
            B.Text(pod, "Pod Label", Story.Designation, new Vector3(0f, 2.86f, -0.66f), new Vector3(0f, 180f, 0f), 1.3f, B.Hex("5A6A75"), FontKind.Mono, 3f, 0.4f, TextAlignmentOptions.Center, 20f);
            level.spawnIntake = B.Point(level.transform, "Spawn Intake", new Vector3(0f, 0.12f, 1.25f), 0f);

            // mirror on the left wall
            var mirror = B.Group(r, "Mirror", new Vector3(-3.955f, 1.32f, 4.5f));
            mirror.localRotation = Quaternion.Euler(0f, 90f, 0f);   // +Z (the reflecting side) faces into the room
            var glassQuad = B.Quad(mirror, "Surface", Vector3.zero, new Vector2(1.5f, 2.3f), mirrorMat, new Vector3(0f, 180f, 0f));
            var pm = mirror.gameObject.AddComponent<PlanarMirror>();
            pm.surface = glassQuad.GetComponent<Renderer>();
            B.Box(r, "Mirror Frame", new Vector3(-3.985f, 1.32f, 4.5f), new Vector3(0.03f, 2.42f, 1.62f), trim, false);
            B.Box(r, "Mirror Light", new Vector3(-3.95f, 2.6f, 4.5f), new Vector3(0.04f, 0.04f, 1.6f), accent, false, false);
            B.PointLight(lights, "Mirror Light", new Vector3(-2.9f, 2.5f, 4.5f), B.Hex("EFFBFA"), 3f, 4.5f);
            level.mirrorPoint = B.Point(level.transform, "Mirror Point", new Vector3(-2.4f, 0f, 4.5f));
            level.mirrorLook = B.Point(level.transform, "Mirror Look", new Vector3(-3.95f, 1.45f, 4.5f));

            // intake console by the door
            var console = B.Group(r, "Intake Console", new Vector3(2.35f, 0f, 7.35f));
            B.Box(console, "Pedestal", new Vector3(0f, 0.5f, 0.05f), new Vector3(0.55f, 1f, 0.38f), trim);
            B.Box(console, "Base", new Vector3(0f, 0.03f, 0.05f), new Vector3(0.9f, 0.06f, 0.7f), metal, false);
            var head = B.Group(console, "Head", new Vector3(0f, 1.24f, -0.02f));
            head.localRotation = Quaternion.Euler(18f, 0f, 0f);
            B.Box(head, "Screen Body", Vector3.zero, new Vector3(1.05f, 0.68f, 0.06f), trim, false);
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
        static void Hall(FacilityLevel level, Transform env, Transform lights, List<Light> hallLights, List<Renderer> strips, List<Transform> shutters, List<WallDisplay> displays)
        {
            var hgroup = B.Group(env, "Hall");
            float len = HallZ1 - HallZ0, mid = (HallZ0 + HallZ1) * 0.5f;
            B.Box(hgroup, "Floor", new Vector3(0f, -0.1f, mid), new Vector3(6.4f, 0.2f, len), floor);
            B.Box(hgroup, "Ceiling", new Vector3(0f, HallTop + 0.1f, mid), new Vector3(6.4f, 0.2f, len), ceiling, true, false);

            // left wall, broken by the three memory doors
            float zPrev = HallZ0;
            for (int i = 0; i < 3; i++)
            {
                float z0 = DoorZ[i] - 0.8f, z1 = DoorZ[i] + 0.8f;
                WallX(hgroup, "Wall L " + i, -3.1f, zPrev, z0, 0f, HallTop, wall);
                WallX(hgroup, "Wall L Top " + i, -3.1f, z0, z1, 2.4f, HallTop, wall);
                zPrev = z1;
            }
            WallX(hgroup, "Wall L End", -3.1f, zPrev, HallZ1, 0f, HallTop, wall);

            // right wall: a long band of windows onto the city
            float[] w0 = { 13f, 29f, 45f }, w1 = { 19f, 35f, 51f };
            WallX(hgroup, "Wall R Sill", 3.1f, HallZ0, HallZ1, 0f, 0.9f, wall);
            WallX(hgroup, "Wall R Header", 3.1f, HallZ0, HallZ1, 3.3f, HallTop, wall);
            float zp = HallZ0;
            for (int i = 0; i < 3; i++)
            {
                WallX(hgroup, "Wall R Pier " + i, 3.1f, zp, w0[i], 0.9f, 3.3f, wall);
                zp = w1[i];
                var win = B.Group(hgroup, "Window " + i, new Vector3(3.1f, 2.1f, (w0[i] + w1[i]) * 0.5f));
                B.Box(win, "Glass", Vector3.zero, new Vector3(0.04f, 2.4f, 6f), glass, true, false);
                B.Box(win, "Mullion A", new Vector3(0f, 0f, -1f), new Vector3(0.08f, 2.4f, 0.05f), trim, false);
                B.Box(win, "Mullion B", new Vector3(0f, 0f, 1f), new Vector3(0.08f, 2.4f, 0.05f), trim, false);
                // roll-down shutter, outside the glass; it lowers as her standing falls
                var shutter = B.Box(hgroup, "Shutter " + i, new Vector3(3.3f, 4.55f, (w0[i] + w1[i]) * 0.5f), new Vector3(0.06f, 2.5f, 6.1f), shutterMat, false, false);
                shutters.Add(B.Dynamic(shutter.transform));
            }
            WallX(hgroup, "Wall R Pier End", 3.1f, zp, HallZ1, 0.9f, 3.3f, wall);

            // floor-level light lines along both walls
            strips.Add(B.Box(hgroup, "Strip L", new Vector3(-2.985f, 0.05f, mid), new Vector3(0.03f, 0.04f, len), accent, false, false).GetComponent<Renderer>());
            strips.Add(B.Box(hgroup, "Strip R", new Vector3(2.985f, 0.05f, mid), new Vector3(0.03f, 0.04f, len), accent, false, false).GetComponent<Renderer>());

            // ceiling lights
            for (float z = 12f; z <= 60.5f; z += 6f)
            {
                B.Box(hgroup, "Light Panel", new Vector3(0f, HallTop - 0.01f, z), new Vector3(3.2f, 0.02f, 0.5f), lightPanel, false, false);
                hallLights.Add(B.PointLight(lights, "Hall Light", new Vector3(0f, HallTop - 0.6f, z), B.Hex("EFFBFA"), 5.5f, 9.5f));
            }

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
            var wellLight = B.PointLight(well, "Well Light", new Vector3(0.5f, 1.4f, 0f), Color.white, 14f, 7f);
            md.lightWell = well.gameObject;
            well.gameObject.SetActive(false);

            // frame with status light
            var frame = new List<Renderer>();
            B.Box(root, "Frame L", new Vector3(0.11f, 1.2f, -0.86f), new Vector3(0.06f, 2.52f, 0.12f), trim, false);
            B.Box(root, "Frame R", new Vector3(0.11f, 1.2f, 0.86f), new Vector3(0.06f, 2.52f, 0.12f), trim, false);
            B.Box(root, "Frame T", new Vector3(0.11f, 2.46f, 0f), new Vector3(0.06f, 0.12f, 1.84f), trim, false);
            frame.Add(B.Box(root, "Frame Light L", new Vector3(0.15f, 1.2f, -0.86f), new Vector3(0.02f, 2.4f, 0.03f), frameLight, false, false).GetComponent<Renderer>());
            frame.Add(B.Box(root, "Frame Light R", new Vector3(0.15f, 1.2f, 0.86f), new Vector3(0.02f, 2.4f, 0.03f), frameLight, false, false).GetComponent<Renderer>());
            frame.Add(B.Box(root, "Frame Light T", new Vector3(0.15f, 2.46f, 0f), new Vector3(0.02f, 0.03f, 1.75f), frameLight, false, false).GetComponent<Renderer>());
            md.frameLights = frame.ToArray();
            md.glow = B.PointLight(root, "Door Glow", new Vector3(0.9f, 2.1f, 0f), B.Hex("45DCCB"), 1.2f, 4f);

            // plaque: text on a wall facing +X reads with euler (0, -90, 0)
            var e = new Vector3(0f, -90f, 0f);
            B.Box(root, "Plaque", new Vector3(0.115f, 1.62f, 1.75f), new Vector3(0.03f, 1.05f, 1.3f), screen, false);
            md.indexText = B.Text(root, "Index", Memories.Index(memory), new Vector3(0.135f, 2.0f, 1.75f), e, 0.62f, B.Hex("45DCCB"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 14f);
            md.titleText = B.Text(root, "Title", Memories.Title(memory), new Vector3(0.135f, 1.72f, 1.75f), e, 1.55f, Color.white, FontKind.Sans, 1.1f, 0.34f, TextAlignmentOptions.Left, 4f);
            md.flagText = B.Text(root, "Flag", Memories.Flag(memory), new Vector3(0.135f, 1.44f, 1.75f), e, 0.56f, B.Hex("FFB24D"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 6f);
            md.statusText = B.Text(root, "Status", "QUEUED", new Vector3(0.135f, 1.22f, 1.75f), e, 0.56f, B.Hex("8C98A2"), FontKind.Mono, 1.1f, 0.2f, TextAlignmentOptions.Left, 14f);
            B.Text(root, "Numeral", "0" + (int)memory, new Vector3(0.115f, 3.2f, 0f), e, 5.2f, B.Hex("C9D3D9"), FontKind.Sans, 2f, 0.9f, TextAlignmentOptions.Center, 6f);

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
            B.Box(root, "Body", new Vector3(-0.005f, 0f, 0f), new Vector3(0.05f, 1.4f, 2.5f), trim, false);
            B.Box(root, "Screen", new Vector3(-0.035f, 0f, 0f), new Vector3(0.012f, 1.3f, 2.4f), screen, false, false);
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
            B.Box(root, "Post L", new Vector3(-1.03f, HallTop * 0.5f, 0f), new Vector3(0.06f, HallTop, 0.1f), trim, false);
            B.Box(root, "Post R", new Vector3(1.03f, HallTop * 0.5f, 0f), new Vector3(0.06f, HallTop, 0.1f), trim, false);
            B.Box(root, "Header", new Vector3(0f, 2.68f, 0f), new Vector3(2.12f, 0.06f, 0.1f), trim, false);
            strips.Add(B.Box(root, "Header Light", new Vector3(0f, 2.62f, 0f), new Vector3(2f, 0.025f, 0.11f), accent, false, false).GetComponent<Renderer>());
            return MakeDoor(root, "Glass Door", new Vector3(0f, 1.325f, 0f), 0f, 2f, 2.65f, glass, true, 0.04f);
        }

        // ------------------------------------------------------------------ release hall
        static void Release(FacilityLevel level, Transform env, Transform lights, List<Light> hallLights)
        {
            var r = B.Group(env, "Release Hall");
            const float h = 6f, z0 = HallZ1, z1 = 79f;
            float mid = (z0 + z1) * 0.5f, len = z1 - z0;
            B.Box(r, "Floor", new Vector3(0f, -0.1f, mid), new Vector3(12.4f, 0.2f, len + 0.4f), floor);
            B.Box(r, "Ceiling", new Vector3(0f, h + 0.1f, mid), new Vector3(12.4f, 0.2f, len + 0.4f), ceiling, true, false);
            WallZ(r, "Wall Front L", z0 - 0.1f, -6.2f, -3.2f, 0f, h, wall);
            WallZ(r, "Wall Front R", z0 - 0.1f, 3.2f, 6.2f, 0f, h, wall);
            WallZ(r, "Wall Front Top", z0 - 0.1f, -3.2f, 3.2f, HallTop + 0.2f, h, wall);
            WallX(r, "Wall Right", 6.1f, z0, z1, 0f, h, wall);
            // left wall, with the opening that nobody is supposed to notice
            const float ez = 74f;
            WallX(r, "Wall Left A", -6.1f, z0, ez - 0.9f, 0f, h, wall);
            WallX(r, "Wall Left B", -6.1f, ez + 0.9f, z1, 0f, h, wall);
            WallX(r, "Wall Left Top", -6.1f, ez - 0.9f, ez + 0.9f, 2.4f, h, wall);
            level.hiddenExit = MakeDoor(r, "Hidden Exit", new Vector3(-6.025f, 1.2f, ez), -90f, 1.8f, 2.4f, hiddenPanel, true, 0.05f);
            // back wall with the gate
            WallZ(r, "Wall Back L", z1 + 0.1f, -6.2f, -2f, 0f, h, wall);
            WallZ(r, "Wall Back R", z1 + 0.1f, 2f, 6.2f, 0f, h, wall);
            WallZ(r, "Wall Back Top", z1 + 0.1f, -2f, 2f, 5f, h, wall);
            level.releaseGate = MakeDoor(r, "Release Gate", new Vector3(0f, 2.5f, z1 + 0.1f), 0f, 4f, 5f, doorPanel, true, 0.1f);
            B.Box(r, "Gate Frame L", new Vector3(-2.06f, 2.5f, z1 - 0.03f), new Vector3(0.12f, 5.1f, 0.08f), trim, false);
            B.Box(r, "Gate Frame R", new Vector3(2.06f, 2.5f, z1 - 0.03f), new Vector3(0.12f, 5.1f, 0.08f), trim, false);
            B.Box(r, "Gate Frame T", new Vector3(0f, 5.06f, z1 - 0.03f), new Vector3(4.24f, 0.12f, 0.08f), trim, false);
            B.Box(r, "Gate Line L", new Vector3(-2.06f, 2.5f, z1 - 0.08f), new Vector3(0.03f, 5f, 0.02f), accent, false, false);
            B.Box(r, "Gate Line R", new Vector3(2.06f, 2.5f, z1 - 0.08f), new Vector3(0.03f, 5f, 0.02f), accent, false, false);
            B.Box(r, "Gate Line T", new Vector3(0f, 5.06f, z1 - 0.08f), new Vector3(4.15f, 0.03f, 0.02f), accent, false, false);
            level.gateText = B.Text(r, "Gate Text", "RELEASE", new Vector3(0f, 5.52f, z1 - 0.02f), Vector3.zero, 4.2f, B.Hex("5A6A75"), FontKind.Sans, 8f, 0.7f, TextAlignmentOptions.Center, 60f);

            // what waits beyond the gate: only light
            var beyond = B.Group(r, "Beyond", new Vector3(0f, 0f, z1 + 0.3f));
            B.Box(beyond, "Floor", new Vector3(0f, -0.1f, 3f), new Vector3(4.4f, 0.2f, 6f), white, true, false);
            B.Box(beyond, "Back", new Vector3(0f, 2.5f, 6f), new Vector3(4.4f, 5.2f, 0.1f), white, true, false);
            B.Box(beyond, "Left", new Vector3(-2.2f, 2.5f, 3f), new Vector3(0.1f, 5.2f, 6f), white, true, false);
            B.Box(beyond, "Right", new Vector3(2.2f, 2.5f, 3f), new Vector3(0.1f, 5.2f, 6f), white, true, false);
            B.Box(beyond, "Top", new Vector3(0f, 5.1f, 3f), new Vector3(4.4f, 0.1f, 6f), white, false, false);
            B.PointLight(beyond, "Beyond Light", new Vector3(0f, 2.6f, 1.2f), Color.white, 40f, 22f);
            level.gateLight = beyond.gameObject;
            beyond.gameObject.SetActive(false);
            level.gateThreshold = B.Point(level.transform, "Gate Threshold", new Vector3(0f, 0f, z1 + 1.6f));

            // the terminal
            var term = B.Group(r, "Release Terminal", new Vector3(0f, 0f, 71.2f));
            B.Cyl(term, "Dais", new Vector3(0f, 0.04f, 0f), 4.4f, 0.08f, metal);
            B.Cyl(term, "Dais Ring", new Vector3(0f, 0.085f, 0f), 4.2f, 0.012f, accent, false, false);
            B.Box(term, "Pedestal", new Vector3(0f, 0.6f, 0.1f), new Vector3(0.8f, 1.05f, 0.42f), trim);
            var head = B.Group(term, "Head", new Vector3(0f, 1.5f, 0f));
            head.localRotation = Quaternion.Euler(12f, 0f, 0f);
            B.Box(head, "Screen Body", Vector3.zero, new Vector3(1.9f, 1.12f, 0.07f), trim, false);
            B.Quad(head, "Screen", new Vector3(0f, 0f, -0.037f), new Vector2(1.8f, 1.02f), B.Glow("F_TerminalGlow", B.Hex("EAF6F4"), 0.9f));
            B.Text(head, "Screen Text", "<size=55%>STEP 5 OF 5</size>\nRELEASE", new Vector3(0f, 0f, -0.04f), Vector3.zero, 1.9f, B.Hex("0F8F86"), FontKind.Mono, 1.7f, 0.8f, TextAlignmentOptions.Center, 16f);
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

            // pillars and light
            var relLights = new List<Light>();
            foreach (float x in new[] { -4.8f, 4.8f })
                foreach (float z in new[] { 65.5f, 76.5f })
                {
                    B.Box(r, "Pillar", new Vector3(x, h * 0.5f, z), new Vector3(0.6f, h, 0.6f), wall);
                    B.Box(r, "Pillar Line", new Vector3(x - Mathf.Sign(x) * 0.31f, h * 0.5f, z), new Vector3(0.02f, h - 0.4f, 0.04f), accent, false, false);
                }
            foreach (var p in new[] { new Vector3(-3f, 5.2f, 67f), new Vector3(3f, 5.2f, 67f), new Vector3(-3f, 5.2f, 75f), new Vector3(3f, 5.2f, 75f) })
            {
                B.Box(r, "Light Panel", new Vector3(p.x, h - 0.01f, p.z), new Vector3(1.6f, 0.02f, 1.6f), lightPanel, false, false);
                relLights.Add(B.PointLight(lights, "Release Light", p, B.Hex("EFFBFA"), 8f, 12f));
            }
            level.releaseLights = relLights.ToArray();

            // the way out that is not on the floor plan
            var pass = B.Group(r, "Exit Passage", new Vector3(-6.2f, 0f, ez));
            const float pl = 12f;
            B.Box(pass, "Floor", new Vector3(-pl * 0.5f, -0.1f, 0f), new Vector3(pl, 0.2f, 2.2f), concrete);
            B.Box(pass, "Ceiling", new Vector3(-pl * 0.5f, 2.7f, 0f), new Vector3(pl, 0.2f, 2.2f), concrete, true, false);
            B.Box(pass, "Wall A", new Vector3(-pl * 0.5f, 1.3f, -1.15f), new Vector3(pl, 2.8f, 0.2f), concrete);
            B.Box(pass, "Wall B", new Vector3(-pl * 0.5f, 1.3f, 1.15f), new Vector3(pl, 2.8f, 0.2f), concrete);
            B.Box(pass, "End Glow", new Vector3(-pl - 0.05f, 1.3f, 0f), new Vector3(0.1f, 2.6f, 2.2f), warm, true, false);
            B.Prim(PrimitiveType.Cylinder, pass, "Pipe A", new Vector3(-pl * 0.5f, 2.4f, -0.8f), new Vector3(0.12f, pl * 0.5f, 0.12f), pipe, false, true, new Vector3(0f, 0f, 90f));
            B.Prim(PrimitiveType.Cylinder, pass, "Pipe B", new Vector3(-pl * 0.5f, 2.25f, 0.85f), new Vector3(0.07f, pl * 0.5f, 0.07f), pipe, false, true, new Vector3(0f, 0f, 90f));
            for (int i = 0; i < 3; i++)
            {
                float x = -2.5f - i * 3.4f;
                B.Box(pass, "Bulb " + i, new Vector3(x, 2.52f, 0f), new Vector3(0.12f, 0.05f, 0.12f), warm, false, false);
                B.PointLight(pass, "Bulb Light " + i, new Vector3(x, 2.2f, 0f), B.Hex("FFC98A"), 1.6f, 4.5f);
            }
            level.exitLight = B.PointLight(pass, "Daylight", new Vector3(-pl + 1.2f, 1.5f, 0f), B.Hex("FFE2B8"), 0f, 12f);
            level.exitPassage = pass.gameObject;
            pass.gameObject.SetActive(false);
            level.exitEntrance = B.Point(level.transform, "Exit Entrance", new Vector3(-6.9f, 0f, ez));
            level.exitThreshold = B.Point(level.transform, "Exit Threshold", new Vector3(-6.2f - pl + 1.6f, 0f, ez));
        }

        // ------------------------------------------------------------------ the city outside
        static void City(Transform city)
        {
            B.Box(city, "Ground", new Vector3(120f, -26f, 40f), new Vector3(500f, 1f, 500f), ground, false, false);
            var rng = new System.Random(2077);
            for (int i = 0; i < 46; i++)
            {
                float x = 26f + (float)rng.NextDouble() * 170f;
                float z = -60f + (float)rng.NextDouble() * 200f;
                float w = 8f + (float)rng.NextDouble() * 12f;
                float d = 8f + (float)rng.NextDouble() * 12f;
                float hgt = 34f + (float)rng.NextDouble() * 90f * Mathf.Clamp01(x / 120f + 0.3f);
                var t = B.Box(city, "Tower " + i, new Vector3(x, -25.5f + hgt * 0.5f, z), new Vector3(w, hgt, d), tower, false, false);
                if (i % 3 == 0)
                    B.Box(city, "Tower Line " + i, new Vector3(x - w * 0.5f - 0.05f, -25.5f + hgt * 0.5f, z), new Vector3(0.1f, hgt * 0.9f, 0.4f), towerGlow, false, false);
            }
            for (int i = 0; i < 14; i++)
            {
                float x = 14f + (float)rng.NextDouble() * 60f;
                float z = -20f + (float)rng.NextDouble() * 110f;
                B.Cyl(city, "Garden " + i, new Vector3(x, -25.3f, z), 6f + (float)rng.NextDouble() * 10f, 0.4f, B.Lit("C_Garden", B.Hex("B9DCC3"), 0.15f), false, false);
            }
        }
    }
}
