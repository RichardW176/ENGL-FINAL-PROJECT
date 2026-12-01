// One-time project setup, executed against the open Editor with:
//   unity command script run --file Tools/Builders/Setup.cs --entry CleanInstall.Build.Setup.<Method>
// Lives outside Assets/ on purpose: it is not part of the game, adds no menus, and is never compiled into a build.
namespace CleanInstall.Build
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.TextCore.LowLevel;

    public static class Setup
    {
        // ---------------------------------------------------------------- TextMeshPro essentials
        public static string ImportTmp()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return "TMP essentials already present";
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            return "TMP essentials import requested";
        }

        // ---------------------------------------------------------------- Fonts
        // Inter (SIL OFL 1.1) and Roboto Mono (Apache 2.0) ship inside the Unity Editor install.
        static readonly string[] FontFiles =
        {
            "Inter-Regular.ttf", "Inter-SemiBold.ttf", "Inter-Italic.ttf", "Inter-SemiBoldItalic.ttf",
            "RobotoMono-Regular.ttf", "RobotoMono-Bold.ttf",
        };

        const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            " ¡¢£§©«®°±·»¿ÀÁÂÄÇÈÉÊËÍÑÓÖ×ÚÜ" +
            "àáâäçèéêëíîñóôö÷úü" +
            "–—‘’“”…•←↑→↓−✓✕✗" +
            "─│█░▒▓■□▪▮▶◀●○◆◇⚠";

        public static string Fonts()
        {
            var log = new List<string>();
            Directory.CreateDirectory("Assets/Fonts");
            string src = Path.Combine(EditorApplication.applicationContentsPath, "Resources", "Fonts");
            foreach (var f in FontFiles)
            {
                string dst = Path.Combine("Assets/Fonts", f);
                if (!File.Exists(dst)) { File.Copy(Path.Combine(src, f), dst); log.Add("copied " + f); }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var made = new Dictionary<string, TMP_FontAsset>();
            foreach (var f in FontFiles)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                string ttfPath = "Assets/Fonts/" + f;
                string assetPath = "Assets/Fonts/" + name + " SDF.asset";
                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (existing != null) { made[name] = existing; continue; }

                var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
                if (font == null) { log.Add("MISSING FONT " + ttfPath); continue; }

                var fa = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
                fa.name = name + " SDF";
                fa.TryAddCharacters(Charset, out string missing);
                if (!string.IsNullOrEmpty(missing))
                    log.Add(name + " lacks: " + string.Join(" ", missing.Select(c => "U+" + ((int)c).ToString("X4"))));

                AssetDatabase.CreateAsset(fa, assetPath);
                fa.material.name = name + " SDF Material";
                fa.atlasTexture.name = name + " SDF Atlas";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);

                // Remember the source font so the asset can be regenerated from the Font Asset Creator.
                var t = typeof(TMP_FontAsset);
                const BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                t.GetField("m_SourceFontFileGUID", bf)?.SetValue(fa, AssetDatabase.AssetPathToGUID(ttfPath));
                t.GetField("m_SourceFontFile_EditorRef", bf)?.SetValue(fa, font);

                // Freeze the atlas: nothing is added at runtime, so playing in the Editor never dirties the asset.
                fa.atlasPopulationMode = AtlasPopulationMode.Static;
                EditorUtility.SetDirty(fa);
                made[name] = fa;
                log.Add("created " + assetPath + " (" + fa.characterTable.Count + " glyphs)");
            }

            // Real bold / italic faces instead of TMP's synthesized ones.
            if (made.TryGetValue("Inter-Regular", out var reg))
            {
                var table = reg.fontWeightTable;
                made.TryGetValue("Inter-Italic", out var ital);
                made.TryGetValue("Inter-SemiBold", out var semi);
                made.TryGetValue("Inter-SemiBoldItalic", out var semiItal);
                table[4].italicTypeface = ital;
                table[7].regularTypeface = semi;
                table[7].italicTypeface = semiItal;
                EditorUtility.SetDirty(reg);
            }
            if (made.TryGetValue("Inter-SemiBold", out var sb) && made.TryGetValue("Inter-SemiBoldItalic", out var sbi))
            {
                var table = sb.fontWeightTable;
                table[4].italicTypeface = sbi;
                table[7].regularTypeface = sb;
                table[7].italicTypeface = sbi;
                EditorUtility.SetDirty(sb);
            }
            if (made.TryGetValue("RobotoMono-Regular", out var mono) && made.TryGetValue("RobotoMono-Bold", out var monoB))
            {
                var table = mono.fontWeightTable;
                table[7].regularTypeface = monoB;
                EditorUtility.SetDirty(mono);
            }

            File.WriteAllText("Assets/Fonts/README.txt",
                "Fonts in this folder were copied from the Unity Editor installation (Editor/Data/Resources/Fonts).\n\n" +
                "Inter - Copyright The Inter Project Authors (https://github.com/rsms/inter). SIL Open Font License 1.1.\n" +
                "Roboto Mono - Copyright Google LLC. Apache License 2.0.\n\n" +
                "The '* SDF' assets are static TextMeshPro atlases baked from these files.\n");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return string.Join("\n", log);
        }

        // ---------------------------------------------------------------- Player settings + layers
        public static string Settings()
        {
            PlayerSettings.productName = "Clean Install";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            SetLayer(layers, 6, "Portrait");
            tagManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            return "product=" + PlayerSettings.productName + ", layer6=" + LayerMask.LayerToName(6);
        }

        static void SetLayer(SerializedProperty layers, int index, string name)
        {
            var p = layers.GetArrayElementAtIndex(index);
            if (p.stringValue != name) p.stringValue = name;
        }

        // ---------------------------------------------------------------- Input actions
        // Rewrites the "Player" map of the project-wide actions asset; the default "UI" map is left untouched.
        public static string Input()
        {
            const string path = "Assets/InputSystem_Actions.inputactions";
            var a = InputActionAsset.FromJson(File.ReadAllText(path));
            a.name = "InputSystem_Actions";
            var old = a.FindActionMap("Player");
            if (old != null) a.RemoveActionMap(old);
            var map = a.AddActionMap("Player");
            const string KM = "Keyboard&Mouse", GP = "Gamepad";

            var move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", KM).With("Down", "<Keyboard>/s", KM)
                .With("Left", "<Keyboard>/a", KM).With("Right", "<Keyboard>/d", KM);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", KM).With("Down", "<Keyboard>/downArrow", KM)
                .With("Left", "<Keyboard>/leftArrow", KM).With("Right", "<Keyboard>/rightArrow", KM);
            move.AddBinding("<Gamepad>/leftStick", groups: GP);

            var look = map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta", groups: KM);
            look.AddBinding("<Gamepad>/rightStick", groups: GP);

            var interact = map.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e", groups: KM);
            interact.AddBinding("<Mouse>/leftButton", groups: KM);
            interact.AddBinding("<Gamepad>/buttonSouth", groups: GP);

            var secondary = map.AddAction("Secondary", InputActionType.Button);
            secondary.AddBinding("<Keyboard>/q", groups: KM);
            secondary.AddBinding("<Mouse>/rightButton", groups: KM);
            secondary.AddBinding("<Gamepad>/buttonEast", groups: GP);

            var sprint = map.AddAction("Sprint", InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift", groups: KM);
            sprint.AddBinding("<Gamepad>/leftStickPress", groups: GP);

            var skip = map.AddAction("Skip", InputActionType.Button);
            skip.AddBinding("<Keyboard>/space", groups: KM);
            skip.AddBinding("<Keyboard>/enter", groups: KM);
            skip.AddBinding("<Gamepad>/buttonNorth", groups: GP);

            var pause = map.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape", groups: KM);
            pause.AddBinding("<Keyboard>/p", groups: KM);
            pause.AddBinding("<Gamepad>/start", groups: GP);

            File.WriteAllText(path, a.ToJson());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            UnityEngine.Object.DestroyImmediate(a);
            var imported = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            return "maps: " + string.Join(", ", imported.actionMaps.Select(m => m.name + "[" + string.Join("/", m.actions.Select(x => x.name)) + "]"));
        }
    }
}
