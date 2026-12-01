using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CleanInstall
{
    /// <summary>
    /// Screen-space effects driven by the story, layered over each scene's own look with high-priority
    /// global volumes: bleaching (a memory being cleaned), glitching, and a vignette.
    /// Each effect is a volume whose weight is its strength.
    /// </summary>
    public class PostFx : MonoBehaviour
    {
        Volume bleachVolume, glitchVolume, vignetteVolume, warmVolume, darkVolume;
        float glitchBase, glitchPulse, pulseDecay = 1f;
        Coroutine bleachRoutine, vignetteRoutine, warmRoutine, darkRoutine;

        public void Build()
        {
            bleachVolume = NewVolume("Bleach", 100);
            var bleach = bleachVolume.profile.Add<ColorAdjustments>(true);
            bleach.saturation.Override(-100f);
            bleach.contrast.Override(-35f);
            bleach.postExposure.Override(1.1f);

            warmVolume = NewVolume("Warm", 101);
            var warm = warmVolume.profile.Add<ColorAdjustments>(true);
            warm.saturation.Override(22f);
            warm.postExposure.Override(0.3f);
            warm.colorFilter.Override(new Color(1f, 0.93f, 0.82f));

            darkVolume = NewVolume("Dark", 102);
            var dark = darkVolume.profile.Add<ColorAdjustments>(true);
            dark.postExposure.Override(-1.5f);
            dark.contrast.Override(18f);

            glitchVolume = NewVolume("Glitch", 110);
            var ca = glitchVolume.profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(1f);
            var lens = glitchVolume.profile.Add<LensDistortion>(true);
            lens.intensity.Override(-0.42f);
            lens.scale.Override(1.06f);
            var grain = glitchVolume.profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Large01);
            grain.intensity.Override(1f);
            grain.response.Override(0.2f);

            vignetteVolume = NewVolume("Vignette", 105);
            var vig = vignetteVolume.profile.Add<Vignette>(true);
            vig.intensity.Override(0.52f);
            vig.smoothness.Override(0.6f);
            vig.color.Override(Color.black);
        }

        Volume NewVolume(string volumeName, float priority)
        {
            var go = new GameObject("Volume " + volumeName);
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = 0f;
            v.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            v.profile.hideFlags = HideFlags.HideAndDontSave;
            return v;
        }

        public void ResetAll()
        {
            StopAllCoroutines();
            bleachRoutine = vignetteRoutine = warmRoutine = darkRoutine = null;
            darkVolume.weight = 0f;
            bleachVolume.weight = 0f;
            warmVolume.weight = 0f;
            vignetteVolume.weight = 0f;
            glitchBase = glitchPulse = 0f;
            glitchVolume.weight = 0f;
        }

        /// <summary>Drain colour and lift exposure: the facility overwriting a memory.</summary>
        public void SetBleach(float amount, float seconds)
        {
            Tween.Restart(this, ref bleachRoutine, Blend(bleachVolume, amount, seconds));
        }

        /// <summary>The opposite: a memory held, fuller and warmer than before.</summary>
        public void SetWarm(float amount, float seconds)
        {
            Tween.Restart(this, ref warmRoutine, Blend(warmVolume, amount, seconds));
        }

        /// <summary>Take the light out of everything on screen, lamps and glowing panels included: the facility losing power.</summary>
        public void SetDark(float amount, float seconds)
        {
            Tween.Restart(this, ref darkRoutine, Blend(darkVolume, amount, seconds));
        }

        public void SetVignette(float amount, float seconds)
        {
            Tween.Restart(this, ref vignetteRoutine, Blend(vignetteVolume, amount, seconds));
        }

        static IEnumerator Blend(Volume v, float to, float seconds)
        {
            float from = v.weight;
            yield return Tween.Run(seconds, k => v.weight = Mathf.Lerp(from, to, k), Ease.Smooth);
            v.weight = to;
        }

        /// <summary>Ongoing distortion, 0..1.</summary>
        public void SetGlitch(float level) => glitchBase = Mathf.Clamp01(level);

        /// <summary>A hit of distortion that decays.</summary>
        public void Glitch(float level = 0.8f, float seconds = 0.4f)
        {
            glitchPulse = Mathf.Max(glitchPulse, Mathf.Clamp01(level));
            pulseDecay = level / Mathf.Max(0.05f, seconds);
        }

        void Update()
        {
            glitchPulse = Mathf.Max(0f, glitchPulse - pulseDecay * Time.unscaledDeltaTime);
            float scale = Game.I != null ? Game.I.Settings.FlashScale : 1f;
            float level = Mathf.Max(glitchBase, glitchPulse);
            // A little flicker so continuous glitching never looks like a static filter.
            if (level > 0.01f) level *= 0.75f + 0.25f * Mathf.PerlinNoise(Time.unscaledTime * 14f, 0.3f);
            glitchVolume.weight = Mathf.Clamp01(level * scale);
        }
    }
}
