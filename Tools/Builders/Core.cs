// Builds the shared assets: layers, render-pipeline tweaks, the avatar and player prefabs, GameAssets, audio import settings.
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Core
    {
        public static string Build()
        {
            var log = new List<string>();
            Layers(log);
            Pipeline(log);
            Shape.Begin("Avatar");
            var avatar = Avatar(log);
            Shape.End();
            Player(avatar, log);
            Assets(avatar, log);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void Layers(List<string> log)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(PortraitRig.Layer).stringValue = "Portrait";
            layers.GetArrayElementAtIndex(PortraitRig.BodyLayer).stringValue = "PlayerBody";
            tagManager.ApplyModifiedProperties();
            log.Add("layers: 6=" + LayerMask.LayerToName(6) + " 7=" + LayerMask.LayerToName(7));
        }

        static void Pipeline(List<string> log)
        {
            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                Set(so, "m_ReflectionProbeBlending", true);
                Set(so, "m_ReflectionProbeBoxProjection", true);
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
            }
            log.Add("pipeline: reflection probe blending + box projection on");
        }

        static void Set(SerializedObject so, string prop, bool value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = value;
        }

        // ------------------------------------------------------------------ avatar
        static Material AvatarMat(string name, string hex, float rim = 0.3f, float glow = 0f, string shade = null)
        {
            var m = B.Custom(name, "CleanInstall/Avatar");
            m.SetColor("_BaseColor", B.Hex(hex));
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Glow", glow);
            if (shade != null) m.SetColor("_ShadeColor", B.Hex(shade));
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Thicknesses along a limb: the given values spread evenly from one end to the other, with straight lines between.</summary>
        static float[] Taper(int count, params float[] keys)
        {
            var radii = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1) * (keys.Length - 1);
                int k = Mathf.Min((int)t, keys.Length - 2);
                radii[i] = Mathf.Lerp(keys[k], keys[k + 1], t - k);
            }
            return radii;
        }

        /// <summary>Evenly spaced points along a straight length of limb.</summary>
        static List<Vector3> Line(Vector3 from, Vector3 to, int count)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < count; i++) points.Add(Vector3.Lerp(from, to, i / (float)(count - 1)));
            return points;
        }

        static GameObject Avatar(List<string> log)
        {
            var skin = AvatarMat("Avatar_Skin", "7B4A2B", 0.32f, 0f, "83698F");
            var hairNat = AvatarMat("Avatar_HairNatural", "1B1311", 0.12f, 0f, "8A7C96");
            var hairStd = AvatarMat("Avatar_HairStandard", "D9D6D0", 0.55f, 0f, "9BA5B8");
            var suit = AvatarMat("Avatar_Suit", "E8EEF0", 0.25f, 0f, "A9B6CC");
            var trim = AvatarMat("Avatar_Trim", "45DCCB", 0f, 1.4f, "FFFFFF");
            var eye = AvatarMat("Avatar_Eye", "FFB84D", 0f, 2.2f, "FFFFFF");

            var root = new GameObject("Avatar");
            var rig = B.Group(root.transform, "Rig");

            // body: torso and hips are one shape turned on a lathe and flattened front to back; limbs taper
            var skinParts = new List<Renderer>();
            var torso = B.Turned(rig, "Torso", Vector3.zero, Shape.Smooth(new[]
            {
                B.P(0f, 0.835f), B.P(0.105f, 0.85f), B.P(0.172f, 0.93f), B.P(0.15f, 1.04f), B.P(0.166f, 1.17f),
                B.P(0.186f, 1.3f), B.P(0.19f, 1.385f), B.P(0.14f, 1.44f), B.P(0.066f, 1.47f), B.P(0f, 1.475f),
            }, 4), suit, 28, false);
            torso.transform.localScale = new Vector3(1f, 1f, 0.64f);

            // Limbs hang from pivots at the joints, so AvatarGait can walk her: thigh from the hip, shin from the knee,
            // foot from the ankle; upper arm from the shoulder, forearm and hand from the elbow. Each length ends in a
            // dome the size of the next one's start, so a joint is a ball and nothing opens up when it bends.
            var gait = root.AddComponent<AvatarGait>();
            gait.rig = rig;
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Vector3 hipAt = new Vector3(0.085f * s, 0.9f, 0f), kneeAt = new Vector3(0.092f * s, 0.5f, 0.014f), ankleAt = new Vector3(0.088f * s, 0.085f, -0.004f);
                var hip = B.Group(rig, "Hip " + side, hipAt);
                var knee = B.Group(hip, "Knee " + side, kneeAt - hipAt);
                var ankle = B.Group(knee, "Ankle " + side, ankleAt - kneeAt);
                B.Limb(hip, "Thigh " + side, Vector3.zero, Line(Vector3.zero, kneeAt - hipAt, 7), Taper(7, 0.088f, 0.074f, 0.06f), suit, 14, false);
                B.Limb(knee, "Shin " + side, Vector3.zero, Line(Vector3.zero, ankleAt - kneeAt, 7), Taper(7, 0.06f, 0.057f, 0.037f), suit, 14, false);
                B.Orb(ankle, "Foot " + side, new Vector3(0f, -0.043f, 0.054f), new Vector3(0.092f, 0.084f, 0.25f), suit, false);
                B.Ring(ankle, "Ankle Band " + side, new Vector3(0f, 0.015f, 0.002f), 0.037f, 0.005f, trim);

                Vector3 shoulderAt = new Vector3(0.178f * s, 1.39f, 0f), elbowAt = new Vector3(0.24f * s, 1.11f, -0.014f), wristAt = new Vector3(0.262f * s, 0.84f, 0.04f);
                var shoulder = B.Group(rig, "Shoulder " + side, shoulderAt);
                var elbow = B.Group(shoulder, "Elbow " + side, elbowAt - shoulderAt);
                B.Limb(shoulder, "Upper Arm " + side, Vector3.zero, Line(Vector3.zero, elbowAt - shoulderAt, 6), Taper(6, 0.062f, 0.05f, 0.044f), suit, 12, false);
                B.Limb(elbow, "Forearm " + side, Vector3.zero, Line(Vector3.zero, wristAt - elbowAt, 6), Taper(6, 0.044f, 0.04f, 0.032f), suit, 12, false);
                B.Ring(elbow, "Cuff " + side, new Vector3(0.262f * s, 0.838f, 0.04f) - elbowAt, 0.033f, 0.006f, trim, false, new Vector3(-11f, 0f, 3f * s));
                skinParts.Add(B.Orb(elbow, "Hand " + side, new Vector3(0.267f * s, 0.762f, 0.054f) - elbowAt, new Vector3(0.066f, 0.108f, 0.046f), skin, false, new Vector3(-10f, 0f, 0f)).GetComponent<Renderer>());
                skinParts.Add(B.Orb(elbow, "Thumb " + side, new Vector3(0.238f * s, 0.775f, 0.072f) - elbowAt, new Vector3(0.022f, 0.052f, 0.024f), skin, false, new Vector3(-20f, 0f, 14f * s)).GetComponent<Renderer>());

                if (s < 0) { gait.hipL = hip; gait.kneeL = knee; gait.ankleL = ankle; gait.shoulderL = shoulder; gait.elbowL = elbow; }
                else { gait.hipR = hip; gait.kneeR = knee; gait.ankleR = ankle; gait.shoulderR = shoulder; gait.elbowR = elbow; }
            }
            B.Box(rig, "Chest Seam", new Vector3(0f, 1.26f, 0.116f), new Vector3(0.008f, 0.22f, 0.006f), trim, false, false);
            B.Ring(rig, "Collar", new Vector3(0f, 1.466f, 0f), 0.068f, 0.007f, trim);
            B.Ring(rig, "Waist", new Vector3(0f, 1.04f, 0f), 0.151f, 0.005f, trim).transform.localScale = new Vector3(1f, 1f, 0.64f);

            // head: a turned shape too, narrower at the jaw than at the temples
            var pivot = B.Group(rig, "HeadPivot", new Vector3(0f, 1.49f, 0f));
            skinParts.Add(B.Turned(pivot, "Neck", new Vector3(0f, -0.035f, 0f), new[] { B.P(0.047f, 0f), B.P(0.04f, 0.06f), B.P(0.043f, 0.11f) }, skin, 16, false).GetComponent<Renderer>());
            Vector3 hc = new Vector3(0f, 0.145f, 0f);   // head centre, relative to the pivot
            var head = B.Turned(pivot, "Head", hc, Shape.Smooth(new[]
            {
                B.P(0f, -0.118f), B.P(0.042f, -0.106f), B.P(0.072f, -0.07f), B.P(0.089f, -0.02f), B.P(0.096f, 0.03f),
                B.P(0.09f, 0.072f), B.P(0.07f, 0.102f), B.P(0.036f, 0.118f), B.P(0f, 0.122f),
            }, 4), skin, 28, false);
            head.transform.localScale = new Vector3(0.99f, 1f, 1.06f);
            skinParts.Add(head.GetComponent<Renderer>());
            skinParts.Add(B.Orb(pivot, "Nose", hc + new Vector3(0f, -0.02f, 0.097f), new Vector3(0.024f, 0.038f, 0.03f), skin, false).GetComponent<Renderer>());
            for (int s = -1; s <= 1; s += 2)
                skinParts.Add(B.Orb(pivot, "Ear " + (s < 0 ? "L" : "R"), hc + new Vector3(0.094f * s, -0.006f, -0.008f), new Vector3(0.018f, 0.046f, 0.03f), skin, false).GetComponent<Renderer>());
            var eyeL = B.Orb(pivot, "Eye L", hc + new Vector3(-0.043f, 0.012f, 0.089f), new Vector3(0.034f, 0.016f, 0.014f), eye, false);
            var eyeR = B.Orb(pivot, "Eye R", hc + new Vector3(0.043f, 0.012f, 0.089f), new Vector3(0.034f, 0.016f, 0.014f), eye, false);
            B.Prim(PrimitiveType.Cylinder, pivot, "Temple Node", hc + new Vector3(0.094f, 0.028f, 0.018f), new Vector3(0.03f, 0.003f, 0.03f), trim, false, false, new Vector3(0f, 0f, 90f));

            // natural hair: one full shape plus a ring of smaller forms so the silhouette has texture
            var natural = B.Group(pivot, "HairNatural", hc);
            B.Ball(natural, "Crown", new Vector3(0f, 0.105f, -0.05f), new Vector3(0.335f, 0.31f, 0.33f), hairNat);
            var rng = new System.Random(417);
            const int forms = 30;
            for (int i = 0; i < forms; i++)
            {
                float y = 1f - (i + 0.5f) / forms * 1.45f;                 // +1 (top) .. -0.45
                float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float a = i * 2.39996f;
                var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                if (dir.z > 0.45f && dir.y < 0.5f) continue;               // keep the face clear
                float size = 0.115f + (float)rng.NextDouble() * 0.04f;
                Vector3 p = new Vector3(0f, 0.105f, -0.05f) + Vector3.Scale(dir, new Vector3(0.15f, 0.14f, 0.15f));
                B.Ball(natural, "Form " + i, p, Vector3.one * size, hairNat);
            }

            // the facility default: a smooth pale cap
            var standard = B.Group(pivot, "HairStandard", hc);
            // it follows the skull a few millimetres out, tipped back so it clears the forehead and comes down the nape
            var cap = B.Turned(standard, "Cap", Vector3.zero, Shape.Smooth(new[]
            {
                B.P(0.0985f, 0.028f), B.P(0.1025f, 0.036f), B.P(0.101f, 0.06f), B.P(0.095f, 0.08f), B.P(0.076f, 0.108f), B.P(0.04f, 0.127f), B.P(0f, 0.132f),
            }, 4), hairStd, 28, false, new Vector3(-14f, 0f, 0f));
            cap.transform.localScale = new Vector3(0.99f, 1f, 1.06f);

            var av = root.AddComponent<AvatarAppearance>();
            av.hairNatural = natural;
            av.hairStandard = standard;
            av.headPivot = pivot;
            av.torso = torso.transform;
            av.skin = skinParts.ToArray();
            av.eyes = new[] { eyeL.GetComponent<Renderer>(), eyeR.GetComponent<Renderer>() };
            av.all = root.GetComponentsInChildren<Renderer>();
            foreach (var r in av.all)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            standard.gameObject.SetActive(false);

            B.EnsureDir(B.PrefabDir);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, B.PrefabDir + "/Avatar.prefab");
            Object.DestroyImmediate(root);
            log.Add("avatar prefab: " + av.all.Length + " renderers");
            return prefab;
        }

        // ------------------------------------------------------------------ player
        static void Player(GameObject avatarPrefab, List<string> log)
        {
            var root = new GameObject("Player") { layer = 2 };   // Ignore Raycast: her own capsule never blocks her gaze
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            var head = B.Group(root.transform, "Head", new Vector3(0f, 1.62f, 0f));

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 70f;
            cam.cullingMask = ~((1 << PortraitRig.Layer) | (1 << PortraitRig.BodyLayer));
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;   // the air is all soft gradients: without this they band

            var hold = B.Group(camGo.transform, "Hold Anchor", new Vector3(0.34f, -0.31f, 0.62f));

            var body = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab, root.transform);
            body.name = "Body";
            PortraitRig.SetLayer(body.transform, PortraitRig.BodyLayer);
            var pb = body.AddComponent<PlayerBody>();

            var pc = root.AddComponent<PlayerController>();
            pc.cam = cam;
            pc.head = head;
            pc.holdAnchor = hold;
            var pi = root.AddComponent<PlayerInteractor>();
            pi.player = pc;
            pi.holdAnchor = hold;
            pb.player = pc;
            pb.avatar = body.GetComponent<AvatarAppearance>();
            pb.gait = body.GetComponent<AvatarGait>();

            PrefabUtility.SaveAsPrefabAsset(root, B.PrefabDir + "/Player.prefab");
            Object.DestroyImmediate(root);
            log.Add("player prefab saved");
        }

        // ------------------------------------------------------------------ shared references
        static void Assets(GameObject avatarPrefab, List<string> log)
        {
            B.EnsureDir("Assets/Resources");
            const string path = "Assets/Resources/GameAssets.asset";
            var a = AssetDatabase.LoadAssetAtPath<GameAssets>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<GameAssets>();
                AssetDatabase.CreateAsset(a, path);
            }
            a.sans = Font("Inter-Regular");
            a.sansBold = Font("Inter-SemiBold");
            a.sansItalic = Font("Inter-Italic");
            a.mono = Font("RobotoMono-Regular");
            a.monoBold = Font("RobotoMono-Bold");
            a.avatarPrefab = avatarPrefab;
            a.uiInvert = Shader.Find("CleanInstall/UI/Invert");
            EditorUtility.SetDirty(a);
            log.Add("GameAssets: sans=" + (a.sans != null) + " mono=" + (a.mono != null) + " avatar=" + (a.avatarPrefab != null) + " invert=" + (a.uiInvert != null));
        }

        static TMP_FontAsset Font(string name) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/" + name + " SDF.asset");

        // ------------------------------------------------------------------ build settings
        /// <summary>Registers every scene that exists, in play order (Facility first: it holds the title screen).</summary>
        public static string Scenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var n in new[] { "Facility", "Home", "Shore", "Mirror" })
            {
                string p = B.SceneDir + "/" + n + ".unity";
                if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();   // without this the list is lost if the editor is closed uncleanly
            return "build scenes: " + string.Join(", ", list.Select(s => Path.GetFileNameWithoutExtension(s.path)));
        }

        // ------------------------------------------------------------------ audio import settings
        public static string Audio()
        {
            const string dir = "Assets/Resources/Audio";
            if (!Directory.Exists(dir)) return "no audio folder yet";
            AssetDatabase.Refresh();
            int loops = 0, shots = 0;
            foreach (var file in Directory.GetFiles(dir, "*.wav"))
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                bool loop = name.StartsWith("mus_") || name.StartsWith("amb_");
                var s = importer.defaultSampleSettings;
                if (loop)
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.62f;
                    importer.loadInBackground = true;
                    loops++;
                }
                else
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = AudioCompressionFormat.ADPCM;
                    importer.forceToMono = true;
                    importer.loadInBackground = false;
                    shots++;
                }
                s.preloadAudioData = true;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
            return "audio configured: " + loops + " loops, " + shots + " one-shots";
        }
    }
}
