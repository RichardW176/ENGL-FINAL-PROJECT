using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Her body, and what the facility does to it. Each lost memory applies one "correction":
    /// hair replaced with the default, warmth drained, hue shifted toward the facility's neutral, eyes standardized.
    /// Used by the player's own body (seen in mirrors), the profile portrait, and the double.
    /// </summary>
    public class AvatarAppearance : MonoBehaviour
    {
        /// <summary>Avatars that follow the player's state (her body, her portrait).</summary>
        public static readonly List<AvatarAppearance> Tracking = new List<AvatarAppearance>();

        static readonly int DesatId = Shader.PropertyToID("_Desat");
        static readonly int ShiftId = Shader.PropertyToID("_Shift");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        [Tooltip("Follows the player's game state. Off for the double, which the mirror level drives itself.")]
        public bool tracksPlayer = true;

        [Header("Parts")]
        public Transform hairNatural;
        public Transform hairStandard;
        public Transform headPivot;
        public Transform torso;
        public Renderer[] skin;
        public Renderer[] eyes;
        public Renderer[] all;

        [Header("Eyes")]
        public Color eyeColor = new Color(1f, 0.72f, 0.3f);
        public Color eyeStandard = new Color(0.72f, 0.95f, 0.93f);

        Appearance current;
        float hair, desat, shift, eye, flash;          // animated 0..1
        float hairT, desatT, shiftT, eyeT;              // targets
        Vector3 hairNaturalScale = Vector3.one, hairStandardScale = Vector3.one, torsoScale = Vector3.one;
        MaterialPropertyBlock block;
        bool initialized;
        float breath;

        public Appearance Current => current;

        void Awake() => Init();

        void Init()
        {
            if (initialized) return;
            initialized = true;
            block = new MaterialPropertyBlock();
            if (hairNatural != null) hairNaturalScale = hairNatural.localScale;
            if (hairStandard != null) hairStandardScale = hairStandard.localScale;
            if (torso != null) torsoScale = torso.localScale;
            breath = Random.value * 10f;
            Paint();
        }

        void OnEnable()
        {
            if (tracksPlayer && !Tracking.Contains(this)) Tracking.Add(this);
            if (tracksPlayer && Game.I != null) Apply(Game.I.State.Appearance, false);
        }

        void OnDisable() => Tracking.Remove(this);

        public void Apply(Appearance look, bool animate)
        {
            Init();
            bool changed = !look.Equals(current);
            current = look;
            hairT = look.hairStandardized ? 1f : 0f;
            desatT = look.toneNeutralized ? 1f : 0f;
            shiftT = look.hueCorrected ? 1f : 0f;
            eyeT = look.eyesStandardized ? 1f : 0f;
            if (!animate)
            {
                hair = hairT; desat = desatT; shift = shiftT; eye = eyeT;
                Paint();
            }
            else if (changed && isActiveAndEnabled)
            {
                StartCoroutine(FlashRoutine());
            }
        }

        IEnumerator FlashRoutine()
        {
            yield return Tween.Run(0.9f, k => flash = Mathf.Sin(k * Mathf.PI), null, true);
            flash = 0f;
            Paint();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool dirty = flash > 0f;
            dirty |= Step(ref hair, hairT, dt * 1.6f);
            dirty |= Step(ref desat, desatT, dt * 0.8f);
            dirty |= Step(ref shift, shiftT, dt * 0.8f);
            dirty |= Step(ref eye, eyeT, dt * 1.2f);
            if (dirty) Paint();

            if (torso != null)
            {
                breath += dt;
                float b = Mathf.Sin(breath * 1.5f) * 0.012f;
                torso.localScale = new Vector3(torsoScale.x * (1f + b * 0.5f), torsoScale.y, torsoScale.z * (1f + b));
            }
        }

        static bool Step(ref float value, float target, float delta)
        {
            if (Mathf.Approximately(value, target)) return false;
            value = Mathf.MoveTowards(value, target, delta);
            return true;
        }

        void Paint()
        {
            if (block == null) return;
            // Hair swaps by scale: the natural hair sinks away as the standard cap closes over it.
            float h = Ease.InOutCubic(hair);
            if (hairNatural != null)
            {
                hairNatural.localScale = hairNaturalScale * Mathf.Max(0.0001f, 1f - h);
                hairNatural.gameObject.SetActive(h < 0.999f);
            }
            if (hairStandard != null)
            {
                hairStandard.localScale = hairStandardScale * Mathf.Max(0.0001f, h);
                hairStandard.gameObject.SetActive(h > 0.001f);
            }

            if (skin != null)
                foreach (var r in skin)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetFloat(DesatId, desat);
                    block.SetFloat(ShiftId, shift);
                    block.SetFloat(FlashId, flash);
                    r.SetPropertyBlock(block);
                }

            if (eyes != null)
            {
                Color c = Color.Lerp(eyeColor, eyeStandard, eye);
                foreach (var r in eyes)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, c);
                    block.SetFloat(GlowId, Mathf.Lerp(2.2f, 0.9f, eye));
                    r.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Fade the whole figure toward transparent grey (the double being erased). 0 = present, 1 = gone.</summary>
        public void SetFlashAll(float amount)
        {
            if (all == null) return;
            Init();
            foreach (var r in all)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FlashId, amount);
                r.SetPropertyBlock(block);
            }
        }
    }
}
