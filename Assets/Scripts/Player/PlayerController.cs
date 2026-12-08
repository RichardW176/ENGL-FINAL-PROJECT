using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// First-person body: walking, looking, a light head bob with footsteps, and a "focus" mode in which the
    /// camera glides to a fixed viewpoint (a console, the writing in the sand) and hands the cursor back.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera cam;
        public Transform head;
        public Transform holdAnchor;
        public float walkSpeed = 2.7f;
        public float sprintSpeed = 4.2f;
        public float eyeHeight = 1.62f;

        [Tooltip("hard, wood or sand: picks the footstep set.")]
        public string surface = "hard";

        CharacterController cc;
        float yaw, pitch, verticalVelocity, bobPhase, bobAmount, lastStepSign = 1f, speed01;
        Vector3 planarVelocity;
        bool moveEnabled = true, lookEnabled = true;

        // focus
        Transform focusView;
        float focusBlend, focusFov = 50f;
        Coroutine focusRoutine;

        // scripted turn
        Coroutine turnRoutine;

        // scripted look: the camera is turned to a point and held on it
        bool lookHeld;
        Vector3 lookPoint;
        float lookTime = 0.4f, lookYawVelocity, lookPitchVelocity;

        // scripted walk
        bool walking;
        Vector3 walkPoint;
        float walkPace = 1f;

        public bool InFocus => focusView != null;
        /// <summary>True while a level script is holding the camera on something.</summary>
        public bool LookHeld => lookHeld;
        public float FocusBlend => focusBlend;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector3 EyePosition => head.position;
        public float Speed01 => speed01;
        /// <summary>Where she is in her stride, in radians. A footstep sounds each time it passes a multiple of π.</summary>
        public float StridePhase => bobPhase;
        /// <summary>How she is moving across the floor, in world space.</summary>
        public Vector3 Velocity => planarVelocity;
        public float DistanceWalked { get; private set; }
        public float AngleLooked { get; private set; }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
            if (head != null) head.localPosition = new Vector3(0f, eyeHeight, 0f);
        }

        void OnEnable()
        {
            if (Game.I != null) Game.I.Settings.Changed += ApplySettings;
            ApplySettings();
        }

        void OnDisable()
        {
            if (Game.I != null && Game.I.Settings != null) Game.I.Settings.Changed -= ApplySettings;
        }

        void ApplySettings()
        {
            if (cam != null && Game.I != null && !InFocus) cam.fieldOfView = Game.I.Settings.fieldOfView;
        }

        /// <summary>Level scripts gate movement and looking separately (waking up: look first, then walk).</summary>
        public void SetControl(bool move, bool look)
        {
            moveEnabled = move;
            lookEnabled = look;
            if (!move) planarVelocity = Vector3.zero;
        }

        public void Teleport(Vector3 position, float yawDegrees, float pitchDegrees = 0f)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            cc.enabled = true;
            yaw = yawDegrees;
            pitch = pitchDegrees;
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
            walking = false;
            ReleaseLook();
            ApplyLook();
        }

        public void Teleport(Transform point)
        {
            Teleport(point.position, point.eulerAngles.y);
        }

        void Update()
        {
            var game = Game.I;
            if (game == null) return;
            bool active = game.PlayerActive && !InFocus;
            float dt = Time.deltaTime;

            if (lookHeld) HoldLook(dt);
            else if (active && lookEnabled && turnRoutine == null) Look(game, dt);
            Move(game, active && moveEnabled, dt);
            Bob(game, dt);
            ApplyLook();
            ApplyCamera(game);
        }

        void Look(Game game, float dt)
        {
            Vector2 v = game.Input.Look.ReadValue<Vector2>();
            if (v.sqrMagnitude <= 0f) return;
            float dx, dy;
            if (game.Input.LookIsPointer)
            {
                if (Cursor.lockState != CursorLockMode.Locked) return;
                float k = game.Settings.MouseDegreesPerPixel;
                dx = v.x * k;
                dy = v.y * k;
            }
            else
            {
                float k = game.Settings.StickDegreesPerSecond * dt;
                // A little response curve so small stick motions aim precisely.
                dx = Mathf.Sign(v.x) * Mathf.Pow(Mathf.Abs(v.x), 1.6f) * k;
                dy = Mathf.Sign(v.y) * Mathf.Pow(Mathf.Abs(v.y), 1.6f) * k * 0.7f;
            }
            if (game.Settings.invertY) dy = -dy;
            yaw += dx;
            pitch = Mathf.Clamp(pitch - dy, -82f, 82f);
            AngleLooked += Mathf.Abs(dx) + Mathf.Abs(dy);
        }

        void Move(Game game, bool canMove, float dt)
        {
            Vector2 input = canMove ? Vector2.ClampMagnitude(game.Input.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            bool sprint = canMove && game.Input.Sprint.IsPressed();
            float speed = sprint ? sprintSpeed : walkSpeed;
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 desired = facing * new Vector3(input.x, 0f, input.y) * speed;
            if (walking)
            {
                // Being walked somewhere: straight to the spot whichever way she faces, easing off as she arrives.
                Vector3 to = walkPoint - transform.position;
                to.y = 0f;
                float left = to.magnitude;
                if (left < 0.05f)
                {
                    walking = false;
                    desired = Vector3.zero;
                }
                else desired = to / left * Mathf.Clamp(left * 3.5f, 0.3f, walkSpeed * walkPace);
            }
            float accel = desired.sqrMagnitude > 0.001f ? 11f : 14f;
            planarVelocity = Vector3.Lerp(planarVelocity, desired, 1f - Mathf.Exp(-accel * dt));

            if (cc.isGrounded) verticalVelocity = -2f;
            else verticalVelocity -= 20f * dt;

            if (cc.enabled && dt > 0f)
            {
                Vector3 before = transform.position;
                cc.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);
                Vector3 moved = transform.position - before;
                moved.y = 0f;
                DistanceWalked += moved.magnitude;
                speed01 = Mathf.Clamp01(moved.magnitude / dt / walkSpeed);
            }
        }

        void Bob(Game game, float dt)
        {
            bool grounded = cc.isGrounded;
            float target = grounded && game.Settings.headBob ? speed01 : 0f;
            bobAmount = Mathf.Lerp(bobAmount, target, 1f - Mathf.Exp(-8f * dt));
            if (grounded && speed01 > 0.15f)
            {
                bobPhase += dt * Mathf.Lerp(5.6f, 8.2f, Mathf.InverseLerp(walkSpeed, sprintSpeed, planarVelocity.magnitude)) * Mathf.Max(0.5f, speed01);
                float s = Mathf.Sin(bobPhase);
                if (Mathf.Sign(s) != lastStepSign)
                {
                    lastStepSign = Mathf.Sign(s);
                    game.Audio.Step(surface);
                }
            }
            if (head != null)
            {
                float y = Mathf.Abs(Mathf.Sin(bobPhase)) * -0.034f * bobAmount;
                float x = Mathf.Sin(bobPhase) * 0.016f * bobAmount;
                head.localPosition = new Vector3(x, eyeHeight + y, 0f);
            }
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void ApplyCamera(Game game)
        {
            if (cam == null || head == null) return;
            float fov = game.Settings.fieldOfView;
            if (focusBlend <= 0.0001f || focusView == null && focusBlend <= 0.0001f)
            {
                cam.transform.SetPositionAndRotation(head.position, head.rotation);
                cam.fieldOfView = fov;
                return;
            }
            float k = Ease.InOutCubic(focusBlend);
            cam.transform.SetPositionAndRotation(
                Vector3.Lerp(head.position, focusTarget, k),
                Quaternion.Slerp(head.rotation, focusRotation, k));
            cam.fieldOfView = Mathf.Lerp(fov, focusFov, k);
        }

        Vector3 focusTarget;
        Quaternion focusRotation;

        /// <summary>Glide the camera to a viewpoint. Movement and looking stop; the cursor is released by the caller.</summary>
        public IEnumerator EnterFocus(Transform view, float fov = 50f, float duration = 0.9f)
        {
            if (focusRoutine != null) StopCoroutine(focusRoutine);
            focusView = view;
            focusTarget = view.position;
            focusRotation = view.rotation;
            focusFov = fov;
            if (Game.I != null) Game.I.Audio.Sfx("focus_in", 0.7f);
            focusRoutine = StartCoroutine(BlendFocus(1f, duration));
            yield return focusRoutine;
        }

        public IEnumerator ExitFocus(float duration = 0.7f)
        {
            if (focusView == null) yield break;
            if (focusRoutine != null) StopCoroutine(focusRoutine);
            if (Game.I != null) Game.I.Audio.Sfx("focus_out", 0.7f);
            focusRoutine = StartCoroutine(BlendFocus(0f, duration));
            yield return focusRoutine;
            focusView = null;
        }

        IEnumerator BlendFocus(float to, float duration)
        {
            float from = focusBlend;
            yield return Tween.Run(duration, k => focusBlend = Mathf.Lerp(from, to, k));
            focusBlend = to;
            focusRoutine = null;
        }

        /// <summary>Scripted: turn to face a point, as if her attention were drawn to it.</summary>
        public IEnumerator TurnTo(Vector3 worldPoint, float duration = 1.2f)
        {
            if (turnRoutine != null) StopCoroutine(turnRoutine);
            turnRoutine = StartCoroutine(TurnRoutine(worldPoint, duration));
            yield return turnRoutine;
        }

        IEnumerator TurnRoutine(Vector3 point, float duration)
        {
            Vector3 dir = point - head.position;
            float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float targetPitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            float y0 = yaw, p0 = pitch;
            float dy = Mathf.DeltaAngle(y0, targetYaw);
            yield return Tween.Run(duration, k =>
            {
                yaw = y0 + dy * k;
                pitch = Mathf.Lerp(p0, Mathf.Clamp(targetPitch, -82f, 82f), k);
            }, Ease.InOutCubic);
            turnRoutine = null;
        }

        /// <summary>
        /// Scripted: the camera turns to a point and stays on it, following it if she is moved, until
        /// <see cref="ReleaseLook"/> or the next call. The player's own looking does nothing meanwhile. Returns
        /// once the camera has arrived, which takes about <paramref name="seconds"/>.
        /// </summary>
        public IEnumerator LookAt(Vector3 worldPoint, float seconds = 1.4f)
        {
            HoldLookOn(worldPoint, seconds);
            float waited = 0f;
            yield return null;
            while (lookHeld && lookPoint == worldPoint && waited < seconds * 2f && LookError() > 0.7f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>The same as <see cref="LookAt"/> without waiting for the camera to arrive.</summary>
        public void HoldLookOn(Vector3 worldPoint, float seconds = 1.4f)
        {
            if (turnRoutine != null)
            {
                StopCoroutine(turnRoutine);
                turnRoutine = null;
            }
            lookHeld = true;
            lookPoint = worldPoint;
            lookTime = Mathf.Max(0.05f, seconds * 0.3f);   // a critically damped turn is within a degree after about 3.4 of these
        }

        /// <summary>Hands the camera back. It stays where it was pointing.</summary>
        public void ReleaseLook()
        {
            lookHeld = false;
            lookYawVelocity = lookPitchVelocity = 0f;
        }

        void HoldLook(float dt)
        {
            if (dt <= 0f) return;
            LookAngles(out float targetYaw, out float targetPitch);
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref lookYawVelocity, lookTime, Mathf.Infinity, dt);
            pitch = Mathf.SmoothDamp(pitch, targetPitch, ref lookPitchVelocity, lookTime, Mathf.Infinity, dt);
        }

        void LookAngles(out float targetYaw, out float targetPitch)
        {
            // from where her eyes rest, not where the head bob has them this frame
            Vector3 dir = lookPoint - (transform.position + Vector3.up * eyeHeight);
            targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            targetPitch = Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, -82f, 82f);
        }

        float LookError()
        {
            LookAngles(out float targetYaw, out float targetPitch);
            return Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)), Mathf.Abs(targetPitch - pitch));
        }

        /// <summary>
        /// Scripted: she is walked to a spot on the floor, with her usual stride and footsteps, whatever the
        /// player is pressing. <paramref name="pace"/> is a fraction of her walking speed. Nothing steers her
        /// round obstacles, so the way there has to be clear; it gives up after <paramref name="timeout"/> seconds.
        /// </summary>
        public IEnumerator WalkTo(Vector3 worldPoint, float pace = 0.85f, float timeout = 8f)
        {
            walking = true;
            walkPoint = worldPoint;
            walkPace = pace;
            float waited = 0f;
            while (walking && walkPoint == worldPoint && waited < timeout)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (walkPoint == worldPoint) walking = false;
        }
    }
}
