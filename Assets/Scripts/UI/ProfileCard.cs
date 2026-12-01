using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CleanInstall
{
    /// <summary>
    /// The facility's view of her, pinned to the corner of the screen: a live portrait, her designation,
    /// release eligibility, and one pip per memory. Every correction the facility makes shows up here.
    /// </summary>
    public class ProfileCard : MonoBehaviour
    {
        RectTransform box;
        CanvasGroup group;
        RawImage portrait;
        Image portraitScan, flash, barFill;
        TextMeshProUGUI idText, nameText, percentText, statusText;
        readonly Image[] pips = new Image[GameState.MemoryCount];
        readonly Image[] pipMarks = new Image[GameState.MemoryCount];
        readonly int[] pipState = { -1, -1, -1, -1 };

        float shownStanding = 100f, targetStanding = 100f;
        bool visible, nameShown;
        Coroutine scanRoutine;

        public RectTransform Box => box;

        public void Build(Transform parent)
        {
            box = UI.Node("Profile Card", parent);
            box.Pin(0f, 1f, 0f, 1f, 36f, -36f, 372f, 120f);
            group = box.Group();
            group.alpha = 0f;

            UI.Shadow(box, 16, 20, 0.35f);
            UI.Box(box, "Bg", UI.C.InkSoft.A(0.94f), 16).RT().Fill();
            UI.Stroke(box, "Edge", UI.C.White.A(0.1f), 16, 1).RT().Fill();
            flash = UI.Box(box, "Flash", Color.clear, 16);
            flash.RT().Fill();

            // Portrait, clipped to a rounded square.
            var frame = UI.Box(box, "Portrait Mask", Color.white, 12);
            frame.RT().Pin(0f, 0.5f, 0f, 0.5f, 12f, 0f, 96f, 96f);
            var mask = frame.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            portrait = UI.Node("Portrait", frame.transform).gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;
            portrait.RT().Fill();
            portrait.color = Color.white;
            portraitScan = UI.Img(frame.transform, "Scan", UI.C.Teal.A(0f), Sprites.GradientUp);
            portraitScan.RT().Pin(0.5f, 0f, 0.5f, 1f, 0f, 0f, 96f, 42f);
            UI.Stroke(box, "Portrait Edge", UI.C.White.A(0.16f), 12, 1).RT().Pin(0f, 0.5f, 0f, 0.5f, 12f, 0f, 96f, 96f);

            const float x = 122f, w = 236f;
            idText = UI.Micro(box, "Designation", Story.Designation, UI.C.Mist, 13f);
            idText.RT().Pin(0f, 1f, 0f, 1f, x, -14f, w, 18f);
            nameText = UI.Txt(box, "Name", "", 17f, UI.C.Warm, FontKind.SansItalic, TextAlignmentOptions.TopRight);
            nameText.RT().Pin(0f, 1f, 0f, 1f, x, -11f, w, 22f);
            nameText.alpha = 0f;

            var eligibility = UI.Micro(box, "Eligibility Label", "RELEASE ELIGIBILITY", UI.C.Mist.A(0.75f), 11f);
            eligibility.RT().Pin(0f, 1f, 0f, 1f, x, -42f, w, 16f);
            percentText = UI.Txt(box, "Percent", "100%", 26f, UI.C.White, FontKind.SansBold, TextAlignmentOptions.TopRight);
            percentText.RT().Pin(0f, 1f, 0f, 1f, x, -33f, w, 32f);

            var track = UI.Box(box, "Bar", UI.C.White.A(0.14f), 3);
            track.RT().Pin(0f, 1f, 0f, 1f, x, -68f, w, 6f);
            barFill = UI.Box(track.transform, "Fill", UI.C.Teal, 3);
            barFill.RT().anchorMin = Vector2.zero;
            barFill.RT().anchorMax = Vector2.one;
            barFill.RT().offsetMin = barFill.RT().offsetMax = Vector2.zero;

            statusText = UI.Micro(box, "Status", "CLEARED FOR RELEASE", UI.C.Teal, 11f);
            statusText.RT().Pin(0f, 1f, 0f, 1f, x, -86f, 170f, 16f);

            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = UI.Img(box, "Pip " + i, UI.C.White.A(0.3f), Sprites.Ring(0.22f));
                pips[i].RT().Pin(0f, 1f, 0.5f, 0.5f, x + w - 60f + i * 18f, -94f, 13f, 13f);
                pipMarks[i] = UI.Img(pips[i].transform, "Mark", Color.clear, Sprites.Circle);
                pipMarks[i].RT().Fill(2.5f, 2.5f, 2.5f, 2.5f);
            }
        }

        public void SetTexture(Texture texture) => portrait.texture = texture;

        public void Show(bool animate = true)
        {
            if (visible) return;
            visible = true;
            if (!animate) { group.alpha = 1f; return; }
            StartCoroutine(Tween.Run(0.7f, k =>
            {
                group.alpha = k;
                box.anchoredPosition = new Vector2(Mathf.Lerp(8f, 36f, k), -36f);
            }, Ease.OutCubic, true));
        }

        public void Hide()
        {
            visible = false;
            StartCoroutine(Tween.Fade(group, 0f, 0.4f));
        }

        public void SetVisibleInstant(bool on)
        {
            visible = on;
            group.alpha = on ? 1f : 0f;
            box.anchoredPosition = new Vector2(36f, -36f);
        }

        /// <summary>Syncs the card with the game state. With animate, changes are called out.</summary>
        public void Refresh(GameState s, bool animate)
        {
            int standing = s.Standing;
            if (!animate) shownStanding = standing;
            if (animate && standing < targetStanding) Pulse(UI.C.Amber);
            if (animate && standing > targetStanding) Pulse(UI.C.Teal);
            targetStanding = standing;

            for (int i = 0; i < pips.Length; i++)
            {
                int st = s.memory[i];
                if (pipState[i] == st) continue;
                pipState[i] = st;
                switch ((MemoryStatus)st)
                {
                    case MemoryStatus.Kept:     // a warm, filled dot
                        pips[i].color = UI.C.Amber;
                        pipMarks[i].sprite = Sprites.Circle;
                        pipMarks[i].color = UI.C.Amber;
                        pipMarks[i].RT().Fill(2.5f, 2.5f, 2.5f, 2.5f);
                        break;
                    case MemoryStatus.Lost:     // crossed out
                        pips[i].color = Color.clear;
                        pipMarks[i].sprite = Sprites.Cross;
                        pipMarks[i].color = UI.C.Mute;
                        pipMarks[i].RT().Fill(-1.5f, -1.5f, -1.5f, -1.5f);
                        break;
                    default:                    // still to come: an empty ring
                        pips[i].color = UI.C.White.A(0.4f);
                        pipMarks[i].color = Color.clear;
                        break;
                }
                if (animate) StartCoroutine(PipPop(pips[i].RT()));
            }

            if (s.nameKnown != nameShown)
            {
                nameShown = s.nameKnown;
                nameText.text = s.nameKnown ? Story.Name : "";
                if (animate && s.nameKnown) StartCoroutine(Tween.Run(1.2f, k => nameText.alpha = k, Ease.OutCubic, true));
                else nameText.alpha = s.nameKnown ? 1f : 0f;
            }
            Paint();
        }

        IEnumerator PipPop(RectTransform pip)
        {
            yield return Tween.Run(0.5f, k => pip.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k), Ease.OutBack, true);
            pip.localScale = Vector3.one;
        }

        void Pulse(Color color)
        {
            StartCoroutine(Tween.Run(1.1f, k => flash.color = color.A(0.3f * (1f - k)), Ease.OutCubic, true));
        }

        /// <summary>A scan sweeps the portrait: the facility is editing her.</summary>
        public void Scan(Color color)
        {
            Tween.Restart(this, ref scanRoutine, ScanRoutine(color));
        }

        IEnumerator ScanRoutine(Color color)
        {
            var rt = portraitScan.RT();
            for (int pass = 0; pass < 2; pass++)
            {
                yield return Tween.Run(0.55f, k =>
                {
                    rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-10f, 140f, k));
                    portraitScan.color = color.A(0.7f * Mathf.Sin(k * Mathf.PI));
                }, Ease.Linear, true);
            }
            portraitScan.color = Color.clear;
        }

        void Update()
        {
            if (Mathf.Approximately(shownStanding, targetStanding)) return;
            shownStanding = Mathf.MoveTowards(shownStanding, targetStanding, Time.unscaledDeltaTime * 22f);
            Paint();
        }

        void Paint()
        {
            int shown = Mathf.RoundToInt(shownStanding);
            percentText.text = shown + "%";
            barFill.RT().anchorMax = new Vector2(Mathf.Clamp01(shownStanding / 100f), 1f);
            Color c = StandingColor(shown);
            barFill.color = c;
            statusText.text = GameState.StandingLabel(shown);
            statusText.color = c;
        }

        public static Color StandingColor(int standing)
        {
            if (standing >= 100) return UI.C.Teal;
            if (standing >= 60) return Color.Lerp(UI.C.Amber, UI.C.Teal, Mathf.InverseLerp(60f, 100f, standing) * 0.35f);
            return Color.Lerp(UI.C.Rose, UI.C.Amber, Mathf.InverseLerp(20f, 60f, standing));
        }
    }
}
