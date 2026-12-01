using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Memory 02, The Shore. An ocean she has never seen, and a sentence someone wrote in the sand.
    /// The tide takes the words the record does not want; she puts them back.
    /// </summary>
    public class ShoreLevel : LevelBase
    {
        const int KeepThreshold = 3;
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Header("Shore")]
        public Interactable writing;
        public Transform writingPoint;
        public Transform boardView;
        public ShoreBoard board;
        public Renderer water;
        [Tooltip("The lights under the water. They brighten as lines are held.")]
        public Renderer[] deepLights;
        public Light deepGlow;
        public Light sun;

        MaterialPropertyBlock block;
        float glow, glowTarget = 0.12f;
        Color deepColor = new Color(0.35f, 0.85f, 1f);

        public override void Prepare(Stage stage)
        {
            base.Prepare(stage);
            block = new MaterialPropertyBlock();
            Audio.Music("mus_shore", 3f, 0.9f);
            Audio.Ambience("amb_ocean", 3f, 0.9f);
            writing.available = false;
            PaintGlow(0.12f);
        }

        public override IEnumerator Run(Stage stage)
        {
            Player.SetControl(false, true);
            yield return MemoryCard(MemoryId.Shore);
            Player.SetControl(true, true);

            bool used = false;
            writing.available = true;
            writing.onInteract = _ => used = true;
            Hud.SetObjective("Walk to the water");
            var talk = StartCoroutine(ApproachTalk());
            yield return Tween.Until(() => used);
            StopCoroutine(talk);
            G.Narrator.Clear();
            writing.available = false;
            Hud.SetObjective(null);

            // Kneel to the writing.
            G.Interactor.Locked = true;
            G.UiMode = true;
            G.Narrator.AllowSkip = false;
            Hud.SetVisible(false);
            yield return Player.EnterFocus(boardView, 46f, 1.4f);
            G.Narrator.Queue(Speakers.Clarity, "Someone wrote in the sand. The tide will smooth it over. Just watch.");
            Hud.SetVisible(true);
            Hud.SetObjective("Put the words back before the tide returns");
            board.onLineResolved = OnLine;
            yield return board.Play();
            Hud.SetObjective(null);
            G.UiMode = false;
            G.Narrator.AllowSkip = true;
            yield return Player.ExitFocus(1.2f);
            Player.SetControl(false, true);
            yield return G.Narrator.WaitUntilQuiet();

            bool kept = board.Held >= KeepThreshold;
            if (kept) yield return KeptEnding();
            else yield return LostEnding();
            G.GoTo(Stage.HallToMirror, Color.white, 1.6f);
        }

        IEnumerator ApproachTalk()
        {
            yield return Clarity("You see? Nothing here. Sand, water. Nobody's memory.");
            yield return Tween.Until(() => Near(writingPoint, 7f));
            yield return G.Narrator.WaitUntilQuiet();
            yield return Say(Speakers.Water, "…you came back.");
            yield return Clarity("That isn't anyone. That is noise in the file.");
            Hud.SetObjective("Read what is written in the sand");
        }

        void OnLine(int index, bool held)
        {
            if (held)
            {
                // Each line she holds lets a little more of the sound through, and the lights below answer.
                glowTarget = 0.12f + 0.22f * board.Held;
                Audio.Layer("mus_shore_clear", 0.22f * board.Held, 3f, true);
                if (index == 0) G.Narrator.Queue(Speakers.Clarity, "I can suggest replacements, if the gaps bother you.");
            }
        }

        void Update()
        {
            if (Mathf.Approximately(glow, glowTarget)) return;
            glow = Mathf.MoveTowards(glow, glowTarget, Time.deltaTime * 0.25f);
            PaintGlow(glow);
        }

        void PaintGlow(float amount)
        {
            glow = amount;
            if (block == null) block = new MaterialPropertyBlock();
            if (water != null)
            {
                water.GetPropertyBlock(block);
                block.SetFloat(GlowId, amount);
                water.SetPropertyBlock(block);
            }
            if (deepLights != null)
                foreach (var r in deepLights)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(EmissionId, deepColor * (amount * 6f));
                    r.SetPropertyBlock(block);
                }
            if (deepGlow != null) deepGlow.intensity = amount * 9f;
        }

        IEnumerator KeptEnding()
        {
            // The water lights from underneath. They are still down there.
            Audio.Sfx("reveal_warm", 0.8f);
            Audio.Layer("mus_shore_clear", 1f, 4f, true);
            glowTarget = 1.25f;
            yield return Player.TurnTo(water.transform.position + new Vector3(0f, 0.3f, -10f), 2.6f);
            yield return Wait(1.2f);
            yield return Say(Speakers.Water, "They wrote us down as cargo. We wrote ourselves down as a country.");
            yield return Say(Speakers.Water, "Carry it. It was always yours.");
            yield return Wait(0.8f);
            yield return Clarity("…That file has no source.");
            G.ResolveMemory(MemoryId.Shore, true, board.Held / (float)board.Total);
            yield return Wait(1.6f);
            yield return Clarity("You are retaining something I cannot verify. That is noted.");
            yield return Wait(0.6f);
        }

        IEnumerator LostEnding()
        {
            // The tide has it. The beach is flattened into nowhere.
            Audio.Music(null, 3f);
            Audio.Layer(null, 0f, 2f);
            glowTarget = 0f;
            G.Post.SetBleach(1f, 5f);
            if (Atmosphere.Current != null) Atmosphere.Current.FadeTint(new Color(0.62f, 0.64f, 0.7f), 4f);   // and the dusk out of the mist
            if (sun != null) StartCoroutine(Tween.Run(4f, k => sun.intensity = Mathf.Lerp(sun.intensity, 0.1f, k)));
            yield return Wait(3.4f);
            yield return Clarity("There. Smooth sand. No one was ever here.");
            G.ResolveMemory(MemoryId.Shore, false);
            yield return Wait(1.4f);
            yield return Clarity("Doesn't that feel roomier?");
            yield return Wait(0.6f);
        }

        // ------------------------------------------------------------------ development
        public void DevUse() => writing.Interact(G.Interactor);
        public void DevResolveLine(bool hold) => board.DevResolve(hold);
    }
}
