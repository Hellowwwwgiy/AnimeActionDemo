using UnityEngine;

namespace AnimeDemo.Audio
{
    /// <summary>
    /// 程序化合成的打击音效：命中闷响（只保留命中，不做挥空破风声）。
    /// 挂在静态 AudioSource 上，首次播放时自动创建，不需要外部音频文件。
    /// </summary>
    public static class SfxPlayer
    {
        const int SampleRate = 22050;

        static AudioSource source;
        static AudioClip hitClip;
        static AudioClip batHitClip;

        /// <summary>命中音效：低频闷响 + 高频冲击噪点，每次播放音高略有随机。</summary>
        public static void PlayHit(Vector3 position)
        {
            if (hitClip == null) hitClip = BuildHit();
            Play(hitClip, 0.9f, Random.Range(0.93f, 1.07f));
        }

        /// <summary>木棍命中：清脆的木裂声 + 木头共鸣，比剑击更干、更亮。</summary>
        public static void PlayBatHit(Vector3 position)
        {
            if (batHitClip == null) batHitClip = BuildBatHit();
            Play(batHitClip, 0.95f, Random.Range(0.95f, 1.09f));
        }

        static void Play(AudioClip clip, float volume, float pitch)
        {
            if (source == null)
            {
                var go = new GameObject("打击音效");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 1f;
            }

            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }

        static AudioClip BuildHit()
        {
            int total = Mathf.RoundToInt(SampleRate * 0.18f);
            var data = new float[total];

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / SampleRate;

                // 低频闷响：从 150Hz 快速下滑，模拟拳头/钝器冲击
                float phase = 2f * Mathf.PI * (150f * t - 250f * t * t);
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * 16f);

                // 高频噪点：起手瞬间的冲击感
                float noise = (Random.value * 2f - 1f) * Mathf.Exp(-t * 45f);

                data[i] = (body * 0.7f + noise * 0.55f) * Mathf.Exp(-t * 9f) * 0.85f;
            }

            return Create("HitSfx", data);
        }

        static AudioClip BuildBatHit()
        {
            int total = Mathf.RoundToInt(SampleRate * 0.16f);
            var data = new float[total];

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / SampleRate;

                // 起手木裂：极短的高频噪点
                float crack = (Random.value * 2f - 1f) * Mathf.Exp(-t * 130f);

                // 木头共鸣：三个衰减速度不同的正弦，形成“咚”的空心感
                float body = Mathf.Sin(2f * Mathf.PI * 205f * t) * Mathf.Exp(-t * 20f) * 0.55f;
                float wood = Mathf.Sin(2f * Mathf.PI * 615f * t) * Mathf.Exp(-t * 38f) * 0.28f;
                float ring = Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 62f) * 0.15f;

                data[i] = (crack * 0.8f + body + wood + ring) * 0.8f;
            }

            return Create("BatHitSfx", data);
        }

        static AudioClip Create(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
