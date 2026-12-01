using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CleanInstall
{
    /// <summary>
    /// Renders a copy of her avatar to a small texture for the profile card. Lives far below the world on its
    /// own layer so nothing else sees it. Because it is the same avatar component as her body, every correction
    /// the facility applies shows up in the portrait automatically.
    /// </summary>
    public class PortraitRig : MonoBehaviour
    {
        public const int Layer = 6;       // "Portrait"
        public const int BodyLayer = 7;   // "PlayerBody": her own body, visible only in mirrors

        public RenderTexture Texture { get; private set; }
        public AvatarAppearance Avatar { get; private set; }

        Camera cam;

        public void Build()
        {
            Texture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
            {
                name = "Portrait",
                antiAliasing = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };
            transform.position = new Vector3(0f, -500f, 0f);

            var prefab = GameAssets.I.avatarPrefab;
            if (prefab == null) return;
            var body = Instantiate(prefab, transform);
            body.name = "Portrait Avatar";
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // face the camera
            SetLayer(body.transform, Layer);
            Avatar = body.GetComponent<AvatarAppearance>();

            var camGo = new GameObject("Portrait Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0.2f, 1.63f, -1.02f);
            camGo.transform.LookAt(transform.position + new Vector3(0f, 1.6f, 0f));
            cam = camGo.AddComponent<Camera>();
            cam.targetTexture = Texture;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.84f, 0.86f, 1f);
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 6f;
            cam.depth = -10f;
            cam.allowHDR = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
        }

        public static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i), layer);
        }

        void OnDestroy()
        {
            if (Texture != null) Texture.Release();
        }
    }
}
