using UnityEngine;

namespace CleanInstall
{
    /// <summary>Drifts gently in place: for things that hang in the air.</summary>
    public class Floaty : MonoBehaviour
    {
        public float height = 0.12f;
        public float period = 5f;
        public float sway = 4f;

        Vector3 home;
        Quaternion homeRotation;
        float offset;

        void Awake()
        {
            home = transform.localPosition;
            homeRotation = transform.localRotation;
            offset = (Mathf.Abs(home.x * 7.3f + home.y * 3.1f + home.z * 5.7f) % 1f) * Mathf.PI * 2f;
        }

        void Update()
        {
            float t = Time.time * (Mathf.PI * 2f / Mathf.Max(0.1f, period)) + offset;
            transform.localPosition = home + new Vector3(0f, Mathf.Sin(t) * height, 0f);
            transform.localRotation = homeRotation * Quaternion.Euler(0f, Mathf.Sin(t * 0.6f) * sway, 0f);
        }
    }
}
