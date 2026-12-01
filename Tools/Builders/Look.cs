// Render-pipeline settings the look depends on: the fog pass, ambient occlusion, shadows, reflections.
// Run once (and again after changing any value here):  .\Tools\Builders\build.ps1 Look
namespace CleanInstall.Build
{
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;

    public static class Look
    {
        const string FeatureName = "Atmosphere";

        public static string Build()
        {
            var log = new List<string>();
            B.Noise();
            var fog = B.Custom("Fx_Fog", "Hidden/CleanInstall/Fog");

            foreach (var path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) continue;
                FogPass(data, fog, log);
                Occlusion(data, log);
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }

            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                Set(so, "m_RequireDepthTexture", true);
                Set(so, "m_SupportsHDR", true);
                Set(so, "m_ShadowDistance", 80f);
                Set(so, "m_MainLightShadowmapResolution", 4096);
                Set(so, "m_AdditionalLightsShadowmapResolution", 4096);
                Set(so, "m_AdditionalLightShadowsSupported", true);
                Set(so, "m_SoftShadowsSupported", true);
                Set(so, "m_ColorGradingMode", 1);   // grade in HDR, so bright whites roll off instead of clipping
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
                log.Add(asset.name + ": shadows 80 m / 4096, HDR grading");
            }

            // Floors mirror their rooms through reflection probes captured when a scene starts.
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var probes = levels.GetArrayElementAtIndex(i).FindPropertyRelative("realtimeReflectionProbes");
                if (probes != null) probes.boolValue = true;
            }
            quality.ApplyModifiedProperties();
            log.Add("quality: realtime reflection probes on for " + levels.arraySize + " levels");

            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void FogPass(ScriptableRendererData data, Material material, List<string> log)
        {
            FullScreenPassRendererFeature feature = null;
            foreach (var f in data.rendererFeatures)
                if (f is FullScreenPassRendererFeature fs && f.name == FeatureName) feature = fs;

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedProperties();
                log.Add(data.name + ": added the Atmosphere pass");
            }

            // Drawn after everything in the world, transparent things included, and before bloom.
            // Fetch Color Buffer must stay on: besides giving the shader the frame to draw over, it is what makes
            // URP give every camera an intermediate colour target. Without it a camera that renders straight
            // into a texture (the mirrors) has nothing for this pass to draw into, and the editor crashes.
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
        }

        static void Occlusion(ScriptableRendererData data, List<string> log)
        {
            foreach (var f in data.rendererFeatures)
            {
                if (!(f is ScreenSpaceAmbientOcclusion)) continue;
                var so = new SerializedObject(f);
                Set(so, "m_Settings.Intensity", 1.6f);
                Set(so, "m_Settings.Radius", 0.55f);
                Set(so, "m_Settings.DirectLightingStrength", 0.45f);
                Set(so, "m_Settings.Falloff", 60f);
                Set(so, "m_Settings.Samples", 0);        // high
                Set(so, "m_Settings.BlurQuality", 0);    // high
                Set(so, "m_Settings.Downsample", false);
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(f);
                log.Add(data.name + ": ambient occlusion tuned");
            }
        }

        static void Set(SerializedObject so, string path, bool value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.boolValue = value;
        }

        static void Set(SerializedObject so, string path, float value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.floatValue = value;
        }

        static void Set(SerializedObject so, string path, int value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.intValue = value;
        }
    }
}
