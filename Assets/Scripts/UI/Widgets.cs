using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CleanInstall
{
    public enum ButtonStyle { Primary, Secondary, Ghost, Menu, Danger }

    /// <summary>
    /// A button with animated hover/press states that works with mouse, keyboard and gamepad.
    /// Hovering with the mouse also selects it, so there is only ever one highlighted item.
    /// </summary>
    public class UIButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Action onClick;
        public Image bg;
        public TMP_Text label;
        public RectTransform marker;     // optional accent bar (menu style)
        public RectTransform content;    // optional: shifts right while hot (menu style)

        public Color bgNormal, bgHot, bgPress, bgDisabled;
        public Color textNormal = Color.white, textHot = Color.white, textDisabled = new Color(1f, 1f, 1f, 0.3f);
        public float hotScale = 1.02f, pressScale = 0.97f, contentShift;
        public string clickSound = "ui_click";
        public bool selectOnHover = true;

        Color targetBg, targetText;
        float targetScale = 1f, hot01, hotTarget;
        bool isHot, ready;

        public bool IsHot => isHot;
        public bool PointerInside { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ready = true;
            Snap();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            bool wasHot = isHot;
            switch (state)
            {
                case SelectionState.Disabled:
                    targetBg = bgDisabled; targetText = textDisabled; targetScale = 1f; isHot = false; break;
                case SelectionState.Pressed:
                    targetBg = bgPress; targetText = textHot; targetScale = pressScale; isHot = true; break;
                case SelectionState.Highlighted:
                case SelectionState.Selected:
                    targetBg = bgHot; targetText = textHot; targetScale = hotScale; isHot = true; break;
                default:
                    targetBg = bgNormal; targetText = textNormal; targetScale = 1f; isHot = false; break;
            }
            hotTarget = isHot ? 1f : 0f;
            if (isHot && !wasHot && !instant && ready && Application.isPlaying && Game.I != null) Game.I.Audio.Ui("ui_hover", 0.45f);
            if (instant || !ready) Snap();
        }

        void Snap()
        {
            hot01 = hotTarget;
            if (bg != null) bg.color = targetBg;
            if (label != null) label.color = targetText;
            transform.localScale = Vector3.one * targetScale;
            ApplyHot();
        }

        void ApplyHot()
        {
            if (marker != null) marker.localScale = new Vector3(1f, Ease.OutCubic(hot01), 1f);
            if (content != null) content.anchoredPosition = new Vector2(contentShift * Ease.OutCubic(hot01), content.anchoredPosition.y);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            if (bg != null) bg.color = Color.Lerp(bg.color, targetBg, k);
            if (label != null) label.color = Color.Lerp(label.color, targetText, k);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, k);
            if (!Mathf.Approximately(hot01, hotTarget))
            {
                hot01 = Mathf.MoveTowards(hot01, hotTarget, Time.unscaledDeltaTime * 7f);
                ApplyHot();
            }
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            PointerInside = true;
            if (selectOnHover && IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            PointerInside = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Press();
        }

        public void OnSubmit(BaseEventData eventData) => Press();

        public void Press()
        {
            if (!IsActive() || !IsInteractable()) return;
            if (Game.I != null && !string.IsNullOrEmpty(clickSound)) Game.I.Audio.Ui(clickSound);
            onClick?.Invoke();
        }

        public void SetText(string text)
        {
            if (label != null) label.text = text;
        }
    }

    /// <summary>An on/off switch.</summary>
    public class UIToggle : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Action<bool> onChanged;
        public Image track;
        public RectTransform knob;
        public Image focusRing;
        bool isOn;
        float t;

        public bool IsOn => isOn;

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
        }

        public void Set(bool on, bool notify = false)
        {
            isOn = on;
            if (notify) onChanged?.Invoke(isOn);
        }

        public void SetInstant(bool on)
        {
            isOn = on;
            t = on ? 1f : 0f;
            Paint();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (focusRing != null) focusRing.enabled = state == SelectionState.Selected || state == SelectionState.Highlighted || state == SelectionState.Pressed;
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Flip();
        }

        public void OnSubmit(BaseEventData eventData) => Flip();

        void Flip()
        {
            if (!IsInteractable()) return;
            isOn = !isOn;
            if (Game.I != null) Game.I.Audio.Ui("ui_toggle", 1f, isOn ? 1.12f : 0.92f);
            onChanged?.Invoke(isOn);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            float target = isOn ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime * 8f);
            Paint();
        }

        void Paint()
        {
            float k = Ease.OutCubic(t);
            if (track != null) track.color = Color.Lerp(UI.C.White.A(0.16f), UI.C.Teal, k);
            if (knob != null) knob.anchoredPosition = new Vector2(Mathf.Lerp(-11f, 11f, k), 0f);
        }
    }

    /// <summary>A left/right option picker: "&lt; Medium &gt;".</summary>
    public class UIChoice : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Action<int> onChanged;
        public string[] options = Array.Empty<string>();
        public TMP_Text label;
        public Image focusRing;
        public RectTransform left, right;
        int index;

        public int Index => index;

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
        }

        public void SetInstant(int i)
        {
            index = Mathf.Clamp(i, 0, Mathf.Max(0, options.Length - 1));
            if (label != null && options.Length > 0) label.text = options[index];
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (focusRing != null) focusRing.enabled = state == SelectionState.Selected || state == SelectionState.Highlighted || state == SelectionState.Pressed;
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left) { Step(-1); eventData.Use(); return; }
            if (eventData.moveDir == MoveDirection.Right) { Step(1); eventData.Use(); return; }
            base.OnMove(eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, eventData.pressEventCamera, out var local);
            Step(local.x < 0f ? -1 : 1);
        }

        public void OnSubmit(BaseEventData eventData) => Step(1);

        void Step(int dir)
        {
            if (!IsInteractable() || options.Length == 0) return;
            index = (index + dir + options.Length) % options.Length;
            if (label != null) label.text = options[index];
            if (Game.I != null) Game.I.Audio.Ui("ui_toggle", 1f, dir > 0 ? 1.08f : 0.94f);
            onChanged?.Invoke(index);
        }
    }

    /// <summary>Factories for the interactive widgets.</summary>
    public static class Widgets
    {
        public static UIButton Button(Transform parent, string text, Action onClick, ButtonStyle style = ButtonStyle.Primary, float width = 320f, float height = 56f)
        {
            var root = UI.Node("Button " + text, parent);
            root.sizeDelta = new Vector2(width, height);
            var b = root.gameObject.AddComponent<UIButton>();
            b.onClick = onClick;

            if (style == ButtonStyle.Menu)
            {
                var hit = UI.Img(root, "Hit", Color.clear, null, true);
                hit.RT().Fill();
                b.targetGraphic = hit;
                b.bg = UI.Img(root, "Wash", Color.clear, Sprites.GradientLeft);
                b.bg.RT().Fill(-24f, 2f, 40f, 2f);
                var marker = UI.Img(root, "Marker", UI.C.Teal, Sprites.Rounded(2));
                marker.RT().Pin(0f, 0.5f, 0.5f, 0.5f, -12f, 0f, 4f, height * 0.5f);
                b.marker = marker.RT();
                var content = UI.Node("Content", root);
                content.Fill();
                b.content = content;
                b.contentShift = 12f;
                b.label = UI.Txt(content, "Label", text, Mathf.Round(height * 0.46f), UI.C.Mist, FontKind.Sans, TextAlignmentOptions.MidlineLeft);
                b.label.RT().Fill(8f, 0f, 0f, 0f);
                b.label.textWrappingMode = TextWrappingModes.NoWrap;
                b.bgNormal = Color.clear; b.bgHot = UI.C.Teal.A(0.16f); b.bgPress = UI.C.Teal.A(0.28f); b.bgDisabled = Color.clear;
                b.textNormal = UI.C.Mist.A(0.82f); b.textHot = UI.C.White; b.textDisabled = UI.C.Mist.A(0.28f);
                b.hotScale = 1f; b.pressScale = 0.99f;
            }
            else
            {
                int radius = Mathf.Min(12, Mathf.RoundToInt(height * 0.5f));
                b.bg = UI.Box(root, "Bg", Color.white, radius, true);
                b.bg.RT().Fill();
                b.targetGraphic = b.bg;
                b.label = UI.Txt(root, "Label", text, Mathf.Round(height * 0.36f), UI.C.Ink, FontKind.SansBold, TextAlignmentOptions.Center);
                b.label.RT().Fill(14f, 0f, 14f, 0f);
                b.label.textWrappingMode = TextWrappingModes.NoWrap;
                switch (style)
                {
                    case ButtonStyle.Primary:
                        b.bgNormal = UI.C.Teal; b.bgHot = UI.C.TealPale; b.bgPress = UI.C.TealDeep; b.bgDisabled = UI.C.White.A(0.08f);
                        b.textNormal = UI.C.Ink; b.textHot = UI.C.Ink; b.textDisabled = UI.C.White.A(0.32f);
                        break;
                    case ButtonStyle.Danger:
                        b.bgNormal = UI.C.Rose.A(0.9f); b.bgHot = UI.Hex("FF9085"); b.bgPress = UI.Hex("C94A40"); b.bgDisabled = UI.C.White.A(0.08f);
                        b.textNormal = UI.C.Ink; b.textHot = UI.C.Ink; b.textDisabled = UI.C.White.A(0.32f);
                        break;
                    case ButtonStyle.Secondary:
                        UI.Stroke(root, "Stroke", UI.C.White.A(0.28f), radius, 2).RT().Fill();
                        b.bgNormal = UI.C.White.A(0.06f); b.bgHot = UI.C.White.A(0.2f); b.bgPress = UI.C.White.A(0.3f); b.bgDisabled = UI.C.White.A(0.03f);
                        b.textNormal = UI.C.Paper; b.textHot = UI.C.White; b.textDisabled = UI.C.White.A(0.3f);
                        break;
                    default:
                        b.bgNormal = Color.clear; b.bgHot = UI.C.White.A(0.12f); b.bgPress = UI.C.White.A(0.2f); b.bgDisabled = Color.clear;
                        b.textNormal = UI.C.Mist; b.textHot = UI.C.White; b.textDisabled = UI.C.White.A(0.3f);
                        break;
                }
            }
            b.bg.color = b.bgNormal;
            b.label.color = b.textNormal;
            return b;
        }

        public static Slider Slider(Transform parent, float min, float max, float value, Action<float> onChanged, float width = 300f)
        {
            var root = UI.Node("Slider", parent);
            root.sizeDelta = new Vector2(width, 32f);
            var hit = UI.Img(root, "Hit", Color.clear, null, true);
            hit.RT().Fill();

            var track = UI.Box(root, "Track", UI.C.White.A(0.16f), 3);
            track.RT().Row(0.5f, 0.5f, 0f, 0f, 0f, 6f);

            var fillArea = UI.Node("Fill Area", root);
            fillArea.Row(0.5f, 0.5f, 0f, 0f, 0f, 6f);
            var fill = UI.Box(fillArea, "Fill", UI.C.Teal, 3);
            fill.RT().anchorMin = Vector2.zero;
            fill.RT().anchorMax = new Vector2(0f, 1f);
            fill.RT().offsetMin = Vector2.zero;
            fill.RT().offsetMax = Vector2.zero;

            // Slider stretches the handle across the height of this area, so the area is a zero-height line
            // through the middle of the row: the handle then keeps its own size and stays round.
            var handleArea = UI.Node("Handle Area", root);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.offsetMin = new Vector2(11f, 0f);
            handleArea.offsetMax = new Vector2(-11f, 0f);
            var handle = UI.Img(handleArea, "Handle", UI.C.White, Sprites.Circle, true);
            handle.RT().sizeDelta = new Vector2(22f, 22f);
            handle.RT().anchorMin = new Vector2(0f, 0f);
            handle.RT().anchorMax = new Vector2(0f, 1f);

            var s = root.gameObject.AddComponent<Slider>();
            s.transition = Selectable.Transition.ColorTint;
            s.targetGraphic = handle;
            var colors = s.colors;
            colors.normalColor = UI.C.Mist;
            colors.highlightedColor = Color.white;
            colors.selectedColor = UI.C.TealPale;
            colors.pressedColor = UI.C.Teal;
            colors.fadeDuration = 0.08f;
            s.colors = colors;
            s.fillRect = fill.RT();
            s.handleRect = handle.RT();
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min;
            s.maxValue = max;
            s.SetValueWithoutNotify(value);
            float lastTick = -1f;
            s.onValueChanged.AddListener(v =>
            {
                if (Game.I != null && Time.unscaledTime - lastTick > 0.06f)
                {
                    lastTick = Time.unscaledTime;
                    Game.I.Audio.Ui("ui_slider", 0.7f, Mathf.Lerp(0.9f, 1.25f, Mathf.InverseLerp(min, max, v)));
                }
                onChanged?.Invoke(v);
            });
            return s;
        }

        public static UIToggle Toggle(Transform parent, bool value, Action<bool> onChanged)
        {
            var root = UI.Node("Toggle", parent);
            root.sizeDelta = new Vector2(52f, 30f);
            var t = root.gameObject.AddComponent<UIToggle>();
            t.focusRing = UI.Stroke(root, "Focus", UI.C.TealPale, 17, 2);
            t.focusRing.RT().Fill(-4f, -4f, -4f, -4f);
            t.focusRing.enabled = false;
            t.track = UI.Box(root, "Track", UI.C.White.A(0.16f), 15, true);
            t.track.RT().Fill();
            t.targetGraphic = t.track;
            var knob = UI.Img(root, "Knob", Color.white, Sprites.Circle);
            knob.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 22f, 22f);
            t.knob = knob.RT();
            t.onChanged = onChanged;
            t.SetInstant(value);
            return t;
        }

        public static UIChoice Choice(Transform parent, string[] options, int index, Action<int> onChanged, float width = 300f)
        {
            var root = UI.Node("Choice", parent);
            root.sizeDelta = new Vector2(width, 40f);
            var c = root.gameObject.AddComponent<UIChoice>();
            c.focusRing = UI.Stroke(root, "Focus", UI.C.TealPale, 10, 2);
            c.focusRing.RT().Fill(-2f, -2f, -2f, -2f);
            c.focusRing.enabled = false;
            var bg = UI.Box(root, "Bg", UI.C.White.A(0.08f), 10, true);
            bg.RT().Fill();
            c.targetGraphic = bg;
            var l = UI.Img(root, "Left", UI.C.Mist, Sprites.Chevron);
            l.RT().Pin(0f, 0.5f, 0.5f, 0.5f, 22f, 0f, 20f, 20f);
            l.RT().localScale = new Vector3(-1f, 1f, 1f);
            var r = UI.Img(root, "Right", UI.C.Mist, Sprites.Chevron);
            r.RT().Pin(1f, 0.5f, 0.5f, 0.5f, -22f, 0f, 20f, 20f);
            c.left = l.RT();
            c.right = r.RT();
            c.label = UI.Txt(root, "Value", "", 20f, UI.C.Paper, FontKind.Sans, TextAlignmentOptions.Center);
            c.label.RT().Fill(40f, 0f, 40f, 0f);
            c.options = options;
            c.onChanged = onChanged;
            c.SetInstant(index);
            return c;
        }
    }
}
