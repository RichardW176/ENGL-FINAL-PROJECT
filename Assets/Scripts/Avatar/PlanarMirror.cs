using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CleanInstall
{
    /// <summary>
    /// A real mirror: a second camera renders the scene reflected about this object's plane into a texture
    /// that the mirror surface samples in screen space. The mirror faces along this transform's +Z.
    /// </summary>
    public class PlanarMirror : MonoBehaviour
    {
        static readonly int ReflectionTexId = Shader.PropertyToID("_ReflectionTex");

        public Renderer surface;
        [Range(0.25f, 1f)] public float resolutionScale = 0.75f;
        public float clipOffset = 0.02f;
        public float maxDistance = 14f;
        [Tooltip("Layers the reflection can see. Includes the player's own body; excludes the profile portrait.")]
        public LayerMask reflectLayers = ~(1 << PortraitRig.Layer);

        Camera reflectionCamera;
        RenderTexture texture;
        MaterialPropertyBlock block;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            block = new MaterialPropertyBlock();

            var go = new GameObject("Mirror Camera") { hideFlags = HideFlags.HideAndDontSave };
            reflectionCamera = go.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.depth = -5f;
            var data = reflectionCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            if (reflectionCamera != null) Destroy(reflectionCamera.gameObject);
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
            GL.invertCulling = false;
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera) GL.invertCulling = true;
        }

        void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera) GL.invertCulling = false;
        }

        void LateUpdate()
        {
            var main = Camera.main;
            if (main == null || surface == null || reflectionCamera == null) return;

            Vector3 normal = transform.forward;
            Vector3 point = transform.position;
            Vector3 toCamera = main.transform.position - point;
            bool visible = Vector3.Dot(toCamera, normal) > 0.01f && toCamera.sqrMagnitude < maxDistance * maxDistance && surface.isVisible;
            reflectionCamera.enabled = visible;
            if (!visible) return;

            EnsureTexture();

            reflectionCamera.CopyFrom(main);
            reflectionCamera.enabled = true;
            reflectionCamera.depth = -5f;
            reflectionCamera.targetTexture = texture;
            reflectionCamera.cullingMask = reflectLayers;
            reflectionCamera.useOcclusionCulling = false;

            float d = -Vector3.Dot(normal, point);
            var plane = new Vector4(normal.x, normal.y, normal.z, d);
            Matrix4x4 reflection = Reflection(plane);
            reflectionCamera.worldToCameraMatrix = main.worldToCameraMatrix * reflection;
            reflectionCamera.transform.position = reflection.MultiplyPoint(main.transform.position);

            Vector4 clip = CameraSpacePlane(reflectionCamera.worldToCameraMatrix, point + normal * clipOffset, normal);
            reflectionCamera.projectionMatrix = main.CalculateObliqueMatrix(clip);

            surface.GetPropertyBlock(block);
            block.SetTexture(ReflectionTexId, texture);
            surface.SetPropertyBlock(block);
        }

        void EnsureTexture()
        {
            int w = Mathf.Max(256, Mathf.RoundToInt(Screen.width * resolutionScale));
            int h = Mathf.Max(256, Mathf.RoundToInt(Screen.height * resolutionScale));
            if (texture != null && texture.width == w && texture.height == h) return;
            if (texture != null)
            {
                reflectionCamera.targetTexture = null;
                texture.Release();
                Destroy(texture);
            }
            texture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Mirror",
                antiAliasing = 2,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        static Vector4 CameraSpacePlane(Matrix4x4 worldToCamera, Vector3 point, Vector3 normal)
        {
            Vector3 p = worldToCamera.MultiplyPoint(point);
            Vector3 n = worldToCamera.MultiplyVector(normal).normalized;
            return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
        }

        static Matrix4x4 Reflection(Vector4 p)
        {
            var m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y;     m.m02 = -2f * p.x * p.z;     m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x;     m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z;     m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x;     m.m21 = -2f * p.z * p.y;     m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            return m;
        }
    }
}
