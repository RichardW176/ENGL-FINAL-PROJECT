using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    public enum ToastKind { Info, Kept, Lost, Warning }

    /// <summary>
    /// In-game overlay: reticle, interaction prompt, subtitles, objective, profile card, notifications,
    /// level title cards and control hints. Built once and kept across scenes.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        RectTransform root, top;
        CanvasGroup rootGroup;
        float rootTarget = 1f;

        // reticle
        CanvasGroup reticleGroup;
        RectTransform ring;
        Image ringImage, holdRing;
        bool reticleVisible, reticleHot;
        float holdProgress;

        // prompt
        CanvasGroup promptGroup;
        RectTransform promptBox, glyphBox;
        TextMeshProUGUI glyphText, promptText;
        string promptShown;
        bool promptVisible;

        // subtitles
        CanvasGroup subGroup;
        RectTransform subBox;
        Image subBg;
        TextMeshProUGUI subSpeaker, subLine;
        bool subVisible;

        // objective
        CanvasGroup objGroup;
        RectTransform objBox;
        TextMeshProUGUI objText;
        string objCurrent;
        Coroutine objRoutine;

        // toasts
        RectTransform toastRoot;
        readonly List<RectTransform> toasts = new List<RectTransform>();

        // title card
        CanvasGroup cardGroup;
        TextMeshProUGUI cardKicker, cardTitle, cardSub;
        RectTransform cardLine;

        // hints
        RectTransform hintRoot;
        readonly Dictionary<string, CanvasGroup> hints = new Dictionary<string, CanvasGroup>();

        public ProfileCard Profile { get; private set; }
        public Transform PuzzleLayer { get; private set; }

        public void Build(Transform parent)
        {
            var canvas = UI.MakeCanvas("HUD", parent, 0);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            root = canvas.RT();
            rootGroup = root.Group();
            rootGroup.SetInteractive(false);

            // Subtitles and notifications sit above the puzzle screens (which are above the rest of the HUD).
            var topCanvas = UI.MakeCanvas("HUD Top", parent, 15);
            Destroy(topCanvas.GetComponent<GraphicRaycaster>());
            top = topCanvas.RT();
            top.Group().SetInteractive(false);

            BuildReticle();
            BuildPrompt();
            BuildSubtitles();
            BuildObjective();
            BuildTitleCard();

            toastRoot = UI.Node("Toasts", top);
            toastRoot.Pin(1f, 1f, 1f, 1f, -36f, -36f, 440f, 600f);
            hintRoot = UI.Node("Hints", root);
            hintRoot.Pin(0f, 0f, 0f, 0f, 48f, 48f, 520f, 200f);

            Profile = root.gameObject.AddComponent<ProfileCard>();
            Profile.Build(root);

            // Puzzle screens (intake console, release terminal) live on their own canvas above the HUD.
            var puzzle = UI.MakeCanvas("Puzzle", parent, 10);
            PuzzleLayer = puzzle.transform;

            if (Game.I != null) Game.I.Settings.Changed += ApplySettings;
            ApplySettings();
        }

        void OnDestroy()
        {
            if (Game.I != null && Game.I.Settings != null) Game.I.Settings.Changed -= ApplySettings;
        }

        void ApplySettings()
        {
            if (subLine == null || Game.I == null) return;
            subLine.fontSize = Game.I.Settings.SubtitleFontSize;
            subBg.enabled = Game.I.Settings.subtitleBackground;
        }

        /// <summary>Hide or show the whole HUD (menus, cinematic moments).</summary>
        public void SetVisible(bool visible, bool instant = false)
        {
            rootTarget = visible ? 1f : 0f;
            if (instant) rootGroup.alpha = rootTarget;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, rootTarget, dt * 4f);

            // reticle
            reticleGroup.alpha = Mathf.MoveTowards(reticleGroup.alpha, reticleVisible ? 1f : 0f, dt * 6f);
            float targetSize = reticleHot ? 30f : 10f;
            float size = Mathf.Lerp(ring.sizeDelta.x, targetSize, 1f - Mathf.Exp(-16f * dt));
            ring.sizeDelta = new Vector2(size, size);
            ringImage.color = Color.Lerp(ringImage.color, reticleHot ? UI.C.White.A(0.9f) : UI.C.White.A(0f), 1f - Mathf.Exp(-16f * dt));
            holdRing.fillAmount = holdProgress;
            holdRing.enabled = holdProgress > 0.001f;

            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, promptVisible ? 1f : 0f, dt * 9f);
            subGroup.alpha = Mathf.MoveTowards(subGroup.alpha, subVisible ? 1f : 0f, dt * 7f);

            // toast stacking
            float y = 0f;
            for (int i = 0; i < toasts.Count; i++)
            {
                var t = toasts[i];
                if (t == null) continue;
                var p = t.anchoredPosition;
                p.y = Mathf.Lerp(p.y, y, 1f - Mathf.Exp(-12f * dt));
                t.anchoredPosition = p;
                y -= t.sizeDelta.y + 12f;
            }
        }

        // ------------------------------------------------------------------ reticle
        void BuildReticle()
        {
            var r = UI.Node("Reticle", root);
            r.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 64f, 64f);
            reticleGroup = r.Group();
            reticleGroup.alpha = 0f;
            var shadow = UI.Img(r, "Dot Shadow", Color.black.A(0.35f), Sprites.Circle);
            shadow.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 9f, 9f);
            var dot = UI.Img(r, "Dot", UI.C.White.A(0.92f), Sprites.Circle);
            dot.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 5f, 5f);
            ringImage = UI.Img(r, "Ring", UI.C.White.A(0f), Sprites.Ring(0.14f));
            ring = ringImage.RT();
            ring.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 10f, 10f);
            holdRing = UI.Img(r, "Hold", UI.C.Teal, Sprites.Ring(0.2f));
            holdRing.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 46f, 46f);
            holdRing.type = Image.Type.Filled;
            holdRing.fillMethod = Image.FillMethod.Radial360;
            holdRing.fillOrigin = (int)Image.Origin360.Top;
            holdRing.fillClockwise = true;
            holdRing.fillAmount = 0f;
        }

        public void SetReticle(bool visible, bool hot = false, float hold = 0f)
        {
            reticleVisible = visible;
            reticleHot = visible && hot;
            holdProgress = visible ? Mathf.Clamp01(hold) : 0f;
        }

        // ------------------------------------------------------------------ prompt
        void BuildPrompt()
        {
            promptBox = UI.Node("Prompt", root);
            promptBox.Pin(0.5f, 0.5f, 0.5f, 1f, 0f, -58f, 300f, 46f);
            promptGroup = promptBox.Group();
            promptGroup.alpha = 0f;
            var bg = UI.Box(promptBox, "Bg", UI.C.Ink.A(0.88f), 23);
            bg.RT().Fill();
            var glyph = UI.Box(promptBox, "Glyph", UI.C.White.A(0.94f), 8);
            glyphBox = glyph.RT();
            glyphBox.Pin(0f, 0.5f, 0f, 0.5f, 8f, 0f, 32f, 30f);
            glyphText = UI.Txt(glyphBox, "Key", "E", 17f, UI.C.Ink, FontKind.MonoBold, TextAlignmentOptions.Center);
            glyphText.RT().Fill();
            glyphText.textWrappingMode = TextWrappingModes.NoWrap;
            promptText = UI.Txt(promptBox, "Text", "", 21f, UI.C.Paper, FontKind.Sans, TextAlignmentOptions.MidlineLeft);
            promptText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void SetPrompt(string glyph, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                promptVisible = false;
                return;
            }
            promptVisible = true;
            string key = glyph + "|" + text;
            if (key == promptShown) return;
            promptShown = key;
            glyphText.text = glyph;
            promptText.text = text;
            float gw = Mathf.Max(32f, glyphText.GetPreferredValues(glyph).x + 16f);
            float tw = promptText.GetPreferredValues(text).x;
            glyphBox.sizeDelta = new Vector2(gw, 30f);
            promptText.RT().Pin(0f, 0.5f, 0f, 0.5f, 8f + gw + 12f, 0f, tw + 4f, 46f);
            promptBox.sizeDelta = new Vector2(8f + gw + 12f + tw + 22f, 46f);
        }

        public void ClearPrompt() => promptVisible = false;

        // ------------------------------------------------------------------ subtitles
        void BuildSubtitles()
        {
            subBox = UI.Node("Subtitles", top);
            subBox.Pin(0.5f, 0f, 0.5f, 0f, 0f, 84f, 800f, 100f);
            subGroup = subBox.Group();
            subGroup.alpha = 0f;
            subBg = UI.Box(subBox, "Bg", UI.C.Ink.A(0.93f), 16);
            subBg.RT().Fill();
            subSpeaker = UI.Micro(subBox, "Speaker", "", UI.C.Teal, 14f);
            subSpeaker.RT().Pin(0f, 1f, 0f, 1f, 26f, -14f, 600f, 20f);
            subLine = UI.Txt(subBox, "Line", "", 32f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            subLine.lineSpacing = 4f;
        }

        /// <summary>Lays out a line with nothing revealed yet. Returns the number of characters to type.</summary>
        public int ShowLine(Speaker speaker, string richText)
        {
            const float maxWidth = 1120f, padX = 26f;
            subSpeaker.text = speaker.name;
            subSpeaker.color = speaker.color;
            subLine.font = UI.Font(speaker.memory ? FontKind.SansItalic : FontKind.Sans);
            subLine.color = speaker.memory ? Color.Lerp(Color.white, speaker.color, 0.3f) : UI.C.White;
            subLine.text = richText;
            Vector2 pref = subLine.GetPreferredValues(richText, maxWidth, 0f);
            float w = Mathf.Min(maxWidth, Mathf.Max(pref.x, subSpeaker.GetPreferredValues(speaker.name).x)) + 2f;
            subLine.RT().Pin(0f, 1f, 0f, 1f, padX, -40f, w, pref.y + 4f);
            subBox.sizeDelta = new Vector2(w + padX * 2f, pref.y + 40f + 20f);
            subLine.maxVisibleCharacters = 0;
            subLine.ForceMeshUpdate();
            subVisible = true;
            return subLine.textInfo.characterCount;
        }

        public void SetLineProgress(int visibleCharacters) => subLine.maxVisibleCharacters = visibleCharacters;

        /// <summary>The character most recently revealed, for deciding whether to play a blip.</summary>
        public char LineCharacter(int index)
        {
            var info = subLine.textInfo;
            return index >= 0 && index < info.characterCount ? info.characterInfo[index].character : ' ';
        }

        public void HideLine() => subVisible = false;

        // ------------------------------------------------------------------ objective
        void BuildObjective()
        {
            objBox = UI.Node("Objective", root);
            objBox.Pin(0.5f, 1f, 0.5f, 1f, 0f, -34f, 400f, 40f);
            objGroup = objBox.Group();
            objGroup.alpha = 0f;
            var bg = UI.Box(objBox, "Bg", UI.C.Ink.A(0.82f), 20);
            bg.RT().Fill();
            var gem = UI.Img(objBox, "Gem", UI.C.Teal, Sprites.Rounded(2));
            gem.RT().Pin(0f, 0.5f, 0.5f, 0.5f, 22f, 0f, 9f, 9f);
            gem.RT().localRotation = Quaternion.Euler(0f, 0f, 45f);
            objText = UI.Txt(objBox, "Text", "", 20f, UI.C.Paper.A(0.95f), FontKind.Sans, TextAlignmentOptions.MidlineLeft);
            objText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>Sets the line at the top of the screen. An optional counter ("2 / 5") is shown in the system face.</summary>
        public void SetObjective(string text, string counter = null)
        {
            string full = string.IsNullOrEmpty(text) ? null
                : string.IsNullOrEmpty(counter) ? text
                : text + "   <color=" + UI.Tag(UI.C.Teal) + "><b>" + counter + "</b></color>";
            if (full == objCurrent) return;
            bool textChanged = objCurrent == null || full == null || StripCounter(objCurrent) != StripCounter(full);
            objCurrent = full;
            Tween.Restart(this, ref objRoutine, ObjectiveRoutine(full, textChanged));
        }

        static string StripCounter(string s)
        {
            int i = s.IndexOf("   <color", System.StringComparison.Ordinal);
            return i < 0 ? s : s.Substring(0, i);
        }

        IEnumerator ObjectiveRoutine(string full, bool animate)
        {
            if (animate && objGroup.alpha > 0.01f) yield return Tween.Fade(objGroup, 0f, 0.2f);
            if (full == null)
            {
                yield return Tween.Fade(objGroup, 0f, 0.25f);
                yield break;
            }
            objText.text = full;
            float w = objText.GetPreferredValues(full).x;
            objText.RT().Pin(0f, 0.5f, 0f, 0.5f, 40f, 0f, w + 4f, 40f);
            objBox.sizeDelta = new Vector2(40f + w + 26f, 40f);
            if (animate)
            {
                if (Game.I != null) Game.I.Audio.Ui("ui_open", 0.35f);
                yield return Tween.Fade(objGroup, 1f, 0.35f);
            }
            else objGroup.alpha = 1f;
        }

        // ------------------------------------------------------------------ toasts
        public void Toast(ToastKind kind, string title, string body, float seconds = 5f)
        {
            Color accent = kind switch
            {
                ToastKind.Kept => UI.C.Amber,
                ToastKind.Lost => UI.C.Teal,
                ToastKind.Warning => UI.C.Rose,
                _ => UI.C.Mist,
            };
            var box = UI.Node("Toast", toastRoot);
            float bodyHeight = string.IsNullOrEmpty(body) ? 0f : 30f;
            box.Pin(1f, 1f, 1f, 1f, 0f, toasts.Count > 0 ? -(toasts.Count * 96f) : 0f, 440f, 52f + bodyHeight);
            var g = box.Group();
            g.alpha = 0f;
            UI.Shadow(box, 14, 18, 0.35f);
            UI.Box(box, "Bg", UI.C.InkSoft.A(0.96f), 14).RT().Fill();
            var bar = UI.Box(box, "Accent", accent, 2);
            bar.RT().Column(0f, 0f, 14f, 14f, 14f, 4f);
            var t = UI.Micro(box, "Title", title, accent, 14f);
            t.RT().Pin(0f, 1f, 0f, 1f, 32f, -17f, 390f, 20f);
            if (bodyHeight > 0f)
            {
                var b = UI.Txt(box, "Body", body, 19f, UI.C.Paper.A(0.92f), FontKind.Sans, TextAlignmentOptions.TopLeft);
                b.RT().Pin(0f, 1f, 0f, 1f, 32f, -41f, 390f, 28f);
                b.textWrappingMode = TextWrappingModes.NoWrap;
                b.overflowMode = TextOverflowModes.Ellipsis;
            }
            toasts.Add(box);
            StartCoroutine(ToastRoutine(box, g, seconds));
        }

        IEnumerator ToastRoutine(RectTransform box, CanvasGroup g, float seconds)
        {
            yield return Tween.Run(0.4f, k =>
            {
                g.alpha = k;
                var p = box.anchoredPosition;
                p.x = Mathf.Lerp(60f, 0f, k);
                box.anchoredPosition = p;
            }, Ease.OutCubic, true);
            yield return Tween.Wait(seconds, true);
            yield return Tween.Run(0.45f, k =>
            {
                g.alpha = 1f - k;
                var p = box.anchoredPosition;
                p.x = Mathf.Lerp(0f, 40f, k);
                box.anchoredPosition = p;
            }, Ease.InCubic, true);
            toasts.Remove(box);
            Destroy(box.gameObject);
        }

        // ------------------------------------------------------------------ title card
        void BuildTitleCard()
        {
            var card = UI.Node("Title Card", root);
            card.Fill();
            cardGroup = card.Group();
            cardGroup.alpha = 0f;
            var band = UI.Img(card, "Band", UI.C.Ink.A(0.8f));
            band.RT().Row(0.5f, 0.5f, 0f, 0f, 0f, 330f);
            cardKicker = UI.Micro(card, "Kicker", "", UI.C.Teal, 18f, TextAlignmentOptions.Center);
            cardKicker.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 92f, 1200f, 28f);
            cardTitle = UI.Txt(card, "Title", "", 104f, UI.C.White, FontKind.Sans, TextAlignmentOptions.Center);
            cardTitle.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 8f, 1700f, 130f);
            cardTitle.characterSpacing = 14f;
            cardTitle.textWrappingMode = TextWrappingModes.NoWrap;
            var line = UI.Img(card, "Line", UI.C.White.A(0.7f));
            cardLine = line.RT();
            cardLine.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, -70f, 300f, 2f);
            cardSub = UI.Micro(card, "Sub", "", UI.C.Amber, 16f, TextAlignmentOptions.Center);
            cardSub.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, -100f, 1200f, 26f);
        }

        /// <summary>The card shown when a level begins: "MEMORY 01 / HOME / flagged: corrupted".</summary>
        public IEnumerator TitleCard(string kicker, string title, string sub, float hold = 2.4f)
        {
            cardKicker.text = kicker;
            cardTitle.text = title;
            cardSub.text = sub;
            cardLine.sizeDelta = new Vector2(0f, 2f);
            yield return Tween.Run(0.9f, k =>
            {
                cardGroup.alpha = k;
                cardLine.sizeDelta = new Vector2(Mathf.Lerp(0f, 340f, k), 2f);
                cardTitle.characterSpacing = Mathf.Lerp(26f, 14f, k);
            }, Ease.OutCubic);
            yield return Tween.Wait(hold);
            yield return Tween.Run(0.8f, k => cardGroup.alpha = 1f - k, Ease.InCubic);
            cardGroup.alpha = 0f;
        }

        // ------------------------------------------------------------------ hints
        /// <summary>Shows a control hint (bottom-left) until <see cref="HideHint"/> is called with the same key.</summary>
        public void ShowHint(string key, string glyph, string text)
        {
            if (hints.ContainsKey(key)) return;
            var row = UI.Node("Hint " + key, hintRoot);
            row.Pin(0f, 0f, 0f, 0f, 0f, hints.Count * 50f, 520f, 40f);
            var g = row.Group();
            g.alpha = 0f;
            var keyBox = UI.Box(row, "Key", UI.C.White.A(0.94f), 8);
            var keyText = UI.Txt(keyBox.transform, "Text", glyph, 16f, UI.C.Ink, FontKind.MonoBold, TextAlignmentOptions.Center);
            keyText.textWrappingMode = TextWrappingModes.NoWrap;
            keyText.RT().Fill();
            float gw = Mathf.Max(34f, keyText.GetPreferredValues(glyph).x + 18f);
            keyBox.RT().Pin(0f, 0.5f, 0f, 0.5f, 0f, 0f, gw, 32f);
            var label = UI.Txt(row, "Label", text, 21f, UI.C.Paper, FontKind.Sans, TextAlignmentOptions.MidlineLeft);
            label.RT().Pin(0f, 0.5f, 0f, 0.5f, gw + 14f, 0f, 460f, 40f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            hints[key] = g;
            StartCoroutine(Tween.Fade(g, 1f, 0.5f));
        }

        public void HideHint(string key)
        {
            if (!hints.TryGetValue(key, out var g)) return;
            hints.Remove(key);
            StartCoroutine(HideHintRoutine(g));
        }

        IEnumerator HideHintRoutine(CanvasGroup g)
        {
            yield return Tween.Fade(g, 0f, 0.4f);
            if (g != null) Destroy(g.gameObject);
            int i = 0;
            foreach (var kv in hints)
            {
                if (kv.Value != null) kv.Value.RT().anchoredPosition = new Vector2(0f, i * 50f);
                i++;
            }
        }

        public void ClearHints()
        {
            foreach (var key in new List<string>(hints.Keys)) HideHint(key);
        }

        /// <summary>Clears everything transient; used when changing scenes.</summary>
        public void ResetTransient()
        {
            ClearPrompt();
            HideLine();
            ClearHints();
            SetObjective(null);
            SetReticle(false);
        }
    }
}
