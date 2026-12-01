using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Optional, beside a Light: how strongly that light glows in the air (see <see cref="Atmosphere"/>).
    /// 1 is the default for a light with no such component; 0 leaves the light out, for fills that have no visible source.
    /// </summary>
    public class AtmosphereLight : MonoBehaviour
    {
        public float scatter = 1f;
    }
}
