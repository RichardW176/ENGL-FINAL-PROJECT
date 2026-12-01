using System;
using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>An object the player can pick up, carry in front of her, put back, or hand to someone.</summary>
    public class Carryable : Interactable
    {
        public string itemId = "";
        public Vector3 heldEuler = new Vector3(10f, -20f, 0f);
        public float heldScale = 0.8f;

        Transform homeParent;
        Vector3 homePosition, homeScale;
        Quaternion homeRotation;
        Collider[] colliders;
        Coroutine routine;

        public bool IsHeld { get; private set; }
        public bool Consumed { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            homeParent = transform.parent;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            homeScale = transform.localScale;
            colliders = GetComponentsInChildren<Collider>();
            verb = "Pick up";
        }

        public override bool CanInteract(PlayerInteractor player) => base.CanInteract(player) && !Consumed && !IsHeld;

        public override string Prompt(PlayerInteractor player) =>
            player.Held != null && player.Held != this ? "Swap for " + label : "Pick up " + label;

        public override void Interact(PlayerInteractor player)
        {
            if (player.Held != null && player.Held != this) player.Held.ReturnHome();
            player.Take(this);
            base.Interact(player);
        }

        void SetColliders(bool on)
        {
            foreach (var c in colliders) if (c != null) c.enabled = on;
        }

        /// <summary>Called by the interactor: fly into the hand.</summary>
        public void AttachTo(Transform anchor)
        {
            IsHeld = true;
            SetHover(false);
            SetColliders(false);
            transform.SetParent(anchor, true);
            Tween.Restart(this, ref routine, MoveLocal(Vector3.zero, Quaternion.Euler(heldEuler), homeScale * heldScale, 0.28f));
        }

        /// <summary>Back to where it was found.</summary>
        public void ReturnHome()
        {
            if (!IsHeld || Consumed) return;
            IsHeld = false;
            transform.SetParent(homeParent, true);
            if (Game.I != null)
            {
                if (Game.I.Interactor != null) Game.I.Interactor.Release(this);
                Game.I.Audio.Sfx("putdown", 0.7f);
            }
            Tween.Restart(this, ref routine, ReturnRoutine());
        }

        IEnumerator ReturnRoutine()
        {
            yield return MoveLocal(homePosition, homeRotation, homeScale, 0.32f);
            SetColliders(true);
        }

        /// <summary>Leave the hand for good: fly to a point (the pot, someone's hands) and vanish.</summary>
        public void Consume(Vector3 worldTarget, Action onArrive = null)
        {
            if (Consumed) return;
            Consumed = true;
            IsHeld = false;
            available = false;
            SetColliders(false);
            if (Game.I != null && Game.I.Interactor != null) Game.I.Interactor.Release(this);
            transform.SetParent(homeParent, true);
            Tween.Restart(this, ref routine, ConsumeRoutine(worldTarget, onArrive));
        }

        IEnumerator ConsumeRoutine(Vector3 target, Action onArrive)
        {
            Vector3 from = transform.position;
            Vector3 scale = transform.localScale;
            Vector3 apex = Vector3.Lerp(from, target, 0.5f) + Vector3.up * 0.35f;
            yield return Tween.Run(0.6f, k =>
            {
                Vector3 a = Vector3.Lerp(from, apex, k), b = Vector3.Lerp(apex, target, k);
                transform.position = Vector3.Lerp(a, b, k);
                transform.localScale = scale * Mathf.Lerp(1f, 0.25f, k * k);
            }, Ease.InOutCubic);
            onArrive?.Invoke();
            gameObject.SetActive(false);
        }

        /// <summary>Removed where it stands (the facility deletes an "unreferenced" item).</summary>
        public void Dissolve()
        {
            if (Consumed) return;
            Consumed = true;
            available = false;
            SetColliders(false);
            if (IsHeld && Game.I != null && Game.I.Interactor != null) Game.I.Interactor.Release(this);
            IsHeld = false;
            Tween.Restart(this, ref routine, DissolveRoutine());
        }

        IEnumerator DissolveRoutine()
        {
            Vector3 scale = transform.localScale;
            yield return Tween.Run(0.5f, k => transform.localScale = scale * (1f - k), Ease.InCubic);
            gameObject.SetActive(false);
        }

        IEnumerator MoveLocal(Vector3 position, Quaternion rotation, Vector3 scale, float duration)
        {
            Vector3 p0 = transform.localPosition, s0 = transform.localScale;
            Quaternion r0 = transform.localRotation;
            yield return Tween.Run(duration, k =>
            {
                transform.localPosition = Vector3.Lerp(p0, position, k);
                transform.localRotation = Quaternion.Slerp(r0, rotation, k);
                transform.localScale = Vector3.Lerp(s0, scale, k);
            }, Ease.OutCubic);
        }
    }
}
