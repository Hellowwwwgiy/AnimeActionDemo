using UnityEngine;
using AnimeDemo.Core;

namespace AnimeDemo.Combat
{
    /// <summary>顿帧计时器（由 HitStop 自动创建）。</summary>
    public class HitStopRunner : MonoBehaviour
    {
        float remaining;

        public void Begin(float duration, float timeScale)
        {
            remaining = Mathf.Max(remaining, duration);
            Time.timeScale = timeScale;
        }

        void Update()
        {
            if (remaining <= 0f) return;

            remaining -= Time.unscaledDeltaTime;
            if (remaining > 0f) return;

            bool paused = GameManager.Instance != null && GameManager.Instance.State == GameState.Paused;
            Time.timeScale = paused ? 0f : 1f;
        }
    }
}
