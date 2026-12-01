// Shared helpers for the scene builders. See Tools/Builders/README.md.
namespace CleanInstall.Build
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using TMPro;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;
    using UnityEngine.SceneManagement;

    public static class B
    {
        public const string MaterialDir = "Assets/Materials";
        public const string PrefabDir = "Assets/Prefabs";
        public const string SceneDir = "Assets/Scenes";

        public static Color Hex(string hex, float a = 1f) => UI.Hex(hex, a);

        public static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        // ------------------------------------------------------------------ materials
        static Material LoadOrCreate(string name, string shaderName)
        {
            EnsureDir(MaterialDir);
            string path = MaterialDir + "/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception("Shader not found: " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Opaque URP Lit material. Emission is an HDR colour (already multiplied by intensity).</summary>
        public static Material Lit(string name, Color color, float smoothness = 0.3f, float metallic = 0f, Color? emission = null)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            return m;
        }

        /// <summary>A surface that only glows (black base, HDR emission).</summary>
        public static Material Glow(string name, Color color, float intensity)
        {
            return Lit(name, Color.black, 0.2f, 0f, color * intensity);
        }

        /// <summary>Alpha-blended URP Lit material (glass, light curtains).</summary>
        public static Material Glass(string name, Color color, float smoothness = 0.9f, Color? emission = null)
        {
            var m = Lit(name, color, smoothness, 0f, emission);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            return m;
        }

        /// <summary>A material using one of the project's own shaders; set its properties on the result.</summary>
        public static Material Custom(string name, string shaderName) => LoadOrCreate(name, shaderName);

        // ------------------------------------------------------------------ objects
        public static Transform Group(Transform parent, string name, Vector3 localPosition = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material m,
            bool collider = true, bool castShadows = true, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>Box by centre and size (metres).</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m, bool collider = true, bool castShadows = true, Vector3 euler = default) =>
            Prim(PrimitiveType.Cube, parent, name, center, size, m, collider, castShadows, euler);

        /// <summary>Upright cylinder by centre, diameter and height.</summary>
        public static GameObject Cyl(Transform parent, string name, Vector3 center, float diameter, float height, Material m, bool collider = true, bool castShadows = true, Vector3 euler = default)
        {
            var go = Prim(PrimitiveType.Cylinder, parent, name, center, new Vector3(diameter, height * 0.5f, diameter), m, collider, castShadows, euler);
            if (collider)
            {
                // Unity gives cylinders a capsule collider, which turns a flat disc into a huge invisible ball.
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
            }
            return go;
        }

        public static GameObject Ball(Transform parent, string name, Vector3 center, Vector3 size, Material m, bool collider = false, bool castShadows = true) =>
            Prim(PrimitiveType.Sphere, parent, name, center, size, m, collider, castShadows);

        public static GameObject Cap(Transform parent, string name, Vector3 center, float diameter, float height, Material m, bool collider = false, Vector3 euler = default) =>
            Prim(PrimitiveType.Capsule, parent, name, center, new Vector3(diameter, height * 0.5f, diameter), m, collider, true, euler);

        /// <summary>A single-sided quad facing along its local -Z (Unity's quad convention), by centre and size.</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 center, Vector2 size, Material m, Vector3 euler = default, bool collider = false)
        {
            return Prim(PrimitiveType.Quad, parent, name, center, new Vector3(size.x, size.y, 1f), m, collider, false, euler);
        }

        /// <summary>Invisible wall.</summary>
        public static GameObject Blocker(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        static readonly HashSet<Transform> dynamicRoots = new HashSet<Transform>();

        /// <summary>Marks an object (and everything under it) as something that moves, so it is never static-batched.</summary>
        public static T Dynamic<T>(T component) where T : Component
        {
            dynamicRoots.Add(component.transform);
            return component;
        }

        static bool IsDynamic(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (dynamicRoots.Contains(p)) return true;
            return false;
        }

        public static void MarkStatic(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!IsDynamic(t)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            dynamicRoots.Clear();
        }

        // ------------------------------------------------------------------ lights
        public static Light PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.AddComponent<UniversalAdditionalLightData>();
            return l;
        }

        public static Light SpotLight(Transform parent, string name, Vector3 pos, Vector3 euler, Color color, float intensity, float range, float angle, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.AddComponent<UniversalAdditionalLightData>();
            return l;
        }

        public static Light Sun(Transform parent, string name, Vector3 euler, Color color, float intensity, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.6f;
            go.AddComponent<UniversalAdditionalLightData>();
            return l;
        }

        /// <summary>A reflection probe captured once when the scene starts (no baking step, no baked assets).</summary>
        public static ReflectionProbe Probe(Transform parent, string name, Vector3 center, Vector3 size, int resolution = 128)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            p.size = size;
            p.boxProjection = true;
            p.resolution = resolution;
            p.hdr = true;
            p.cullingMask = ~((1 << PortraitRig.Layer) | (1 << PortraitRig.BodyLayer));
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.nearClipPlane = 0.1f;
            p.farClipPlane = 120f;
            return p;
        }

        // ------------------------------------------------------------------ text
        /// <summary>World-space label. Size is roughly the cap height in metres x 10 (TextMeshPro 3D units).</summary>
        public static TextMeshPro Text(Transform parent, string name, string text, Vector3 pos, Vector3 euler, float size, Color color,
            FontKind font = FontKind.Sans, float width = 4f, float height = 1f, TextAlignmentOptions align = TextAlignmentOptions.Center, float spacing = 0f)
        {
            var t = UI.WorldText(parent, name, text, size, color, font, align);
            t.transform.localPosition = pos;
            t.transform.localRotation = Quaternion.Euler(euler);
            t.rectTransform.sizeDelta = new Vector2(width, height);
            t.characterSpacing = spacing;
            return t;
        }

        // ------------------------------------------------------------------ volumes
        public static Volume GlobalVolume(Transform parent, string name, string profileName, Action<VolumeProfile> setup)
        {
            EnsureDir("Assets/Settings/Profiles");
            string path = "Assets/Settings/Profiles/" + profileName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            setup(profile);
            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                if (!AssetDatabase.Contains(c)) AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 0f;
            v.sharedProfile = profile;
            return v;
        }

        public static T Fx<T>(VolumeProfile profile) where T : VolumeComponent => profile.Add<T>(true);

        // ------------------------------------------------------------------ particles
        /// <summary>A soft round dot, saved as a texture asset, for steam, spray and motes.</summary>
        public static Texture2D SoftDot()
        {
            const string path = "Assets/Textures/SoftDot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            EnsureDir("Assets/Textures");
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f));
                    float a = Mathf.Pow(1f - d, 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Soft alpha-blended (or additive) particle material.</summary>
        public static Material ParticleMat(string name, Color color, bool additive)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Particles/Unlit");
            m.SetTexture("_BaseMap", SoftDot());
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            return m;
        }

        /// <summary>A simple rising-puff particle system (steam, spray).</summary>
        public static ParticleSystem Puffs(Transform parent, string name, Vector3 pos, Material m, float rate, float lifetime, float size, float speed, float radius, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.loop = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.7f));
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.5f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ------------------------------------------------------------------ scenes
        public static Scene NewScene()
        {
            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        public static void SaveScene(Scene scene, string name)
        {
            EnsureDir(SceneDir);
            string path = SceneDir + "/" + name + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Flat ambient light and fog; no baked lighting is used anywhere.</summary>
        public static void Environment(Color skyAmbient, Color equatorAmbient, Color groundAmbient, Material skybox, bool fog, Color fogColor, float fogDensity)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmbient;
            RenderSettings.ambientEquatorColor = equatorAmbient;
            RenderSettings.ambientGroundColor = groundAmbient;
            RenderSettings.skybox = skybox;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
        }

        /// <summary>Drops the Player prefab at a spawn point.</summary>
        public static GameObject PlacePlayer(Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Player.prefab");
            if (prefab == null) throw new Exception("Player prefab missing: run Core.Build first.");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        public static Transform Point(Transform parent, string name, Vector3 pos, float yaw = 0f)
        {
            var t = Group(parent, name, pos);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }
    }
}
