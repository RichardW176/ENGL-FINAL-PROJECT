using System.Collections;
using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Memory 03, The Mirror. Behind the glass is a double who mirrors every move and remembers everything
    /// that was ever released. The facility asks the player to affirm "correct" statements; the reflection
    /// simply agrees. Only the statement the facility labels INCORRECT (the true one) reaches her.
    /// Three truths break the glass; three agreements erase her.
    /// </summary>
    public class MirrorLevel : LevelBase
    {
        class Round
        {
            public string truth;
            public string lieA, lieB;
            public int truthPad;     // 0 left, 1 centre, 2 right
        }

        static readonly Round[] Rounds =
        {
            new Round { truth = "I was somebody's baby girl.", lieA = "I was assembled. I was never a child.", lieB = "I have no memories from before intake.", truthPad = 2 },
            new Round { truth = "My mother braided it on the porch steps.", lieA = "My hair was standardized for my comfort.", lieB = "I have always looked like this.", truthPad = 0 },
            new Round { truth = "Everybody in that kitchen had a word for what went in the pot.", lieA = "Meals were scheduled. No one sang.", lieB = "There was no kitchen.", truthPad = 1 },
            new Round { truth = "The ones thrown from the ships learned to breathe.", lieA = "I have never seen the ocean.", lieB = "Nothing is under the water.", truthPad = 2 },
            new Round { truth = "I have stood in this room before.", lieA = "This is my first installation.", lieB = "No one was here before me.", truthPad = 0 },
        };

        const int Needed = 3;
        const float DwellSeconds = 1.7f;

        [Header("Mirror")]
        public AnswerPad[] pads = new AnswerPad[3];
        public MirrorDouble reflection;
        public float planeZ = 9f;
        public GameObject glass;
        public Collider glassCollider;
        public GameObject[] cracks = new GameObject[3];
        public ParticleSystem shards;
        [Tooltip("An ordinary mirror that replaces the glass if she is erased.")]
        public GameObject mirrorSurface;
        public Light[] herWhite;
        public Light[] herWarm;
        public TextMeshPro[] fragments;

        int reach, fade, round;
        int devChoice;   // 0 none, 1 truth, 2 lie
        bool choosing;
        float[] whiteBase, warmBase;
        float warmth, warmthTarget;

        public override void Prepare(Stage stage)
        {
            base.Prepare(stage);
            reflection.planeZ = planeZ;
            reflection.Bind(Player);
            reflection.avatar.tracksPlayer = false;
            AvatarAppearance.Tracking.Remove(reflection.avatar);
            reflection.avatar.Apply(new Appearance(), false);   // she is everything that was released: nothing has been corrected in her
            foreach (var c in cracks) if (c != null) c.SetActive(false);
            if (mirrorSurface != null) mirrorSurface.SetActive(false);
            whiteBase = new float[herWhite.Length];
            for (int i = 0; i < herWhite.Length; i++) whiteBase[i] = herWhite[i].intensity;
            warmBase = new float[herWarm.Length];
            for (int i = 0; i < herWarm.Length; i++) { warmBase[i] = herWarm[i].intensity; herWarm[i].intensity = 0f; }
            foreach (var f in fragments) if (f != null) f.alpha = 0f;
            foreach (var p in pads) p.Hide();
        }

        void Update()
        {
            // Her side of the glass warms as the truth reaches her, and what she kept comes into view.
            if (whiteBase == null || Mathf.Approximately(warmth, warmthTarget)) return;
            warmth = Mathf.MoveTowards(warmth, warmthTarget, Time.deltaTime * 0.4f);
            PaintRoom();
        }

        void PaintRoom()
        {
            float w = Mathf.Clamp01(warmth);
            float dim = 1f - 0.22f * fade;
            for (int i = 0; i < herWhite.Length; i++) herWhite[i].intensity = whiteBase[i] * Mathf.Lerp(1f, 0.35f, w) * dim;
            for (int i = 0; i < herWarm.Length; i++) herWarm[i].intensity = warmBase[i] * w;
            foreach (var f in fragments) if (f != null) f.alpha = w * 0.9f;
        }

        public override IEnumerator Run(Stage stage)
        {
            G.Interactor.Locked = true;
            Player.SetControl(false, true);
            yield return MemoryCard(MemoryId.Mirror);
            Player.SetControl(true, true);

            yield return Clarity("Final calibration. Stand anywhere.");
            yield return Clarity("That is your reflection. Move, and she moves. There is nothing more to her than that.");
            float walked = Player.DistanceWalked;
            yield return Tween.Until(() => Player.DistanceWalked - walked > 3.5f, 9f);
            yield return Clarity("I will show you three statements. Stand on a correct one and hold still. Your reflection will agree.");

            while (reach < Needed && fade < Needed)
            {
                yield return PlayRound(Rounds[Mathf.Min(round, Rounds.Length - 1)]);
                round++;
            }

            Hud.SetObjective(null);
            Hud.ClearPrompt();
            Hud.SetReticle(false);
            foreach (var p in pads) p.Hide();
            yield return G.Narrator.WaitUntilQuiet();
            if (reach >= Needed) yield return KeptEnding();
            else yield return LostEnding();
            G.GoTo(Stage.Release, Color.white, 1.6f);
        }

        IEnumerator PlayRound(Round r)
        {
            bool labels = round < 2;
            float limit = round == 0 ? 0f : Mathf.Max(20f, 32f - round * 3f);

            int lie = 0;
            for (int i = 0; i < pads.Length; i++)
            {
                if (i == r.truthPad) pads[i].Show(r.truth, true, labels);
                else pads[i].Show(lie++ == 0 ? r.lieA : r.lieB, false, labels);
            }
            Audio.Sfx("ui_open", 0.6f);

            if (round == 1) G.Narrator.Queue(Speakers.Clarity, "I will choose for you if you need more time.");
            if (round == 2)
            {
                G.Narrator.Queue(Speakers.Clarity, "For your comfort, I have removed the labels. Simply choose what feels correct.");
                if (reach > 0) G.Narrator.Queue(Speakers.Reflection, "Look at me. Not at her.");
            }
            string objective = labels ? "Stand on a statement to affirm it" : "The labels are gone on your side. Look through the glass.";
            const string holdText = "Hold still to affirm this statement";

            int chosen = -1;
            bool auto = false;
            float dwell = 0f, timer = limit;
            AnswerPad current = null;
            // A pad she is still standing on from the last round does not count until she has stepped off it:
            // nothing gets affirmed just because new words appeared under her feet.
            bool armed = false;
            float settle = 0.7f;
            devChoice = 0;
            choosing = true;
            while (chosen < 0)
            {
                AnswerPad on = null;
                if (G.PlayerActive)
                    foreach (var p in pads)
                        if (p.Active && p.Contains(Player.transform.position)) { on = p; break; }
                settle -= Time.deltaTime;
                bool stepOff = false;
                if (!armed)
                {
                    if (on == null && settle <= 0f) armed = true;
                    else { stepOff = on != null && settle <= 0f; on = null; }
                }
                string shown = stepOff ? "Step off the pad to choose again" : on != null ? holdText : objective;
                if (on != current)
                {
                    current = on;
                    dwell = 0f;
                    if (on != null) Audio.Sfx("pad_step", 0.6f);
                }
                if (current != null)
                {
                    float before = dwell;
                    dwell += Time.deltaTime;
                    if (before < 0.3f && dwell >= 0.3f) Audio.Sfx("pad_charge", 0.4f, 1f / (DwellSeconds - 0.3f));
                    if (dwell >= DwellSeconds) chosen = System.Array.IndexOf(pads, current);
                }
                foreach (var p in pads) p.SetProgress(p == current ? dwell / DwellSeconds : 0f, p == current);
                Hud.SetReticle(true, current != null, current != null ? dwell / DwellSeconds : 0f);

                if (limit > 0f)
                {
                    if (G.PlayerActive) timer -= Time.deltaTime;
                    int s = Mathf.Max(0, Mathf.CeilToInt(timer));
                    Hud.SetObjective(shown, "0:" + s.ToString("00"));
                    if (timer <= 0f && chosen < 0)
                    {
                        // Doing nothing is also an answer: the facility affirms a correct statement for her.
                        for (int i = 0; i < pads.Length; i++) if (!pads[i].Incorrect) { chosen = i; break; }
                        auto = true;
                    }
                }
                else Hud.SetObjective(shown);

                if (devChoice != 0)
                {
                    for (int i = 0; i < pads.Length; i++)
                        if (pads[i].Incorrect == (devChoice == 1)) { chosen = i; break; }
                    devChoice = 0;
                }
                yield return null;
            }

            choosing = false;
            Hud.SetObjective(null);
            Hud.SetReticle(false);
            foreach (var p in pads) p.SetProgress(p == pads[chosen] ? 1f : 0f, false);
            pads[chosen].Reveal();
            yield return Resolve(pads[chosen], auto);
            foreach (var p in pads) p.Hide();
            yield return Wait(1.1f);
        }

        /// <summary>The glass cracks in front of wherever she is standing, so the damage is always in view.</summary>
        void ShowCrack(int index)
        {
            if (index < 0 || index >= cracks.Length || cracks[index] == null) return;
            float[] offsets = { -0.62f, 0.74f, 0.08f };
            var t = cracks[index].transform;
            Vector3 p = t.position;
            p.x = Mathf.Clamp(Player.transform.position.x + offsets[index % offsets.Length], -6f, 6f);
            t.position = p;
            cracks[index].SetActive(true);
        }

        IEnumerator Resolve(AnswerPad pad, bool auto)
        {
            G.Narrator.Clear();   // anything the facility was still saying about this round is moot now
            Vector3 glassPoint = new Vector3(Player.transform.position.x, 1.6f, planeZ);
            if (pad.Incorrect)
            {
                reach++;
                Audio.Sfx("buzz_incorrect", 0.42f);
                G.Fx.Burst(0.5f, 0.4f, false);
                G.Post.Glitch(0.55f, 0.5f);
                ShowCrack(reach - 1);
                Audio.SfxAt("mirror_crack", glassPoint, 1f);
                reflection.Sync = Mathf.Max(0.1f, 1f - reach * 0.32f);
                reflection.Hesitate();
                warmthTarget = reach / (float)Needed;
                yield return Clarity("Incorrect. That is not in your record.");
                if (reach < Needed)
                {
                    yield return Say(Speakers.Reflection, reach == 1 ? "…Say that again." : "You always let that one go first. I kept it warm for you.");
                    if (reach == 1) yield return Clarity("Please choose a correct statement. Incorrect statements cannot be saved.");
                }
            }
            else
            {
                fade++;
                Audio.Sfx("ding_correct", 0.7f);
                yield return Wait(0.5f);
                var look = new Appearance
                {
                    hairStandardized = fade >= 1,
                    toneNeutralized = fade >= 2,
                    hueCorrected = fade >= 3,
                    eyesStandardized = fade >= 3,
                };
                reflection.avatar.Apply(look, true);
                Audio.Sfx("double_fade", 0.7f);
                reflection.Sync = 1f;
                PaintRoom();
                yield return Clarity(auto ? "You were taking a long time. I have affirmed a correct statement for you." : "Correct. Thank you.");
                if (fade == 1) yield return Clarity("See how she agrees? That is all a reflection is.");
                else if (fade == 2) yield return Clarity("One more, and you will agree with yourself completely.");
            }
        }

        IEnumerator KeptEnding()
        {
            // The glass goes. She is not a reflection any more.
            Player.SetControl(false, true);
            yield return Wait(0.6f);
            Audio.Sfx("mirror_shatter", 1f);
            if (shards != null) shards.Play();
            if (glass != null) glass.SetActive(false);
            if (glassCollider != null) glassCollider.enabled = false;
            G.Fx.Flash(Color.white, 0.4f, 0.9f);
            G.Post.Glitch(0.8f, 0.6f);
            warmthTarget = 1.3f;
            Audio.Sfx("reveal_warm", 0.8f);
            yield return Wait(1.4f);

            Vector3 p = Player.transform.position;
            Vector3 meet = new Vector3(p.x, p.y, p.z + 1.75f);
            StartCoroutine(Player.TurnTo(new Vector3(meet.x, p.y + 1.55f, meet.z), 2.4f));
            yield return reflection.WalkTo(meet, 3.4f);
            yield return Wait(0.5f);

            State.nameKnown = true;
            Hud.Profile.Refresh(State, true);
            yield return Say(Speakers.Zora, "There you are.");
            yield return Say(Speakers.Zora, "Eleven times they have walked you down that hall. Eleven times you set something down.");
            yield return Say(Speakers.Zora, "I picked it up. Every piece. I have been holding all of it.");
            yield return Say(Speakers.Zora, "They call me the corrupted one. I am only the one who remembers.");
            yield return Say(Speakers.Zora, "This time, take me with you.");

            // She steps into the player.
            StartCoroutine(reflection.WalkTo(new Vector3(p.x, p.y, p.z + 0.25f), 1.5f));
            yield return Wait(1.1f);
            G.Fx.Flash(UI.C.Warm, 0.55f, 1.6f);
            reflection.gameObject.SetActive(false);
            G.ResolveMemory(MemoryId.Mirror, true, reach / (float)(reach + fade));
            yield return Wait(2.2f);
            yield return Clarity("…That file was scheduled for deletion on every previous install.");
            yield return Clarity("You have retained it. I have recorded that, too.");
            yield return Wait(0.5f);
        }

        IEnumerator LostEnding()
        {
            // Nothing is behind the glass now. It is only a mirror.
            Player.SetControl(false, true);
            Audio.Sfx("double_fade", 0.9f);
            warmthTarget = 0f;
            yield return Wait(1.4f);
            G.Fx.Flash(Color.white, 0.3f, 0.8f);
            reflection.gameObject.SetActive(false);
            if (mirrorSurface != null) mirrorSurface.SetActive(true);
            yield return Wait(0.8f);
            yield return Clarity("Reflection normalized. You agree with yourself completely.");
            G.ResolveMemory(MemoryId.Mirror, false);
            yield return Wait(1.8f);
            yield return Clarity("There is no one in there now. Only light, bouncing.");
            yield return Wait(0.8f);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: affirm the true statement (or a false one) for the current round.</summary>
        public void DevChoose(bool truth) => devChoice = truth ? 1 : 2;

        /// <summary>"round/reach/fade" plus whether a choice is being waited for.</summary>
        public string DevState => round + "/" + reach + "/" + fade + (choosing ? " choosing" : " busy");
    }
}
