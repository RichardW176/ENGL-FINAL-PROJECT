using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CleanInstall
{
    /// <summary>The numbers that describe the air in one place. See Assets/Shaders/Fog.shader for what each does.</summary>
    [System.Serializable]
    public class AtmosphereSettings
    {
        [Header("Haze: distance fog that levels off")]
        [ColorUsage(false, true)] public Color hazeColor = new Color(0.9f, 0.95f, 0.97f);
        [Tooltip("Per metre. 0.03 is clearly hazy across a 50 m hall.")]
        public float hazeDensity = 0.03f;
        [Range(0f, 1f), Tooltip("The most the haze may hide, however far away something is.")]
        public float hazeMax = 0.8f;
        public float hazeStart = 0f;

        [Header("Far: a slow fade that only matters outdoors")]
        [ColorUsage(false, true)] public Color farColor = new Color(0.9f, 0.95f, 0.97f);
        public float farDensity = 0.002f;

        [Header("Low mist")]
        [ColorUsage(false, true)] public Color mistColor = Color.white;
        [Tooltip("Density at the base height, per metre. 0 turns the layer off.")]
        public float mistDensity = 0f;
        public float mistBase = 0f;
        [Tooltip("How quickly it thins with height, per metre.")]
        public float mistFalloff = 1.2f;
        [Range(0f, 1f)] public float mistNoise = 0.4f;
        public float mistNoiseScale = 0.12f;

        [Header("Sun glow in the air")]
        [ColorUsage(false, true)] public Color sunColor = Color.black;
        public float sunTightness = 8f;

        [Header("Sky")]
        [Range(0f, 1f), Tooltip("How much of the fog reaches the sky at the horizon.")]
        public float skyAmount = 1f;
        [Tooltip("How quickly the sky clears above the horizon.")]
        public float skyFalloff = 3f;
        public float skyDistance = 300f;

        [Header("Lamps glowing in the air")]
        public float lampScatter = 0.02f;

        public void CopyFrom(AtmosphereSettings o)
        {
            hazeColor = o.hazeColor; hazeDensity = o.hazeDensity; hazeMax = o.hazeMax; hazeStart = o.hazeStart;
            farColor = o.farColor; farDensity = o.farDensity;
            mistColor = o.mistColor; mistDensity = o.mistDensity; mistBase = o.mistBase; mistFalloff = o.mistFalloff;
            mistNoise = o.mistNoise; mistNoiseScale = o.mistNoiseScale;
            sunColor = o.sunColor; sunTightness = o.sunTightness;
            skyAmount = o.skyAmount; skyFalloff = o.skyFalloff; skyDistance = o.skyDistance;
            lampScatter = o.lampScatter;
        }

        /// <summary>Moves this set of values toward another by t.</summary>
        public void BlendToward(AtmosphereSettings o, float t)
        {
            if (t <= 0f) return;
            hazeColor = Color.Lerp(hazeColor, o.hazeColor, t);
            hazeDensity = Mathf.Lerp(hazeDensity, o.hazeDensity, t);
            hazeMax = Mathf.Lerp(hazeMax, o.hazeMax, t);
            hazeStart = Mathf.Lerp(hazeStart, o.hazeStart, t);
            farColor = Color.Lerp(farColor, o.farColor, t);
            farDensity = Mathf.Lerp(farDensity, o.farDensity, t);
            mistColor = Color.Lerp(mistColor, o.mistColor, t);
            mistDensity = Mathf.Lerp(mistDensity, o.mistDensity, t);
            mistBase = Mathf.Lerp(mistBase, o.mistBase, t);
            mistFalloff = Mathf.Lerp(mistFalloff, o.mistFalloff, t);
            mistNoise = Mathf.Lerp(mistNoise, o.mistNoise, t);
            mistNoiseScale = Mathf.Lerp(mistNoiseScale, o.mistNoiseScale, t);
            sunColor = Color.Lerp(sunColor, o.sunColor, t);
            sunTightness = Mathf.Lerp(sunTightness, o.sunTightness, t);
            skyAmount = Mathf.Lerp(skyAmount, o.skyAmount, t);
            skyFalloff = Mathf.Lerp(skyFalloff, o.skyFalloff, t);
            skyDistance = Mathf.Lerp(skyDistance, o.skyDistance, t);
            lampScatter = Mathf.Lerp(lampScatter, o.lampScatter, t);
        }
    }

    /// <summary>
    /// One per scene. Feeds the fog pass: the scene's own air, blended with any AtmosphereZone the camera is in,
    /// plus the nearest lamps so they glow in the haze. Level scripts can thicken or thin it through
    /// <see cref="densityScale"/> and <see cref="lampScale"/>.
    /// </summary>
    [ExecuteAlways]
    public class Atmosphere : MonoBehaviour
    {
        const int MaxLamps = 24;

        public static Atmosphere Current { get; private set; }

        public AtmosphereSettings settings = new AtmosphereSettings();
        [Tooltip("The light whose direction the sun glow follows. Leave empty to use Sun Direction.")]
        public Light sun;
        [Tooltip("Direction toward the sun, used when no sun light is set.")]
        public Vector3 sunDirection = new Vector3(0f, 0.3f, 1f);
        [Tooltip("Lamps further than this from the camera are left out of the glow.")]
        public float lampDistance = 60f;
        [Tooltip("Fraction of a light's range over which its glow in the air is drawn.")]
        public float lampReach = 0.55f;
        [Tooltip("Smallest radius of a lamp's bright core, in metres.")]
        public float lampCore = 0.22f;

        [Header("Changed while playing")]
        public float densityScale = 1f;
        public float lampScale = 1f;
        [Tooltip("Multiplies every colour of the air: grey it down when a place loses its light.")]
        public Color tint = Color.white;
        [HideInInspector, Tooltip("The sun light's intensity when the scene was built; the glow toward the sun scales with it. 0 = do not follow.")]
        public float sunBaseIntensity;

        static readonly int OnId = Shader.PropertyToID("_CIFogOn");
        static readonly int HazeId = Shader.PropertyToID("_CIFogHaze");
        static readonly int ParamsId = Shader.PropertyToID("_CIFogParams");
        static readonly int FarId = Shader.PropertyToID("_CIFogFar");
        static readonly int MistId = Shader.PropertyToID("_CIFogMist");
        static readonly int MistParamsId = Shader.PropertyToID("_CIFogMistParams");
        static readonly int SunDirId = Shader.PropertyToID("_CIFogSunDir");
        static readonly int SunId = Shader.PropertyToID("_CIFogSun");
        static readonly int SkyId = Shader.PropertyToID("_CIFogSky");
        static readonly int LampId = Shader.PropertyToID("_CIFogLamp");
        static readonly int LampPosId = Shader.PropertyToID("_CIFogLampPos");
        static readonly int LampColorId = Shader.PropertyToID("_CIFogLampColor");

        static readonly Vector4[] lampPos = new Vector4[MaxLamps];
        static readonly Vector4[] lampColor = new Vector4[MaxLamps];
        static readonly float[] lampScore = new float[MaxLamps];

        readonly AtmosphereSettings blended = new AtmosphereSettings();
        Light[] lights = new Light[0];
        AtmosphereLight[] lightOptions = new AtmosphereLight[0];
        float nextScan;
        Coroutine densityRoutine, lampRoutine, tintRoutine;

        void OnEnable()
        {
            Current = this;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            nextScan = 0f;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (Current == this)
            {
                Current = null;
                Shader.SetGlobalFloat(OnId, 0f);
            }
        }

        // The portrait camera draws her face for the profile card: no air between it and her.
        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (Current != this) return;
            bool portrait = cam.cullingMask == (1 << PortraitRig.Layer);
            bool world = cam.cameraType == CameraType.Game || cam.cameraType == CameraType.SceneView;
            Shader.SetGlobalFloat(OnId, world && !portrait ? 1f : 0f);
        }

        /// <summary>Thicken or thin all of the air. 1 is the scene's own value.</summary>
        public void FadeDensity(float to, float seconds)
        {
            if (!isActiveAndEnabled) { densityScale = to; return; }
            if (densityRoutine != null) StopCoroutine(densityRoutine);
            densityRoutine = StartCoroutine(Fade(v => densityScale = v, densityScale, to, seconds));
        }

        /// <summary>Raise or lower how strongly lamps glow in the air. 1 is the scene's own value.</summary>
        public void FadeLamps(float to, float seconds)
        {
            if (!isActiveAndEnabled) { lampScale = to; return; }
            if (lampRoutine != null) StopCoroutine(lampRoutine);
            lampRoutine = StartCoroutine(Fade(v => lampScale = v, lampScale, to, seconds));
        }

        /// <summary>Tint every colour of the air toward a colour over time: white is the scene's own air.</summary>
        public void FadeTint(Color to, float seconds)
        {
            if (!isActiveAndEnabled) { tint = to; return; }
            if (tintRoutine != null) StopCoroutine(tintRoutine);
            Color from = tint;
            tintRoutine = StartCoroutine(Fade(v => tint = Color.Lerp(from, to, v), 0f, 1f, seconds));
        }

        static IEnumerator Fade(System.Action<float> set, float from, float to, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / Mathf.Max(0.0001f, seconds));
                set(Mathf.Lerp(from, to, k * k * (3f - 2f * k)));
                yield return null;
            }
            set(to);
        }

        void LateUpdate()
        {
            if (Current != this) return;
            var cam = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            Vector3 eye = cam != null ? cam.transform.position : transform.position;

            blended.CopyFrom(settings);
            var zones = AtmosphereZone.Active;
            for (int i = 0; i < zones.Count; i++)
            {
                float w = zones[i].Weight(eye);
                if (w > 0f) blended.BlendToward(zones[i].settings, w);
            }

            float d = Mathf.Max(0f, densityScale);
            Color haze = blended.hazeColor * tint;
            Shader.SetGlobalVector(HazeId, new Vector4(haze.r, haze.g, haze.b, Mathf.Clamp01(blended.hazeMax * Mathf.Min(d, 1f) + (d > 1f ? (1f - blended.hazeMax) * Mathf.Clamp01(d - 1f) : 0f))));
            Shader.SetGlobalVector(ParamsId, new Vector4(blended.hazeDensity * d, blended.farDensity * d, blended.hazeStart, blended.skyDistance));
            Shader.SetGlobalVector(FarId, (Vector4)(blended.farColor * tint));
            Color mist = blended.mistColor * tint;
            Shader.SetGlobalVector(MistId, new Vector4(mist.r, mist.g, mist.b, blended.mistDensity * d));
            Shader.SetGlobalVector(MistParamsId, new Vector4(blended.mistBase, blended.mistFalloff, blended.mistNoise, blended.mistNoiseScale));
            Vector3 toSun = sun != null ? -sun.transform.forward : sunDirection.normalized;
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, blended.sunTightness));
            float sunLevel = sun != null && sunBaseIntensity > 0f ? (sun.isActiveAndEnabled ? sun.intensity / sunBaseIntensity : 0f) : 1f;
            Shader.SetGlobalVector(SunId, (Vector4)(blended.sunColor * tint * sunLevel));
            Shader.SetGlobalVector(SkyId, new Vector4(blended.skyAmount, blended.skyFalloff, 0f, 0f));

            int count = CollectLamps(eye);
            Shader.SetGlobalVector(LampId, new Vector4(blended.lampScatter * lampScale, count, lampCore, 0f));
            Shader.SetGlobalVectorArray(LampPosId, lampPos);
            Shader.SetGlobalVectorArray(LampColorId, lampColor);
        }

        /// <summary>Picks the lamps that matter most from where the camera is. Returns how many were written.</summary>
        int CollectLamps(Vector3 eye)
        {
            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            if (!Application.isPlaying || now >= nextScan)
            {
                // Lights come and go (a door's light well, the passage): look again a few times a second.
                lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                lightOptions = new AtmosphereLight[lights.Length];
                for (int i = 0; i < lights.Length; i++) lightOptions[i] = lights[i].GetComponent<AtmosphereLight>();
                nextScan = now + 0.5f;
            }

            int count = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null || !l.isActiveAndEnabled || l.intensity <= 0.001f) continue;
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                float scatter = lightOptions[i] != null ? lightOptions[i].scatter : 1f;
                if (scatter <= 0f) continue;

                Vector3 p = l.transform.position;
                float reach = l.range * lampReach;
                float strength = l.intensity * scatter;
                if (l.type == LightType.Spot)
                {
                    // A cone lights the air in front of it, not around it.
                    p += l.transform.forward * (reach * 0.45f);
                    reach *= 0.75f;
                    strength *= 0.6f;
                }
                float dist = Vector3.Distance(eye, p);
                float fade = 1f - Mathf.Clamp01((dist - lampDistance * 0.7f) / (lampDistance * 0.3f));
                if (fade <= 0f) continue;
                strength *= fade;

                Color c = l.color.linear * strength;
                float score = strength * reach / (1f + dist * 0.15f);
                int slot = count;
                if (count < MaxLamps) count++;
                else
                {
                    // Full: replace the weakest, if this one beats it.
                    slot = 0;
                    for (int k = 1; k < MaxLamps; k++) if (lampScore[k] < lampScore[slot]) slot = k;
                    if (lampScore[slot] >= score) continue;
                }
                lampScore[slot] = score;
                lampPos[slot] = new Vector4(p.x, p.y, p.z, reach);
                lampColor[slot] = new Vector4(c.r, c.g, c.b, 0f);
            }
            return count;
        }
    }
}
