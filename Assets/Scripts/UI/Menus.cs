using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>Title screen, pause menu, settings, credits and confirmation dialogs.</summary>
    public class Menus : MonoBehaviour
    {
        class Page
        {
            public RectTransform rt;
            public CanvasGroup group;
            public Selectable first;
            public Selectable remembered;
            public Action onShow;
        }

        RectTransform root;
        CanvasGroup scrim;
        Page title, pause, settings, credits, confirm;
        readonly List<Page> stack = new List<Page>();

        // title
        UIButton continueButton;
        // pause
        TextMeshProUGUI pauseStep;
        readonly Image[] stepDots = new Image[5];
        readonly TextMeshProUGUI[] stepLabels = new TextMeshProUGUI[5];
        // confirm
        TextMeshProUGUI confirmTitle, confirmBody;
        UIButton confirmYes;
        Action confirmAction;

        public bool AnyOpen => stack.Count > 0;

        Game G => Game.I;

        public void Build(Transform parent)
        {
            var canvas = UI.MakeCanvas("Menus", parent, 20);
            root = canvas.RT();
            var s = UI.Img(root, "Scrim", UI.C.Ink.A(0.94f), null, true);   // (alpha blends in linear space: this reads as a ~75% dim)
            s.RT().Fill();
            scrim = s.Group();
            scrim.alpha = 0f;
            scrim.SetInteractive(false);

            title = BuildTitle();
            pause = BuildPause();
            settings = BuildSettings();
            credits = BuildCredits();
            confirm = BuildConfirm();
        }

        Page NewPage(string pageName)
        {
            var rt = UI.Node(pageName, root);
            rt.Fill();
            var g = rt.Group();
            g.alpha = 0f;
            g.SetInteractive(false);
            rt.gameObject.SetActive(false);
            return new Page { rt = rt, group = g };
        }

        // ------------------------------------------------------------------ navigation
        void Push(Page page)
        {
            if (stack.Contains(page)) return;
            if (stack.Count > 0)
            {
                var top = stack[stack.Count - 1];
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                top.remembered = selected != null ? selected.GetComponent<Selectable>() : null;
                StartCoroutine(Hide(top));
            }
            stack.Add(page);
            page.onShow?.Invoke();
            StartCoroutine(Show(page, page.first));
            UpdateScrim();
        }

        public void Back()
        {
            if (stack.Count == 0) return;
            var top = stack[stack.Count - 1];
            if (top == title) return;   // the title is the root: nothing behind it
            G.Audio.Ui("ui_back");
            stack.RemoveAt(stack.Count - 1);
            StartCoroutine(Hide(top));
            if (top == settings) G.Settings.Save();
            if (stack.Count > 0)
            {
                var next = stack[stack.Count - 1];
                StartCoroutine(Show(next, next.remembered != null ? next.remembered : next.first));
            }
            else if (G.Paused)
            {
                G.SetPaused(false);
            }
            UpdateScrim();
        }

        public void CloseAll()
        {
            foreach (var p in stack) StartCoroutine(Hide(p));
            stack.Clear();
            UpdateScrim();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void UpdateScrim()
        {
            // The title page has its own treatment; everything else sits on the dark scrim.
            bool on = stack.Count > 0 && stack[stack.Count - 1] != title;
            StartCoroutine(Tween.Fade(scrim, on ? 1f : 0f, 0.25f));
            scrim.blocksRaycasts = on;
        }

        IEnumerator Show(Page page, Selectable select)
        {
            page.rt.gameObject.SetActive(true);
            page.group.SetInteractive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            float a0 = page.group.alpha;
            yield return Tween.Run(0.28f, k =>
            {
                page.group.alpha = Mathf.Lerp(a0, 1f, k);
                page.rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-14f, 0f, k));
            }, Ease.OutCubic, true);
            if (stack.Count > 0 && stack[stack.Count - 1] == page && select != null && select.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(select.gameObject);
        }

        IEnumerator Hide(Page page)
        {
            page.group.SetInteractive(false);
            yield return Tween.Fade(page.group, 0f, 0.16f);
            if (!stack.Contains(page)) page.rt.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ title
        Page BuildTitle()
        {
            var p = NewPage("Title");
            var wash = UI.Img(p.rt, "Wash", UI.C.Ink.A(0.93f), Sprites.GradientLeft);
            wash.RT().anchorMin = Vector2.zero;
            wash.RT().anchorMax = new Vector2(0.92f, 1f);
            wash.RT().offsetMin = wash.RT().offsetMax = Vector2.zero;
            var floor = UI.Img(p.rt, "Floor", UI.C.Ink.A(0.6f), Sprites.GradientUp);
            floor.RT().Row(0f, 0.5f, 0f, 0f, 150f, 300f);
            floor.RT().localScale = new Vector3(1f, -1f, 1f);   // darkest at the bottom edge

            var col = UI.Node("Column", p.rt);
            col.Pin(0f, 0.5f, 0f, 0.5f, 150f, 20f, 1100f, 760f);

            var kicker = UI.Micro(col, "Kicker", "CLARITY SETUP  ·  VERSION 12", UI.C.Teal, 16f);
            kicker.RT().Pin(0f, 1f, 0f, 1f, 6f, -60f, 900f, 24f);
            var name = UI.Txt(col, "Title", "CLEAN INSTALL", 118f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            name.RT().Pin(0f, 1f, 0f, 1f, 0f, -92f, 1100f, 140f);
            name.characterSpacing = 10f;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            var line = UI.Img(col, "Line", UI.C.Teal);
            line.RT().Pin(0f, 1f, 0f, 1f, 6f, -246f, 86f, 3f);
            var tag = UI.Txt(col, "Tagline", "A place has been reserved for you.", 27f, UI.C.Mist, FontKind.SansItalic, TextAlignmentOptions.TopLeft);
            tag.RT().Pin(0f, 1f, 0f, 1f, 6f, -270f, 900f, 40f);

            var list = UI.Node("Menu", col);
            list.Pin(0f, 1f, 0f, 1f, 6f, -372f, 460f, 400f);
            list.VStack(6f);
            var begin = MenuItem(list, "Begin installation", OnBegin);
            continueButton = MenuItem(list, "Resume installation", () => G.Continue());
            MenuItem(list, "Settings", () => Push(settings));
            MenuItem(list, "Credits", () => Push(credits));
            if (Application.platform != RuntimePlatform.WebGLPlayer) MenuItem(list, "Quit", Quit);
            p.first = begin;

            var foot = UI.Micro(p.rt, "Foot", "A FIRST-PERSON MEMORY", UI.C.Mist.A(0.5f), 13f);
            foot.RT().Pin(0f, 0f, 0f, 0f, 156f, 54f, 800f, 20f);

            p.onShow = () =>
            {
                bool has = GameState.HasSave;
                continueButton.gameObject.SetActive(has);
                p.first = has ? continueButton : begin;
            };
            return p;
        }

        UIButton MenuItem(Transform list, string text, Action onClick)
        {
            var b = Widgets.Button(list, text, onClick, ButtonStyle.Menu, 460f, 60f);
            b.Layout(-1f, 60f);
            return b;
        }

        void OnBegin()
        {
            if (GameState.HasSave)
                Confirm("Begin a new installation?", "Your saved progress will be erased.", "Begin", () => { CloseAll(); G.NewGame(); });
            else
            {
                CloseAll();
                G.NewGame();
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ShowTitle()
        {
            CloseAll();
            Push(title);
        }

        // ------------------------------------------------------------------ pause
        Page BuildPause()
        {
            var p = NewPage("Pause");
            var card = Card(p.rt, 660f, 640f);
            var col = UI.Node("Column", card);
            col.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 560f, 536f);

            var kicker = UI.Micro(col, "Kicker", "INSTALLATION SUSPENDED", UI.C.Teal, 15f, TextAlignmentOptions.Center);
            kicker.RT().Row(1f, 1f, 0f, 0f, -8f, 22f);
            var head = UI.Txt(col, "Title", "Paused", 64f, UI.C.White, FontKind.Sans, TextAlignmentOptions.Center);
            head.RT().Row(1f, 1f, 0f, 0f, -38f, 80f);
            pauseStep = UI.Txt(col, "Step", "", 21f, UI.C.Mist, FontKind.Sans, TextAlignmentOptions.Center);
            pauseStep.RT().Row(1f, 1f, 0f, 0f, -122f, 28f);

            // Progress through the five steps of the "installer".
            var stepper = UI.Node("Stepper", col);
            stepper.Row(1f, 1f, 20f, 20f, -170f, 56f);
            string[] names = { "INTAKE", "HOME", "SHORE", "MIRROR", "RELEASE" };
            var rail = UI.Img(stepper, "Rail", UI.C.White.A(0.16f));
            rail.RT().Row(1f, 0.5f, 52f, 52f, -10f, 2f);
            for (int i = 0; i < 5; i++)
            {
                float x = Mathf.Lerp(52f, 468f, i / 4f);
                stepDots[i] = UI.Img(stepper, "Dot " + i, UI.C.White.A(0.3f), Sprites.Circle);
                stepDots[i].RT().Pin(0f, 1f, 0.5f, 0.5f, x, -10f, 14f, 14f);
                stepLabels[i] = UI.Micro(stepper, "Label " + i, names[i], UI.C.Mist.A(0.6f), 10f, TextAlignmentOptions.Center);
                stepLabels[i].RT().Pin(0f, 1f, 0.5f, 1f, x, -28f, 120f, 16f);
            }

            var list = UI.Node("Buttons", col);
            list.Pin(0.5f, 1f, 0.5f, 1f, 0f, -262f, 380f, 320f);
            list.VStack(12f);
            var resume = Widgets.Button(list, "Resume", () => G.SetPaused(false), ButtonStyle.Primary, 380f, 58f);
            resume.Layout(-1f, 58f);
            Widgets.Button(list, "Restart this step", () =>
                Confirm("Restart this step?", "You will return to the start of the current step.", "Restart", () => { CloseAll(); G.RestartStage(); }),
                ButtonStyle.Secondary, 380f, 58f).Layout(-1f, 58f);
            Widgets.Button(list, "Settings", () => Push(settings), ButtonStyle.Secondary, 380f, 58f).Layout(-1f, 58f);
            Widgets.Button(list, "Quit to title", () =>
                Confirm("Quit to title?", "Progress is saved at the start of each step.", "Quit", () => { CloseAll(); G.QuitToTitle(); }),
                ButtonStyle.Ghost, 380f, 58f).Layout(-1f, 58f);
            p.first = resume;
            p.onShow = RefreshPause;
            return p;
        }

        void RefreshPause()
        {
            var st = G.State.Stage;
            int step = st == Stage.Intake ? 0 : st <= Stage.Home ? 1 : st <= Stage.Shore ? 2 : st <= Stage.Mirror ? 3 : 4;
            string[] names = { "Intake", "Home", "The Shore", "The Mirror", "Release" };
            pauseStep.text = "Step " + (step + 1) + " of 5  —  " + names[step];
            for (int i = 0; i < 5; i++)
            {
                bool done = i < step, now = i == step;
                Color c = now ? UI.C.Teal : done ? UI.C.White.A(0.85f) : UI.C.White.A(0.25f);
                // Completed memory steps take the colour of their outcome.
                if (done && i >= 1 && i <= 3)
                {
                    var status = G.State.Get((MemoryId)i);
                    c = status == MemoryStatus.Kept ? UI.C.Amber : UI.C.Mute;
                }
                else if (done && i == 0)
                {
                    c = G.State.Kept(MemoryId.Porch) ? UI.C.Amber : UI.C.Mute;
                }
                stepDots[i].color = c;
                stepDots[i].RT().sizeDelta = Vector2.one * (now ? 18f : 14f);
                stepLabels[i].color = now ? UI.C.Teal : UI.C.Mist.A(done ? 0.8f : 0.45f);
            }
        }

        public void ShowPause()
        {
            CloseAll();
            Push(pause);
        }

        // ------------------------------------------------------------------ settings
        Page BuildSettings()
        {
            var p = NewPage("Settings");
            var card = Card(p.rt, 1280f, 760f);
            var head = UI.Txt(card, "Title", "Settings", 44f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            head.RT().Pin(0f, 1f, 0f, 1f, 56f, -42f, 600f, 56f);

            var s = G.Settings;
            var left = UI.Node("Left", card);
            left.Pin(0f, 1f, 0f, 1f, 56f, -124f, 556f, 560f);
            left.VStack(4f);
            var right = UI.Node("Right", card);
            right.Pin(1f, 1f, 1f, 1f, -56f, -124f, 556f, 560f);
            right.VStack(4f);

            Section(left, "AUDIO");
            Selectable first = SliderRow(left, "Master volume", 0f, 1f, s.masterVolume, v => { s.masterVolume = v; s.Apply(); }, Percent);
            SliderRow(left, "Music", 0f, 1f, s.musicVolume, v => { s.musicVolume = v; s.Apply(); }, Percent);
            SliderRow(left, "Sound effects", 0f, 1f, s.sfxVolume, v => { s.sfxVolume = v; s.Apply(); }, Percent);
            ToggleRow(left, "Voice blips", s.voiceBlips, v => { s.voiceBlips = v; s.Apply(); });

            Section(left, "CONTROLS");
            SliderRow(left, "Mouse sensitivity", 0f, 1f, s.mouseSensitivity, v => { s.mouseSensitivity = v; s.Apply(); }, Percent);
            SliderRow(left, "Stick sensitivity", 0f, 1f, s.stickSensitivity, v => { s.stickSensitivity = v; s.Apply(); }, Percent);
            ToggleRow(left, "Invert vertical look", s.invertY, v => { s.invertY = v; s.Apply(); });

            Section(right, "VIEW");
            SliderRow(right, "Field of view", 60f, 95f, s.fieldOfView, v => { s.fieldOfView = Mathf.Round(v); s.Apply(); }, v => Mathf.RoundToInt(v) + "°");
            ToggleRow(right, "Head bob", s.headBob, v => { s.headBob = v; s.Apply(); });
            ToggleRow(right, "Reduce flashing and glitches", s.reduceFlashing, v => { s.reduceFlashing = v; s.Apply(); });
            if (Application.platform != RuntimePlatform.WebGLPlayer)
            {
                ToggleRow(right, "Fullscreen", s.fullscreen, v => { s.fullscreen = v; s.Apply(true); });
                ToggleRow(right, "V-Sync", s.vsync, v => { s.vsync = v; s.Apply(); });
            }

            Section(right, "TEXT");
            ChoiceRow(right, "Subtitle size", new[] { "Small", "Medium", "Large" }, s.subtitleSize, i => { s.subtitleSize = i; s.Apply(); });
            ToggleRow(right, "Subtitle background", s.subtitleBackground, v => { s.subtitleBackground = v; s.Apply(); });
            SliderRow(right, "Text speed", 0.5f, 2f, s.textSpeed, v => { s.textSpeed = Mathf.Round(v * 10f) / 10f; s.Apply(); }, v => (Mathf.Round(v * 10f) / 10f).ToString("0.0") + "×");

            var back = Widgets.Button(card, "Done", Back, ButtonStyle.Primary, 220f, 54f);
            back.RT().Pin(1f, 0f, 1f, 0f, -56f, 40f, 220f, 54f);
            p.first = first;
            return p;
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        RectTransform Card(Transform parent, float width, float height)
        {
            var card = UI.Node("Card", parent);
            card.Pin(0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, width, height);
            UI.Shadow(card, 22, 40, 0.5f, -14f);
            UI.Box(card, "Bg", UI.C.InkSoft.A(0.985f), 22, true).RT().Fill();
            UI.Stroke(card, "Edge", UI.C.White.A(0.1f), 22, 1).RT().Fill();
            return card;
        }

        void Section(Transform parent, string text)
        {
            var holder = UI.Node("Section " + text, parent);
            holder.Layout(-1f, 44f);
            var t = UI.Micro(holder, "Label", text, UI.C.Teal, 13f);
            t.RT().Row(0f, 0f, 0f, 0f, 8f, 18f);
            var rule = UI.Img(holder, "Rule", UI.C.White.A(0.1f));
            rule.RT().Row(0f, 0f, 0f, 0f, 0f, 1f);
        }

        RectTransform RowBase(Transform parent, string label)
        {
            var row = UI.Node("Row " + label, parent);
            row.Layout(-1f, 50f);
            var t = UI.Txt(row, "Label", label, 21f, UI.C.Paper.A(0.92f), FontKind.Sans, TextAlignmentOptions.MidlineLeft);
            t.RT().Fill(0f, 0f, 250f, 0f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return row;
        }

        Selectable SliderRow(Transform parent, string label, float min, float max, float value, Action<float> set, Func<float, string> format)
        {
            var row = RowBase(parent, label);
            var val = UI.Txt(row, "Value", format(value), 18f, UI.C.Mist, FontKind.Mono, TextAlignmentOptions.MidlineRight);
            val.RT().Pin(1f, 0.5f, 1f, 0.5f, 0f, 0f, 70f, 30f);
            var slider = Widgets.Slider(row, min, max, value, v =>
            {
                set(v);
                val.text = format(v);
            }, 200f);
            slider.RT().Pin(1f, 0.5f, 1f, 0.5f, -84f, 0f, 200f, 32f);
            return slider;
        }

        Selectable ToggleRow(Transform parent, string label, bool value, Action<bool> set)
        {
            var row = RowBase(parent, label);
            var t = Widgets.Toggle(row, value, set);
            t.RT().Pin(1f, 0.5f, 1f, 0.5f, 0f, 0f, 52f, 30f);
            return t;
        }

        Selectable ChoiceRow(Transform parent, string label, string[] options, int index, Action<int> set)
        {
            var row = RowBase(parent, label);
            var c = Widgets.Choice(row, options, index, set, 240f);
            c.RT().Pin(1f, 0.5f, 1f, 0.5f, 0f, 0f, 240f, 40f);
            return c;
        }

        // ------------------------------------------------------------------ credits
        Page BuildCredits()
        {
            var p = NewPage("Credits");
            var card = Card(p.rt, 980f, 780f);
            var head = UI.Txt(card, "Title", "Credits", 44f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            head.RT().Pin(0f, 1f, 0f, 1f, 56f, -42f, 600f, 56f);
            var body = UI.Txt(card, "Body", CreditsText(), 21f, UI.C.Paper.A(0.9f), FontKind.Sans, TextAlignmentOptions.TopLeft);
            body.RT().Fill(56f, 110f, 56f, 122f);
            body.lineSpacing = 10f;
            var back = Widgets.Button(card, "Back", Back, ButtonStyle.Primary, 220f, 54f);
            back.RT().Pin(1f, 0f, 1f, 0f, -56f, 40f, 220f, 54f);
            p.first = back;
            return p;
        }

        public static string CreditsText()
        {
            string teal = UI.Tag(UI.C.Teal), mute = UI.Tag(UI.C.Mist);
            return
                "<color=" + teal + "><size=15><cspace=3>A GAME BY</cspace></size></color>\n" +
                "Richard Wang\n\n" +
                "<color=" + teal + "><size=15><cspace=3>IN CONVERSATION WITH</cspace></size></color>\n" +
                // First the works the memories and endings retell, then the papers the facility is built from, then the
                // rest of the proposal's reading, which shaped the idea but is not quoted from.
                // Reed and Sharpe are met through Nelson and Musser, who quote them. The Musser chapter as supplied carries
                // no first name; it is the author of Sensational Flesh and Sensual Excess, which the chapter mentions.
                "<color=" + mute + ">Derrick Bell, “The Space Traders”  ·  Thaddeus Howze, “Bludgeon”\n" +
                "Ytasha Womack, <i>Afrofuturism</i>  ·  Alondra Nelson, “Future Texts”\n" +
                "Ishmael Reed, <i>Mumbo Jumbo</i>  ·  Drexciya, and Nettrice Gaskins on Drexciya\n" +
                "Jordan Peele, <i>Us</i>, and Amber Jamilla Musser on <i>Us</i>  ·  Christina Sharpe\n" +
                "Sigmund Freud, “The Uncanny”  ·  Alexander Weheliye, “Feenin”\n" +
                "Rochelle Spencer, <i>AfroSurrealism</i>  ·  F. Z. Chrifi Alaoui on “Striking Vipers”\n" +
                "Janelle Monáe, <i>Dirty Computer</i>  ·  Victor LaValle, “Up from Slavery”\n" +
                "Tanner Higgin, “Blackless Fantasy”\n" +
                "Chen, Kemper, Harpstead, Higashi and Uchidiuno, “Designing Black Children in Video Games”</color>\n\n" +
                "<color=" + teal + "><size=15><cspace=3>MADE WITH</cspace></size></color>\n" +
                "<color=" + mute + ">Unity  ·  Inter (The Inter Project Authors, SIL OFL)  ·  Roboto Mono (Google, Apache 2.0)\n" +
                "All sound and music are procedurally synthesized placeholders.</color>";
        }

        // ------------------------------------------------------------------ confirm
        Page BuildConfirm()
        {
            var p = NewPage("Confirm");
            var card = Card(p.rt, 640f, 320f);
            confirmTitle = UI.Txt(card, "Title", "", 34f, UI.C.White, FontKind.Sans, TextAlignmentOptions.TopLeft);
            confirmTitle.RT().Pin(0f, 1f, 0f, 1f, 48f, -44f, 544f, 46f);
            confirmBody = UI.Txt(card, "Body", "", 21f, UI.C.Mist, FontKind.Sans, TextAlignmentOptions.TopLeft);
            confirmBody.RT().Pin(0f, 1f, 0f, 1f, 48f, -104f, 544f, 90f);
            var cancel = Widgets.Button(card, "Cancel", Back, ButtonStyle.Secondary, 200f, 54f);
            cancel.RT().Pin(1f, 0f, 1f, 0f, -264f, 40f, 200f, 54f);
            confirmYes = Widgets.Button(card, "OK", () =>
            {
                var a = confirmAction;
                confirmAction = null;
                a?.Invoke();
            }, ButtonStyle.Primary, 200f, 54f);
            confirmYes.RT().Pin(1f, 0f, 1f, 0f, -48f, 40f, 200f, 54f);
            p.first = cancel;
            return p;
        }

        public void Confirm(string heading, string body, string yes, Action action)
        {
            confirmTitle.text = heading;
            confirmBody.text = body;
            confirmYes.SetText(yes);
            confirmAction = action;
            Push(confirm);
        }
    }
}
