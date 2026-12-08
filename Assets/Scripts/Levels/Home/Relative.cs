using System.Collections;
using TMPro;
using UnityEngine;

namespace CleanInstall
{
    public enum RelativeState { Waiting, Satisfied, Corrected, Faded }

    /// <summary>
    /// A family member in the kitchen memory: a figure of light who named one ingredient of the recipe.
    /// Give them the right ingredient and they stay. Give them the wrong one and the facility "corrects" them
    /// into a grey stand-in who agrees with the record.
    /// </summary>
    public class Relative : Interactable
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AliveId = Shader.PropertyToID("_Alive");
        static readonly int SolidId = Shader.PropertyToID("_Solid");
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int CoreId = Shader.PropertyToID("_Core");

        [Header("Who")]
        public string displayName = "";
        [Tooltip("grandma, mama, vee, ray or junie")]
        public string speakerId = "";
        public string ingredientId = "";
        public Color color = new Color(1f, 0.72f, 0.36f);

        [Header("Lines")]
        [Tooltip("The part of what they say that retells a reading. The cooking cue that ends it, and their two other lines, are in the script file: home.family.<speakerId>.cue, .thanks and .lost.")]
        [TextArea] public string clue = "";

        [Header("Parts")]
        public Renderer[] body;
        public Light glow;
        public WorldLabel nameLabel;
        public Transform hands;

        public HomeLevel level;

        public RelativeState State { get; private set; } = RelativeState.Waiting;
        public bool Heard { get; private set; }

        MaterialPropertyBlock block;
        float alive = 1f, solid, fade = 0.5f, core = 0.14f, lightLevel = 0.5f;
        float aliveT = 1f, solidT, fadeT = 0.5f, coreT = 0.14f, lightT = 0.5f;
        float phase, flicker;
        Vector3 home;
        string correctedLine = "";

        public Speaker Speaker => speakerId switch
        {
            "grandma" => Speakers.Grandma,
            "mama" => Speakers.Mama,
            "vee" => Speakers.Vee,
            "ray" => Speakers.Ray,
            _ => Speakers.Junie,
        };

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            home = transform.localPosition;
            phase = Random.value * 10f;
            verb = "Listen to";
            label = displayName;
            if (nameLabel != null)
            {
                nameLabel.text.text = displayName;
                nameLabel.text.color = Color.Lerp(Color.white, color, 0.55f);
                nameLabel.Visibility = 0f;
            }
            Paint();
        }

        public override string Prompt(PlayerInteractor player)
        {
            var item = player.Held as Ingredient;
            if (item != null && State == RelativeState.Waiting)
            {
                holdSeconds = 0.75f;
                return "Give " + item.label + " to " + displayName;
            }
            holdSeconds = 0f;
            return State == RelativeState.Corrected ? "Listen" : "Listen to " + displayName;
        }

        public override void Interact(PlayerInteractor player)
        {
            if (level == null) return;
            var item = player.Held as Ingredient;
            if (item != null && State == RelativeState.Waiting) level.Give(this, item);
            else level.Listen(this);
        }

        /// <summary>They have spoken at least once: their name appears and they come forward a little.</summary>
        public void MarkHeard()
        {
            if (Heard) return;
            Heard = true;
            if (State == RelativeState.Waiting)
            {
                fadeT = 0.85f;
                lightT = 0.9f;
            }
            if (nameLabel != null) nameLabel.Visibility = 1f;
        }

        string Script(string part) => ClarityScript.Line("home.family." + speakerId + "." + part);

        /// <summary>What they say when she comes near: the passage they retell, then the cue for their ingredient.</summary>
        public string Clue
        {
            get
            {
                string cue = Script("cue").Trim();
                return cue.Length == 0 ? clue : clue + " " + cue;
            }
        }

        /// <summary>What they say when she brings them their own ingredient.</summary>
        public string Thanks => Script("thanks");

        /// <summary>What they say when their word has been given to someone else and taken from them.</summary>
        public string LostWord => Script("lost");

        public string CurrentLine => State switch
        {
            RelativeState.Satisfied => Thanks,
            RelativeState.Corrected => correctedLine,
            RelativeState.Faded => LostWord,
            _ => Clue,
        };

        public Speaker CurrentSpeaker => State == RelativeState.Corrected ? Speakers.Generic : Speaker;

        public void Satisfy()
        {
            State = RelativeState.Satisfied;
            MarkHeard();
            fadeT = 1.25f;
            coreT = 0.3f;
            lightT = 1.8f;
            StartCoroutine(Pop());
        }

        /// <summary>The facility overwrites them: grey, flat, agreeing with whatever was handed over.</summary>
        public void Correct(string wrongItemSpoken)
        {
            State = RelativeState.Corrected;
            // A replaced memory that cannot be argued with: the trained observers in Howze's "Bludgeon" (p. 42) who
            // come away remembering a picnic and will not be told otherwise.
            correctedLine = wrongItemSpoken + ". Yes. That is what I always said. Nobody could tell me otherwise.";
            aliveT = 0f;
            solidT = 1f;
            fadeT = 0.9f;
            coreT = 0.1f;
            lightT = 0.25f;
            if (nameLabel != null)
            {
                nameLabel.text.text = "RELATIVE (GENERIC)";
                nameLabel.text.font = UI.Font(FontKind.Mono);
                nameLabel.text.fontSize *= 0.7f;
                nameLabel.text.characterSpacing = 8f;
                nameLabel.text.color = UI.C.Mist;
                nameLabel.Visibility = 1f;
            }
            label = "the relative";
        }

        /// <summary>Their word is gone, and they go with it.</summary>
        public void Fade()
        {
            State = RelativeState.Faded;
            fadeT = 0.16f;
            lightT = 0.08f;
            flicker = 1f;
            if (nameLabel != null) nameLabel.text.color = nameLabel.text.color.A(0.5f);
        }

        /// <summary>Dissolve entirely (the memory is being cleaned).</summary>
        public void Vanish(float seconds)
        {
            available = false;
            StartCoroutine(VanishRoutine(seconds));
        }

        IEnumerator VanishRoutine(float seconds)
        {
            float f0 = fade, l0 = lightLevel;
            if (nameLabel != null) nameLabel.Visibility = 0f;
            yield return Tween.Run(seconds, k =>
            {
                fade = fadeT = Mathf.Lerp(f0, 0f, k);
                lightLevel = lightT = Mathf.Lerp(l0, 0f, k);
                Paint();
            });
        }

        IEnumerator Pop()
        {
            Vector3 s = transform.localScale;
            yield return Tween.Run(0.6f, k => transform.localScale = s * (1f + 0.06f * Mathf.Sin(k * Mathf.PI)), Ease.OutCubic);
            transform.localScale = s;
        }

        protected override void Update()
        {
            base.Update();
            float dt = Time.deltaTime;
            alive = Mathf.MoveTowards(alive, aliveT, dt * 1.6f);
            solid = Mathf.MoveTowards(solid, solidT, dt * 1.6f);
            fade = Mathf.MoveTowards(fade, fadeT, dt * 0.9f);
            core = Mathf.MoveTowards(core, coreT, dt * 0.5f);
            lightLevel = Mathf.MoveTowards(lightLevel, lightT, dt * 1.2f);

            // They breathe and sway a little; a corrected stand-in does not.
            phase += dt;
            float life = alive * (State == RelativeState.Faded ? 0.3f : 1f);
            transform.localPosition = home + new Vector3(Mathf.Sin(phase * 0.7f) * 0.012f, Mathf.Sin(phase * 1.3f) * 0.014f, 0f) * life;
            Paint();
            if (nameLabel != null) nameLabel.Emphasis = Hovered ? 1f : 0f;
        }

        void Paint()
        {
            if (block == null) return;
            float f = fade;
            if (flicker > 0f) f *= 0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 9f, phase);
            if (Hovered && State != RelativeState.Faded) f *= 1.15f;
            if (body != null)
                foreach (var r in body)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(ColorId, color);
                    block.SetFloat(AliveId, alive);
                    block.SetFloat(SolidId, solid);
                    block.SetFloat(FadeId, f);
                    block.SetFloat(CoreId, core);
                    r.SetPropertyBlock(block);
                }
            if (glow != null)
            {
                glow.color = Color.Lerp(new Color(0.8f, 0.86f, 0.9f), color, alive);
                glow.intensity = lightLevel * (flicker > 0f ? 0.5f + 0.5f * Mathf.PerlinNoise(Time.time * 9f, phase) : 1f);
            }
        }
    }
}
