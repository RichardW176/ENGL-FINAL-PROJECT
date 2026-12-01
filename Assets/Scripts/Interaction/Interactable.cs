using System;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Something the player can look at and use. Needs a collider on this object or a child.
    /// Level scripts usually just assign <see cref="onInteract"/>; richer objects subclass it.
    /// </summary>
    public class Interactable : MonoBehaviour
    {
        [Tooltip("Shown after the key glyph, e.g. \"Use\" + \"console\".")]
        public string verb = "Use";
        public string label = "";
        public float range = 2.7f;
        [Tooltip("Above zero, the player must hold the key this long.")]
        public float holdSeconds = 0f;
        public bool available = true;
        [Tooltip("Optional: scales up slightly while looked at.")]
        public Transform hoverPop;

        public Action<PlayerInteractor> onInteract;

        Vector3 popBase = Vector3.one;
        float pop;
        bool hovered;

        public bool Hovered => hovered;

        protected virtual void Awake()
        {
            if (hoverPop != null) popBase = hoverPop.localScale;
        }

        public virtual bool CanInteract(PlayerInteractor player) => available && isActiveAndEnabled;

        /// <summary>Text after the key glyph. Return null to show no prompt at all.</summary>
        public virtual string Prompt(PlayerInteractor player) => string.IsNullOrEmpty(label) ? verb : verb + " " + label;

        public virtual void Interact(PlayerInteractor player) => onInteract?.Invoke(player);

        public virtual void SetHover(bool on) => hovered = on;

        protected virtual void Update()
        {
            if (hoverPop == null) return;
            float target = hovered ? 1f : 0f;
            if (Mathf.Approximately(pop, target)) return;
            pop = Mathf.MoveTowards(pop, target, Time.deltaTime * 7f);
            hoverPop.localScale = popBase * (1f + 0.07f * Ease.OutCubic(pop));
        }
    }
}
