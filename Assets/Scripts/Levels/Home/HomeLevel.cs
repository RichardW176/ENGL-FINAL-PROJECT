using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Memory 01, Home. A kitchen full of family voices. Each relative named one ingredient of the recipe;
    /// the facility has redacted the names. Carry each ingredient to the one who named it. A wrong match is
    /// "corrected": the relative is overwritten to agree with the record, and the one whose word it was fades.
    /// </summary>
    public class HomeLevel : LevelBase
    {
        const int KeepThreshold = 3;

        [Header("Home")]
        public Relative[] relatives;
        public Ingredient[] ingredients;
        public Transform pot;
        public ParticleSystem steam;
        public Light potLight;
        public Light[] warmLights;
        public Renderer simmer;

        int heard, matched, wrong;
        bool namesRemarked, pickupRemarked, matching, finished;
        float[] warmBase;

        public override void Prepare(Stage stage)
        {
            base.Prepare(stage);
            foreach (var r in relatives) r.level = this;
            foreach (var i in ingredients) i.onInteract = _ => OnPickup();
            warmBase = new float[warmLights.Length];
            for (int i = 0; i < warmLights.Length; i++) warmBase[i] = warmLights[i].intensity;
            if (steam != null)
            {
                var emission = steam.emission;
                emission.rateOverTime = 3f;
            }
        }

        public override IEnumerator Run(Stage stage)
        {
            Player.SetControl(false, true);
            yield return MemoryCard(MemoryId.Home);
            Player.SetControl(true, true);
            yield return Clarity("Here we are. Please don't touch anything.");
            yield return Clarity("I'm matching each item to a standard record. Anything that doesn't match gets corrected.");
            if (!matching) Hud.SetObjective("Listen to your family", heard + " / " + relatives.Length);

            while (!finished) yield return null;
            yield return Wait(1.2f);
            yield return G.Narrator.WaitUntilQuiet();

            int intact = matched;
            bool kept = intact >= KeepThreshold;
            if (kept) yield return KeptEnding(intact);
            else yield return LostEnding();
            G.GoTo(Stage.HallToShore, Color.white, 1.6f);
        }

        void Update()
        {
            if (finished || G == null || !G.PlayerActive || Player == null) return;
            // Walking up to someone who has not spoken yet is enough to hear them.
            if (G.Narrator.Busy) return;
            foreach (var r in relatives)
            {
                if (r.Heard || r.State != RelativeState.Waiting) continue;
                Vector3 d = r.transform.position - Player.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < 2.1f * 2.1f)
                {
                    Listen(r);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ events from the room
        public void Listen(Relative r)
        {
            if (finished) return;
            bool first = !r.Heard;
            r.MarkHeard();
            G.Narrator.Queue(r.CurrentSpeaker, r.CurrentLine);
            if (!first) return;
            heard++;
            if (!matching) Hud.SetObjective("Listen to your family", heard + " / " + relatives.Length);
            if (!namesRemarked)
            {
                namesRemarked = true;
                G.Narrator.Queue(Speakers.Clarity, "Those names aren't in my records. I've removed them for your comfort.");
            }
            if (heard >= relatives.Length && !matching) BeginMatching();
        }

        void OnPickup()
        {
            if (finished) return;
            if (!matching) BeginMatching();
            if (pickupRemarked) return;
            pickupRemarked = true;
            G.Narrator.Queue(Speakers.Clarity, "Please put that down. Unlisted substances can't be matched.");
            G.Narrator.Queue(Speakers.Clarity, "If you insist on matching them yourself: one wrong match, and I correct the record.");
        }

        void BeginMatching()
        {
            matching = true;
            UpdateObjective();
        }

        void UpdateObjective()
        {
            Hud.SetObjective("Bring each ingredient to the one who named it", matched + " / " + relatives.Length);
        }

        public void Give(Relative r, Ingredient item)
        {
            if (finished || r.State != RelativeState.Waiting || item.Consumed) return;
            if (!matching) BeginMatching();
            Vector3 target = r.hands != null ? r.hands.position : r.transform.position + Vector3.up * 1.1f;
            Audio.Sfx("give", 0.8f);

            if (item.itemId == r.ingredientId)
            {
                matched++;
                item.Consume(target, () => StartCoroutine(IntoPot(target)));
                r.Satisfy();
                Audio.Sfx("match_correct", 0.9f);
                G.Narrator.Clear();
                G.Narrator.Queue(r.Speaker, r.thanks);
                Stir(matched);
            }
            else
            {
                wrong++;
                item.Consume(target);
                G.Narrator.Clear();
                Audio.Sfx("correction", 0.9f);
                G.Post.Glitch(0.6f, 0.5f);
                G.Fx.Flash(UI.C.Teal, 0.12f, 0.5f);
                G.Narrator.Queue(Speakers.Clarity, "Mismatch. Correcting the record.");
                r.Correct(item.spokenName);
                G.Narrator.Queue(Speakers.Generic, r.CurrentLine);

                // The one whose word it really was loses it.
                foreach (var owner in relatives)
                {
                    if (owner == r || owner.ingredientId != item.itemId || owner.State != RelativeState.Waiting) continue;
                    owner.MarkHeard();
                    owner.Fade();
                    G.Narrator.Queue(owner.Speaker, owner.lostWord);
                }
                // And the corrected relative's own ingredient no longer refers to anyone.
                foreach (var orphan in ingredients)
                {
                    if (orphan.itemId != r.ingredientId || orphan.Consumed) continue;
                    orphan.Dissolve();
                    Audio.SfxAt("fragment_delete", orphan.transform.position, 0.7f);
                }
                if (wrong == 1) G.Narrator.Queue(Speakers.Clarity, "Two entries resolved. Isn't that tidier?");
            }

            UpdateObjective();
            CheckFinished();
        }

        IEnumerator IntoPot(Vector3 from)
        {
            // A spark of the relative's light travels to the pot.
            if (pot == null) yield break;
            Audio.SfxAt("word_place", pot.position, 0.6f);
            if (potLight != null)
            {
                float baseIntensity = potLight.intensity;
                yield return Tween.Run(0.7f, k => potLight.intensity = baseIntensity + 2.5f * Mathf.Sin(k * Mathf.PI));
                potLight.intensity = baseIntensity + 0.35f;
            }
        }

        void Stir(int count)
        {
            if (steam == null) return;
            var emission = steam.emission;
            emission.rateOverTime = 3f + count * 4f;
        }

        void CheckFinished()
        {
            foreach (var r in relatives) if (r.State == RelativeState.Waiting) return;
            finished = true;
            Hud.SetObjective(null);
            G.Interactor.Locked = true;
            if (G.Interactor.Held != null) G.Interactor.Held.ReturnHome();
        }

        // ------------------------------------------------------------------ endings
        IEnumerator KeptEnding(int intact)
        {
            // The pot comes together: the room warms, everyone still here brightens.
            Audio.Sfx("reveal_warm", 0.9f);
            G.Post.SetWarm(1f, 3f);
            for (int i = 0; i < warmLights.Length; i++) StartCoroutine(Brighten(warmLights[i], warmBase[i] * 1.5f, 3f));
            Stir(8);
            yield return Wait(1.6f);

            Relative caller = null;
            foreach (var r in relatives)
            {
                if (r.State != RelativeState.Satisfied) continue;
                if (r.speakerId == "grandma") { caller = r; break; }
                if (caller == null) caller = r;
            }
            if (caller != null)
            {
                if (caller.speakerId == "grandma") yield return Say(caller.Speaker, "Mm. That's it. That's the one.");
                yield return Say(caller.Speaker, "Come taste this, " + Story.Name + ".");
            }
            // Someone has said her name. The facility has no field for it.
            State.nameKnown = true;
            Hud.Profile.Refresh(State, true);
            Hud.Toast(ToastKind.Warning, "UNAUTHORIZED ENTRY", "Name field  ·  “" + Story.Name + "”", 6f);
            Audio.Sfx("ui_deny", 0.6f);
            yield return Wait(1.4f);
            yield return Clarity("…That name is not in your file.");
            G.ResolveMemory(MemoryId.Home, true, intact / (float)relatives.Length);
            yield return Wait(1.5f);
            yield return Clarity("You've chosen to retain a corrupted memory. That's permitted. It is also recorded.");
            if (intact < relatives.Length) yield return Clarity("It's damaged, at least. Some of them won't be speaking again.");
            yield return Wait(0.6f);
        }

        IEnumerator LostEnding()
        {
            // The voices cut out mid-sentence and the kitchen bleaches away.
            Audio.Music(null, 2.5f);
            foreach (var r in relatives)
            {
                if (r.State == RelativeState.Satisfied)
                {
                    G.Narrator.Queue(r.Speaker, "Come taste th—", 0.5f);
                    break;
                }
            }
            G.Post.SetBleach(1f, 4.5f);
            if (Atmosphere.Current != null) Atmosphere.Current.FadeTint(new Color(0.5f, 0.55f, 0.62f), 3.5f);   // the gold goes out of the air
            foreach (var r in relatives) r.Vanish(Random.Range(1.2f, 3.2f));
            for (int i = 0; i < warmLights.Length; i++) StartCoroutine(Brighten(warmLights[i], 0f, 3.5f));
            if (steam != null) steam.Stop();
            yield return Wait(3.2f);
            G.Narrator.Clear();
            yield return Clarity("There. A standard nutrition memory. Balanced. Quiet.");
            G.ResolveMemory(MemoryId.Home, false);
            yield return Wait(1.2f);
            yield return Clarity("Nobody in it to miss.");
            yield return Wait(0.8f);
        }

        static IEnumerator Brighten(Light l, float to, float seconds)
        {
            if (l == null) yield break;
            float from = l.intensity;
            yield return Tween.Run(seconds, k => l.intensity = Mathf.Lerp(from, to, k), Ease.Smooth);
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: resolve every pairing, with the given number of wrong matches.</summary>
        public void DevFinish(int mistakes)
        {
            if (finished) return;
            foreach (var r in relatives) r.MarkHeard();
            int made = 0;
            foreach (var r in relatives)
            {
                if (r.State != RelativeState.Waiting) continue;
                Ingredient right = null, other = null;
                foreach (var i in ingredients)
                {
                    if (i.Consumed) continue;
                    if (i.itemId == r.ingredientId) right = i;
                    else if (other == null) other = i;
                }
                if (made < mistakes && other != null) { made++; Give(r, other); }
                else if (right != null) Give(r, right);
            }
        }
    }
}
