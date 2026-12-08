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
        static Material floor, wall, ceiling, trim, accent, lightPanel, cove, beamMat, glassMat, padBase, padRing, padFill, panelMat, signEdge, crackMat;

        // an answer pad: a low glowing disc with a chamfered edge, and a dark plate raised on it
        static readonly Vector2[] RingProfile = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.008f), new Vector2(0.988f, 0.016f), new Vector2(0.988f, 0.016f), new Vector2(0f, 0.016f) };
        static readonly Vector2[] BaseProfile = { new Vector2(0.89f, 0.012f), new Vector2(0.89f, 0.019f), new Vector2(0.882f, 0.024f), new Vector2(0.882f, 0.024f), new Vector2(0f, 0.024f) };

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
            Shape.Begin("Mirror");
            floor = B.Surface("M_Floor", B.Hex("D6DDE2"), 0.84f, B.Pattern.Panels, new Vector2(1.5f, 1.5f), 0.008f, 0.32f, 0.3f, 0.016f, 0.006f, 0.05f, 2.5f, 0.04f);
            wall = B.Surface("M_Wall", B.Hex("E0E5E8"), 0.3f, B.Pattern.Panels, new Vector2(1.5f, 1.15f), 0.006f, 0.28f, 0.35f, 0.014f, 0.003f, 0.04f, 2f, 0.05f);
            ceiling = B.Surface("M_Ceiling", B.Hex("E8EDF0"), 0.1f, B.Pattern.Panels, new Vector2(0.75f, 0.75f), 0.006f, 0.22f, 0.2f, 0.012f, 0.002f, 0.03f, 3f, 0.02f);
            trim = B.Lit("M_Trim", B.Hex("202A33"), 0.45f);
            accent = B.Glow("M_Accent", B.Hex("45DCCB"), 2.4f);
            lightPanel = B.Glow("M_LightPanel", B.Hex("EAFBF8"), 2.4f);
            cove = B.Glow("M_Cove", B.Hex("E3F8F6"), 1.4f);
            beamMat = B.BeamMat("M_Beam", new Color(0.85f, 0.97f, 1f) * 0.6f, 0.22f, 0.6f, 0.55f, 1.3f, 0.35f, 0.3f);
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
            B.Environment(B.Hex("A9B8C1"), B.Hex("93A2AB"), B.Hex("78838B"), sky);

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
                B.Box(env, "Door" + tag, new Vector3(0f, 1.25f, m(0.03f)), new Vector3(1.8f, 2.5f, 0.05f), B.Lit("M_Door", B.Hex("D8DFE4"), 0.7f), false, false);
                B.RBox(env, "Door Frame L" + tag, new Vector3(-0.95f, 1.25f, m(0.05f)), new Vector3(0.1f, 2.5f, 0.06f), trim, false, false, radius: 0.012f);
                B.RBox(env, "Door Frame R" + tag, new Vector3(0.95f, 1.25f, m(0.05f)), new Vector3(0.1f, 2.5f, 0.06f), trim, false, false, radius: 0.012f);
                B.RBox(env, "Door Frame T" + tag, new Vector3(0f, 2.55f, m(0.05f)), new Vector3(2f, 0.1f, 0.06f), trim, false, false, radius: 0.012f);
                B.Box(env, "Door Light" + tag, new Vector3(0f, 2.64f, m(0.06f)), new Vector3(1.8f, 0.03f, 0.03f), accent, false, false);
                // lines of light along the floor and where the walls meet the ceiling, a dark line at waist height
                foreach (float sx in new[] { -1f, 1f })
                {
                    B.Box(env, "Strip" + tag, new Vector3(sx * (HalfX - 0.015f), 0.05f, m(4.5f)), new Vector3(0.03f, 0.04f, Depth - 0.2f), accent, false, false);
                    B.Box(env, "Cove" + tag, new Vector3(sx * (HalfX - 0.025f), Height - 0.04f, m(4.5f)), new Vector3(0.03f, 0.035f, Depth - 0.2f), cove, false, false);
                    B.Box(env, "Datum" + tag, new Vector3(sx * (HalfX - 0.006f), 1.02f, m(4.5f)), new Vector3(0.012f, 0.03f, Depth - 0.2f), trim, false, false);
                }
                // ceiling lights: a dark tray, a glowing plate, and the shaft of light under it
                foreach (float x in new[] { -3.5f, 3.5f })
                {
                    var at = new Vector3(x, Height, m(4.5f));
                    B.RBox(env, "Light Tray" + tag, at + new Vector3(0f, -0.03f, 0f), new Vector3(2.56f, 0.06f, 1.36f), trim, false, false, radius: 0.012f);
                    B.Slab(env, "Light Plate" + tag, at + new Vector3(0f, -0.066f, 0f), new Vector2(2.4f, 1.2f), 0.012f, 0.2f, lightPanel, false, false, new Vector3(90f, 0f, 0f));
                    var l = B.Scatter(B.PointLight(lights, "Light" + tag, at + new Vector3(0f, -0.6f, 0f), B.Hex("EFFBFA"), 6f, 11f), 0.4f);
                    B.Volume(env, "Light Beam" + tag, at + new Vector3(0f, -0.08f - 2f, 0f), new Vector3(4f, 4f, 2.8f), beamMat, default, l);
                    if (side == 1) whites.Add(l);
                }
            }
            level.herWhite = whites.ToArray();

            // what her side becomes as the truth reaches it
            var warm = new List<Light>
            {
                B.Scatter(B.PointLight(lights, "Her Amber", new Vector3(0f, 2.6f, 13.5f), B.Hex("FFB66B"), 9f, 11f), 1.7f),
                B.Scatter(B.PointLight(lights, "Her Rose", new Vector3(-4.5f, 1.8f, 15.5f), B.Hex("FF8FB8"), 5f, 8f), 1.7f),
                B.Scatter(B.PointLight(lights, "Her Blue", new Vector3(4.5f, 1.8f, 15.5f), B.Hex("7CC4FF"), 5f, 8f), 1.7f),
            };
            level.herWarm = warm.ToArray();

            // ---- the glass
            var divider = B.Group(env, "Divider");
            B.RBox(divider, "Sill", new Vector3(0f, 0.03f, PlaneZ), new Vector3(HalfX * 2f, 0.06f, 0.16f), trim, false, false);
            B.RBox(divider, "Head", new Vector3(0f, Height - 0.04f, PlaneZ), new Vector3(HalfX * 2f, 0.08f, 0.16f), trim, false, false);
            B.RBox(divider, "Post L", new Vector3(-HalfX + 0.05f, Height * 0.5f, PlaneZ), new Vector3(0.1f, Height, 0.16f), trim, false, false);
            B.RBox(divider, "Post R", new Vector3(HalfX - 0.05f, Height * 0.5f, PlaneZ), new Vector3(0.1f, Height, 0.16f), trim, false, false);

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
            md.gait = body.GetComponent<AvatarGait>();
            md.planeZ = PlaneZ;
            level.reflection = md;

            // ---- everything she kept, hanging in the air on her side
            // Set out a row at a time: the shorter phrases in the two lower rows, which have to part around the door,
            // and the longest two, which are set smallest, in the two stronger colours.
            string[] phrases =
            {
                // (all of them are words from her four memories: see IntakePuzzle, the Home builder and ShoreBoard)
                "two thick braids", "it jes grew", "we win by one", "page one of ours",
                "eleven times", "off the fire, then in", "say it with me", "come taste this",
                "we learned to breathe", "a princess from outer space", "nobody is watching my hands", "it was never lost",
            };
            string[] tints = { "E08A1E", "DB5A93", "3F93DB", "D19B25" };
            var rng = new System.Random(303);
            var frags = new List<TextMeshPro>();
            var fragRoot = B.Group(root, "Kept Things");
            // Three rows of four. Each row is set out from the true width of its phrases, so that no two of them run
            // into each other from any of the three pads. The rows step back as they come down: the lowest hangs
            // behind anywhere her reflection can walk, and the other two are over her head. The lower two part around
            // the door at her back, and the top one sits under the line of the statement signs as seen from the pads.
            float[] rowY = { 1.25f, 2.38f, 3.3f };
            float[] rowZ = { 17.3f, 16.3f, 15.3f };
            float[] rowDrift = { 0.15f, 0.06f, 0.06f };
            const float reach = 6.4f, between = 0.45f, doorClear = 1.5f;
            for (int row = 0; row < 3; row++)
            {
                var line = new TextMeshPro[4];
                var wide = new float[4];
                for (int c = 0; c < 4; c++)
                {
                    int i = row * 4 + c;
                    // long phrases are set smaller
                    float size = Mathf.Lerp(3.6f, 2.5f, Mathf.InverseLerp(10f, 27f, phrases[i].Length)) * (0.92f + (float)rng.NextDouble() * 0.16f);
                    line[c] = B.Text(fragRoot, "Kept " + i, phrases[i], Vector3.zero, Vector3.zero, size, B.Hex(tints[c]), FontKind.SansItalic, 7f, 0.7f);
                    line[c].ForceMeshUpdate();
                    wide[c] = line[c].textBounds.size.x;
                }
                if (row < 2)
                {
                    Spread(line, wide, 0, 2, -reach, -doorClear, between);
                    Spread(line, wide, 2, 2, doorClear, reach, between);
                }
                else Spread(line, wide, 0, 4, -reach, reach, between);

                foreach (var t in line)
                {
                    // Placed through the rect and not the transform: a text is a rect, and a position given to its
                    // transform once its mesh has been made is not what gets written into the scene.
                    t.rectTransform.anchoredPosition3D = new Vector3(t.rectTransform.anchoredPosition3D.x,
                        rowY[row] + ((float)rng.NextDouble() * 2f - 1f) * rowDrift[row], rowZ[row] + (float)rng.NextDouble() * 0.1f - 0.05f);
                    t.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 4f - 2f, 0f);
                    var fl = t.gameObject.AddComponent<Floaty>();
                    fl.height = 0.06f + (float)rng.NextDouble() * 0.06f;
                    fl.period = 5f + (float)rng.NextDouble() * 4f;
                    fl.sway = 3f;
                    frags.Add(t);
                }
            }
            level.fragments = frags.ToArray();

            B.GlobalVolume(lights, "Global Volume", "Mirror", p =>
            {
                B.Fx<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                var bloom = B.Fx<Bloom>(p);
                bloom.intensity.Override(0.75f);
                bloom.threshold.Override(1.0f);
                bloom.scatter.Override(0.76f);
                bloom.highQualityFiltering.Override(true);
                var color = B.Fx<ColorAdjustments>(p);
                color.postExposure.Override(0.0f);
                color.contrast.Override(14f);
                color.saturation.Override(0f);
                B.Fx<WhiteBalance>(p).temperature.Override(-8f);
                var split = B.Fx<SplitToning>(p);
                split.shadows.Override(B.Hex("7A9DB4"));
                split.highlights.Override(B.Hex("BFB29C"));
                split.balance.Override(-10f);
                var vig = B.Fx<Vignette>(p);
                vig.intensity.Override(0.3f);
                vig.smoothness.Override(0.5f);
                var grain = B.Fx<FilmGrain>(p);
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(0.16f);
                grain.response.Override(0.7f);
            });
            // The same pale haze as the facility. The lamps glow in it strongly here, so that when her side turns
            // amber, rose and blue the air behind the glass turns with it.
            var air = B.Air(lights, s =>
            {
                s.hazeColor = new Color(0.76f, 0.85f, 0.9f);
                s.hazeDensity = 0.03f;
                s.hazeMax = 0.6f;
                s.hazeStart = 1.5f;
                s.farColor = new Color(0.8f, 0.87f, 0.92f);
                s.farDensity = 0.002f;
                s.mistDensity = 0f;
                s.sunColor = Color.black;
                s.skyAmount = 1f;
                s.lampScatter = 0.009f;
            });
            air.lampReach = 0.5f;
            B.Motes(root, "Motes", new Vector3(0f, 2.2f, 9f), new Vector3(13f, 3.6f, 17f), 130, new Color(0.9f, 1f, 1f, 0.5f));
            B.Sun(lights, "Top Light", new Vector3(90f, 0f, 0f), B.Hex("F2FAFF"), 0.25f, false);
            B.Probe(lights, "Probe Near", new Vector3(0f, Height * 0.5f, 4.5f), new Vector3(HalfX * 2f, Height, Depth));
            B.Probe(lights, "Probe Far", new Vector3(0f, Height * 0.5f, 13.5f), new Vector3(HalfX * 2f, Height, Depth));

            level.spawn = B.Point(root, "Spawn", new Vector3(0f, 0f, 1.6f), 0f);
            B.MarkStatic(env);
            var player = B.PlacePlayer(level.spawn.position, 0f);
            player.transform.SetAsFirstSibling();
            Shape.End();
            B.SaveScene(scene, "Mirror");
            return "Mirror built: " + root.GetComponentsInChildren<Renderer>(true).Length + " renderers";
        }

        /// <summary>Sets part of a row of phrases side by side between two points: a little smaller if they would not
        /// otherwise fit with the gap they are owed, and with whatever room is left over shared out between them and
        /// at the two ends.</summary>
        static void Spread(TextMeshPro[] line, float[] wide, int from, int count, float x0, float x1, float gap)
        {
            float total = 0f;
            for (int k = from; k < from + count; k++) total += wide[k];
            float room = x1 - x0;
            float fit = Mathf.Min(1f, (room - gap * (count - 1)) / total);
            float spare = room - total * fit;
            float step = Mathf.Max(gap, spare / count);
            float x = x0 + (spare - step * (count - 1)) * 0.5f;
            for (int k = from; k < from + count; k++)
            {
                float w = wide[k] * fit;
                line[k].fontSize *= fit;
                line[k].rectTransform.anchoredPosition3D = new Vector3(x + w * 0.5f, 0f, 0f);
                x += w + step;
            }
        }

        static AnswerPad Pad(Transform root, int index, float x)
        {
            const float z = 5.8f, panelZ = 8.5f;
            var pad = B.Group(root, "Pad " + index, new Vector3(x, 0f, z));
            var ap = pad.gameObject.AddComponent<AnswerPad>();
            ap.radius = 0.9f;
            ap.ring = B.Turned(pad, "Ring", Vector3.zero, RingProfile, padRing, 56, false).GetComponent<Renderer>();
            B.Turned(pad, "Base", Vector3.zero, BaseProfile, padBase, 56, false);
            var fill = B.Prim(PrimitiveType.Cylinder, pad, "Fill", new Vector3(0f, 0.02f, 0f), new Vector3(1.7f, 0.006f, 1.7f), padFill, false, false);
            ap.fill = fill.transform;
            ap.fillRenderer = fill.GetComponent<Renderer>();

            // the statement: a sign hanging high over the glass line, tipped down, so it never hides who is behind the glass.
            // It carries the statement and nothing else. The strip along its top stays empty until she has affirmed it,
            // and only then does the facility's verdict come up there.
            var panel = B.Group(pad, "Sign", new Vector3(0f, 2.92f, panelZ - z));
            panel.localRotation = Quaternion.Euler(-13f, 0f, 0f);
            B.Slab(panel, "Backing", Vector3.zero, new Vector2(3.3f, 1.3f), 0.02f, 0.08f, panelMat, false, false);
            B.Box(panel, "Edge", new Vector3(0f, -0.65f, -0.012f), new Vector3(3.12f, 0.014f, 0.012f), signEdge, false, false);
            ap.label = B.Text(panel, "Label", "", new Vector3(0f, 0.5f, -0.02f), Vector3.zero, 1.1f, B.Hex("45DCCB"), FontKind.MonoBold, 3.0f, 0.22f, TextAlignmentOptions.Center, 26f);
            ap.statement = B.Text(panel, "Statement", "", new Vector3(0f, -0.06f, -0.02f), Vector3.zero, 2.0f, Color.white, FontKind.SansBold, 3.0f, 0.86f, TextAlignmentOptions.Center);
            ap.panel = panel.gameObject;

            // its twin behind the glass: where the verdict hangs once there is one, over where she will stand,
            // seen from behind, the way a mirror would show it
            float tz = 2f * PlaneZ - z;
            var twin = B.Group(root, "Pad " + index + " (twin)", new Vector3(x, 0f, tz));
            ap.twinRing = B.Turned(twin, "Ring", Vector3.zero, RingProfile, padRing, 56, false).GetComponent<Renderer>();
            B.Turned(twin, "Base", Vector3.zero, BaseProfile, padBase, 56, false);
            var verdict = B.Group(twin, "Verdict", new Vector3(0f, 2.3f, 0f));
            B.Slab(verdict, "Backing", new Vector3(0f, 0f, 0.02f), new Vector2(2.9f, 0.5f), 0.02f, 0.08f, panelMat, false, false);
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
