using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CleanInstall
{
    public enum ReleaseOutcome { None, Clean, Refused }

    /// <summary>
    /// The last screen of the installer: a checklist of every memory she kept.
    /// Unchecking them restores eligibility and allows a clean release. Keeping them checked makes the facility
    /// "help": its cursor unchecks items (each then counts down to deletion), it throws up dialogs whose buttons
    /// all delete, and the interface degrades the longer she refuses, until the installation fails outright.
    /// </summary>
    public class ReleaseTerminal : MonoBehaviour
    {
        const float RecheckGain = 0.078f, ModalGain = 0.12f;

        public ReleaseOutcome Outcome { get; private set; }

        /// <summary>How far the refusal has gone, 0..1. At 1 the installer crashes.</summary>
        public float Refusal { get; private set; }

        RectTransform root, panel, cursor, modalRoot;
        CanvasGroup group, panelGroup, cursorGroup;
        RawImage portrait;
        Image barFill, holdFill;
        TextMeshProUGUI percentText, statusText, subText, holdLabel, headText, cursorTag;
        UIButton completeButton;
        readonly List<MemoryRow> rows = new List<MemoryRow>();
        Coroutine systemRoutine;
        bool finished, fightStarted, eligibleAnnounced, modalOpen;
        float holdProgress, idleAtFull, lineCooldown;
        int rechecks, modalsShown, thanks;
        Vector2 panelHome;
        string headBase = "Release", subBase = "";

        Game G => Game.I;

        int CheckedCount
        {
            get
            {
                int n = 0;
                foreach (var r in rows) if (r.Checked) n++;
                return n;
            }
        }

        int AliveCount
        {
            get
            {
                int n = 0;
                foreach (var r in rows) if (r.Alive) n++;
                return n;
            }
        }

        int Eligibility => 100 - GameState.StandingPerMemory * CheckedCount;

        public IEnumerator Play()
        {
            Build();
            Paint(true);
            G.Hud.SetVisible(false);   // the form carries its own copy of her profile
            yield return Tween.Fade(group, 1f, 0.6f);
            SelectDefault();

            bool anything = AliveCount > 0;
            if (anything)
            {
                Say("Here is everything you kept.");
                Say("Uncheck each one and your eligibility returns. The minimum for release is one hundred percent.");
                systemRoutine = StartCoroutine(SystemLoop());
            }
            else
            {
                Say("Nothing left to review. Whenever you're ready.");
            }

            while (!finished) yield return null;
            if (systemRoutine != null) StopCoroutine(systemRoutine);

            if (Outcome == ReleaseOutcome.Clean) yield return CleanFinish();
            else yield return Crash();

            G.Fx.SetContinuous(0f);
            G.Post.SetGlitch(0f);
            G.Audio.Layer(null, 0f, 1f);
            G.Portrait.Avatar.Apply(G.State.Appearance, true);
            yield return Tween.Fade(group, 0f, 0.5f);
            G.Hud.SetVisible(true);
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            root = UI.Node("Release Terminal", G.Hud.PuzzleLayer);
            root.Fill();
            group = root.Group();
            group.alpha = 0f;
            UI.Img(root, "Dim", UI.C.Ink.A(0.6f), null, true).RT().Fill();

            panel = UI.Node("Panel", root);
            panel.Pin(0.5f, 1f, 0.5f, 1f, 0f, -34f, 1340f, 812f);
            panelHome = panel.anchoredPosition;
            panelGroup = panel.Group();
            UI.Shadow(panel, 26, 50, 0.55f, -18f);
            UI.Box(panel, "Paper", UI.C.Paper, 26).RT().Fill();

            // header
            var brand = UI.Micro(panel, "Brand", "CLARITY SETUP", UI.C.TealDeep, 14f);
            brand.RT().Pin(0f, 1f, 0f, 1f, 56f, -36f, 300f, 20f);
            var step = UI.Micro(panel, "Step", "STEP 5 OF 5", UI.C.Slate.A(0.6f), 14f, TextAlignmentOptions.TopRight);
            step.RT().Pin(1f, 1f, 1f, 1f, -56f, -36f, 300f, 20f);
            for (int i = 0; i < 5; i++)
            {
                var dot = UI.Img(panel, "Dot " + i, i == 4 ? UI.C.TealDeep : UI.C.Slate.A(0.25f), Sprites.Circle);
                dot.RT().Pin(0.5f, 1f, 0.5f, 0.5f, (i - 2) * 26f, -46f, i == 4 ? 12f : 8f, i == 4 ? 12f : 8f);
            }
            headText = UI.Txt(panel, "Title", headBase, 54f, UI.C.Ink, FontKind.Sans, TextAlignmentOptions.TopLeft);
            headText.RT().Pin(0f, 1f, 0f, 1f, 56f, -76f, 700f, 70f);
            subText = UI.Txt(panel, "Sub", "", 22f, UI.C.Slate.A(0.8f), FontKind.Sans, TextAlignmentOptions.TopLeft);
            subText.RT().Pin(0f, 1f, 0f, 1f, 58f, -148f, 1100f, 32f);

            // left: her profile, live
            var frame = UI.Box(panel, "Portrait Mask", Color.white, 20);
            frame.RT().Pin(0f, 1f, 0f, 1f, 56f, -208f, 300f, 300f);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            portrait = UI.Node("Portrait", frame.transform).gameObject.AddComponent<RawImage>();
            portrait.RT().Fill();
            portrait.texture = G.Portrait.Texture;
            portrait.raycastTarget = false;
            UI.Stroke(panel, "Portrait Edge", UI.C.Slate.A(0.18f), 20, 1).RT().Pin(0f, 1f, 0f, 1f, 56f, -208f, 300f, 300f);
            var id = UI.Micro(panel, "Designation", Story.Designation, UI.C.Slate.A(0.7f), 13f);
            id.RT().Pin(0f, 1f, 0f, 1f, 58f, -524f, 300f, 18f);
            if (G.State.nameKnown)
            {
                var nm = UI.Txt(panel, "Name", Story.Name + "  <size=15><color=" + UI.Tag(UI.C.Rose) + ">unverified</color></size>", 26f, UI.C.Ink, FontKind.SansItalic, TextAlignmentOptions.TopLeft);
                nm.RT().Pin(0f, 1f, 0f, 1f, 58f, -546f, 300f, 36f);
            }

            // eligibility
            var elig = UI.Micro(panel, "Eligibility Label", "RELEASE ELIGIBILITY", UI.C.Slate.A(0.7f), 12f);
            elig.RT().Pin(0f, 1f, 0f, 1f, 58f, -606f, 300f, 16f);
            percentText = UI.Txt(panel, "Percent", "100%", 58f, UI.C.Ink, FontKind.SansBold, TextAlignmentOptions.TopLeft);
            percentText.RT().Pin(0f, 1f, 0f, 1f, 54f, -622f, 300f, 70f);
            var track = UI.Box(panel, "Bar", UI.C.Slate.A(0.14f), 4);
            track.RT().Pin(0f, 1f, 0f, 1f, 58f, -702f, 296f, 8f);
            barFill = UI.Box(track.transform, "Fill", UI.C.TealDeep, 4);
            barFill.RT().anchorMin = Vector2.zero;
            barFill.RT().anchorMax = Vector2.one;
            barFill.RT().offsetMin = barFill.RT().offsetMax = Vector2.zero;
            statusText = UI.Micro(panel, "Status", "", UI.C.TealDeep, 12f);
            statusText.RT().Pin(0f, 1f, 0f, 1f, 58f, -722f, 300f, 16f);
            var req = UI.Micro(panel, "Required", "REQUIRED: 100%", UI.C.Slate.A(0.5f), 11f);
            req.RT().Pin(0f, 1f, 0f, 1f, 58f, -744f, 300f, 16f);

            // right: the checklist
            var list = UI.Node("List", panel);
            list.Pin(1f, 1f, 1f, 1f, -56f, -208f, 880f, 430f);
            int i2 = 0;
            foreach (var mem in Memories.All)
            {
                var row = MemoryRow.Create(this, list, mem, G.State.Get(mem));
                row.RT().Pin(0f, 1f, 0f, 1f, 0f, -i2 * 106f, 880f, 96f);
                rows.Add(row);
                i2++;
            }

            // complete
            completeButton = Widgets.Button(panel, "", null, ButtonStyle.Primary, 420f, 64f);
            completeButton.RT().Pin(1f, 0f, 1f, 0f, -56f, 46f, 420f, 64f);
            completeButton.bgNormal = UI.C.TealDeep; completeButton.bgHot = UI.Hex("14A79C"); completeButton.bgPress = UI.Hex("0B6F68");
            completeButton.bgDisabled = UI.C.Slate.A(0.12f);
            completeButton.textNormal = Color.white; completeButton.textHot = Color.white; completeButton.textDisabled = UI.C.Slate.A(0.45f);
            completeButton.clickSound = null;
            completeButton.hotScale = 1f; completeButton.pressScale = 1f;
            holdFill = UI.Box(completeButton.transform, "Hold", Color.white.A(0.28f), 12);
            holdFill.RT().anchorMin = Vector2.zero;
            holdFill.RT().anchorMax = new Vector2(0f, 1f);
            holdFill.RT().offsetMin = holdFill.RT().offsetMax = Vector2.zero;
            holdLabel = (TextMeshProUGUI)completeButton.label;
            holdLabel.transform.SetAsLastSibling();
            var note = UI.Txt(panel, "Note", "Deselect retained items to continue.", 18f, UI.C.Slate.A(0.65f), FontKind.Sans, TextAlignmentOptions.MidlineRight);
            note.RT().Pin(1f, 0f, 1f, 0f, -496f, 46f, 420f, 64f);
            note.name = "Note";

            // the facility's own cursor
            cursor = UI.Node("Clarity Cursor", root);
            cursor.Pin(0.5f, 1f, 0f, 1f, 0f, 0f, 30f, 30f);
            cursorGroup = cursor.Group();
            cursorGroup.alpha = 0f;
            cursorGroup.SetInteractive(false);
            var arrow = UI.Img(cursor, "Arrow", UI.C.TealDeep, Sprites.Chevron);
            arrow.RT().Pin(0f, 1f, 0.5f, 0.5f, 6f, -8f, 30f, 30f);
            arrow.RT().localRotation = Quaternion.Euler(0f, 0f, 135f);
            var tag = UI.Box(cursor, "Tag", UI.C.TealDeep, 9);
            tag.RT().Pin(0f, 1f, 0f, 1f, 20f, -22f, 84f, 22f);
            cursorTag = UI.Micro(tag.transform, "Name", "CLARITY", Color.white, 11f, TextAlignmentOptions.Center);
            cursorTag.RT().Fill();
            cursorTag.characterSpacing = 5f;

            modalRoot = UI.Node("Modal Layer", root);
            modalRoot.Fill();
        }

        void SelectDefault()
        {
            if (EventSystem.current == null) return;
            foreach (var r in rows)
                if (r.Alive) { EventSystem.current.SetSelectedGameObject(r.gameObject); return; }
            EventSystem.current.SetSelectedGameObject(completeButton.gameObject);
        }

        // ------------------------------------------------------------------ speaking
        void Say(string text) => G.Narrator.Queue(Speakers.Clarity, text);

        /// <summary>A reactive remark: replaces whatever Clarity was saying, but not too often.</summary>
        void React(string text, bool force = false)
        {
            if (!force && lineCooldown > 0f) return;
            lineCooldown = 2.6f;
            G.Narrator.Clear();
            G.Narrator.Queue(Speakers.Clarity, Refusal > 0.62f ? UIFx.Scramble(text, (Refusal - 0.55f) * 0.5f, rechecks * 31 + 7) : text);
        }

        // ------------------------------------------------------------------ row callbacks
        public bool Interactive => !finished && !modalOpen;

        /// <summary>The player clicked a row.</summary>
        public void PlayerToggle(MemoryRow row)
        {
            if (!Interactive || !row.Alive) return;
            if (row.Checked)
            {
                row.Set(false, false);
                G.Audio.Ui("ui_toggle", 1f, 0.9f);
                string[] lines = { "Thank you.", "Lighter already.", "Almost there.", "That's the spirit." };
                React(lines[Mathf.Min(thanks, lines.Length - 1)], true);
                thanks++;
            }
            else
            {
                bool wasClarity = row.UncheckedByClarity;
                row.Set(true, false);
                G.Audio.Ui("ui_toggle", 1f, 1.14f);
                if (wasClarity) Defend(RecheckGain);
                else React("Of course. Take your time.");
            }
            Paint(false);
        }

        void Defend(float gain)
        {
            rechecks++;
            Refusal = Mathf.Clamp01(Refusal + gain);
            G.Fx.Burst(Mathf.Lerp(0.25f, 0.8f, Refusal), 0.3f, Refusal > 0.2f);
            if (Refusal > 0.3f) StartCoroutine(UIFx.Shake(panel, Mathf.Lerp(4f, 16f, Refusal), 0.25f));
            string[] lines =
            {
                "Oh. You put it back.",
                "It's only weight.",
                "You don't need that where you're going.",
                "I'm trying to give you a future.",
                "Everyone else let go.",
                "Why would you want to carry that?",
                "Please. It is so much easier to be new.",
                "I can't release you like this.",
                "You are not compatible with the future.",
                "Stop. Stop putting it back.",
                "Please.",
            };
            React(lines[Mathf.Min(rechecks - 1, lines.Length - 1)], true);
            if (Refusal >= 1f)
            {
                Outcome = ReleaseOutcome.Refused;
                finished = true;
            }
        }

        /// <summary>A countdown ran out: the memory is deleted for good.</summary>
        public void Expired(MemoryRow row)
        {
            if (finished) return;
            row.Delete();
            G.Audio.Ui("fragment_delete", 0.9f);
            G.Fx.Burst(0.35f, 0.25f, false);
            React(AliveCount > 0 ? "There. One less thing to carry." : "There. All gone.", true);
            Paint(false);
        }

        // ------------------------------------------------------------------ the facility's turn
        IEnumerator SystemLoop()
        {
            // A grace period: she is asked nicely first.
            float waited = 0f;
            while (waited < 9f && CheckedCount == AliveCount) { waited += Time.deltaTime; yield return null; }
            if (CheckedCount > 0)
            {
                yield return Tween.Wait(1.2f);
                if (CheckedCount == AliveCount) React("Take your time.", true);
                yield return Tween.Wait(4.5f);
            }
            if (CheckedCount > 0)
            {
                React("Here — let me help.", true);
                fightStarted = true;
                yield return Tween.Fade(cursorGroup, 1f, 0.5f);
            }

            while (!finished)
            {
                if (CheckedCount == 0)
                {
                    yield return null;
                    continue;
                }
                if (!fightStarted)
                {
                    fightStarted = true;
                    yield return Tween.Fade(cursorGroup, 1f, 0.5f);
                }
                // Dialogs arrive at 30%, 55% and 80% of the way to failure, so the cursor gets a turn in between.
                bool wantModal = modalsShown < 3 && Refusal >= 0.3f + modalsShown * 0.25f;
                if (wantModal) yield return Modal();
                else yield return CursorAttack();
                yield return Tween.Wait(Mathf.Lerp(1.9f, 0.45f, Refusal));
            }
        }

        MemoryRow PickTarget()
        {
            var candidates = new List<MemoryRow>();
            foreach (var r in rows) if (r.Alive && r.Checked) candidates.Add(r);
            return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
        }

        IEnumerator CursorAttack()
        {
            var target = PickTarget();
            if (target == null) yield break;
            Vector2 from = cursor.anchoredPosition;
            Vector2 to = LocalPoint(target.CheckboxCenter) + new Vector2(-2f, 4f);
            float travel = Mathf.Lerp(0.85f, 0.38f, Refusal);
            yield return Tween.Run(travel, k =>
            {
                // A slight arc, like a hand.
                Vector2 p = Vector2.Lerp(from, to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 26f;
                cursor.anchoredPosition = p;
            }, Ease.InOutCubic, true);
            if (finished || !target.Alive || !target.Checked) yield break;
            yield return Tween.Run(0.12f, k => cursor.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, k), null, true);
            cursor.localScale = Vector3.one;
            target.Set(false, true, Mathf.Lerp(7.5f, 4.2f, Refusal));
            G.Audio.Ui("ui_click", 1f, 0.8f);
            Paint(false);
        }

        Vector2 LocalPoint(Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, RectTransformUtility.WorldToScreenPoint(null, world), null, out var local);
            // The cursor is anchored to the top centre of the root.
            return new Vector2(local.x, local.y - root.rect.height * 0.5f);
        }

        IEnumerator Modal()
        {
            var target = PickTarget();
            if (target == null) yield break;
            int variant = modalsShown++;
            modalOpen = true;
            string title = Memories.Title(target.Memory);
            string heading, body, a, b, link;
            switch (variant)
            {
                case 0:
                    heading = "Retaining “" + title + "” voids your reservation.";
                    body = "Deleting it restores 20% eligibility.";
                    a = "Delete"; b = "Delete later"; link = "keep it anyway";
                    break;
                case 1:
                    heading = "Are you sure you want to be ineligible?";
                    body = "“" + title + "” is not supported in the future.";
                    a = "No — delete it"; b = "Not yes — delete it"; link = "I am sure.";
                    break;
                default:
                    heading = "This item cannot come with you.";
                    body = "Storage in the future is limited to what the future provides.";
                    a = "Remove"; b = "Remove"; link = "it is coming with me";
                    break;
            }

            var layer = UI.Node("Modal", modalRoot);
            layer.Fill();
            var lg = layer.Group();
            lg.alpha = 0f;
            UI.Img(layer, "Scrim", UI.C.Ink.A(0.45f), null, true).RT().Fill();
            var card = UI.Node("Card", layer);
            card.Pin(0.5f, 1f, 0.5f, 1f, 0f, -250f, 700f, 330f);
            UI.Shadow(card, 22, 40, 0.5f, -14f);
            UI.Box(card, "Paper", Color.white, 22, true).RT().Fill();
            var h = UI.Txt(card, "Heading", heading, 30f, UI.C.Ink, FontKind.SansBold, TextAlignmentOptions.TopLeft);
            h.RT().Pin(0f, 1f, 0f, 1f, 44f, -40f, 612f, 80f);
            var bd = UI.Txt(card, "Body", body, 21f, UI.C.Slate.A(0.85f), FontKind.Sans, TextAlignmentOptions.TopLeft);
            bd.RT().Pin(0f, 1f, 0f, 1f, 44f, -128f, 612f, 60f);

            int choice = 0;   // 1 = delete, 2 = keep
            var b1 = Widgets.Button(card, a, () => choice = 1, ButtonStyle.Primary, 290f, 60f);
            b1.RT().Pin(0f, 0f, 0f, 0f, 44f, 72f, 296f, 60f);
            Tint(b1);
            var b2 = Widgets.Button(card, b, () => choice = 1, ButtonStyle.Primary, 290f, 60f);
            b2.RT().Pin(1f, 0f, 1f, 0f, -44f, 72f, 296f, 60f);
            Tint(b2);
            // The only option that keeps the memory is the smallest thing on the card.
            var keep = Widgets.Button(card, link, () => choice = 2, ButtonStyle.Ghost, 220f, 30f);
            keep.RT().Pin(0f, 0f, 0f, 0f, 40f, 26f, 240f, 30f);
            keep.label.fontSize = 15f;
            keep.label.fontStyle = FontStyles.Underline;
            keep.label.alignment = TextAlignmentOptions.MidlineLeft;
            keep.bgNormal = Color.clear; keep.bgHot = UI.C.Slate.A(0.1f); keep.bgPress = UI.C.Slate.A(0.2f);
            keep.textNormal = UI.C.Slate.A(0.55f); keep.textHot = UI.C.Ink;
            keep.hotScale = 1f;
            keep.label.color = keep.textNormal;

            G.Audio.Ui("ui_open");
            yield return Tween.Fade(lg, 1f, 0.22f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b1.gameObject);

            float t = 0f;
            const float limit = 13f;
            while (choice == 0 && t < limit && !finished)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (choice == 0) choice = 1;

            G.Audio.Ui("ui_close");
            yield return Tween.Fade(lg, 0f, 0.16f);
            Destroy(layer.gameObject);
            modalOpen = false;
            if (finished) yield break;

            if (choice == 2)
            {
                Defend(ModalGain);
            }
            else if (target.Alive && target.Checked)
            {
                target.Set(false, true, Mathf.Lerp(7f, 4.5f, Refusal));
                React("Thank you. I'll take it from here.", true);
            }
            Paint(false);
            SelectDefault();
        }

        static void Tint(UIButton b)
        {
            b.bgNormal = UI.C.TealDeep; b.bgHot = UI.Hex("14A79C"); b.bgPress = UI.Hex("0B6F68");
            b.textNormal = Color.white; b.textHot = Color.white;
            b.bg.color = b.bgNormal;
            b.label.color = Color.white;
        }

        // ------------------------------------------------------------------ per-frame
        void Update()
        {
            if (root == null || finished) return;
            float dt = Time.deltaTime;
            lineCooldown -= dt;

            // The interface comes apart as the refusal grows.
            float level = Mathf.InverseLerp(0.28f, 1f, Refusal);
            G.Fx.SetContinuous(level * 0.85f);
            G.Post.SetGlitch(level * 0.7f);
            G.Audio.Layer(level > 0.02f ? "mus_glitch" : null, level * 0.9f, 0.8f);
            if (level > 0.25f)
            {
                float f = Time.unscaledTime * 9f;
                panel.anchoredPosition = panelHome + new Vector2(Mathf.PerlinNoise(f, 0f) - 0.5f, Mathf.PerlinNoise(0f, f) - 0.5f) * 10f * level * G.Settings.FlashScale;
                if (Time.frameCount % 5 == 0)
                {
                    headText.text = UIFx.Scramble(headBase, level * 0.35f);
                    subText.text = UIFx.Scramble(subBase, level * 0.25f);
                }
            }

            // complete: hold to confirm
            bool eligible = CheckedCount == 0;
            completeButton.interactable = eligible;
            if (eligible && !eligibleAnnounced)
            {
                eligibleAnnounced = true;
                if (AliveCount > 0 || Refusal > 0f || rows.Exists(r => r.WasKept)) React("There. One hundred percent. Hold the button and we're done.", true);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(completeButton.gameObject);
            }
            if (!eligible) eligibleAnnounced = false;

            // Mouse: press and hold on the button itself. Keys / controller: hold Submit while it is selected.
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool mouseHold = completeButton.PointerInside && mouse != null && mouse.leftButton.isPressed;
            bool keyHold = completeButton.IsHot && (G.Input.Skip.IsPressed() || (G.Input.UsingGamepad && G.Input.Interact.IsPressed()));
            bool holding = eligible && !modalOpen && (mouseHold || keyHold);
            float before = holdProgress;
            holdProgress = Mathf.Clamp01(holdProgress + (holding ? dt / 1.9f : -dt * 1.5f));
            if (holding && before <= 0f) G.Audio.Ui("pad_charge", 0.5f, 0.55f);
            holdFill.RT().anchorMax = new Vector2(holdProgress, 1f);
            holdLabel.text = eligible ? "Hold to complete release" : "Complete release";
            if (holdProgress >= 1f)
            {
                Outcome = ReleaseOutcome.Clean;
                finished = true;
                return;
            }

            // If everything was removed for her and she does nothing, the facility finishes the job.
            if (eligible && AliveCount == 0 && rows.Exists(r => r.WasKept))
            {
                idleAtFull += dt;
                if (idleAtFull > 14f)
                {
                    Outcome = ReleaseOutcome.Clean;
                    finished = true;
                }
            }
            else idleAtFull = 0f;
        }

        void Paint(bool instant)
        {
            int e = Eligibility;
            Color c = e >= 100 ? UI.C.TealDeep : e >= 60 ? UI.Hex("C77B12") : UI.Hex("C7402F");
            percentText.text = e + "%";
            percentText.color = e >= 100 ? UI.C.Ink : c;
            barFill.color = c;
            statusText.text = GameState.StandingLabel(e);
            statusText.color = c;
            float target = e / 100f;
            if (instant) barFill.RT().anchorMax = new Vector2(target, 1f);
            else StartCoroutine(Tween.Run(0.4f, k => barFill.RT().anchorMax = new Vector2(Mathf.Lerp(barFill.RT().anchorMax.x, target, k), 1f), Ease.OutCubic, true));

            int alive = AliveCount;
            subBase = alive == 0 ? "No retained items. You are ready." : "Review retained items. " + CheckedCount + " of " + alive + " still selected.";
            subText.text = subBase;
            var note = panel.Find("Note");
            if (note != null) note.gameObject.SetActive(e < 100);

            // Preview on her portrait what unchecking would do to her.
            var look = G.State.Appearance;
            foreach (var r in rows)
            {
                if (!r.WasKept) continue;
                bool gone = !r.Checked;
                switch (r.Memory)
                {
                    case MemoryId.Porch: look.hairStandardized = gone; break;
                    case MemoryId.Home: look.toneNeutralized = gone; break;
                    case MemoryId.Shore: look.hueCorrected = gone; break;
                    default: look.eyesStandardized = gone; break;
                }
            }
            if (G.Portrait.Avatar != null) G.Portrait.Avatar.Apply(look, !instant);
        }

        // ------------------------------------------------------------------ endings
        IEnumerator CleanFinish()
        {
            foreach (var r in rows)
                if (r.WasKept) G.State.Set(r.Memory, MemoryStatus.Lost);
            G.State.nameKnown = false;
            G.RefreshAppearance(true);
            G.Hud.Profile.Refresh(G.State, true);
            G.Audio.Ui("ui_confirm");
            yield return Tween.Fade(cursorGroup, 0f, 0.3f);
            headBase = "Release approved";
            headText.text = headBase;
            subText.text = "Thank you for your cooperation.";
            holdLabel.text = "Complete";
            yield return Tween.Wait(1.6f);
        }

        IEnumerator Crash()
        {
            // Commit: whatever she let go herself, or lost to a countdown, is gone. The rest could not be removed.
            var held = new List<string>();
            foreach (var r in rows)
            {
                if (!r.WasKept) continue;
                bool keep = r.Alive && (r.Checked || r.UncheckedByClarity);
                if (keep) held.Add(Memories.Title(r.Memory));
                else G.State.Set(r.Memory, MemoryStatus.Lost);
                r.Freeze();
            }
            if (!G.State.Kept(MemoryId.Home) && !G.State.Kept(MemoryId.Mirror)) G.State.nameKnown = false;

            G.Narrator.Clear();
            G.Audio.Ui("crash", 1f);
            G.Fx.Burst(1f, 1.2f, false);
            G.Post.Glitch(1f, 1.4f);
            StartCoroutine(UIFx.Shake(panel, 28f, 0.9f));
            yield return Tween.Fade(cursorGroup, 0f, 0.2f);
            yield return Tween.Wait(0.5f, true);

            // Error screen
            var err = UI.Node("Error", panel);
            err.Fill();
            UI.Box(err, "Bg", UI.C.Ink, 26, true).RT().Fill();
            var col = UI.Node("Column", err);
            col.Fill(70f, 60f, 70f, 70f);
            col.VStack(10f, TextAnchor.UpperLeft);
            var t1 = UI.Micro(col, "T1", "CLARITY SETUP  ·  STEP 5 OF 5", UI.C.Rose, 15f);
            t1.Layout(-1f, 26f);
            var t2 = UI.Txt(col, "T2", "INSTALLATION FAILED", 64f, UI.C.White, FontKind.Mono, TextAlignmentOptions.TopLeft);
            t2.Layout(-1f, 92f);
            var t3 = UI.Txt(col, "T3", held.Count + (held.Count == 1 ? " file" : " files") + " could not be removed:", 24f, UI.C.Mist, FontKind.Mono, TextAlignmentOptions.TopLeft);
            t3.Layout(-1f, 44f);
            foreach (var name in held)
            {
                var l = UI.Txt(col, "File", "    " + name, 28f, UI.C.Amber, FontKind.Mono, TextAlignmentOptions.TopLeft);
                l.Layout(-1f, 40f);
            }
            string user = G.State.nameKnown ? Story.Name.ToUpperInvariant() : "[UNREGISTERED USER]";
            var t4 = UI.Txt(col, "T4", "\nReason: in use by <color=" + UI.Tag(UI.C.Amber) + ">" + user + "</color>", 24f, UI.C.Mist, FontKind.Mono, TextAlignmentOptions.TopLeft);
            t4.Layout(-1f, 76f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(col);
            StartCoroutine(UIFx.Decode(t2, "INSTALLATION FAILED", 0.7f));
            G.Fx.SetContinuous(0.25f);
            yield return Tween.Wait(1.8f, true);
            G.Narrator.Queue(Speakers.Clarity, G.State.nameKnown
                ? "There is no ‘" + Story.Name + "’ in my records. There is no—"
                : "There is no one registered to keep them. There is no—", 2.4f);
            yield return Tween.Wait(3.6f, true);
            G.Narrator.Clear();
            G.Audio.Ui("glitch_2", 0.8f, 0.7f);
            G.Fx.Burst(0.9f, 0.5f, false);
            G.RefreshAppearance(true);
            G.Hud.Profile.Refresh(G.State, true);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: resolve the terminal without the fight.</summary>
        public void DevFinish(bool refuse)
        {
            if (finished || root == null) return;
            if (refuse && AliveCount > 0)
            {
                Refusal = 1f;
                Outcome = ReleaseOutcome.Refused;
            }
            else
            {
                foreach (var r in rows) if (r.Alive && r.Checked) r.Set(false, false);
                Outcome = ReleaseOutcome.Clean;
            }
            finished = true;
        }
    }

    /// <summary>One line of the release checklist.</summary>
    public class MemoryRow : Selectable, IPointerClickHandler, ISubmitHandler
    {
        ReleaseTerminal terminal;
        Image bg, box, check, ring, countdown;
        TextMeshProUGUI title, summary, tag;
        float deadline, duration, checkT;
        bool frozen;

        public MemoryId Memory { get; private set; }
        public bool WasKept { get; private set; }
        public bool Checked { get; private set; }
        public bool Deleted { get; private set; }
        public bool UncheckedByClarity { get; private set; }

        /// <summary>Still hers to keep or let go (kept on arrival and not yet deleted).</summary>
        public bool Alive => WasKept && !Deleted;

        public Vector3 CheckboxCenter => box.transform.position;

        public static MemoryRow Create(ReleaseTerminal terminal, Transform parent, MemoryId memory, MemoryStatus status)
        {
            var node = UI.Node("Row " + memory, parent);
            var r = node.gameObject.AddComponent<MemoryRow>();
            r.terminal = terminal;
            r.Memory = memory;
            r.WasKept = status == MemoryStatus.Kept;
            r.Checked = r.WasKept;
            r.transition = Transition.None;

            r.bg = UI.Box(node, "Bg", UI.C.Slate.A(0.05f), 16, true);
            r.bg.RT().Fill();
            r.targetGraphic = r.bg;
            r.ring = UI.Stroke(node, "Focus", UI.C.TealDeep, 16, 2);
            r.ring.RT().Fill();
            r.ring.enabled = false;

            r.box = UI.Box(node, "Box", Color.white, 9);
            r.box.RT().Pin(0f, 0.5f, 0.5f, 0.5f, 48f, 0f, 38f, 38f);
            UI.Stroke(r.box.transform, "Edge", UI.C.Slate.A(0.4f), 9, 2).RT().Fill();
            r.countdown = UI.Img(node, "Countdown", UI.C.Rose, Sprites.Ring(0.16f));
            r.countdown.RT().Pin(0f, 0.5f, 0.5f, 0.5f, 48f, 0f, 62f, 62f);
            r.countdown.type = Image.Type.Filled;
            r.countdown.fillMethod = Image.FillMethod.Radial360;
            r.countdown.fillOrigin = (int)Image.Origin360.Top;
            r.countdown.fillClockwise = false;
            r.countdown.enabled = false;
            r.check = UI.Img(r.box.transform, "Check", Color.white, Sprites.Check);
            r.check.RT().Fill(3f, 3f, 3f, 3f);

            r.title = UI.Txt(node, "Title", Memories.Title(memory), 27f, UI.C.Ink, FontKind.SansBold, TextAlignmentOptions.TopLeft);
            r.title.RT().Pin(0f, 1f, 0f, 1f, 96f, -18f, 560f, 36f);
            r.summary = UI.Txt(node, "Summary", Memories.Summary(memory), 19f, UI.C.Slate.A(0.78f), FontKind.SansItalic, TextAlignmentOptions.TopLeft);
            r.summary.RT().Pin(0f, 1f, 0f, 1f, 96f, -54f, 600f, 28f);
            r.tag = UI.Micro(node, "Tag", "", UI.C.Slate, 13f, TextAlignmentOptions.MidlineRight);
            r.tag.RT().Pin(1f, 0.5f, 1f, 0.5f, -28f, 0f, 240f, 22f);

            r.checkT = r.Checked ? 1f : 0f;
            if (!r.WasKept)
            {
                r.Deleted = true;
                r.interactable = false;
            }
            r.Paint();
            return r;
        }

        /// <summary>Check or uncheck. When the facility unchecks, a countdown to deletion starts.</summary>
        public void Set(bool on, bool byClarity, float countdownSeconds = 0f)
        {
            Checked = on;
            UncheckedByClarity = !on && byClarity;
            if (!on && byClarity)
            {
                duration = countdownSeconds;
                deadline = countdownSeconds;
            }
            else deadline = 0f;
            Paint();
        }

        public void Delete()
        {
            Deleted = true;
            Checked = false;
            UncheckedByClarity = false;
            deadline = 0f;
            interactable = false;
            Paint();
        }

        /// <summary>Stop all countdowns (the installer has crashed).</summary>
        public void Freeze()
        {
            frozen = true;
            deadline = 0f;
            countdown.enabled = false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;
            checkT = Mathf.MoveTowards(checkT, Checked ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            box.color = Color.Lerp(Color.white, UI.C.TealDeep, checkT);
            check.color = Color.white.A(checkT);
            check.RT().localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, Ease.OutBack(checkT));

            if (deadline > 0f && !frozen)
            {
                deadline -= dt;
                countdown.enabled = true;
                countdown.fillAmount = Mathf.Clamp01(deadline / duration);
                float urgency = 1f - Mathf.Clamp01(deadline / duration);
                countdown.color = Color.Lerp(UI.Hex("C77B12"), UI.Hex("C7402F"), urgency);
                bg.color = UI.Hex("C7402F").A(0.06f + 0.08f * Mathf.PingPong(Time.unscaledTime * (1.5f + urgency * 4f), 1f));
                if (deadline <= 0f)
                {
                    countdown.enabled = false;
                    terminal.Expired(this);
                }
            }
            else if (countdown.enabled && deadline <= 0f)
            {
                countdown.enabled = false;
                Paint();
            }
        }

        void Paint()
        {
            if (Deleted || !WasKept)
            {
                bg.color = UI.C.Slate.A(0.03f);
                title.color = UI.C.Slate.A(0.4f);
                title.fontStyle = FontStyles.Strikethrough;
                summary.color = UI.C.Slate.A(0.3f);
                tag.text = "CLEANED";
                tag.color = UI.C.Slate.A(0.45f);
                box.gameObject.SetActive(false);
                countdown.enabled = false;
                return;
            }
            title.fontStyle = FontStyles.Normal;
            if (Checked)
            {
                bg.color = UI.C.Amber.A(0.13f);
                title.color = UI.C.Ink;
                summary.color = UI.C.Slate.A(0.8f);
                tag.text = "RETAINED  ·  −20%";
                tag.color = UI.Hex("B56A00");
            }
            else
            {
                bg.color = UncheckedByClarity ? UI.Hex("C7402F").A(0.08f) : UI.C.Slate.A(0.05f);
                title.color = UI.C.Slate.A(0.6f);
                summary.color = UI.C.Slate.A(0.45f);
                tag.text = UncheckedByClarity ? "REMOVING…" : "TO BE REMOVED";
                tag.color = UncheckedByClarity ? UI.Hex("C7402F") : UI.C.Slate.A(0.6f);
            }
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (ring != null) ring.enabled = state == SelectionState.Selected || state == SelectionState.Highlighted || state == SelectionState.Pressed;
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) terminal.PlayerToggle(this);
        }

        public void OnSubmit(BaseEventData eventData) => terminal.PlayerToggle(this);
    }
}
