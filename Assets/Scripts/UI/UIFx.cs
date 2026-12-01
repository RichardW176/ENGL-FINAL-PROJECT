using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>
    /// Interface-level glitches: bars of inverted or tinted screen, plus helpers to scramble text and jitter panels.
    /// Sits above every other canvas except the fader. Intensity respects the "reduce flashing" option.
    /// </summary>
    public class UIFx : MonoBehaviour
    {
        const int BarCount = 22;
        const string Junk = "#%&@$*/\\|<>[]{}=+-_!?01";

        Image[] bars;
        float[] life;
        Material invert;
        RectTransform root;
        float continuous, burst, burstDecay = 1f, sfxTimer;
        Image tint;

        public float Level => Mathf.Max(continuous, burst);

        public void Build(Transform parent)
        {
            var canvas = UI.MakeCanvas("Glitch", parent, 90);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            root = canvas.RT();
            tint = UI.Img(root, "Tint", Color.clear);
            tint.RT().Fill();

            var shader = GameAssets.I.uiInvert;
            if (shader != null) invert = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            bars = new Image[BarCount];
            life = new float[BarCount];
            for (int i = 0; i < BarCount; i++)
            {
                bars[i] = UI.Img(root, "Bar", Color.white);
                bars[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Ongoing glitch level, 0..1 (the release terminal raises this as it breaks).</summary>
        public void SetContinuous(float level) => continuous = Mathf.Clamp01(level);

        /// <summary>A short burst that decays by itself.</summary>
        public void Burst(float level = 0.6f, float duration = 0.35f, bool sound = true)
        {
            burst = Mathf.Max(burst, Mathf.Clamp01(level));
            burstDecay = level / Mathf.Max(0.05f, duration);
            if (sound && Game.I != null) Game.I.Audio.Ui("glitch_" + Random.Range(1, 5), Mathf.Lerp(0.35f, 0.8f, level));
        }

        /// <summary>A brief colour wash over the whole screen.</summary>
        public void Flash(Color color, float alpha, float duration)
        {
            float scale = Game.I != null ? Game.I.Settings.FlashScale : 1f;
            StartCoroutine(FlashRoutine(color, alpha * scale, duration));
        }

        IEnumerator FlashRoutine(Color color, float alpha, float duration)
        {
            yield return Tween.Run(duration, k => tint.color = color.A(alpha * (1f - k)), Ease.OutCubic, true);
            tint.color = Color.clear;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            burst = Mathf.Max(0f, burst - burstDecay * dt);
            float scale = Game.I != null ? Game.I.Settings.FlashScale : 1f;
            float level = Level * scale;

            for (int i = 0; i < BarCount; i++)
            {
                if (life[i] > 0f)
                {
                    life[i] -= dt;
                    if (life[i] <= 0f) bars[i].gameObject.SetActive(false);
                }
            }
            if (level <= 0.01f) return;

            // Spawn rate scales with the level; each bar lives a few frames.
            float expected = level * level * 90f * dt;
            int spawn = Mathf.FloorToInt(expected) + (Random.value < expected % 1f ? 1 : 0);
            for (int n = 0; n < spawn; n++) Spawn(level);

            if (continuous > 0.25f && Game.I != null)
            {
                sfxTimer -= dt;
                if (sfxTimer <= 0f)
                {
                    sfxTimer = Mathf.Lerp(1.6f, 0.25f, continuous) * Random.Range(0.6f, 1.4f);
                    Game.I.Audio.Ui("glitch_" + Random.Range(1, 5), Mathf.Lerp(0.15f, 0.5f, continuous), Random.Range(0.8f, 1.3f));
                }
            }
        }

        void Spawn(float level)
        {
            int slot = -1;
            for (int i = 0; i < BarCount; i++) if (life[i] <= 0f) { slot = i; break; }
            if (slot < 0) return;
            var img = bars[slot];
            Vector2 size = root.rect.size;
            bool block = Random.value < 0.25f;
            float w = block ? Random.Range(60f, 360f) : Random.Range(size.x * 0.2f, size.x * 1.1f);
            float h = block ? Random.Range(20f, 120f) : Random.Range(2f, Mathf.Lerp(10f, 46f, level));
            var rt = img.RT();
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(Random.Range(0f, size.x), Random.Range(0f, size.y));

            float roll = Random.value;
            if (roll < 0.45f && invert != null)
            {
                img.material = invert;
                img.color = Color.white.A(Random.Range(0.75f, 1f));
            }
            else
            {
                img.material = null;
                Color c = roll < 0.65f ? UI.C.Teal : roll < 0.82f ? UI.C.Rose : roll < 0.92f ? UI.C.Amber : Color.white;
                img.color = c.A(Random.Range(0.12f, 0.5f) * Mathf.Lerp(0.6f, 1f, level));
            }
            img.gameObject.SetActive(true);
            life[slot] = Random.Range(0.03f, 0.13f);
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Returns the text with a fraction of its letters swapped for junk (rich-text tags are left alone).</summary>
        public static string Scramble(string text, float amount, int seed = -1)
        {
            if (amount <= 0f || string.IsNullOrEmpty(text)) return text;
            var rng = seed >= 0 ? new System.Random(seed) : new System.Random(Time.frameCount * 7919 + text.Length);
            var sb = new StringBuilder(text.Length);
            bool inTag = false;
            foreach (char ch in text)
            {
                if (ch == '<') inTag = true;
                if (inTag || char.IsWhiteSpace(ch) || rng.NextDouble() > amount) sb.Append(ch);
                else sb.Append(Junk[rng.Next(Junk.Length)]);
                if (ch == '>') inTag = false;
            }
            return sb.ToString();
        }

        /// <summary>Scrambles a label for a moment, then resolves to the given text.</summary>
        public static IEnumerator Decode(TMP_Text label, string text, float duration = 0.5f)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                if (label == null) yield break;
                label.text = Scramble(text, 1f - t / duration);
                yield return new WaitForSecondsRealtime(0.03f);
                t += 0.03f;
            }
            if (label != null) label.text = text;
        }

        /// <summary>Shakes a rect around its resting position for a moment.</summary>
        public static IEnumerator Shake(RectTransform rt, float strength = 10f, float duration = 0.3f)
        {
            if (rt == null) yield break;
            Vector2 home = rt.anchoredPosition;
            float scale = Game.I != null ? Game.I.Settings.FlashScale : 1f;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - t / duration;
                rt.anchoredPosition = home + new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * strength * k * scale;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = home;
        }
    }
}
