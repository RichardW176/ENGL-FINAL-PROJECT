using System;
using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float Smooth(float t) => t * t * (3f - 2f * t);
        public static float InQuad(float t) => t * t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InCubic(float t) => t * t * t;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static float OutQuint(float t) => 1f - Mathf.Pow(1f - t, 5f);
        public static float OutExpo(float t) => t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }

    /// <summary>Coroutine-based tweens. UI uses unscaled time so it keeps animating while the game is paused.</summary>
    public static class Tween
    {
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null, bool unscaled = false)
        {
            if (duration <= 0f) { step(1f); yield break; }
            float t = 0f;
            while (t < 1f)
            {
                t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration;
                float k = Mathf.Clamp01(t);
                step(ease != null ? ease(k) : k);
                yield return null;
            }
        }

        public static IEnumerator Wait(float seconds, bool unscaled = false)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Waits until the condition holds, or (when timeout is positive) until the timeout elapses.</summary>
        public static IEnumerator Until(Func<bool> condition, float timeout = -1f)
        {
            float t = 0f;
            while (!condition())
            {
                if (timeout > 0f && (t += Time.deltaTime) >= timeout) yield break;
                yield return null;
            }
        }

        public static IEnumerator Fade(CanvasGroup group, float to, float duration, bool unscaled = true)
        {
            if (group == null) yield break;
            float from = group.alpha;
            yield return Run(duration, k => { if (group != null) group.alpha = Mathf.Lerp(from, to, k); }, Ease.OutCubic, unscaled);
        }

        /// <summary>Starts a routine on the host, stopping whatever was previously stored in the handle.</summary>
        public static void Restart(MonoBehaviour host, ref Coroutine handle, IEnumerator routine)
        {
            if (host == null) return;
            if (handle != null) host.StopCoroutine(handle);
            handle = host.isActiveAndEnabled ? host.StartCoroutine(routine) : null;
        }
    }
}
