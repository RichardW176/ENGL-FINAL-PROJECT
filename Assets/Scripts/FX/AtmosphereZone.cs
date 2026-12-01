using System.Collections.Generic;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// A box of different air. While the camera is inside it the scene's <see cref="Atmosphere"/> is replaced
    /// by this one, blending in over <see cref="blend"/> metres outside the box.
    /// </summary>
    [ExecuteAlways]
    public class AtmosphereZone : MonoBehaviour
    {
        public static readonly List<AtmosphereZone> Active = new List<AtmosphereZone>();

        public Vector3 size = new Vector3(4f, 3f, 4f);
        public float blend = 2f;
        public AtmosphereSettings settings = new AtmosphereSettings();

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
        }

        public float Weight(Vector3 worldPoint)
        {
            Vector3 p = transform.InverseTransformPoint(worldPoint);
            Vector3 half = size * 0.5f;
            float outside = Mathf.Max(Mathf.Max(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y), Mathf.Abs(p.z) - half.z);
            if (outside <= 0f) return 1f;
            return 1f - Mathf.Clamp01(outside / Mathf.Max(0.01f, blend));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
