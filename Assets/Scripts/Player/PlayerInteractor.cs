using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Finds what the player is looking at, shows the prompt, and performs the interaction.
    /// Also owns the "hand": one carried object at a time, held in front of the camera.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public PlayerController player;
        public Transform holdAnchor;
        public float reach = 3.2f;

        Interactable current;
        float holdTimer;
        bool holdConsumed;
        Vector3 anchorRest;
        Vector2 sway;

        public Carryable Held { get; private set; }
        public Interactable Current => current;

        /// <summary>Level scripts can switch interaction off entirely (cutscenes, focus puzzles).</summary>
        public bool Locked { get; set; }

        void Awake()
        {
            if (holdAnchor != null) anchorRest = holdAnchor.localPosition;
        }

        public void Take(Carryable item)
        {
            Held = item;
            item.AttachTo(holdAnchor);
            if (Game.I != null) Game.I.Audio.Sfx("pickup", 0.8f);
        }

        public void Release(Carryable item)
        {
            if (Held == item) Held = null;
        }

        void Update()
        {
            var game = Game.I;
            if (game == null || player == null) return;

            bool active = game.PlayerActive && !player.InFocus && !Locked;
            Interactable found = active ? Probe() : null;
            if (found != current)
            {
                if (current != null) current.SetHover(false);
                current = found;
                if (current != null) current.SetHover(true);
                holdTimer = 0f;
                holdConsumed = false;
            }

            string prompt = current != null ? current.Prompt(this) : null;
            float hold01 = 0f;

            if (current != null && prompt != null)
            {
                var act = game.Input.Interact;
                if (current.holdSeconds > 0f)
                {
                    if (act.IsPressed() && !holdConsumed)
                    {
                        if (holdTimer <= 0f) game.Audio.Sfx("pad_charge", 0.35f, 1f / Mathf.Max(0.3f, current.holdSeconds));
                        holdTimer += Time.deltaTime;
                        if (holdTimer >= current.holdSeconds)
                        {
                            holdConsumed = true;
                            holdTimer = 0f;
                            current.Interact(this);
                        }
                    }
                    else
                    {
                        if (!act.IsPressed()) holdConsumed = false;
                        holdTimer = Mathf.Max(0f, holdTimer - Time.deltaTime * 2f);
                    }
                    hold01 = holdTimer / current.holdSeconds;
                }
                else if (act.WasPressedThisFrame())
                {
                    current.Interact(this);
                }
            }

            if (active && Held != null && game.Input.Secondary.WasPressedThisFrame()) Held.ReturnHome();

            if (active)
            {
                string glyph = current != null && current.holdSeconds > 0f ? "HOLD " + game.Input.InteractGlyph : game.Input.InteractGlyph;
                if (prompt != null) game.Hud.SetPrompt(glyph, prompt);
                else if (Held != null) game.Hud.SetPrompt(game.Input.SecondaryGlyph, "Put back " + Held.label);
                else game.Hud.ClearPrompt();
                game.Hud.SetReticle(true, current != null && prompt != null, hold01);
            }
            else
            {
                game.Hud.ClearPrompt();
                game.Hud.SetReticle(false);
            }

            UpdateHand();
        }

        Interactable Probe()
        {
            var t = player.cam.transform;
            if (!Physics.SphereCast(t.position, 0.07f, t.forward, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                return null;
            var it = hit.collider.GetComponentInParent<Interactable>();
            if (it == null || hit.distance > it.range || !it.CanInteract(this)) return null;
            return it;
        }

        /// <summary>The carried object trails the view slightly and tucks in when a wall is close.</summary>
        void UpdateHand()
        {
            if (holdAnchor == null) return;
            var game = Game.I;
            float dt = Time.deltaTime;
            Vector2 look = game.PlayerActive ? game.Input.Look.ReadValue<Vector2>() : Vector2.zero;
            if (!game.Input.LookIsPointer) look *= 6f;
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(look * 0.0016f, 0.05f), 1f - Mathf.Exp(-9f * dt));

            float z = anchorRest.z;
            var t = player.cam.transform;
            if (Physics.SphereCast(t.position, 0.12f, t.forward, out var hit, anchorRest.z + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                z = Mathf.Clamp(hit.distance - 0.18f, 0.2f, anchorRest.z);
            Vector3 target = new Vector3(anchorRest.x - sway.x, anchorRest.y - sway.y - 0.012f * Mathf.Sin(Time.time * 1.7f), z);
            holdAnchor.localPosition = Vector3.Lerp(holdAnchor.localPosition, target, 1f - Mathf.Exp(-14f * dt));
        }
    }
}
