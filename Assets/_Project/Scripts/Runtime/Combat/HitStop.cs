using UnityEngine;
using AnimeDemo.Core;

namespace AnimeDemo.Combat
{
    /// <summary>
    /// 命中顿帧：极短时间内放慢时间，增强打击感。
    /// 暂停时不会触发；恢复时会尊重当前的暂停状态。
    /// </summary>
    public static class HitStop
    {
        const float SlowScale = 0.05f;

        static HitStopRunner runner;

        public static void Play(float duration = 0.06f)
        {
            if (runner == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlayable) return;
            runner.Begin(duration, SlowScale);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateRunner()
        {
            var go = new GameObject("[HitStop]");
            go.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<HitStopRunner>();
        }
    }
}
