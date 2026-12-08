using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>
    /// Intake (tutorial): a memory arrives as six fragments out of order. When the countdown ends, "auto-fix"
    /// deletes whatever does not fit. Put the fragments back in sequence and there is nothing left to delete.
    /// Mouse: drag. Keyboard / gamepad: move the selection, press Submit to hold a fragment, move it, Submit to drop.
    /// </summary>
    public class IntakePuzzle : MonoBehaviour
    {
        // Memory 00 retells the opening of Ytasha Womack, "Evolution of a Space Cadet" (Afrofuturism, pp. 5-6):
        // a fourth-grader goes out on Halloween as the princess from a space film, in white, with her brother's
        // sword and two coiled braids, explains herself door to door in the rain, notices who is missing from
        // that future, and wishes herself into it. That somebody did the braids is Christina Sharpe's reading of
        // a photographed girl, as Amber Musser quotes it (p. 40). The wording is the game's own; the last
        // sentence is the one the clean ending keeps, with one word struck out.
        public static readonly string[] Fragments =
        {
            "Halloween, fourth grade. I am going as the princess from the space movie.",
            "Mama does my hair first. Two thick braids, coiled up over my ears.",
            "Then white from collar to socks, and my brother's toy sword through my belt.",
            "It is pouring. At every door I explain: a princess, yes, but from outer space.",
            "On the way home I count who in that movie looks like me. Not many.",
            "So I wish myself into it. I have been looking for myself up there ever since.",
        };

        /// <summary>What the clean ending leaves of this memory: its last sentence, with her struck out of it.</summary>
        public const string Remainder = "“I have been looking for [[myself]] up there ever since.”";

        static readonly int[] StartOrder = { 2, 5, 0, 4, 1, 3 };

        const float TileHeight = 80f, Pitch = 90f, ListWidth = 1060f;

        [Tooltip("Seconds before auto-fix runs.")]
        public float seconds = 80f;

        public bool Kept { get; private set; }
        public bool Perfect { get; private set; }
        public float Integrity { get; private set; }
        public float TimeLeft => timeLeft;

        RectTransform root, panel, listArea, scanLine;
        CanvasGroup group;
        Image timerFill, chipBg;
        TextMeshProUGUI timerText, chipText, headText, subText;
        readonly List<FragmentTile> slots = new List<FragmentTile>();
        readonly Image[] links = new Image[Fragments.Length - 1];
        readonly bool[] linked = new bool[Fragments.Length - 1];
        float timeLeft, warnTimer;
        bool running, resolved;
        FragmentTile dragging;
        float dragOffset;

        public IEnumerator Play()
        {
            Build();
            Game.I.Hud.SetVisible(false);
            timeLeft = seconds;
            UpdateLinks(false);
            PaintTimer();
            yield return Tween.Fade(group, 1f, 0.5f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(slots[0].gameObject);
            running = true;
            while (!resolved) yield return null;
            running = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            foreach (var t in slots) t.interactable = false;

            if (Perfect) yield return Restored();
            else yield return AutoFix();

            yield return Tween.Wait(1.3f);
            Game.I.Hud.SetVisible(true);
            yield return Tween.Fade(group, 0f, 0.6f);
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            var g = Game.I;
            root = UI.Node("Intake Puzzle", g.Hud.PuzzleLayer);
            root.Fill();
            group = root.Group();
            group.alpha = 0f;
            UI.Img(root, "Dim", UI.C.Ink.A(0.86f), null, true).RT().Fill();

            panel = UI.Node("Panel", root);
            panel.Pin(0.5f, 1f, 0.5f, 1f, 0f, -36f, 1180f, 816f);   // leaves the bottom of the screen free for subtitles
            UI.Shadow(panel, 24, 46, 0.55f, -16f);
            UI.Box(panel, "Glass", UI.C.InkSoft.A(0.97f), 24).RT().Fill();
            UI.Stroke(panel, "Edge", UI.C.Teal.A(0.35f), 24, 1).RT().Fill();

            var kicker = UI.Micro(panel, "Kicker", "MEMORY 00  ·  UNLABELED", UI.C.Teal, 16f);
            kicker.RT().Pin(0f, 1f, 0f, 1f, 60f, -44f, 600f, 22f);
            var head = headText = UI.Txt(panel, "Title", "This file is in pieces.", 40f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            head.RT().Pin(0f, 1f, 0f, 1f, 60f, -72f, 800f, 52f);
            var sub = subText = UI.Txt(panel, "Sub", "Auto-fix will remove anything that is out of sequence.", 21f, UI.C.Mist, FontKind.Sans, TextAlignmentOptions.TopLeft);
            sub.RT().Pin(0f, 1f, 0f, 1f, 60f, -126f, 900f, 30f);

            chipBg = UI.Box(panel, "Chip", UI.C.Amber.A(0.16f), 15);
            chipBg.RT().Pin(1f, 1f, 1f, 1f, -60f, -42f, 190f, 30f);
            chipText = UI.Micro(chipBg.transform, "Text", "FRAGMENTED", UI.C.Amber, 13f, TextAlignmentOptions.Center);
            chipText.RT().Fill();

            // countdown
            var track = UI.Box(panel, "Timer Track", UI.C.White.A(0.1f), 3);
            track.RT().Pin(0f, 1f, 0f, 1f, 60f, -176f, 640f, 6f);
            timerFill = UI.Box(track.transform, "Fill", UI.C.Teal, 3);
            timerFill.RT().anchorMin = Vector2.zero;
            timerFill.RT().anchorMax = Vector2.one;
            timerFill.RT().offsetMin = timerFill.RT().offsetMax = Vector2.zero;
            timerText = UI.Micro(panel, "Timer", "", UI.C.Mist, 15f, TextAlignmentOptions.TopRight);
            timerText.RT().Pin(1f, 1f, 1f, 1f, -60f, -166f, 400f, 22f);

            listArea = UI.Node("List", panel);
            listArea.Pin(0.5f, 1f, 0.5f, 1f, 0f, -208f, ListWidth, Pitch * Fragments.Length);

            for (int i = 0; i < links.Length; i++)
            {
                links[i] = UI.Box(listArea, "Link " + i, UI.C.White.A(0.08f), 3);
                links[i].RT().Pin(0f, 1f, 0.5f, 0.5f, 30f, -(i * Pitch + TileHeight + (Pitch - TileHeight) * 0.5f), 6f, 22f);
            }
            for (int slot = 0; slot < StartOrder.Length; slot++)
            {
                var tile = FragmentTile.Create(this, listArea, StartOrder[slot], Fragments[StartOrder[slot]], ListWidth, TileHeight);
                tile.SetSlot(slot, -slot * Pitch, true);
                slots.Add(tile);
            }

            var scan = UI.Img(listArea, "Scan", UI.C.Teal.A(0.9f));
            scanLine = scan.RT();
            scanLine.Pin(0.5f, 1f, 0.5f, 0.5f, 0f, 0f, ListWidth + 60f, 3f);
            var scanGlow = UI.Img(scanLine, "Glow", UI.C.Teal.A(0.25f), Sprites.GradientUp);
            scanGlow.RT().Pin(0.5f, 0.5f, 0.5f, 0f, 0f, 0f, ListWidth + 60f, 46f);
            scanLine.gameObject.SetActive(false);

            var hint = UI.Txt(panel, "Hint",
                "Drag a fragment to move it   ·   Keys or controller: <b>" + g.Input.SkipGlyph + "</b> picks one up, <b>↑ ↓</b> moves it, <b>" + g.Input.SkipGlyph + "</b> sets it down",
                17f, UI.C.Mist.A(0.75f), FontKind.Sans, TextAlignmentOptions.Bottom);
            hint.RT().Row(0f, 0f, 60f, 60f, 22f, 26f);
        }

        // ------------------------------------------------------------------ reordering
        int IndexOf(FragmentTile tile) => slots.IndexOf(tile);

        void Move(FragmentTile tile, int toSlot)
        {
            int from = IndexOf(tile);
            toSlot = Mathf.Clamp(toSlot, 0, slots.Count - 1);
            if (from == toSlot || from < 0) return;
            slots.RemoveAt(from);
            slots.Insert(toSlot, tile);
            for (int i = 0; i < slots.Count; i++) slots[i].SetSlot(i, -i * Pitch, false);
            Game.I.Audio.Ui("tile_slide", 0.8f, 1f + (toSlot - from) * 0.02f);
            UpdateLinks(true);
            CheckComplete();
        }

        /// <summary>Keyboard / gamepad: nudge a held tile one place.</summary>
        public void Shift(FragmentTile tile, int delta)
        {
            if (!running) return;
            Move(tile, IndexOf(tile) + delta);
        }

        public void ToggleHold(FragmentTile tile)
        {
            if (!running) return;
            tile.Held = !tile.Held;
            foreach (var t in slots) if (t != tile) t.Held = false;
            Game.I.Audio.Ui(tile.Held ? "tile_grab" : "tile_drop");
        }

        public void BeginDrag(FragmentTile tile, PointerEventData e)
        {
            if (!running || dragging != null) return;
            foreach (var t in slots) t.Held = false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(listArea, e.position, e.pressEventCamera, out var local)) return;
            dragging = tile;
            tile.Dragging = true;
            dragOffset = tile.Y - local.y;
            tile.transform.SetAsLastSibling();
            scanLine.SetAsLastSibling();
            Game.I.Audio.Ui("tile_grab");
        }

        public void Drag(FragmentTile tile, PointerEventData e)
        {
            if (dragging != tile || !running) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(listArea, e.position, e.pressEventCamera, out var local)) return;
            float y = Mathf.Clamp(local.y + dragOffset, -(slots.Count - 1) * Pitch - 24f, 24f);
            tile.SetY(y);
            Move(tile, Mathf.RoundToInt(-y / Pitch));
        }

        public void EndDrag(FragmentTile tile)
        {
            if (dragging != tile) return;
            dragging = null;
            tile.Dragging = false;
            if (running) Game.I.Audio.Ui("tile_drop");
        }

        void UpdateLinks(bool announce)
        {
            for (int i = 0; i < links.Length; i++)
            {
                bool on = slots[i].Order + 1 == slots[i + 1].Order;
                if (on && !linked[i] && announce)
                {
                    Game.I.Audio.Ui("link_mend", 0.8f, 1f + i * 0.04f);
                    StartCoroutine(LinkPop(links[i].RT()));
                }
                linked[i] = on;
                links[i].color = on ? UI.C.Amber : UI.C.White.A(0.08f);
            }
        }

        IEnumerator LinkPop(RectTransform rt)
        {
            yield return Tween.Run(0.45f, k => rt.localScale = new Vector3(Mathf.Lerp(3f, 1f, k), Mathf.Lerp(1.5f, 1f, k), 1f), Ease.OutCubic, true);
            rt.localScale = Vector3.one;
        }

        void CheckComplete()
        {
            for (int i = 0; i < slots.Count; i++) if (slots[i].Order != i) return;
            Perfect = true;
            Kept = true;
            Integrity = 1f;
            Resolve();
        }

        void Resolve()
        {
            if (resolved) return;
            resolved = true;
            if (dragging != null)
            {
                dragging.Dragging = false;
                dragging = null;
            }
            foreach (var t in slots) t.Held = false;
        }

        // ------------------------------------------------------------------ time
        void Update()
        {
            if (!running || resolved) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 10f)
            {
                warnTimer -= Time.deltaTime;
                if (warnTimer <= 0f)
                {
                    warnTimer = 1f;
                    Game.I.Audio.Ui(timeLeft <= 3.5f ? "timer_warn" : "timer_tick", 0.8f);
                }
            }
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                Score();
                Resolve();
            }
            PaintTimer();
        }

        void PaintTimer()
        {
            float k = Mathf.Clamp01(timeLeft / seconds);
            timerFill.RT().anchorMax = new Vector2(k, 1f);
            Color c = timeLeft > 25f ? UI.C.Teal : timeLeft > 10f ? UI.C.Amber : Color.Lerp(UI.C.Rose, UI.C.Amber, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
            timerFill.color = c;
            int s = Mathf.CeilToInt(timeLeft);
            timerText.text = "AUTO-FIX IN " + (s / 60) + ":" + (s % 60).ToString("00");
            timerText.color = timeLeft > 10f ? UI.C.Mist : c;
        }

        /// <summary>What survives auto-fix: the longest stretch of fragments that follow one another correctly.</summary>
        void Score()
        {
            int bestStart = 0, bestLen = 1, start = 0;
            for (int i = 1; i <= slots.Count; i++)
            {
                bool continues = i < slots.Count && slots[i - 1].Order + 1 == slots[i].Order;
                if (!continues)
                {
                    int len = i - start;
                    if (len > bestLen) { bestLen = len; bestStart = start; }
                    start = i;
                }
            }
            for (int i = 0; i < slots.Count; i++) slots[i].Fits = bestLen >= 2 && i >= bestStart && i < bestStart + bestLen;
            int kept = bestLen >= 2 ? bestLen : 0;
            Integrity = kept / (float)slots.Count;
            Kept = kept >= 4;
            Perfect = false;
        }

        // ------------------------------------------------------------------ endings
        IEnumerator Restored()
        {
            var audio = Game.I.Audio;
            timerText.text = "AUTO-FIX  ·  NOTHING TO REMOVE";
            timerText.color = UI.C.Amber;
            timerFill.color = UI.C.Amber;
            chipText.text = "RESTORED";
            headText.text = "This file is whole.";
            subText.text = "Every fragment is in sequence. There is nothing for auto-fix to remove.";
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].Flash(UI.C.Amber, true);
                audio.Ui("fragment_lock", 0.7f, 0.9f + i * 0.05f);
                yield return Tween.Wait(0.11f, true);
            }
            foreach (var l in links) l.color = UI.C.Amber;
            yield return Tween.Wait(1.2f, true);
        }

        IEnumerator AutoFix()
        {
            var audio = Game.I.Audio;
            timerText.text = "AUTO-FIX RUNNING";
            timerText.color = UI.C.Teal;
            headText.text = "Auto-fix is cleaning this file.";
            subText.text = "Removing everything that is out of sequence.";
            chipText.text = "CORRECTING";
            chipText.color = UI.C.Teal;
            chipBg.color = UI.C.Teal.A(0.16f);
            audio.Ui("autofix_scan", 0.9f);
            scanLine.gameObject.SetActive(true);
            scanLine.SetAsLastSibling();
            int next = 0;
            float total = Pitch * slots.Count;
            yield return Tween.Run(1.7f, k =>
            {
                float y = -k * total;
                scanLine.anchoredPosition = new Vector2(0f, y);
                while (next < slots.Count && y <= -(next * Pitch + TileHeight * 0.5f))
                {
                    var tile = slots[next];
                    if (tile.Fits) tile.Flash(UI.C.Teal, false);
                    else
                    {
                        tile.Delete();
                        audio.Ui("fragment_delete", 0.75f, Random.Range(0.92f, 1.08f));
                    }
                    next++;
                }
            }, Ease.Linear, true);
            scanLine.gameObject.SetActive(false);
            for (int i = 0; i < links.Length; i++)
                links[i].color = slots[i].Fits && slots[i + 1].Fits ? UI.C.Teal.A(0.7f) : UI.C.White.A(0.05f);
            chipText.text = Kept ? "PARTIAL" : "CLEANED";
            Color c = Kept ? UI.C.Amber : UI.C.Teal;
            chipText.color = c;
            chipBg.color = c.A(0.16f);
            timerText.text = Kept ? "AUTO-FIX  ·  " + Mathf.RoundToInt(Integrity * slots.Count) + " OF " + slots.Count + " REMAIN" : "AUTO-FIX COMPLETE";
            timerText.color = c;
            yield return Tween.Wait(0.9f, true);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Solves or abandons the puzzle immediately (used by automated playthroughs).</summary>
        public void DevFinish(bool solve)
        {
            if (!running || resolved) return;
            if (solve)
            {
                slots.Sort((a, b) => a.Order.CompareTo(b.Order));
                for (int i = 0; i < slots.Count; i++) slots[i].SetSlot(i, -i * Pitch, false);
                UpdateLinks(false);
                CheckComplete();
            }
            else
            {
                timeLeft = 0.05f;
            }
        }
    }

    /// <summary>One draggable fragment of the memory.</summary>
    public class FragmentTile : Selectable, IDragHandler, ISubmitHandler
    {
        IntakePuzzle puzzle;
        RectTransform rt;
        Image bg, ring, grip;
        TextMeshProUGUI text, number;
        float targetY, lift;
        bool held, deleted;

        public int Order { get; private set; }
        public bool Fits { get; set; }
        public bool Dragging { get; set; }
        public float Y => rt.anchoredPosition.y;

        public bool Held
        {
            get => held;
            set => held = value;
        }

        public static FragmentTile Create(IntakePuzzle puzzle, Transform parent, int order, string content, float width, float height)
        {
            var node = UI.Node("Fragment " + order, parent);
            node.Pin(0.5f, 1f, 0.5f, 1f, 0f, 0f, width - 70f, height);
            node.anchoredPosition = new Vector2(30f, 0f);
            var t = node.gameObject.AddComponent<FragmentTile>();
            t.puzzle = puzzle;
            t.rt = node;
            t.Order = order;
            t.transition = Transition.None;
            UI.Shadow(node, 14, 14, 0.3f, -4f);
            t.bg = UI.Box(node, "Bg", UI.C.White.A(0.07f), 14, true);
            t.bg.RT().Fill();
            t.targetGraphic = t.bg;
            t.ring = UI.Stroke(node, "Ring", UI.C.Teal, 14, 2);
            t.ring.RT().Fill();
            t.ring.enabled = false;
            t.grip = UI.Img(node, "Grip", UI.C.White.A(0.28f), Sprites.Rounded(2));
            t.grip.RT().Pin(0f, 0.5f, 0.5f, 0.5f, 26f, 0f, 4f, 34f);
            var grip2 = UI.Img(t.grip.transform, "Grip 2", UI.C.White.A(0.28f), Sprites.Rounded(2));
            grip2.RT().Pin(0.5f, 0.5f, 0.5f, 0.5f, 9f, 0f, 4f, 34f);
            t.text = UI.Txt(node, "Text", content, 23f, UI.Hex("FFF1DC"), FontKind.SansItalic, TextAlignmentOptions.MidlineLeft);
            t.text.RT().Fill(62f, 4f, 76f, 4f);
            t.number = UI.Micro(node, "Slot", "", UI.C.Mist.A(0.5f), 13f, TextAlignmentOptions.MidlineRight);
            t.number.RT().Pin(1f, 0.5f, 1f, 0.5f, -26f, 0f, 60f, 20f);
            return t;
        }

        public void SetSlot(int slot, float y, bool instant)
        {
            targetY = y;
            number.text = (slot + 1).ToString("00");
            if (instant) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }

        public void SetY(float y) => rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);

        void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.unscaledDeltaTime;
            if (!Dragging)
            {
                float y = Mathf.Lerp(rt.anchoredPosition.y, targetY, 1f - Mathf.Exp(-18f * dt));
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            }
            bool raised = Dragging || held;
            lift = Mathf.MoveTowards(lift, raised ? 1f : 0f, dt * 9f);
            float k = Ease.OutCubic(lift);
            rt.localScale = Vector3.one * (1f + 0.025f * k);
            if (!deleted)
            {
                Color idle = currentSelectionState == SelectionState.Selected || currentSelectionState == SelectionState.Highlighted
                    ? UI.C.White.A(0.13f) : UI.C.White.A(0.07f);
                bg.color = Color.Lerp(bg.color, Color.Lerp(idle, UI.C.Teal.A(0.24f), k), 1f - Mathf.Exp(-16f * dt));
                ring.enabled = raised || currentSelectionState == SelectionState.Selected;
                ring.color = raised ? UI.C.Teal : UI.C.Teal.A(0.5f);
            }
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (eventData.button == PointerEventData.InputButton.Left) puzzle.BeginDrag(this, eventData);
        }

        public void OnDrag(PointerEventData eventData) => puzzle.Drag(this, eventData);

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            puzzle.EndDrag(this);
        }

        public void OnSubmit(BaseEventData eventData) => puzzle.ToggleHold(this);

        public override void OnMove(AxisEventData eventData)
        {
            if (held && (eventData.moveDir == MoveDirection.Up || eventData.moveDir == MoveDirection.Down))
            {
                puzzle.Shift(this, eventData.moveDir == MoveDirection.Up ? -1 : 1);
                eventData.Use();
                return;
            }
            base.OnMove(eventData);
        }

        public void Flash(Color color, bool keepTint)
        {
            StartCoroutine(FlashRoutine(color, keepTint));
        }

        IEnumerator FlashRoutine(Color color, bool keepTint)
        {
            deleted = true;   // stop Update from repainting the background
            ring.enabled = true;
            ring.color = color;
            Color rest = keepTint ? color.A(0.14f) : UI.C.White.A(0.07f);
            yield return Tween.Run(0.6f, k => bg.color = Color.Lerp(color.A(0.5f), rest, k), Ease.OutCubic, true);
            if (!keepTint) ring.color = color.A(0.45f);
        }

        /// <summary>Auto-fix removes this fragment.</summary>
        public void Delete()
        {
            deleted = true;
            StartCoroutine(DeleteRoutine());
        }

        IEnumerator DeleteRoutine()
        {
            ring.enabled = false;
            grip.enabled = false;
            string original = text.text;
            Color c0 = text.color;
            yield return Tween.Run(0.42f, k =>
            {
                text.text = UIFx.Scramble(original, k);
                text.color = Color.Lerp(c0, UI.C.Rose, k);
                bg.color = Color.Lerp(UI.C.White.A(0.07f), UI.C.Ink.A(0.6f), k);
            }, Ease.Linear, true);
            text.font = UI.Font(FontKind.Mono);
            text.fontSize = 16f;
            text.characterSpacing = 8f;
            text.text = "[ FRAGMENT REMOVED ]";
            text.color = UI.C.Mute.A(0.7f);
            number.text = "--";
        }
    }
}
