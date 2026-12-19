using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CampusRx.Core
{
    /// <summary>
    /// Mirror reflections for the lakes (明镜湖 lives up to its name): a hidden camera renders the scene mirrored
    /// in the water plane into a low-resolution texture, which CampusRx/Water blends over its sky reflection
    /// (globals _CampusPlanarReflection / _CampusPlanarOn). It renders only while some water is in view of the
    /// main camera and the camera is above the water, with no shadows, post-processing or SSAO (its own
    /// renderer, <see cref="rendererIndex"/>), and only the layers in <see cref="cullingMask"/> (not the water
    /// itself). Off with GameSettings.WaterReflections.
    /// </summary>
    public sealed class PlanarReflection : MonoBehaviour
    {
        [SerializeField] Renderer[] waterRenderers;
        [SerializeField] float planeY = -0.5f;
        [SerializeField, Range(0.2f, 1f)] float resolutionScale = 0.5f;
        [SerializeField, Min(20f)] float farClip = 320f;
        [SerializeField] LayerMask cullingMask = ~0;
        [Tooltip("Index of a renderer without SSAO in the URP asset's renderer list (-1 = default).")]
        [SerializeField] int rendererIndex = -1;
        [SerializeField, Min(0f)] float clipOffset = 0.05f;

        static readonly int TexId = Shader.PropertyToID("_CampusPlanarReflection");
        static readonly int OnId = Shader.PropertyToID("_CampusPlanarOn");

        Camera reflCam, main;
        RenderTexture rt;
        readonly Plane[] frustum = new Plane[6];

        public bool Rendering => reflCam != null && reflCam.enabled;
        /// <summary>Mirror this camera instead of Camera.main (cutscene / screenshot cameras); null = main.</summary>
        public Camera ViewOverride { get; set; }
        /// <summary>The largest water surface (tests and screenshots).</summary>
        public Renderer LargestWater
        {
            get
            {
                Renderer best = null;
                if (waterRenderers != null)
                    foreach (var w in waterRenderers)
                        if (w != null && (best == null || w.bounds.size.sqrMagnitude > best.bounds.size.sqrMagnitude)) best = w;
                return best;
            }
        }
        public RenderTexture Texture => rt;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            Shader.SetGlobalFloat(OnId, 0f);
            GL.invertCulling = false;
            if (reflCam != null) Destroy(reflCam.gameObject);
            reflCam = null;
            if (rt != null) { rt.Release(); Destroy(rt); }
            rt = null;
        }

        void LateUpdate()
        {
            if (ViewOverride != null && ViewOverride.isActiveAndEnabled) main = ViewOverride;
            else if (main == null || !main.isActiveAndEnabled || main != Camera.main) main = Camera.main;
            if (!GameSettings.WaterReflections || main == null || main.transform.position.y < planeY + 0.05f || !WaterInView())
            {
                if (reflCam != null) reflCam.enabled = false;
                Shader.SetGlobalFloat(OnId, 0f);
                return;
            }
            Ensure();

            // Mirror the main camera in the plane y = planeY.
            var r = Matrix4x4.identity;
            r.m11 = -1f; r.m13 = 2f * planeY;
            reflCam.fieldOfView = main.fieldOfView;
            reflCam.aspect = main.aspect;
            reflCam.nearClipPlane = main.nearClipPlane;
            reflCam.farClipPlane = Mathf.Min(farClip, main.farClipPlane);
            Vector3 mp = main.transform.position;
            reflCam.transform.SetPositionAndRotation(new Vector3(mp.x, 2f * planeY - mp.y, mp.z), main.transform.rotation);
            reflCam.worldToCameraMatrix = main.worldToCameraMatrix * r;
            // Oblique near plane = the water, so nothing below it shows up in the reflection.
            reflCam.ResetProjectionMatrix();
            var view = reflCam.worldToCameraMatrix;
            Vector3 cpos = view.MultiplyPoint(new Vector3(0f, planeY + clipOffset, 0f));
            Vector3 cnormal = view.MultiplyVector(Vector3.up).normalized;
            reflCam.projectionMatrix = reflCam.CalculateObliqueMatrix(new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal)));
            reflCam.enabled = true;
            Shader.SetGlobalTexture(TexId, rt);
            Shader.SetGlobalFloat(OnId, 1f);
        }

        bool WaterInView()
        {
            if (waterRenderers == null || waterRenderers.Length == 0) return false;
            GeometryUtility.CalculateFrustumPlanes(main, frustum);
            foreach (var w in waterRenderers)
                if (w != null && GeometryUtility.TestPlanesAABB(frustum, w.bounds)) return true;
            return false;
        }

        void Ensure()
        {
            int w = Mathf.Max(64, Mathf.RoundToInt(main.pixelWidth * resolutionScale));
            int h = Mathf.Max(64, Mathf.RoundToInt(main.pixelHeight * resolutionScale));
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "PlanarReflection", useMipMap = false };
                rt.Create();
                if (reflCam != null) reflCam.targetTexture = rt;
            }
            if (reflCam != null) return;
            var go = new GameObject("PlanarReflectionCamera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            reflCam = go.AddComponent<Camera>();
            reflCam.enabled = false;
            reflCam.targetTexture = rt;
            reflCam.clearFlags = CameraClearFlags.SolidColor;
            reflCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // alpha 0 = sky: the water keeps its own sky colour there
            reflCam.cullingMask = cullingMask;
            reflCam.depth = main.depth - 10f;
            reflCam.allowMSAA = false;
            reflCam.allowHDR = true;
            reflCam.useOcclusionCulling = false;
            var data = reflCam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.antialiasing = AntialiasingMode.None;
            if (rendererIndex >= 0) data.SetRenderer(rendererIndex);
        }

        void BeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflCam) GL.invertCulling = true; // the mirror flips triangle winding
        }

        void EndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflCam) GL.invertCulling = false;
        }

#if UNITY_EDITOR
        public void Configure(Renderer[] water, float y, LayerMask mask, int renderer)
        {
            waterRenderers = water; planeY = y; cullingMask = mask; rendererIndex = renderer;
        }
#endif
    }
}
