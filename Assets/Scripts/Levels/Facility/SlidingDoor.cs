using UnityEngine;

namespace CleanInstall
{
    /// <summary>Two panels that slide apart along their local X axis.</summary>
    public class SlidingDoor : MonoBehaviour
    {
        public Transform left, right;
        public float travel = 0.9f;
        public float seconds = 0.9f;
        [Tooltip("Optional collider that blocks the opening while the door is shut.")]
        public Collider blocker;
        public bool startsOpen;

        Vector3 leftHome, rightHome;
        float t, target;
        bool initialized;

        public bool IsOpen => target > 0.5f;

        void Awake() => Init();

        void Init()
        {
            if (initialized) return;
            initialized = true;
            if (left != null) leftHome = left.localPosition;
            if (right != null) rightHome = right.localPosition;
            if (startsOpen) SetOpen(true, true);
        }

        public void SetOpen(bool open, bool instant = false)
        {
            Init();
            float next = open ? 1f : 0f;
            if (Mathf.Approximately(next, target) && !instant) return;
            target = next;
            if (instant)
            {
                t = target;
                Apply();
            }
            else if (Game.I != null)
            {
                Game.I.Audio.SfxAt(open ? "door_open" : "door_close", transform.position + Vector3.up * 1.2f, 0.8f);
            }
        }

        void Update()
        {
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.05f, seconds));
            Apply();
        }

        void Apply()
        {
            float k = Ease.InOutCubic(t);
            if (left != null) left.localPosition = leftHome + Vector3.left * travel * k;
            if (right != null) right.localPosition = rightHome + Vector3.right * travel * k;
            if (blocker != null) blocker.enabled = t < 0.7f;
        }
    }
}
