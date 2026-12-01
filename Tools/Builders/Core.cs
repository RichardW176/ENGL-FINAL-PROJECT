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
            var avatar = Avatar(log);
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

            // body
            var torso = B.Prim(PrimitiveType.Capsule, rig, "Torso", new Vector3(0f, 1.17f, 0f), new Vector3(0.36f, 0.31f, 0.24f), suit, false);
            B.Ball(rig, "Hips", new Vector3(0f, 0.93f, 0f), new Vector3(0.34f, 0.24f, 0.24f), suit);
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                B.Prim(PrimitiveType.Capsule, rig, "Leg " + side, new Vector3(0.09f * s, 0.46f, 0f), new Vector3(0.14f, 0.46f, 0.15f), suit, false);
                B.Ball(rig, "Shoulder " + side, new Vector3(0.2f * s, 1.4f, 0f), Vector3.one * 0.13f, suit);
                B.Prim(PrimitiveType.Capsule, rig, "Upper Arm " + side, new Vector3(0.226f * s, 1.22f, 0f), new Vector3(0.1f, 0.19f, 0.1f), suit, false, true, new Vector3(0f, 0f, 6f * s));
                B.Prim(PrimitiveType.Capsule, rig, "Forearm " + side, new Vector3(0.25f * s, 0.94f, 0.03f), new Vector3(0.085f, 0.17f, 0.085f), suit, false, true, new Vector3(-8f, 0f, 3f * s));
                B.Prim(PrimitiveType.Cylinder, rig, "Cuff " + side, new Vector3(0.258f * s, 0.805f, 0.045f), new Vector3(0.088f, 0.006f, 0.088f), trim, false, false, new Vector3(-8f, 0f, 3f * s));
            }
            var handL = B.Ball(rig, "Hand L", new Vector3(-0.262f, 0.755f, 0.05f), new Vector3(0.075f, 0.1f, 0.062f), skin);
            var handR = B.Ball(rig, "Hand R", new Vector3(0.262f, 0.755f, 0.05f), new Vector3(0.075f, 0.1f, 0.062f), skin);
            B.Box(rig, "Chest Seam", new Vector3(0f, 1.26f, 0.119f), new Vector3(0.008f, 0.22f, 0.006f), trim, false, false);
            B.Prim(PrimitiveType.Cylinder, rig, "Collar", new Vector3(0f, 1.468f, 0f), new Vector3(0.118f, 0.006f, 0.118f), trim, false, false);

            // head
            var pivot = B.Group(rig, "HeadPivot", new Vector3(0f, 1.49f, 0f));
            var neck = B.Prim(PrimitiveType.Cylinder, pivot, "Neck", new Vector3(0f, 0.012f, 0f), new Vector3(0.09f, 0.045f, 0.09f), skin, false);
            Vector3 hc = new Vector3(0f, 0.145f, 0f);   // head centre, relative to the pivot
            var head = B.Ball(pivot, "Head", hc, new Vector3(0.19f, 0.225f, 0.2f), skin);
            var eyeL = B.Ball(pivot, "Eye L", hc + new Vector3(-0.043f, 0.012f, 0.091f), new Vector3(0.034f, 0.016f, 0.012f), eye);
            var eyeR = B.Ball(pivot, "Eye R", hc + new Vector3(0.043f, 0.012f, 0.091f), new Vector3(0.034f, 0.016f, 0.012f), eye);
            B.Prim(PrimitiveType.Cylinder, pivot, "Temple Node", hc + new Vector3(0.094f, 0.028f, 0.018f), new Vector3(0.03f, 0.003f, 0.03f), trim, false, false, new Vector3(0f, 0f, 90f));

            // natural hair: one full shape plus a ring of smaller forms so the silhouette has texture
            var natural = B.Group(pivot, "HairNatural", hc);
            B.Ball(natural, "Crown", new Vector3(0f, 0.105f, -0.05f), new Vector3(0.335f, 0.31f, 0.33f), hairNat);
            var rng = new System.Random(417);
            const int forms = 22;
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
            B.Ball(standard, "Cap", new Vector3(0f, 0.03f, -0.012f), new Vector3(0.2f, 0.2f, 0.212f), hairStd);

            var av = root.AddComponent<AvatarAppearance>();
            av.hairNatural = natural;
            av.hairStandard = standard;
            av.headPivot = pivot;
            av.torso = torso.transform;
            av.skin = new[] { head.GetComponent<Renderer>(), neck.GetComponent<Renderer>(), handL.GetComponent<Renderer>(), handR.GetComponent<Renderer>() };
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
