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

    public static partial class B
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
            // glass shows the room in it, but not a hard white blob for every lamp
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return m;
        }

        /// <summary>A material using one of the project's own shaders; set its properties on the result.</summary>
        public static Material Custom(string name, string shaderName) => LoadOrCreate(name, shaderName);

        public enum Pattern { Plain, Panels, Planks, Sand }

        /// <summary>
        /// A lit surface with its detail drawn by the CleanInstall/Surface shader: tiles or wall panels, floorboards,
        /// sand ripples, or just a mottle. <paramref name="tile"/> is in metres (x across, y up a wall or along a floor's Z).
        /// </summary>
        public static Material Surface(string name, Color color, float smoothness, Pattern pattern, Vector2 tile,
            float seam = 0.006f, float seamDark = 0.35f, float bevel = 0.25f, float variation = 0.02f, float tilt = 0.004f,
            float grain = 0.1f, float grainScale = 3f, float smoothVar = 0.05f, float metallic = 0f)
        {
            var m = LoadOrCreate(name, "CleanInstall/Surface");
            m.SetColor("_BaseColor", color);
            m.SetColor("_Tint2", color);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            m.SetVector("_Offset", Vector4.zero);
            m.SetFloat("_RowShift", 0f);
            m.SetFloat("_SeamWidth", seam);
            m.SetFloat("_SeamDark", seamDark);
            m.SetFloat("_Bevel", bevel);
            m.SetFloat("_BevelWidth", 0.02f);
            m.SetFloat("_Variation", variation);
            m.SetFloat("_Tilt", tilt);
            m.SetFloat("_Grain", grain);
            m.SetFloat("_GrainScale", grainScale);
            m.SetFloat("_SmoothVar", smoothVar);
            m.SetFloat("_Pattern", (float)pattern);
            foreach (Pattern p in Enum.GetValues(typeof(Pattern))) m.DisableKeyword("_PATTERN_" + p.ToString().ToUpperInvariant());
            m.EnableKeyword("_PATTERN_" + pattern.ToString().ToUpperInvariant());
            m.SetFloat("_ObjectSpace", 0f);
            m.DisableKeyword("_OBJECT_SPACE");
            return m;
        }

        /// <summary>Lays a Surface material's pattern out in the object's own space: for doors and anything else that moves.</summary>
        public static Material ObjectSpace(Material m)
        {
            m.SetFloat("_ObjectSpace", 1f);
            m.EnableKeyword("_OBJECT_SPACE");
            return m;
        }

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

        /// <summary>
        /// Ambient light and sky; no baked lighting is used anywhere. Unity's own fog stays off: the air is drawn
        /// by the Atmosphere component instead (see <see cref="Air"/>).
        /// </summary>
        public static void Environment(Color skyAmbient, Color equatorAmbient, Color groundAmbient, Material skybox)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmbient;
            RenderSettings.ambientEquatorColor = equatorAmbient;
            RenderSettings.ambientGroundColor = groundAmbient;
            RenderSettings.skybox = skybox;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
        }

        // ------------------------------------------------------------------ air
        /// <summary>The scene's atmosphere: haze, low mist and the glow of lamps in the air.</summary>
        public static Atmosphere Air(Transform parent, Action<AtmosphereSettings> setup, Light sun = null, Vector3? sunDirection = null)
        {
            var go = new GameObject("Atmosphere");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<Atmosphere>();
            setup(a.settings);
            a.sun = sun;
            if (sun != null) a.sunBaseIntensity = sun.intensity;   // the glow toward the sun fades if a level dims it
            if (sunDirection.HasValue) a.sunDirection = sunDirection.Value;
            return a;
        }

        /// <summary>
        /// A box in which the air is different. Starts from the scene's own settings; <paramref name="change"/> alters the copy.
        /// Where it overlaps another zone, the one with the higher <paramref name="order"/> has the final say.
        /// </summary>
        public static AtmosphereZone AirZone(Transform parent, string name, Vector3 center, Vector3 size, float blend, AtmosphereSettings from, Action<AtmosphereSettings> change, int order = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var z = go.AddComponent<AtmosphereZone>();
            z.size = size;
            z.blend = blend;
            z.order = order;
            z.settings.CopyFrom(from);
            change(z.settings);
            return z;
        }

        /// <summary>How strongly a light glows in the air: 0 for a fill with no visible source, more than 1 for a showpiece.</summary>
        public static Light Scatter(Light light, float amount)
        {
            var o = light.GetComponent<AtmosphereLight>();
            if (o == null) o = light.gameObject.AddComponent<AtmosphereLight>();
            o.scatter = amount;
            return light;
        }

        /// <summary>Tileable cloudy noise, saved as a texture asset, for beams and mist.</summary>
        public static Texture2D Noise()
        {
            const string path = "Assets/Textures/Noise.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            EnsureDir("Assets/Textures");
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f, amp = 0.5f, total = 0f;
                    for (int cells = 4; cells <= 64; cells *= 2)
                    {
                        v += PeriodicNoise(x / (float)n * cells, y / (float)n * cells, cells, cells * 17) * amp;
                        total += amp;
                        amp *= 0.5f;
                    }
                    v = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.78f, v / total));
                    px[y * n + x] = new Color(v, v, v, 1f);
                }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Smooth value noise that repeats every <paramref name="period"/> cells.</summary>
        static float PeriodicNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float Cell(int cx, int cy)
            {
                cx = ((cx % period) + period) % period;
                cy = ((cy % period) + period) % period;
                uint h = (uint)(cx * 374761393 + cy * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
            return Mathf.Lerp(Mathf.Lerp(Cell(x0, y0), Cell(x0 + 1, y0), fx), Mathf.Lerp(Cell(x0, y0 + 1), Cell(x0 + 1, y0 + 1), fx), fy);
        }

        static Material VolumeMat(string name, Color color, float density, bool mist, float additive, float soft, float noise, float noiseScale)
        {
            var m = LoadOrCreate(name, "CleanInstall/Volume");
            m.SetColor("_Color", color);
            m.SetFloat("_Density", density);
            m.SetFloat("_Shape", mist ? 1f : 0f);
            m.DisableKeyword(mist ? "_SHAPE_BEAM" : "_SHAPE_MIST");
            m.EnableKeyword(mist ? "_SHAPE_MIST" : "_SHAPE_BEAM");
            m.SetFloat("_Additive", additive);
            m.SetFloat("_Soft", soft);
            m.SetTexture("_NoiseTex", Noise());
            m.SetFloat("_NoiseAmount", noise);
            m.SetFloat("_NoiseScale", noiseScale);
            return m;
        }

        /// <summary>Material for a shaft of light in the air. Colour is HDR; density is per metre of air looked through.</summary>
        public static Material BeamMat(string name, Color color, float density, float narrow = 0.7f, float soft = 0.45f, float falloff = 1f, float noise = 0.3f, float noiseScale = 0.25f)
        {
            var m = VolumeMat(name, color, density, false, 1f, soft, noise, noiseScale);
            m.SetFloat("_Narrow", narrow);
            m.SetFloat("_Falloff", falloff);
            return m;
        }

        /// <summary>Material for a bank of mist. Additive 0 veils what is behind it; 1 only adds light.</summary>
        public static Material MistMat(string name, Color color, float density, float additive = 0f, float soft = 0.6f, float noise = 0.8f, float noiseScale = 0.08f)
        {
            return VolumeMat(name, color, density, true, additive, soft, noise, noiseScale);
        }

        /// <summary>
        /// A beam or a bank of mist: a cube the Volume shader fills. A beam runs from the cube's top face to its
        /// bottom face, so rotate it to aim it. Never static-batched (the shader needs the cube's own transform).
        /// </summary>
        public static GameObject Volume(Transform parent, string name, Vector3 center, Vector3 size, Material m, Vector3 euler = default, Light follow = null)
        {
            var go = Prim(PrimitiveType.Cube, parent, name, center, size, m, false, false, euler);
            var r = go.GetComponent<MeshRenderer>();
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Dynamic(go.transform);
            if (follow != null)
            {
                // the shaft dims and changes colour with the lamp it comes from
                var beam = go.AddComponent<LightBeam>();
                beam.source = follow;
                beam.baseIntensity = follow.intensity;
                beam.baseColor = follow.color;
            }
            return go;
        }

        /// <summary>Gives a model made by <see cref="Shape"/> a collider that hugs its outline (it must be convex, or near enough).</summary>
        public static GameObject Solid(GameObject go)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
            return go;
        }

        /// <summary>Slow bright specks hanging in a box of air.</summary>
        public static ParticleSystem Motes(Transform parent, string name, Vector3 center, Vector3 size, int count, Color color, float minSize = 0.008f, float maxSize = 0.022f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = count / 12.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.008f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.035f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.08f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat("Fx_Mote", Color.white, true);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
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
