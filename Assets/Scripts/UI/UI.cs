using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    public enum FontKind { Sans, SansBold, SansItalic, Mono, MonoBold }

    /// <summary>
    /// The interface is built in code. This is the small kit everything is made from: palette, fonts,
    /// rect helpers and the basic elements (boxes, strokes, shadows, text).
    /// All sizes are in canvas units on a 1920x1080 reference.
    /// </summary>
    public static class UI
    {
        /// <summary>Palette. The facility is pale and teal; memories are warm.</summary>
        public static class C
        {
            public static readonly Color Ink = Hex("0A0D11");
            public static readonly Color InkSoft = Hex("141A21");
            public static readonly Color Slate = Hex("27313B");
            public static readonly Color Mute = Hex("8C98A2");
            public static readonly Color Mist = Hex("C9D3D9");
            public static readonly Color Paper = Hex("F3F7F8");
            public static readonly Color White = Color.white;

            public static readonly Color Teal = Hex("45DCCB");
            public static readonly Color TealDeep = Hex("0F8F86");
            public static readonly Color TealPale = Hex("B9F3EC");

            public static readonly Color Amber = Hex("FFB24D");
            public static readonly Color Warm = Hex("FFD9A3");
            public static readonly Color Ember = Hex("E9783C");
            public static readonly Color Rose = Hex("FF6B5E");
        }

        public const int UILayer = 5;

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (hex.Length > 0 && hex[0] != '#') hex = "#" + hex;
            if (!ColorUtility.TryParseHtmlString(hex, out var c)) c = Color.magenta;
            c.a *= alpha;
            return c;
        }

        public static Color A(this Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        public static string Tag(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static TMP_FontAsset Font(FontKind kind)
        {
            var a = GameAssets.I;
            TMP_FontAsset f = kind switch
            {
                FontKind.SansBold => a.sansBold,
                FontKind.SansItalic => a.sansItalic,
                FontKind.Mono => a.mono,
                FontKind.MonoBold => a.monoBold,
                _ => a.sans,
            };
            if (f == null) f = a.sans;
            return f != null ? f : TMP_Settings.defaultFontAsset;
        }

        // ------------------------------------------------------------------ structure
        public static Canvas MakeCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UILayer };
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // the 1920x1080 area always fits
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UILayer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Stretch over the parent with margins.</summary>
        public static RectTransform Fill(this RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Fixed-size rect pinned to a point of the parent (ax, ay) by its own pivot (px, py).</summary>
        public static RectTransform Pin(this RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Stretch horizontally (with side margins), fixed height, pinned vertically.</summary>
        public static RectTransform Row(this RectTransform rt, float ay, float py, float left, float right, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, ay);
            rt.anchorMax = new Vector2(1f, ay);
            rt.pivot = new Vector2(0.5f, py);
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-right, 0f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            return rt;
        }

        /// <summary>Stretch vertically (with margins), fixed width, pinned horizontally.</summary>
        public static RectTransform Column(this RectTransform rt, float ax, float px, float bottom, float top, float x, float w)
        {
            rt.anchorMin = new Vector2(ax, 0f);
            rt.anchorMax = new Vector2(ax, 1f);
            rt.pivot = new Vector2(px, 0.5f);
            rt.offsetMin = new Vector2(0f, bottom);
            rt.offsetMax = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            return rt;
        }

        public static RectTransform RT(this Component c) => (RectTransform)c.transform;

        public static CanvasGroup Group(this Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            return g != null ? g : c.gameObject.AddComponent<CanvasGroup>();
        }

        public static void SetInteractive(this CanvasGroup g, bool on)
        {
            g.interactable = on;
            g.blocksRaycasts = on;
        }

        public static LayoutElement Layout(this Component c, float preferredWidth = -1f, float preferredHeight = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = preferredWidth;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
            le.flexibleHeight = flexibleHeight;
            return le;
        }

        public static VerticalLayoutGroup VStack(this RectTransform rt, float spacing, TextAnchor align = TextAnchor.UpperLeft, int padX = 0, int padY = 0)
        {
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = align;
            g.padding = new RectOffset(padX, padX, padY, padY);
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return g;
        }

        public static HorizontalLayoutGroup HStack(this RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleLeft, int padX = 0, int padY = 0)
        {
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = align;
            g.padding = new RectOffset(padX, padX, padY, padY);
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            return g;
        }

        // ------------------------------------------------------------------ elements
        public static Image Img(Transform parent, string name, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>A filled rounded rectangle.</summary>
        public static Image Box(Transform parent, string name, Color color, int radius, bool raycast = false) =>
            Img(parent, name, color, Sprites.Rounded(radius), raycast);

        /// <summary>A rounded outline.</summary>
        public static Image Stroke(Transform parent, string name, Color color, int radius, int thickness = 2) =>
            Img(parent, name, color, Sprites.Outline(radius, thickness));

        /// <summary>A soft drop shadow sized to its parent; add it as the first child so it sits behind.</summary>
        public static Image Shadow(Transform parent, int radius, int blur, float alpha, float offsetY = -6f)
        {
            var img = Img(parent, "Shadow", new Color(0f, 0f, 0f, alpha), Sprites.Shadow(radius, blur));
            img.RT().Fill(-blur, -blur + offsetY, -blur, -blur - offsetY);
            img.transform.SetAsFirstSibling();
            return img;
        }

        public static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color,
            FontKind font = FontKind.Sans, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font(font);
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.text = text;
            return t;
        }

        /// <summary>Small wide-tracked uppercase label in the monospace face: the facility's "system" voice.</summary>
        public static TextMeshProUGUI Micro(Transform parent, string name, string text, Color color, float size = 15f,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = Txt(parent, name, text, size, color, FontKind.Mono, align);
            t.characterSpacing = 9f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>World-space text for plaques and labels.</summary>
        public static TextMeshPro WorldText(Transform parent, string name, string text, float size, Color color,
            FontKind font = FontKind.Sans, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = Font(font);
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.text = text;
            return t;
        }
    }

    /// <summary>Procedural sprites (rounded boxes, outlines, shadows, icons). Generated once and cached.</summary>
    public static class Sprites
    {
        const int K = 2;   // texels per canvas unit
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        static Sprite Make(string key, int w, int h, System.Func<float, float, float> alpha, float border = 0f, float pixelsPerUnit = 100f * K)
        {
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.one * border);
            s.name = key;
            s.hideFlags = HideFlags.HideAndDontSave;
            cache[key] = s;
            return s;
        }

        static float RoundBox(float x, float y, float halfW, float halfH, float r)
        {
            float qx = Mathf.Abs(x) - (halfW - r), qy = Mathf.Abs(y) - (halfH - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Filled rounded rectangle, 9-sliced. Radius in canvas units.</summary>
        public static Sprite Rounded(int radius)
        {
            if (radius <= 0) return null;
            string key = "round" + radius;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            int r = radius * K, size = r * 2 + 4;
            float c = size * 0.5f;
            return Make(key, size, size, (x, y) => 0.5f - RoundBox(x - c, y - c, c - 1f, c - 1f, r), r + 1);
        }

        /// <summary>Rounded outline, 9-sliced.</summary>
        public static Sprite Outline(int radius, int thickness)
        {
            radius = Mathf.Max(radius, thickness);
            string key = "outline" + radius + "_" + thickness;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            int r = radius * K, t = thickness * K, size = r * 2 + 4;
            float c = size * 0.5f;
            return Make(key, size, size, (x, y) =>
            {
                float d = RoundBox(x - c, y - c, c - 1f, c - 1f, r);
                return Mathf.Min(0.5f - d, 0.5f + d + t);
            }, r + 1);
        }

        /// <summary>Blurred rounded rectangle for drop shadows and glows, 9-sliced.</summary>
        public static Sprite Shadow(int radius, int blur)
        {
            string key = "shadow" + radius + "_" + blur;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            int r = Mathf.Max(1, radius) * K, b = blur * K, size = (r + b) * 2 + 4;
            float c = size * 0.5f;
            return Make(key, size, size, (x, y) =>
            {
                float d = RoundBox(x - c, y - c, c - b, c - b, r);
                float a = 1f - Mathf.Clamp01(d / b);
                return a * a;
            }, r + b + 1);
        }

        public static Sprite Circle
        {
            get
            {
                if (cache.TryGetValue("circle", out var s) && s != null) return s;
                const int n = 128;
                return Make("circle", n, n, (x, y) => 0.5f - (Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) - 62f), 0f, 100f);
            }
        }

        /// <summary>Ring whose thickness is a fraction of its radius.</summary>
        public static Sprite Ring(float thickness = 0.12f)
        {
            string key = "ring" + Mathf.RoundToInt(thickness * 100f);
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            const int n = 128;
            float t = 62f * thickness;
            return Make(key, n, n, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) - 62f;
                return Mathf.Min(0.5f - d, 0.5f + d + t);
            }, 0f, 100f);
        }

        /// <summary>Soft radial falloff, for glows.</summary>
        public static Sprite Glow
        {
            get
            {
                if (cache.TryGetValue("glow", out var s) && s != null) return s;
                const int n = 128;
                return Make("glow", n, n, (x, y) =>
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) / 64f);
                    return (1f - d) * (1f - d);
                }, 0f, 100f);
            }
        }

        /// <summary>Vertical gradient: transparent at the bottom, opaque at the top.</summary>
        public static Sprite GradientUp
        {
            get
            {
                if (cache.TryGetValue("gradUp", out var s) && s != null) return s;
                return Make("gradUp", 4, 128, (x, y) => Ease.Smooth(y / 128f), 0f, 100f);
            }
        }

        /// <summary>Horizontal gradient: opaque at the left, transparent at the right.</summary>
        public static Sprite GradientLeft
        {
            get
            {
                if (cache.TryGetValue("gradLeft", out var s) && s != null) return s;
                return Make("gradLeft", 128, 4, (x, y) => Ease.Smooth(1f - x / 128f), 0f, 100f);
            }
        }

        public static Sprite Check
        {
            get
            {
                if (cache.TryGetValue("check", out var s) && s != null) return s;
                const int n = 64;
                return Make("check", n, n, (x, y) =>
                {
                    float d = Mathf.Min(Segment(x, y, 13f, 33f, 26f, 19f), Segment(x, y, 26f, 19f, 51f, 46f));
                    return 0.5f - (d - 4.2f);
                }, 0f, 100f);
            }
        }

        public static Sprite Cross
        {
            get
            {
                if (cache.TryGetValue("cross", out var s) && s != null) return s;
                const int n = 64;
                return Make("cross", n, n, (x, y) =>
                {
                    float d = Mathf.Min(Segment(x, y, 16f, 16f, 48f, 48f), Segment(x, y, 16f, 48f, 48f, 16f));
                    return 0.5f - (d - 3.6f);
                }, 0f, 100f);
            }
        }

        /// <summary>Chevron pointing right; flip the x scale to point left.</summary>
        public static Sprite Chevron
        {
            get
            {
                if (cache.TryGetValue("chevron", out var s) && s != null) return s;
                const int n = 64;
                return Make("chevron", n, n, (x, y) =>
                {
                    float d = Mathf.Min(Segment(x, y, 24f, 14f, 42f, 32f), Segment(x, y, 42f, 32f, 24f, 50f));
                    return 0.5f - (d - 3.6f);
                }, 0f, 100f);
            }
        }

        /// <summary>Greyscale static, for interference overlays.</summary>
        public static Sprite Noise
        {
            get
            {
                if (cache.TryGetValue("noise", out var s) && s != null) return s;
                var rng = new System.Random(417);
                const int n = 128;
                var tex = NewTexture(n, n);
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Point;
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = (byte)rng.Next(256);
                    px[i] = new Color32(255, 255, 255, v);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                sp.name = "noise";
                sp.hideFlags = HideFlags.HideAndDontSave;
                cache["noise"] = sp;
                return sp;
            }
        }
    }
}
