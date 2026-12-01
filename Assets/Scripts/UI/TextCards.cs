using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>
    /// Full-screen text on a flat colour, above everything else: the boot sequence, the ending cards, the credits.
    /// Lines stack in a centred column and are revealed one at a time.
    /// </summary>
    public class TextCards : MonoBehaviour
    {
        RectTransform root, column;
        CanvasGroup group;
        Image background;
        VerticalLayoutGroup layout;
        readonly List<TextMeshProUGUI> lines = new List<TextMeshProUGUI>();

        public bool Visible => group != null && group.alpha > 0.01f;

        public void Build(Transform parent)
        {
            var canvas = UI.MakeCanvas("Cards", parent, 110);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            root = canvas.RT();
            group = root.Group();
            group.alpha = 0f;
            group.SetInteractive(false);
            background = UI.Img(root, "Background", Color.black);
            background.RT().Fill();
            column = UI.Node("Column", root);
            column.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1300f, 100f);
            layout = column.VStack(0f, TextAnchor.MiddleCenter);
            var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public IEnumerator Show(Color color, float seconds)
        {
            background.color = color;
            yield return Tween.Fade(group, 1f, seconds);
        }

        public void ShowInstant(Color color)
        {
            background.color = color;
            group.alpha = 1f;
        }

        public IEnumerator Hide(float seconds)
        {
            yield return Tween.Fade(group, 0f, seconds);
            Clear();
        }

        public IEnumerator Recolor(Color color, float seconds)
        {
            Color from = background.color;
            yield return Tween.Run(seconds, k => background.color = Color.Lerp(from, color, k), Ease.Smooth, true);
        }

        public void Clear()
        {
            foreach (var l in lines) if (l != null) Destroy(l.gameObject);
            lines.Clear();
        }

        /// <summary>Fades the current lines out and removes them, leaving the background.</summary>
        public IEnumerator ClearLines(float seconds = 0.8f)
        {
            var old = new List<TextMeshProUGUI>(lines);
            lines.Clear();
            yield return Tween.Run(seconds, k =>
            {
                foreach (var l in old) if (l != null) l.alpha = Mathf.Min(l.alpha, 1f - k);
            }, Ease.Smooth, true);
            foreach (var l in old) if (l != null) Destroy(l.gameObject);
        }

        /// <summary>Adds a hidden line to the bottom of the column. Reveal it with <see cref="Reveal"/> or <see cref="Type"/>.</summary>
        public TextMeshProUGUI Add(string text, float size, Color color, FontKind font = FontKind.Sans, float gapAbove = 0f,
            TextAlignmentOptions align = TextAlignmentOptions.Center, float spacing = 0f)
        {
            if (gapAbove > 0f)
            {
                var gap = UI.Node("Gap", column);
                gap.Layout(-1f, gapAbove);
                // Gaps are plain layout spacers; track them through a hidden label so Clear removes them too.
                var marker = gap.gameObject.AddComponent<TextMeshProUGUI>();
                marker.text = "";
                marker.raycastTarget = false;
                lines.Add(marker);
            }
            var t = UI.Txt(column, "Line", text, size, color, font, align);
            t.characterSpacing = spacing;
            t.alpha = 0f;
            lines.Add(t);
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            return t;
        }

        public IEnumerator Reveal(TextMeshProUGUI line, float seconds = 1.2f)
        {
            yield return Tween.Run(seconds, k => { if (line != null) line.alpha = k; }, Ease.OutCubic, true);
        }

        /// <summary>Typewriter reveal with a soft tick per character.</summary>
        public IEnumerator Type(TextMeshProUGUI line, float charactersPerSecond = 40f, string blip = "blip_system")
        {
            line.alpha = 1f;
            line.maxVisibleCharacters = 0;
            line.ForceMeshUpdate();
            int count = line.textInfo.characterCount;
            float shown = 0f;
            int last = 0;
            while (last < count)
            {
                shown += charactersPerSecond * Time.unscaledDeltaTime;
                int now = Mathf.Min(count, Mathf.FloorToInt(shown));
                if (now != last)
                {
                    last = now;
                    line.maxVisibleCharacters = now;
                    if (now % 2 == 0 && Game.I != null) Game.I.Audio.Ui(blip, 0.25f, Random.Range(0.95f, 1.05f));
                }
                yield return null;
            }
            line.maxVisibleCharacters = 99999;
        }

        /// <summary>Convenience: add a line, fade it in, and hold.</summary>
        public IEnumerator Line(string text, float size, Color color, FontKind font = FontKind.Sans, float gapAbove = 0f, float fade = 1.3f, float hold = 1.2f, float spacing = 0f)
        {
            var l = Add(text, size, color, font, gapAbove, TextAlignmentOptions.Center, spacing);
            yield return Reveal(l, fade);
            yield return Tween.Wait(hold, true);
        }
    }
}
