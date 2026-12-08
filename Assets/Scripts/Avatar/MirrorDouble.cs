using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// The double behind the glass. By default she is the player's reflection: same position mirrored across
    /// the glass, facing back. The mirror level loosens that hold (she lags, hesitates, turns to look) and
    /// finally lets her walk on her own.
    /// </summary>
    public class MirrorDouble : MonoBehaviour
    {
        public AvatarAppearance avatar;
        public AvatarGait gait;
        [Tooltip("World Z of the glass she is reflected across.")]
        public float planeZ = 9f;

        /// <summary>1 = a perfect reflection. Lower values make her trail behind.</summary>
        public float Sync { get; set; } = 1f;

        public bool Free { get; private set; }

        const float StridePerMetre = Mathf.PI / 0.7f;   // on her own she takes a step every 70 cm

        PlayerController player;
        Vector3 velocity, lastPosition;
        float yaw, yawVelocity, pitch, stride, walking;
        Vector2 heading = Vector2.up;
        Coroutine routine;
        bool holding;

        public void Bind(PlayerController target)
        {
            player = target;
            if (player == null) return;
            transform.position = Reflected(player.transform.position);
            lastPosition = transform.position;
            yaw = 180f - player.Yaw;
            Apply();
        }

        void OnEnable() => lastPosition = transform.position;

        Vector3 Reflected(Vector3 p) => new Vector3(p.x, p.y, 2f * planeZ - p.z);

        void LateUpdate()
        {
            bool reflecting = player != null && !Free && !holding;
            if (reflecting)
            {
                float lag = Mathf.Lerp(0.42f, 0.015f, Sync);
                transform.position = Vector3.SmoothDamp(transform.position, Reflected(player.transform.position), ref velocity, lag);
                yaw = Mathf.SmoothDampAngle(yaw, 180f - player.Yaw, ref yawVelocity, lag);
                pitch = Mathf.Lerp(pitch, player.Pitch, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, lag)));
                Apply();
            }
            else Breathe();
            Walk(reflecting);
        }

        void Breathe()
        {
            if (avatar != null && avatar.headPivot != null)
                avatar.headPivot.localRotation = Quaternion.Slerp(avatar.headPivot.localRotation, Quaternion.Euler(pitch * 0.7f, 0f, 0f), Time.deltaTime * 4f);
        }

        void Apply()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (avatar != null && avatar.headPivot != null)
                avatar.headPivot.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -40f, 40f) * 0.7f, 0f, 0f);
        }

        /// <summary>
        /// Her legs carry her as far as she has actually moved this frame. While she is a reflection she is in step
        /// with the player, left foot for right; once she is not, the stride is her own.
        /// </summary>
        void Walk(bool reflecting)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            lastPosition = transform.position;
            walking = Mathf.Lerp(walking, Mathf.Clamp01(moved.magnitude / dt / 1.6f), 1f - Mathf.Exp(-9f * dt));
            Vector3 local = Quaternion.Inverse(transform.rotation) * moved;
            var going = new Vector2(local.x, local.z);
            if (going.sqrMagnitude > 1e-8f) heading = Vector2.Lerp(heading, going.normalized, 1f - Mathf.Exp(-12f * dt));
            if (reflecting) stride = player.StridePhase + Mathf.PI;
            else stride += moved.magnitude * StridePerMetre;
            if (gait != null) gait.Pose(stride, walking, heading);
        }

        /// <summary>She stops being a reflection for a moment: turns to the player, steps toward the glass, then falls back in.</summary>
        public void Hesitate(float seconds = 3.2f)
        {
            if (Free) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(HesitateRoutine(seconds));
        }

        IEnumerator HesitateRoutine(float seconds)
        {
            holding = true;
            Vector3 from = transform.position;
            Vector3 toward = new Vector3(from.x, from.y, Mathf.Max(planeZ + 0.9f, from.z - 0.7f));
            float y0 = yaw;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 1.1f);
                transform.position = Vector3.Lerp(from, toward, Ease.OutCubic(k));
                Vector3 d = player.transform.position - transform.position;
                float look = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(y0, look, Ease.OutCubic(k));
                pitch = Mathf.Lerp(pitch, 0f, Time.deltaTime * 3f);
                Apply();
                yield return null;
            }
            velocity = Vector3.zero;
            holding = false;
            routine = null;
        }

        /// <summary>She is no longer anyone's reflection. Walks to a point and faces the player.</summary>
        public IEnumerator WalkTo(Vector3 target, float seconds)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            holding = false;
            Free = true;
            Vector3 from = transform.position;
            float y0 = yaw;
            yield return Tween.Run(seconds, k =>
            {
                transform.position = Vector3.Lerp(from, target, k);
                Vector3 d = player.transform.position - transform.position;
                yaw = Mathf.LerpAngle(y0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Clamp01(k * 3f));
                pitch = Mathf.Lerp(pitch, 0f, Time.deltaTime * 3f);
                Apply();
            }, Ease.InOutCubic);
        }
    }
}
