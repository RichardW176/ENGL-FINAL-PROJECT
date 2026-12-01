using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>Full-screen fades, plus a pair of "eyelids" used when she wakes.</summary>
    public class ScreenFader : MonoBehaviour
    {
        Image fill;
        RectTransform lidTop, lidBottom;
        Coroutine routine;

        public float Alpha => fill != null ? fill.color.a : 0f;

        public void Build(Transform parent)
        {
            var canvas = UI.MakeCanvas("Fader", parent, 100);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            var root = canvas.RT();

            var top = UI.Img(root, "Lid Top", Color.black);
            lidTop = top.RT();
            lidTop.anchorMin = new Vector2(0f, 0.5f);
            lidTop.anchorMax = new Vector2(1f, 1f);
            lidTop.offsetMin = lidTop.offsetMax = Vector2.zero;
            lidTop.pivot = new Vector2(0.5f, 1f);
            var bottom = UI.Img(root, "Lid Bottom", Color.black);
            lidBottom = bottom.RT();
            lidBottom.anchorMin = new Vector2(0f, 0f);
            lidBottom.anchorMax = new Vector2(1f, 0.5f);
            lidBottom.offsetMin = lidBottom.offsetMax = Vector2.zero;
            lidBottom.pivot = new Vector2(0.5f, 0f);
            SetEyes(1f);

            fill = UI.Img(root, "Fill", new Color(0f, 0f, 0f, 0f));
            fill.RT().Fill();
        }

        public void Set(Color color, float alpha)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            color.a = alpha;
            fill.color = color;
        }

        /// <summary>Fade the whole screen toward a colour. Runs on unscaled time.</summary>
        public IEnumerator FadeTo(Color color, float alpha, float duration)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(FadeRoutine(color, alpha, duration));
            yield return routine;
        }

        public void FadeToAsync(Color color, float alpha, float duration)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(FadeRoutine(color, alpha, duration));
        }

        IEnumerator FadeRoutine(Color color, float alpha, float duration)
        {
            Color from = fill.color;
            // When starting from fully transparent, take the target hue immediately so it does not pass through grey.
            if (from.a <= 0.001f) from = new Color(color.r, color.g, color.b, 0f);
            Color to = new Color(color.r, color.g, color.b, alpha);
            // Likewise when clearing: keep the colour that is on screen and only drop its opacity.
            if (alpha <= 0.001f) to = new Color(from.r, from.g, from.b, 0f);
            yield return Tween.Run(duration, k => fill.color = Color.Lerp(from, to, k), Ease.Smooth, true);
            fill.color = to;
            routine = null;
        }

        /// <summary>0 = eyes shut, 1 = fully open.</summary>
        public void SetEyes(float open)
        {
            open = Mathf.Clamp01(open);
            lidTop.localScale = new Vector3(1f, 1f - open, 1f);
            lidBottom.localScale = new Vector3(1f, 1f - open, 1f);
            lidTop.gameObject.SetActive(open < 0.999f);
            lidBottom.gameObject.SetActive(open < 0.999f);
        }

        /// <summary>A slow, slightly uneven opening: a blink, a second blink, then awake.</summary>
        public IEnumerator OpenEyes(float duration = 3.2f)
        {
            yield return Tween.Run(duration * 0.3f, k => SetEyes(Mathf.Lerp(0f, 0.34f, k)), Ease.OutCubic);
            yield return Tween.Run(duration * 0.14f, k => SetEyes(Mathf.Lerp(0.34f, 0.06f, k)), Ease.InOutCubic);
            yield return Tween.Wait(duration * 0.08f);
            yield return Tween.Run(duration * 0.48f, k => SetEyes(Mathf.Lerp(0.06f, 1f, k)), Ease.InOutCubic);
            SetEyes(1f);
        }
    }
}
