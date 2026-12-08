using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// A floating text label in the world: turns to face the player and fades with distance,
    /// so a room full of labelled things stays readable.
    /// </summary>
    public class WorldLabel : MonoBehaviour
    {
        public TextMeshPro text;
        [Tooltip("Fully visible inside this distance.")]
        public float near = 2.4f;
        [Tooltip("Invisible beyond this distance.")]
        public float far = 4.2f;
        [Tooltip("Turn to face the player. Off for labels that stand in a row, like tags along a shelf: turned one by one they would cross each other from the side; left flat they never can.")]
        public bool faceCamera = true;
        public bool yawOnly = true;

        float alpha = -1f;
        float boost;

        /// <summary>Extra visibility, 0..1 (set while the labelled thing is being looked at).</summary>
        public float Emphasis { get; set; }

        /// <summary>Multiplies the result; lets owners hide a label entirely.</summary>
        public float Visibility { get; set; } = 1f;

        void Reset() => text = GetComponent<TextMeshPro>();

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || text == null) return;
            Vector3 to = transform.position - cam.transform.position;
            float distance = to.magnitude;
            if (yawOnly) to.y = 0f;
            if (faceCamera && to.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(to);

            boost = Mathf.MoveTowards(boost, Emphasis, Time.deltaTime * 6f);
            float target = Mathf.Clamp01(Mathf.InverseLerp(far, near, distance) + boost) * Visibility;
            if (alpha < 0f) alpha = target;
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime * 3.5f);
            if (!Mathf.Approximately(text.alpha, alpha)) text.alpha = alpha;
        }
    }
}
