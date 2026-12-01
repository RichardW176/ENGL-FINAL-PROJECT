using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// On a beam of light in the air (a cube drawn by the Volume shader): keeps it as bright as the lamp it
    /// comes from, and the same colour, so that when a level dims or tints a light its shaft follows.
    /// </summary>
    public class LightBeam : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public Light source;
        [Tooltip("The lamp's intensity when the scene was built. The beam's own colour is what it shows at this intensity.")]
        public float baseIntensity = 1f;
        [Tooltip("The lamp's colour when the scene was built.")]
        public Color baseColor = Color.white;

        Renderer beam;
        MaterialPropertyBlock block;
        Color own;
        float lastLevel = -1f;
        Color lastColor;

        void Awake()
        {
            beam = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            own = beam != null && beam.sharedMaterial != null ? beam.sharedMaterial.GetColor(ColorId) : Color.white;
        }

        void LateUpdate()
        {
            if (source == null || beam == null) return;
            float level = source.isActiveAndEnabled ? source.intensity / Mathf.Max(0.0001f, baseIntensity) : 0f;
            Color c = source.color;
            if (Mathf.Approximately(level, lastLevel) && c == lastColor) return;
            lastLevel = level;
            lastColor = c;

            beam.enabled = level > 0.002f;
            var tint = new Color(c.r / Mathf.Max(0.02f, baseColor.r), c.g / Mathf.Max(0.02f, baseColor.g), c.b / Mathf.Max(0.02f, baseColor.b), 1f);
            beam.GetPropertyBlock(block);
            block.SetColor(ColorId, own * tint * level);
            beam.SetPropertyBlock(block);
        }
    }
}
