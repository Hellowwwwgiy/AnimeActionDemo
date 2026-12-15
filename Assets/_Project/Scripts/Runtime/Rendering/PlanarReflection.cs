using System.Collections.Generic;
using UnityEngine;

namespace AnimeDemo.Rendering
{
    /// <summary>
    /// 平面反射：用镜像相机把场景渲染到半分辨率贴图，写入全局纹理
    /// _PlanarReflectionTex，供湿地面着色器按屏幕空间采样。
    /// </summary>
    public class PlanarReflection : MonoBehaviour
    {
        [SerializeField] float planeHeight = 0f;
        [Range(0.25f, 1f)]
        [SerializeField] float resolutionScale = 0.4f;
        [Tooltip("每隔几帧更新一次反射，1 为每帧更新；隔帧更新会让亮线倒影出现交替闪烁")]
        [SerializeField] int updateInterval = 1;

        int frameCounter;

        static readonly int ReflectionTexId = Shader.PropertyToID("_PlanarReflectionTex");
        static readonly int ReflectionStrengthId = Shader.PropertyToID("_ReflectionStrength");

        Camera mainCamera;
        Camera reflectionCamera;
        RenderTexture reflectionTexture;

        Material[] reflectiveMaterials = new Material[0];
        float[] savedStrengths = new float[0];
        ParticleSystemRenderer[] particleRenderers = new ParticleSystemRenderer[0];

        void Start()
        {
            CacheReflectiveMaterials();
            particleRenderers = FindObjectsOfType<ParticleSystemRenderer>();
        }

        void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null) return;
            }

            EnsureCamera();
            EnsureRenderTexture();
            UpdateCameraTransform();

            // 隔帧更新：反射画面略滞后，但省掉近一半的整场景重绘开销
            frameCounter++;
            if (updateInterval > 1 && frameCounter % updateInterval != 0) return;

            // 渲染反射时先把地面反射强度清零，避免着色器读写同一张 RenderTexture
            for (int i = 0; i < reflectiveMaterials.Length; i++)
            {
                if (reflectiveMaterials[i] != null)
                    reflectiveMaterials[i].SetFloat(ReflectionStrengthId, 0f);
            }

            // 镜像相机里不渲染粒子：雨丝/火花会在倒影中形成大片亮点
            for (int i = 0; i < particleRenderers.Length; i++)
            {
                if (particleRenderers[i] != null) particleRenderers[i].enabled = false;
            }

            // 镜像视点会翻转三角形绕序，渲染期间反转背面剔除
            GL.invertCulling = true;
            reflectionCamera.Render();
            GL.invertCulling = false;

            for (int i = 0; i < particleRenderers.Length; i++)
            {
                if (particleRenderers[i] != null) particleRenderers[i].enabled = true;
            }

            for (int i = 0; i < reflectiveMaterials.Length; i++)
            {
                if (reflectiveMaterials[i] != null)
                    reflectiveMaterials[i].SetFloat(ReflectionStrengthId, savedStrengths[i]);
            }

            Shader.SetGlobalTexture(ReflectionTexId, reflectionTexture);
        }

        /// <summary>收集所有启用湿面反射的材质（地面、人行道）。</summary>
        void CacheReflectiveMaterials()
        {
            var seen = new HashSet<Material>();
            var materials = new List<Material>();
            var strengths = new List<float>();

            MeshRenderer[] renderers = FindObjectsOfType<MeshRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (renderer == null) continue;

                Material material = renderer.sharedMaterial;
                if (material == null || !material.HasProperty(ReflectionStrengthId)) continue;

                float strength = material.GetFloat(ReflectionStrengthId);
                if (strength <= 0.001f || !seen.Add(material)) continue;

                materials.Add(material);
                strengths.Add(strength);
            }

            reflectiveMaterials = materials.ToArray();
            savedStrengths = strengths.ToArray();
        }

        void EnsureCamera()
        {
            if (reflectionCamera != null) return;

            var cameraObject = new GameObject("PlanarReflectionCamera");
            cameraObject.transform.SetParent(transform, false);

            reflectionCamera = cameraObject.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
            reflectionCamera.backgroundColor = new Color(0.02f, 0.03f, 0.07f, 1f);
            reflectionCamera.allowHDR = false;
            reflectionCamera.allowMSAA = false;
            reflectionCamera.useOcclusionCulling = false;
            reflectionCamera.depth = -100f;
        }

        void EnsureRenderTexture()
        {
            int width = Mathf.Max(64, Mathf.RoundToInt(Screen.width * resolutionScale));
            int height = Mathf.Max(64, Mathf.RoundToInt(Screen.height * resolutionScale));

            if (reflectionTexture != null &&
                reflectionTexture.width == width && reflectionTexture.height == height)
            {
                return;
            }

            if (reflectionTexture != null)
            {
                reflectionCamera.targetTexture = null;
                reflectionTexture.Release();
                Destroy(reflectionTexture);
            }

            reflectionTexture = new RenderTexture(width, height, 16, RenderTextureFormat.Default)
            {
                name = "PlanarReflectionRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            reflectionTexture.Create();

            reflectionCamera.targetTexture = reflectionTexture;
        }

        void UpdateCameraTransform()
        {
            Vector3 normal = Vector3.up;
            Vector3 planePoint = new Vector3(0f, planeHeight, 0f);
            Transform cameraTransform = mainCamera.transform;

            // 相机位置关于地面镜像，朝向与上方向同样镜像
            float distance = Vector3.Dot(cameraTransform.position - planePoint, normal);
            Vector3 mirroredPosition = cameraTransform.position - 2f * distance * normal;
            Vector3 mirroredForward = Vector3.Reflect(cameraTransform.forward, normal);
            Vector3 mirroredUp = Vector3.Reflect(cameraTransform.up, normal);

            reflectionCamera.transform.SetPositionAndRotation(
                mirroredPosition, Quaternion.LookRotation(mirroredForward, mirroredUp));

            reflectionCamera.fieldOfView = mainCamera.fieldOfView;
            reflectionCamera.aspect = mainCamera.aspect;
            reflectionCamera.nearClipPlane = mainCamera.nearClipPlane;
            reflectionCamera.farClipPlane = mainCamera.farClipPlane;
            reflectionCamera.cullingMask = mainCamera.cullingMask;
        }

        void OnDestroy()
        {
            if (reflectionTexture != null)
            {
                reflectionTexture.Release();
                Destroy(reflectionTexture);
            }
        }
    }
}
