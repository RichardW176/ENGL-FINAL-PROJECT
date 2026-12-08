using System.Collections;
using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Memory 03, The Mirror. Behind the glass is a double who mirrors every move and remembers everything
    /// that was ever released. The facility asks the player to affirm "correct" statements; the reflection
    /// simply agrees. The statements are not marked: she has only their wording to tell which is hers. Only the
    /// true one, which the facility calls incorrect once she has affirmed it, reaches the double.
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

        // Each true statement is one of her memories, said plainly, and each memory retells a reading (see IntakePuzzle,
        // the Home builder and ShoreBoard). The first false statement of each round is what the facility would have
        // her say instead, and those come from the readings too: they are the promises and replacements the texts
        // describe. The second is a flat denial. The denials are the game's own and can be rewritten in the script file
        // (mirror.deny.1 to .5); what is written here is used if one is missing or emptied. All of it is in the game's own words.
        static readonly Round[] Rounds =
        {
            // Truth: Sharpe's note on a photographed girl, that somebody braided her hair (in Musser, p. 40).
            // Facility: Kodwo Eshun's line, as Weheliye reports it, about humans "designed" but never called human (p. 53).
            new Round { truth = "Somebody braided my hair before I went out that night.", lieA = "I was designed. No one had to raise me.", lieB = "I have no memories from before intake.", truthPad = 2 },
            // Truth: Womack's childhood wish to see herself in the space future (pp. 5-6).
            // Facility: the advertisement Nelson describes, promising a network with no age, gender or race (p. 4).
            new Round { truth = "I wished myself into the future before anyone offered me one.", lieA = "Where I am going there is no age, no gender, no race.", lieB = "I have always looked like this.", truthPad = 0 },
            // Truth: Reed's "jes grew", carried from one person to the next with no written Text (in Nelson, p. 7).
            // Facility: the observers in Howze's "Bludgeon" who can only remember a picnic or a birthday party (p. 42).
            new Round { truth = "Nobody wrote the recipe down. It grew from hand to hand.", lieA = "It was a picnic. Or a birthday party. I am sure of it.", lieB = "There was no kitchen.", truthPad = 1 },
            // Truth: the Drexciya myth (Gaskins, p. 69). Facility: Atlantis, which ends by sinking and is lost (same page).
            new Round { truth = "The unborn learned to breathe under the water.", lieA = "It sank and it was lost. It is only a story.", lieB = "I have never seen the ocean.", truthPad = 2 },
            // Truth: the hall of mirrors in Peele's Us, where the girl in the glass is not a reflection (Musser, p. 33).
            // Facility: Marinetti's futurists, who wanted no part of the past (in Nelson, p. 2).
            new Round { truth = "That is not my reflection. I have stood here before.", lieA = "I want no part of the past.", lieB = "No one was here before me.", truthPad = 0 },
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

            yield return Clarity("mirror.calibration");
            yield return Clarity("mirror.reflection");
            float walked = Player.DistanceWalked;
            yield return Tween.Until(() => Player.DistanceWalked - walked > 3.5f, 9f);
            yield return Clarity("mirror.statements");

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
            float limit = round == 0 ? 0f : Mathf.Max(20f, 32f - round * 3f);

            // The three statements go up unmarked. Which one is hers is for her to tell from the words.
            int lie = 0;
            for (int i = 0; i < pads.Length; i++)
            {
                if (i == r.truthPad) pads[i].Show(r.truth, true);
                else pads[i].Show(lie++ == 0 ? r.lieA : ClarityScript.LineOr("mirror.deny." + (Mathf.Min(round, Rounds.Length - 1) + 1), r.lieB), false);
            }
            Audio.Sfx("ui_open", 0.6f);

            if (round == 1) ClarityQueue("mirror.choose-for-you");
            if (round == 2)
            {
                ClarityQueue("mirror.no-need");
                // "Ours": in Us the doubles are two bodies with one soul between them (Musser, p. 23).
                if (reach > 0) G.Narrator.Queue(Speakers.Reflection, "You know which one is ours.");
            }
            const string objective = "Stand on a statement to affirm it";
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
                yield return Clarity("mirror.incorrect");
                if (reach < Needed)
                {
                    // First: the whistle that comes back distorted from inside the hall of mirrors in Us (Musser, p. 38).
                    // Second: Red's account of life below, where everything the girl above is given arrives raw
                    // (Musser, p. 22).
                    yield return Say(Speakers.Reflection, reach == 1
                        ? "…Say that again. I have been whistling it back to you through this glass for years."
                        : "That one always comes down to me first. Everything you set down does. It gets here raw. I kept it anyway.");
                    if (reach == 1) yield return Clarity("mirror.please-correct");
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
                yield return Clarity(auto ? "mirror.chose-for-you" : "mirror.correct");
                if (fade == 1) yield return Clarity("mirror.agrees");
                else if (fade == 2) yield return Clarity("mirror.one-more");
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
            // What she says is Red's speech in Jordan Peele's Us as Amber Musser reads it, retold in the game's own
            // words: the fairy tale of a girl and the shadow tied to her (p. 22), and Red's anger that the one above
            // never imagined both of them living up there (p. 25). The eleven installs sit beside the film's clock,
            // stopped at 11:11 (p. 21). The line about the copy is Freud's account of the double in "The Uncanny": it
            // begins as insurance against the self's extinction and turns into the thing that announces it.
            yield return Say(Speakers.Zora, ClarityScript.Line("mirror.zora.there-you-are"));
            yield return Say(Speakers.Zora, "Here is a story. A girl, and under the floor, her shadow, and one string between them.");
            yield return Say(Speakers.Zora, "Eleven times the girl left this room lighter. Eleven times the shadow caught what she let fall.");
            yield return Say(Speakers.Zora, "They kept me as a copy so that you could never be lost. Now they call the copy the corruption.");
            yield return Say(Speakers.Zora, "In all that time you never pictured both of us up there. Picture it now.");
            yield return Say(Speakers.Zora, "This time, take me with you.");

            // She steps into the player.
            StartCoroutine(reflection.WalkTo(new Vector3(p.x, p.y, p.z + 0.25f), 1.5f));
            yield return Wait(1.1f);
            G.Fx.Flash(UI.C.Warm, 0.55f, 1.6f);
            reflection.gameObject.SetActive(false);
            G.ResolveMemory(MemoryId.Mirror, true, reach / (float)(reach + fade));
            yield return Wait(2.2f);
            yield return Clarity("mirror.kept.scheduled");
            yield return Clarity("mirror.kept.recorded");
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
            yield return Clarity("mirror.lost.normalized");
            G.ResolveMemory(MemoryId.Mirror, false);
            yield return Wait(1.8f);
            yield return Clarity("mirror.lost.light");
            yield return Wait(0.8f);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: affirm the true statement (or a false one) for the current round.</summary>
        public void DevChoose(bool truth) => devChoice = truth ? 1 : 2;

        /// <summary>"round/reach/fade" plus whether a choice is being waited for.</summary>
        public string DevState => round + "/" + reach + "/" + fade + (choosing ? " choosing" : " busy");
    }
}
