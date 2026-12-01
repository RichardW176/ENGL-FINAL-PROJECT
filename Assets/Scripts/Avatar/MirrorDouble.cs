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
        [Tooltip("World Z of the glass she is reflected across.")]
        public float planeZ = 9f;

        /// <summary>1 = a perfect reflection. Lower values make her trail behind.</summary>
        public float Sync { get; set; } = 1f;

        public bool Free { get; private set; }

        PlayerController player;
        Vector3 velocity;
        float bob, yaw, yawVelocity, pitch;
        Coroutine routine;
        bool holding;

        public void Bind(PlayerController target)
        {
            player = target;
            if (player == null) return;
            transform.position = Reflected(player.transform.position);
            yaw = 180f - player.Yaw;
            Apply();
        }

        Vector3 Reflected(Vector3 p) => new Vector3(p.x, p.y, 2f * planeZ - p.z);

        void LateUpdate()
        {
            if (player == null || Free || holding) { Breathe(); return; }
            float lag = Mathf.Lerp(0.42f, 0.015f, Sync);
            Vector3 before = transform.position;
            transform.position = Vector3.SmoothDamp(before, Reflected(player.transform.position), ref velocity, lag);
            yaw = Mathf.SmoothDampAngle(yaw, 180f - player.Yaw, ref yawVelocity, lag);
            pitch = Mathf.Lerp(pitch, player.Pitch, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, lag)));
            float moved = (transform.position - before).magnitude;
            bob += moved * 2.6f;
            Apply();
        }

        void Breathe()
        {
            if (avatar != null && avatar.headPivot != null)
                avatar.headPivot.localRotation = Quaternion.Slerp(avatar.headPivot.localRotation, Quaternion.Euler(pitch * 0.7f, 0f, 0f), Time.deltaTime * 4f);
        }

        void Apply()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (avatar != null)
            {
                avatar.transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(bob)) * 0.018f, 0f);
                if (avatar.headPivot != null) avatar.headPivot.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -40f, 40f) * 0.7f, 0f, 0f);
            }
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
                bob += Time.deltaTime * 7f;
                Vector3 d = player.transform.position - transform.position;
                yaw = Mathf.LerpAngle(y0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Clamp01(k * 3f));
                pitch = Mathf.Lerp(pitch, 0f, Time.deltaTime * 3f);
                Apply();
            }, Ease.InOutCubic);
        }
    }
}
