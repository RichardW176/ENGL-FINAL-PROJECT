using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>
    /// The writing in the sand. A line appears; a wave washes over it and takes the words that matter;
    /// the tide leaves a few words behind (some true, some the facility's substitutes) and the player puts
    /// the sentence back before the tide returns. Built as a world-space canvas lying on the beach.
    /// </summary>
    public class ShoreBoard : MonoBehaviour
    {
        class LineData
        {
            public string text;          // the true sentence
            public string[] keys;        // the words the tide takes, in order of appearance
            public string[] substitutes; // what the facility writes instead, same order
            public string[] decoys;      // extra words left on the sand
            public string whisper;       // what the water says when the line is held
            public float seconds;        // time before the tide returns
        }

        // The four lines retell the Drexciya myth as Nettrice Gaskins sets it out ("Deep Sea Dwellers", Shima 10.2),
        // in the voice of the ones it is about. The wording is the game's own. Only the first line is about what was
        // done to them; the other three are about what they made of it. The substitutes are the facility's version.
        static readonly LineData[] Lines =
        {
            // Pregnant African women thrown from slave ships in the Middle Passage (pp. 68-69).
            new LineData
            {
                text = "Our mothers were thrown from the slave ships.",
                keys = new[] { "thrown", "slave" }, substitutes = new[] { "lost", "trade" }, decoys = new[] { "saved" },
                whisper = "Yes. Say it the way it happened.", seconds = 30f,
            },
            // Their unborn children had learned to breathe underwater in the womb (p. 69). "Water is life" (p. 73).
            new LineData
            {
                text = "In the womb we learned to breathe the water.",
                keys = new[] { "womb", "breathe" }, substitutes = new[] { "dark", "fear" }, decoys = new[] { "sleep", "cross" },
                whisper = "Water is life. It was ours first.", seconds = 27f,
            },
            // An underwater country. Atlantis ends by going under; Drexciya begins there, and was never lost (p. 69).
            new LineData
            {
                text = "We built a country on the ocean floor. It was never lost.",
                keys = new[] { "country", "lost" }, substitutes = new[] { "story", "real" }, decoys = new[] { "grave", "found" },
                whisper = "We built it for you, too.", seconds = 25f,
            },
            // The map in the notes to The Quest: four stages, the last of them the journey home, dated "Future" (pp. 70-71).
            new LineData
            {
                text = "Our map ends with a journey home. Its date is the future.",
                keys = new[] { "home", "future" }, substitutes = new[] { "nowhere", "past" }, decoys = new[] { "back", "unknown", "soon" },
                whisper = "You are already on the way.", seconds = 23f,
            },
        };

        class Token
        {
            public string word, suffix;
            public int gap = -1;                 // index into the line's keys, or -1
            public TextMeshProUGUI label, suffixLabel;
            public RectTransform slot;           // gaps only
            public Image slotLine, slotFill;
            public UIButton slotButton;
            public WordTile placed;
            public float y;
            public bool erased;
        }

        class WordTile
        {
            public string word;
            public UIButton button;
            public RectTransform rt;
            public CanvasGroup group;
            public Vector2 home;
            public Token inGap;
        }

        const float CanvasWidth = 1600f, CanvasHeight = 1000f, WordSize = 62f, LineHeight = 104f;
        // Words in the sand read pale against the wet, dark beach; the shells the tide leaves carry dark lettering.
        static readonly Color Carved = new Color(0.97f, 0.91f, 0.8f, 0.95f);
        static readonly Color ShellInk = new Color(0.16f, 0.11f, 0.08f, 0.96f);
        static readonly Color Shell = new Color(0.94f, 0.9f, 0.82f, 0.96f);

        [Tooltip("World Z of the line where the sea rests against the sand. The tide that takes the words runs up the beach from here.")]
        public float waterlineZ = 7f;
        [Tooltip("Metres per canvas unit.")]
        public float unit = 0.002f;
        [Tooltip("Optional: the faint scrawl visible on the sand before the puzzle starts.")]
        public GameObject teaser;

        public int Held { get; private set; }
        public int Total => Lines.Length;
        public System.Action<int, bool> onLineResolved;   // (index, held)

        static readonly int TideId = Shader.PropertyToID("_CITide"), TideWetId = Shader.PropertyToID("_CITideWet");

        RectTransform root, sentenceArea, bankArea, historyArea;
        CanvasGroup rootGroup, workGroup;
        Image tideFill;
        TextMeshProUGUI header, tideLabel;
        readonly List<Token> tokens = new List<Token>();
        readonly List<WordTile> tiles = new List<WordTile>();
        readonly List<TextMeshProUGUI> history = new List<TextMeshProUGUI>();
        LineData line;
        bool filling, devResolve, devHold;
        float timeLeft, tickTimer;
        float wetReach, wetness;
        Coroutine drying;

        Game G => Game.I;

        public IEnumerator Play()
        {
            Build();
            yield return Tween.Fade(rootGroup, 1f, 0.8f);
            for (int i = 0; i < Lines.Length; i++)
            {
                yield return PlayLine(i);
                yield return Tween.Wait(0.9f);
            }
            yield return Poem();
            yield return Tween.Fade(rootGroup, 0f, 1.2f);
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            if (teaser != null) teaser.SetActive(false);
            var go = new GameObject("Sand Writing", typeof(RectTransform)) { layer = 0 };
            go.transform.SetParent(transform, false);
            root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            root.localScale = Vector3.one * unit;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = G.Player.cam;
            go.AddComponent<GraphicRaycaster>();
            rootGroup = root.Group();
            rootGroup.alpha = 0f;

            header = UI.Micro(root, "Header", "", Carved.A(0.7f), 26f);
            header.RT().Pin(0f, 1f, 0f, 1f, 20f, -6f, 600f, 34f);
            historyArea = UI.Node("History", root);
            historyArea.Pin(0f, 1f, 0f, 1f, 20f, -56f, 1560f, 220f);

            var work = UI.Node("Work", root);
            work.Fill();
            workGroup = work.Group();
            sentenceArea = UI.Node("Sentence", work);
            sentenceArea.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 40f, 1480f, 320f);
            bankArea = UI.Node("Bank", work);
            bankArea.Pin(0.5f, 0f, 0.5f, 0.5f, 0f, 151f, 1480f, 110f);

            tideLabel = UI.Micro(work, "Tide Label", "THE TIDE RETURNS", Carved.A(0.55f), 20f, TextAlignmentOptions.Center);
            tideLabel.RT().Pin(0.5f, 0f, 0.5f, 0f, 0f, 44f, 600f, 28f);
            var track = UI.Box(work, "Tide Track", Carved.A(0.18f), 4);
            track.RT().Pin(0.5f, 0f, 0.5f, 0f, 0f, 24f, 900f, 8f);
            tideFill = UI.Box(track.transform, "Fill", new Color(0.95f, 0.97f, 1f, 0.9f), 4);
            tideFill.RT().anchorMin = Vector2.zero;
            tideFill.RT().anchorMax = Vector2.one;
            tideFill.RT().offsetMin = tideFill.RT().offsetMax = Vector2.zero;
            tideLabel.alpha = 0f;
            track.Group().alpha = 0f;
        }

        // ------------------------------------------------------------------ one line
        IEnumerator PlayLine(int index)
        {
            line = Lines[index];
            devResolve = false;
            header.text = "LINE " + (index + 1) + " OF " + Lines.Length;
            LayoutSentence();
            BuildBank();

            // The sand shows the whole line.
            foreach (var t in tokens)
            {
                yield return Tween.Run(0.16f, k => SetTokenAlpha(t, k), null);
                if (t.gap >= 0) G.Audio.Sfx("word_place", 0.25f, Random.Range(0.9f, 1.1f));
            }
            yield return Tween.Wait(2.2f + 0.16f * tokens.Count);

            // A wave comes in and takes the words that matter.
            yield return Wave(erase: true);
            // In the myth going under is where the country begins, not where it ends (Gaskins, p. 69): what is washed
            // off the sand is kept below, and the shells bring it back.
            if (index == 0) G.Narrator.Queue(Speakers.Water, "What gets washed off the sand, we keep below. Take your words back.");

            // What the tide left behind.
            foreach (var w in tiles)
            {
                StartCoroutine(Tween.Fade(w.group, 1f, 0.5f, false));
                w.button.interactable = true;
            }
            var track = tideFill.transform.parent.Group();
            StartCoroutine(Tween.Fade(track, 1f, 0.5f, false));
            StartCoroutine(Tween.Run(0.5f, k => tideLabel.alpha = k));
            SelectFirstTile();

            // Put it back before the tide returns.
            timeLeft = line.seconds;
            filling = true;
            float settle = 0f;
            bool resolved = false, held = false;
            while (!resolved)
            {
                timeLeft -= Time.deltaTime;
                tideFill.RT().anchorMax = new Vector2(Mathf.Clamp01(timeLeft / line.seconds), 1f);
                if (timeLeft < 6f)
                {
                    tickTimer -= Time.deltaTime;
                    if (tickTimer <= 0f) { tickTimer = 1f; G.Audio.Sfx("timer_tick", 0.6f); }
                }
                if (devResolve)
                {
                    DevFill(devHold);
                    settle = 99f;
                }
                // Once every gap is filled the line sets after a breath, unless a word is taken back.
                if (AllFilled()) settle += Time.deltaTime;
                else settle = 0f;
                if (settle > 1.3f || timeLeft <= 0f)
                {
                    resolved = true;
                    held = AllFilled() && AllCorrect();
                }
                yield return null;
            }
            filling = false;
            foreach (var w in tiles) w.button.interactable = false;
            foreach (var t in tokens) if (t.slotButton != null) t.slotButton.interactable = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(Tween.Fade(track, 0f, 0.4f, false));
            StartCoroutine(Tween.Run(0.4f, k => tideLabel.alpha = 1f - k));

            if (held)
            {
                Held++;
                G.Audio.Sfx("line_held", 0.9f);
                foreach (var t in tokens)
                    if (t.gap >= 0) StartCoroutine(HoldWord(t));
                foreach (var w in tiles)
                    if (w.inGap == null) StartCoroutine(Tween.Fade(w.group, 0f, 0.6f, false));
                yield return Tween.Wait(1.0f);
                G.Narrator.Queue(Speakers.Water, line.whisper);
                onLineResolved?.Invoke(index, true);
                yield return Tween.Wait(1.6f);
            }
            else
            {
                // The tide returns, and the facility smooths the line over.
                yield return Wave(erase: false);
                foreach (var w in tiles) w.group.alpha = 0f;
                foreach (var t in tokens)
                {
                    if (t.gap < 0) continue;
                    t.label.gameObject.SetActive(true);
                    t.label.font = UI.Font(FontKind.Mono);
                    t.label.fontSize = WordSize * 0.72f;
                    t.label.characterSpacing = 4f;
                    t.label.text = line.substitutes[t.gap].ToUpperInvariant();
                    t.label.color = UI.C.Teal;
                    t.label.alpha = 0f;
                    if (t.slotLine != null) t.slotLine.enabled = false;
                    if (t.slotFill != null) t.slotFill.enabled = false;
                    var tok = t;
                    StartCoroutine(Tween.Run(0.5f, k => tok.label.alpha = k));
                }
                G.Audio.Sfx("line_lost", 0.9f);
                G.Narrator.Queue(Speakers.Clarity, ClarityScript.Line(index == 0 ? "shore.corrected.first" : index == 1 ? "shore.corrected.second" : "shore.corrected.later"));
                onLineResolved?.Invoke(index, false);
                yield return Tween.Wait(2.6f);
            }

            // The line moves up into the record of what was written, and the sand clears.
            AddHistory(index, held);
            yield return Tween.Fade(workGroup, 0f, 0.6f, false);
            ClearLine();
            workGroup.alpha = 1f;
        }

        // ------------------------------------------------------------------ layout
        void LayoutSentence()
        {
            tokens.Clear();
            string[] raw = line.text.Split(' ');
            float widest = 0f;
            var measure = UI.Txt(sentenceArea, "Measure", "", WordSize, Carved, FontKind.SansItalic);
            measure.textWrappingMode = TextWrappingModes.NoWrap;
            foreach (var w in AllBankWords()) widest = Mathf.Max(widest, measure.GetPreferredValues(w).x);
            float gapWidth = widest + 36f;
            float space = WordSize * 0.3f;

            // Measure and wrap.
            var widths = new List<float>();
            foreach (string r in raw)
            {
                var t = new Token();
                t.word = r.TrimEnd('.', ',', ';', '!', '?');
                t.suffix = r.Substring(t.word.Length);
                for (int k = 0; k < line.keys.Length; k++)
                    if (string.Equals(line.keys[k], t.word, System.StringComparison.OrdinalIgnoreCase)) t.gap = k;
                tokens.Add(t);
                float w = t.gap >= 0 ? gapWidth : measure.GetPreferredValues(t.word).x;
                if (t.suffix.Length > 0) w += measure.GetPreferredValues(t.suffix).x;
                widths.Add(w);
            }
            Destroy(measure.gameObject);

            const float maxWidth = 1420f;
            var rows = new List<List<int>>();
            var row = new List<int>();
            float rowWidth = 0f;
            for (int i = 0; i < tokens.Count; i++)
            {
                float add = (row.Count > 0 ? space : 0f) + widths[i];
                if (row.Count > 0 && rowWidth + add > maxWidth)
                {
                    rows.Add(row);
                    row = new List<int>();
                    rowWidth = 0f;
                    add = widths[i];
                }
                row.Add(i);
                rowWidth += add;
            }
            if (row.Count > 0) rows.Add(row);

            float top = (rows.Count - 1) * LineHeight * 0.5f;
            for (int r = 0; r < rows.Count; r++)
            {
                float total = 0f;
                foreach (int i in rows[r]) total += widths[i];
                total += space * (rows[r].Count - 1);
                float x = -total * 0.5f;
                float y = top - r * LineHeight;
                foreach (int i in rows[r])
                {
                    var t = tokens[i];
                    float w = widths[i];
                    float wordWidth = t.gap >= 0 ? gapWidth : w - (t.suffix.Length > 0 ? SuffixWidth(t.suffix) : 0f);
                    t.y = y;
                    t.label = UI.Txt(sentenceArea, "Word " + t.word, t.word, WordSize, Carved, FontKind.SansItalic, TextAlignmentOptions.Center);
                    t.label.textWrappingMode = TextWrappingModes.NoWrap;
                    t.label.RT().Pin(0.5f, 0.5f, 0f, 0.5f, x, y, wordWidth, LineHeight);
                    t.label.alpha = 0f;
                    if (t.gap >= 0) MakeSlot(t, x, y, gapWidth);
                    if (t.suffix.Length > 0)
                    {
                        t.suffixLabel = UI.Txt(sentenceArea, "Suffix", t.suffix, WordSize, Carved, FontKind.SansItalic, TextAlignmentOptions.Left);
                        t.suffixLabel.textWrappingMode = TextWrappingModes.NoWrap;
                        t.suffixLabel.RT().Pin(0.5f, 0.5f, 0f, 0.5f, x + wordWidth, y, 40f, LineHeight);
                        t.suffixLabel.alpha = 0f;
                    }
                    x += w + space;
                }
            }
        }

        float SuffixWidth(string s) => WordSize * 0.28f * s.Length;

        void MakeSlot(Token t, float x, float y, float width)
        {
            var slot = UI.Node("Gap", sentenceArea);
            slot.Pin(0.5f, 0.5f, 0f, 0.5f, x, y, width, LineHeight - 14f);
            t.slot = slot;
            t.slotFill = UI.Box(slot, "Fill", Carved.A(0f), 14, true);
            t.slotFill.RT().Fill();
            t.slotLine = UI.Box(slot, "Line", Carved.A(0.55f), 2);
            t.slotLine.RT().Row(0f, 0f, 10f, 10f, 6f, 4f);
            t.slotLine.enabled = false;
            var b = slot.gameObject.AddComponent<UIButton>();
            b.targetGraphic = t.slotFill;
            b.bg = t.slotFill;
            b.bgNormal = Carved.A(0f); b.bgHot = Carved.A(0.14f); b.bgPress = Carved.A(0.22f); b.bgDisabled = Carved.A(0f);
            b.hotScale = 1f; b.pressScale = 0.98f;
            b.clickSound = null;
            b.interactable = false;
            var tok = t;
            b.onClick = () => TakeBack(tok);
            t.slotButton = b;
        }

        IEnumerable<string> AllBankWords()
        {
            foreach (var k in line.keys) yield return k;
            foreach (var s in line.substitutes) yield return s;
            foreach (var d in line.decoys) yield return d;
        }

        void BuildBank()
        {
            tiles.Clear();
            var words = new List<string>(AllBankWords());
            // Deterministic shuffle, so the true words are never simply first.
            var rng = new System.Random(line.text.Length * 31 + 7);
            for (int i = words.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (words[i], words[j]) = (words[j], words[i]);
            }
            const float h = 92f, gap = 22f;
            var widths = new List<float>();
            float total = 0f;
            var measure = UI.Txt(bankArea, "Measure", "", 44f, Carved, FontKind.SansItalic);
            measure.textWrappingMode = TextWrappingModes.NoWrap;
            foreach (var w in words)
            {
                float width = measure.GetPreferredValues(w).x + 64f;
                widths.Add(width);
                total += width;
            }
            Destroy(measure.gameObject);
            total += gap * (words.Count - 1);
            float x = -total * 0.5f;
            for (int i = 0; i < words.Count; i++)
            {
                var tile = new WordTile { word = words[i] };
                var node = UI.Node("Shell " + words[i], bankArea);
                node.Pin(0.5f, 0.5f, 0.5f, 0.5f, x + widths[i] * 0.5f, 0f, widths[i], h);
                tile.rt = node;
                tile.home = node.anchoredPosition;
                tile.group = node.Group();
                tile.group.alpha = 0f;
                UI.Shadow(node, 30, 16, 0.28f, -5f);
                var bg = UI.Box(node, "Bg", Shell, 40, true);
                bg.RT().Fill();
                var label = UI.Txt(node, "Label", words[i], 44f, ShellInk, FontKind.SansItalic, TextAlignmentOptions.Center);
                label.RT().Fill();
                label.textWrappingMode = TextWrappingModes.NoWrap;
                var b = node.gameObject.AddComponent<UIButton>();
                b.targetGraphic = bg;
                b.bg = bg;
                b.bgNormal = Shell; b.bgHot = Color.white; b.bgPress = new Color(0.86f, 0.8f, 0.7f, 1f); b.bgDisabled = Shell.A(0.5f);
                b.hotScale = 1.05f; b.pressScale = 0.96f;
                b.clickSound = null;
                b.interactable = false;
                var captured = tile;
                b.onClick = () => Place(captured);
                tile.button = b;
                tiles.Add(tile);
                x += widths[i] + gap;
            }
        }

        void SelectFirstTile()
        {
            if (EventSystem.current == null) return;
            foreach (var w in tiles)
                if (w.inGap == null) { EventSystem.current.SetSelectedGameObject(w.button.gameObject); return; }
        }

        void SetTokenAlpha(Token t, float a)
        {
            if (t.label != null) t.label.alpha = a;
            if (t.suffixLabel != null) t.suffixLabel.alpha = a;
        }

        void ClearLine()
        {
            foreach (Transform c in sentenceArea) Destroy(c.gameObject);
            foreach (Transform c in bankArea) Destroy(c.gameObject);
            tokens.Clear();
            tiles.Clear();
        }

        // ------------------------------------------------------------------ placing words
        Token NextEmptyGap()
        {
            foreach (var t in tokens) if (t.gap >= 0 && t.placed == null) return t;
            return null;
        }

        void Place(WordTile tile)
        {
            if (!filling) return;
            if (tile.inGap != null) { TakeBack(tile.inGap); return; }
            var gap = NextEmptyGap();
            if (gap == null) return;
            gap.placed = tile;
            tile.inGap = gap;
            G.Audio.Sfx("word_place", 0.8f, Random.Range(0.95f, 1.05f));
            // The shell travels up into the gap.
            Vector3 world = gap.slot.TransformPoint(new Vector3(gap.slot.rect.width * 0.5f, 0f, 0f));
            Vector2 target = (Vector2)bankArea.InverseTransformPoint(world);
            StartCoroutine(MoveTile(tile, target));
            gap.slotButton.interactable = true;
            gap.slotLine.enabled = false;
            if (EventSystem.current != null && AllFilled()) EventSystem.current.SetSelectedGameObject(gap.slotButton.gameObject);
            else SelectFirstTile();
        }

        void TakeBack(Token gap)
        {
            if (!filling || gap.placed == null) return;
            var tile = gap.placed;
            gap.placed = null;
            tile.inGap = null;
            gap.slotButton.interactable = false;
            gap.slotLine.enabled = true;
            G.Audio.Sfx("word_remove", 0.8f);
            StartCoroutine(MoveTile(tile, tile.home));
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(tile.button.gameObject);
        }

        IEnumerator MoveTile(WordTile tile, Vector2 to)
        {
            Vector2 from = tile.rt.anchoredPosition;
            // In a gap the shell is not clickable itself: the gap underneath takes the click.
            tile.button.interactable = to == tile.home;
            yield return Tween.Run(0.24f, k => { if (tile.rt != null) tile.rt.anchoredPosition = Vector2.Lerp(from, to, k); }, Ease.OutCubic);
        }

        bool AllFilled()
        {
            foreach (var t in tokens) if (t.gap >= 0 && t.placed == null) return false;
            return true;
        }

        bool AllCorrect()
        {
            foreach (var t in tokens)
                if (t.gap >= 0 && (t.placed == null || !string.Equals(t.placed.word, line.keys[t.gap], System.StringComparison.OrdinalIgnoreCase))) return false;
            return true;
        }

        IEnumerator HoldWord(Token t)
        {
            // The shell sinks in; the word is back in the sand, deeper than before.
            var tile = t.placed;
            t.label.gameObject.SetActive(true);
            t.label.text = line.keys[t.gap];
            t.label.color = UI.C.Amber;
            t.label.alpha = 0f;
            yield return Tween.Run(0.7f, k =>
            {
                if (tile != null) tile.group.alpha = 1f - k;
                t.label.alpha = k;
                t.label.RT().localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, k);
            }, Ease.OutCubic);
        }

        // ------------------------------------------------------------------ the wave
        /// <summary>
        /// Sends the sea up the beach. run is how far its edge stands above where it rests, in metres; foam is how
        /// white it runs. The water and the sand both read these (Water.shader and Surface.shader), and the sand
        /// stays soaked as far up as the water reached.
        /// </summary>
        void SetTide(float run, float foam)
        {
            if (run > 0f)
            {
                wetReach = Mathf.Max(wetReach, run * 1.1f + 0.25f);   // (the front comes in lobes, up to a tenth further than the run)
                wetness = Mathf.Max(wetness, Mathf.Clamp01(run / 0.6f));
            }
            Shader.SetGlobalVector(TideId, new Vector4(run, foam, 0f, 0f));
            Shader.SetGlobalVector(TideWetId, new Vector4(wetReach, wetness, 0f, 0f));
        }

        void OnDisable()
        {
            // These are set for every material at once, so leave the sea where it rests for whoever comes next.
            Shader.SetGlobalVector(TideId, Vector4.zero);
            Shader.SetGlobalVector(TideWetId, Vector4.zero);
        }

        IEnumerator Wave(bool erase)
        {
            G.Audio.Sfx("wave_wash", 1f);
            // The board lies on the slope with its Y axis running down toward the sea. The water has to come
            // far enough to cover everything written on it, and a little past its near edge.
            float towardSea = transform.up.z;
            float nearEdge = transform.position.z - (CanvasHeight * 0.5f * unit + 0.6f) * towardSea;
            float reach = waterlineZ - nearEdge;
            if (drying != null) StopCoroutine(drying);
            if (wetness < 0.05f) wetReach = 0f;

            // The sea runs up the sand, slowing as it climbs.
            yield return Tween.Run(1.7f, k =>
            {
                SetTide(reach * k, 1f);
                if (!erase) return;
                // A word is taken once the water is well over it, so that it is simply gone when the sea draws back.
                float edge = (waterlineZ - reach * k - transform.position.z) / towardSea / unit;   // the water's edge, in canvas units
                foreach (var t in tokens)
                {
                    float y = sentenceArea.anchoredPosition.y + t.y;
                    if (t.gap >= 0 && !t.erased && edge < y - 110f)
                    {
                        var tok = t;
                        StartCoroutine(Erase(tok));
                    }
                }
            }, Ease.OutQuad);
            yield return Tween.Wait(0.4f);
            // It slides back down, its foam thinning as it goes.
            yield return Tween.Run(2.6f, k => SetTide(reach * (1f - k), 1f - 0.7f * k), Ease.InOutCubic);
            SetTide(0f, 0f);
            // What it covered dries slowly.
            drying = StartCoroutine(Tween.Run(10f, k =>
            {
                wetness = 1f - k;
                SetTide(0f, 0f);
            }));
        }

        IEnumerator Erase(Token t)
        {
            if (t.erased) yield break;   // the wave only takes it once
            t.erased = true;
            var label = t.label;
            yield return Tween.Run(0.45f, k => label.alpha = 1f - k);
            label.gameObject.SetActive(false);
            if (t.slotLine != null) t.slotLine.enabled = true;
        }

        // ------------------------------------------------------------------ record
        void AddHistory(int index, bool held)
        {
            string text;
            if (held) text = line.text;
            else
            {
                text = line.text;
                for (int k = 0; k < line.keys.Length; k++)
                    text = ReplaceWord(text, line.keys[k], "<font-weight=700>" + line.substitutes[k] + "</font-weight>");
            }
            var h = UI.Txt(historyArea, "History " + index, text, 40f, held ? UI.C.Amber : UI.C.Teal, held ? FontKind.SansItalic : FontKind.Mono, TextAlignmentOptions.TopLeft);
            if (!held) { h.fontSize = 31f; h.characterSpacing = 1f; }
            h.textWrappingMode = TextWrappingModes.NoWrap;
            h.RT().Pin(0f, 1f, 0f, 1f, 0f, -history.Count * 54f, 1560f, 50f);
            h.alpha = 0f;
            history.Add(h);
            StartCoroutine(Tween.Run(0.8f, k => h.alpha = k * 0.9f));
        }

        static string ReplaceWord(string text, string word, string with)
        {
            int i = text.IndexOf(word, System.StringComparison.OrdinalIgnoreCase);
            return i < 0 ? text : text.Substring(0, i) + with + text.Substring(i + word.Length);
        }

        /// <summary>At the end the four lines stand together, each as it was left.</summary>
        IEnumerator Poem()
        {
            header.text = Held + " OF " + Lines.Length + " LINES HELD";
            for (int i = 0; i < history.Count; i++)
            {
                var h = history[i];
                Vector2 from = h.RT().anchoredPosition;
                Vector2 to = new Vector2(70f, -230f - i * 104f);
                float size0 = h.fontSize, size1 = h.fontSize * 1.4f;
                StartCoroutine(Tween.Run(1.4f, k =>
                {
                    h.RT().anchoredPosition = Vector2.Lerp(from, to, k);
                    h.fontSize = Mathf.Lerp(size0, size1, k);
                    h.alpha = Mathf.Lerp(0.9f, 1f, k);
                }, Ease.InOutCubic));
            }
            yield return Tween.Wait(5.2f);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: resolve the current line at once, correctly or with the facility's words.</summary>
        public void DevResolve(bool hold)
        {
            devResolve = true;
            devHold = hold;
        }

        void DevFill(bool hold)
        {
            devResolve = false;
            foreach (var t in tokens)
            {
                if (t.gap < 0) continue;
                if (t.placed != null) TakeBack(t);
            }
            foreach (var t in tokens)
            {
                if (t.gap < 0) continue;
                string want = hold ? line.keys[t.gap] : line.substitutes[t.gap];
                foreach (var w in tiles)
                    if (w.inGap == null && string.Equals(w.word, want, System.StringComparison.OrdinalIgnoreCase))
                    {
                        // Place() fills the next empty gap, which is this one because gaps are visited in order.
                        Place(w);
                        break;
                    }
            }
        }
    }
}
