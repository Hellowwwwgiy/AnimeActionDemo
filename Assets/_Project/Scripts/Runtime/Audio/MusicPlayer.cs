using UnityEngine;

namespace AnimeDemo.Audio
{
    /// <summary>
    /// 程序化生成的赛博朋克背景音乐，不依赖任何外部音频文件。
    /// 进入场景后自动创建，循环播放；切场景时保留。
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        const int SampleRate = 22050;
        const float LoopSeconds = 8f;

        static MusicPlayer instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;

            var go = new GameObject("背景音乐");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            EnsureListener();

            var source = gameObject.AddComponent<AudioSource>();
            source.clip = BuildClip();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0.5f;
            source.Play();
        }

        /// <summary>没有 AudioListener 时挂到主相机上，否则听不到声音。</summary>
        static void EnsureListener()
        {
            if (Object.FindObjectOfType<AudioListener>() != null) return;

            Camera main = Camera.main;
            if (main != null) main.gameObject.AddComponent<AudioListener>();
        }

        /// <summary>
        /// 合成 8 秒循环：Am - F - G 三小节，低音 + 和弦铺垫 + 高频琶音。
        /// 所有频率都是 1/8 Hz 的整数倍，保证循环点相位连续。
        /// </summary>
        static AudioClip BuildClip()
        {
            int total = Mathf.RoundToInt(SampleRate * LoopSeconds);
            var data = new float[total];

            float[] roots = { 110f, 87.25f, 98f };
            float[][] chords =
            {
                new[] { 110f, 130.75f, 164.75f }, // Am
                new[] { 87.25f, 110f, 130.75f },  // F
                new[] { 98f, 123.5f, 146.75f }    // G
            };

            const float barLength = LoopSeconds / 3f;

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / SampleRate;
                int bar = Mathf.Min(2, Mathf.FloorToInt(t / barLength));
                float local = t - bar * barLength;

                float sample = 0f;

                // 低音：每拍一下，指数衰减
                const float beat = 1f / 3f;
                float beatPhase = Mathf.Repeat(local, beat);
                float bassEnv = Mathf.Exp(-beatPhase * 6f) * 0.5f;
                sample += SoftSaw(roots[bar], t) * bassEnv;

                // 和弦铺垫：缓慢呼吸
                float padEnv = 0.15f * (0.78f + 0.22f * Mathf.Sin(t * Mathf.PI * 0.5f));
                for (int k = 0; k < chords[bar].Length; k++)
                    sample += Mathf.Sin(2f * Mathf.PI * chords[bar][k] * t) * padEnv;

                // 高频琶音：十六分音符轮转和弦音
                const float step = 1f / 6f;
                float arpPhase = Mathf.Repeat(local, step);
                int arpIndex = Mathf.FloorToInt(local / step);
                float arpEnv = Mathf.Exp(-arpPhase * 18f) * 0.11f;
                float arpFreq = chords[bar][arpIndex % 3] * 2f;
                sample += Mathf.Sin(2f * Mathf.PI * arpFreq * t) * arpEnv;

                data[i] = sample * 0.55f;
            }

            // 首尾 20ms 淡入淡出，避免循环点出现爆音
            int fade = SampleRate / 50;
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] *= k;
                data[total - 1 - i] *= k;
            }

            var clip = AudioClip.Create("CyberpunkLoop", total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>带一点谐波的锯齿音，比纯正弦更有电子感。</summary>
        static float SoftSaw(float freq, float t)
        {
            float w = 2f * Mathf.PI * freq * t;
            return (Mathf.Sin(w) + 0.4f * Mathf.Sin(2f * w) + 0.2f * Mathf.Sin(3f * w)) / 1.6f;
        }
    }
}
