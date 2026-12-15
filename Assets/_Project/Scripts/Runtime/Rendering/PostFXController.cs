using UnityEngine;

namespace AnimeDemo.Rendering
{
    /// <summary>
    /// 后处理控制器：Bloom + ACES 色调映射 + 暗角 + 扫描线 + 轻微色差。
    /// 挂在主相机上，通过 OnRenderImage 执行，仅适用于内置渲染管线。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFXController : MonoBehaviour
    {
        [Header("Bloom（亮度阈值与强度）")]
        [Range(0.3f, 2f)] public float threshold = 1.15f;
        [Range(0.01f, 1.5f)] public float knee = 0.3f;
        [Range(0f, 4f)] public float bloomIntensity = 1.6f;
        [Range(0f, 3f)] public float bloomWeight = 0.85f;
        [Range(0f, 3f)] public float bloomWeight2 = 0.75f;

        [Header("整体")]
        [Range(0.5f, 2f)] public float exposure = 1.0f;

        [Header("赛博朋克风格")]
        [Range(0f, 0.004f)] public float chromaticAberration = 0.0012f;
        [Range(0f, 1.5f)] public float vignetteStrength = 1.1f;
        [Range(0f, 0.3f)] public float scanlineStrength = 0.06f;
        [Range(0f, 2000f)] public float scanlineCount = 540f;

        Material material;

        static readonly int ThresholdId = Shader.PropertyToID("_Threshold");
        static readonly int KneeId = Shader.PropertyToID("_Knee");
        static readonly int BloomIntensityId = Shader.PropertyToID("_BloomIntensity");
        static readonly int BloomWeightId = Shader.PropertyToID("_BloomWeight");
        static readonly int BloomWeight2Id = Shader.PropertyToID("_BloomWeight2");
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        static readonly int AberrationId = Shader.PropertyToID("_Aberration");
        static readonly int VignetteId = Shader.PropertyToID("_VignetteStrength");
        static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");
        static readonly int ScanlineCountId = Shader.PropertyToID("_ScanlineCount");
        static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");
        static readonly int BloomTex2Id = Shader.PropertyToID("_BloomTex2");

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
            {
                Shader shader = Shader.Find("Hidden/AnimeDemo/PostFX");
                if (shader == null)
                {
                    Graphics.Blit(source, destination);
                    return;
                }

                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            int halfWidth = Mathf.Max(1, source.width / 2);
            int halfHeight = Mathf.Max(1, source.height / 2);
            int quarterWidth = Mathf.Max(1, halfWidth / 2);
            int quarterHeight = Mathf.Max(1, halfHeight / 2);

            RenderTextureFormat format = source.format;

            // 1) 亮度提取到半分辨率
            material.SetFloat(ThresholdId, threshold);
            material.SetFloat(KneeId, knee);
            material.SetFloat(BloomIntensityId, bloomIntensity);

            RenderTexture bright = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);
            bright.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, bright, material, 0);

            // 2) 半分辨率两次高斯模糊（水平 + 垂直）
            RenderTexture blurHalf = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);
            RenderTexture blurHalfTemp = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);
            blurHalf.filterMode = FilterMode.Bilinear;
            blurHalfTemp.filterMode = FilterMode.Bilinear;

            Graphics.Blit(bright, blurHalfTemp, material, 1);
            Graphics.Blit(blurHalfTemp, blurHalf, material, 2);

            // 3) 再降到四分之一分辨率模糊一次，扩大光晕范围
            RenderTexture quarter = RenderTexture.GetTemporary(quarterWidth, quarterHeight, 0, format);
            RenderTexture quarterTemp = RenderTexture.GetTemporary(quarterWidth, quarterHeight, 0, format);
            quarter.filterMode = FilterMode.Bilinear;
            quarterTemp.filterMode = FilterMode.Bilinear;

            Graphics.Blit(blurHalf, quarterTemp, material, 3);
            Graphics.Blit(quarterTemp, quarter, material, 1);
            Graphics.Blit(quarter, quarterTemp, material, 2);

            // 4) 合成：Bloom + 色调映射 + 暗角 + 扫描线 + 色差
            material.SetTexture(BloomTexId, blurHalf);
            material.SetTexture(BloomTex2Id, quarterTemp);
            material.SetFloat(BloomWeightId, bloomWeight);
            material.SetFloat(BloomWeight2Id, bloomWeight2);
            material.SetFloat(ExposureId, exposure);
            material.SetFloat(AberrationId, chromaticAberration);
            material.SetFloat(VignetteId, vignetteStrength);
            material.SetFloat(ScanlineStrengthId, scanlineStrength);
            material.SetFloat(ScanlineCountId, scanlineCount);

            Graphics.Blit(source, destination, material, 4);

            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(blurHalf);
            RenderTexture.ReleaseTemporary(blurHalfTemp);
            RenderTexture.ReleaseTemporary(quarter);
            RenderTexture.ReleaseTemporary(quarterTemp);
        }

        void OnDisable()
        {
            if (material != null)
            {
                DestroyImmediate(material);
                material = null;
            }
        }
    }
}
