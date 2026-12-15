using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Unity.Profiling;
using AnimeDemo.Rendering;

namespace AnimeDemo.Diagnostics
{
    /// <summary>
    /// 自动性能基准测试（答辩/报告用）。
    /// 依次切换 5 组画质配置，每组先预热再采样固定秒数，采完写 CSV 并在 Console 打印汇总表。
    /// 通过菜单 AnimeDemo/性能基准测试 进入，不影响正常游戏的场景内容。
    /// </summary>
    public class PerformanceBenchmark : MonoBehaviour
    {
        [SerializeField] float warmupSeconds = 1.5f;
        [SerializeField] float sampleSeconds = 10f;

        class Config
        {
            public string name;
            public Action apply;
        }

        struct Result
        {
            public string name;
            public float avgFps;
            public float lowFps;
            public float avgMs;
        }

        readonly List<float> frameTimes = new List<float>();
        readonly List<Result> results = new List<Result>();
        readonly StringBuilder csv = new StringBuilder();

        Config[] configs;
        int configIndex = -1;
        float phaseTimer;
        bool sampling;
        bool finished;

        PostFXController postFx;
        PlanarReflection reflection;
        ShadowQuality originalShadows;
        int originalAntiAliasing;
        bool originalPostFx;
        bool originalReflection;

        ProfilerRecorder batchesRecorder;
        ProfilerRecorder setPassRecorder;
        ProfilerRecorder trianglesRecorder;

        void Start()
        {
            postFx = FindObjectOfType<PostFXController>();
            reflection = FindObjectOfType<PlanarReflection>();

            originalShadows = QualitySettings.shadows;
            originalAntiAliasing = QualitySettings.antiAliasing;
            originalPostFx = postFx != null && postFx.enabled;
            originalReflection = reflection != null && reflection.enabled;

            batchesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

            configs = new[]
            {
                new Config { name = "全部开启", apply = () => SetFeatures(true, true, true, 2) },
                new Config { name = "关闭后处理", apply = () => SetFeatures(false, true, true, 2) },
                new Config { name = "关闭平面反射", apply = () => SetFeatures(true, false, true, 2) },
                new Config { name = "关闭实时阴影", apply = () => SetFeatures(true, true, false, 2) },
                new Config { name = "关闭 MSAA", apply = () => SetFeatures(true, true, true, 0) }
            };

            csv.AppendLine("config,sample,frame_ms,fps,batches,setpass,triangles");
            Debug.Log("AnimeDemo 性能基准：开始，共 " + configs.Length + " 组，每组预热 " + warmupSeconds +
                      " 秒 + 采样 " + sampleSeconds + " 秒");
            NextConfig();
        }

        void OnDestroy()
        {
            batchesRecorder.Dispose();
            setPassRecorder.Dispose();
            trianglesRecorder.Dispose();
        }

        /// <summary>统一切换：后处理 / 平面反射 / 实时阴影 / MSAA。</summary>
        void SetFeatures(bool postFxOn, bool reflectionOn, bool shadowsOn, int antiAliasing)
        {
            if (postFx != null) postFx.enabled = postFxOn;
            if (reflection != null) reflection.enabled = reflectionOn;

            QualitySettings.shadows = shadowsOn ? originalShadows : ShadowQuality.Disable;
            QualitySettings.antiAliasing = antiAliasing;
        }

        void Update()
        {
            if (finished || configIndex < 0) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            phaseTimer -= dt;

            if (sampling)
            {
                frameTimes.Add(dt);

                csv.Append(configs[configIndex].name).Append(',')
                    .Append(frameTimes.Count).Append(',')
                    .Append((dt * 1000f).ToString("F2")).Append(',')
                    .Append((1f / dt).ToString("F1")).Append(',')
                    .Append(GetRecorderValue(batchesRecorder)).Append(',')
                    .Append(GetRecorderValue(setPassRecorder)).Append(',')
                    .Append(GetRecorderValue(trianglesRecorder)).AppendLine();
            }

            if (phaseTimer > 0f) return;

            if (!sampling)
            {
                sampling = true;
                phaseTimer = sampleSeconds;
                return;
            }

            FinishConfig();
        }

        void NextConfig()
        {
            configIndex++;
            if (configIndex >= configs.Length)
            {
                FinishAll();
                return;
            }

            configs[configIndex].apply();
            frameTimes.Clear();
            sampling = false;
            phaseTimer = warmupSeconds;
            Debug.Log("AnimeDemo 性能基准：测试配置「" + configs[configIndex].name + "」");
        }

        void FinishConfig()
        {
            var result = new Result { name = configs[configIndex].name };
            if (frameTimes.Count > 0)
            {
                float total = 0f;
                for (int i = 0; i < frameTimes.Count; i++) total += frameTimes[i];

                result.avgMs = total / frameTimes.Count * 1000f;
                result.avgFps = 1000f / Mathf.Max(0.001f, result.avgMs);

                // 1% 低帧：最慢的 1% 帧的平均帧率，反映卡顿
                var sorted = new List<float>(frameTimes);
                sorted.Sort();
                int slowCount = Mathf.Max(1, sorted.Count / 100);
                float slowTotal = 0f;
                for (int i = sorted.Count - slowCount; i < sorted.Count; i++) slowTotal += sorted[i];
                result.lowFps = 1000f / Mathf.Max(0.001f, slowTotal / slowCount * 1000f);
            }

            results.Add(result);
            NextConfig();
        }

        void FinishAll()
        {
            finished = true;
            SetFeatures(originalPostFx, originalReflection, true, originalAntiAliasing);

            WriteCsv();
            PrintSummary();
        }

        void WriteCsv()
        {
            try
            {
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports"));
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

                string path = Path.Combine(directory,
                    "perf_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                File.WriteAllText(path, csv.ToString(), Encoding.UTF8);
                Debug.Log("AnimeDemo 性能基准：逐帧数据已写入 " + path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("AnimeDemo 性能基准：CSV 写入失败 " + e.Message);
            }
        }

        void PrintSummary()
        {
            var sb = new StringBuilder();
            sb.AppendLine("========== 性能基准汇总 ==========");
            sb.AppendLine("配置            平均FPS   1%低帧FPS   平均帧时间(ms)");
            for (int i = 0; i < results.Count; i++)
            {
                sb.AppendLine(string.Format("{0,-14}{1,8:F1}{2,11:F1}{3,14:F2}",
                    results[i].name, results[i].avgFps, results[i].lowFps, results[i].avgMs));
            }
            sb.Append("==================================");
            Debug.Log(sb.ToString());
        }

        static int GetRecorderValue(ProfilerRecorder recorder)
        {
            if (!recorder.Valid) return -1;

            long value = recorder.LastValue;
            return (int)value;
        }
    }
}
