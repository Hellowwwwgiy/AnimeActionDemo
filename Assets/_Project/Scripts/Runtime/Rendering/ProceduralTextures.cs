using UnityEngine;

namespace AnimeDemo.Rendering
{
    /// <summary>
    /// 程序化纹理生成：沥青、混凝土、木纹的反照率与法线贴图。
    /// 全部基于可平铺的值噪声（Value Noise）+ 分形叠加（fBm）生成，
    /// 不依赖任何外部图片资源。
    /// </summary>
    public static class ProceduralTextures
    {
        public static Texture2D AsphaltAlbedo(int size = 256)
        {
            return BuildColorTexture(size, AsphaltColor);
        }

        public static Texture2D AsphaltNormal(int size = 256)
        {
            return BuildNormalTexture(size, (u, v) =>
                Fbm(u, v, 48, 3, 11) * 0.7f + Fbm(u, v, 160, 2, 37) * 0.3f);
        }

        public static Texture2D ConcreteAlbedo(int size = 256)
        {
            return BuildColorTexture(size, ConcreteColor);
        }

        public static Texture2D ConcreteNormal(int size = 256)
        {
            return BuildNormalTexture(size, (u, v) =>
                Fbm(u, v, 16, 3, 23) * 0.8f + Fbm(u, v, 96, 2, 71) * 0.2f);
        }

        public static Texture2D WoodAlbedo(int size = 128)
        {
            return BuildColorTexture(size, WoodColor);
        }

        // ---------------------------------------------------------------- 颜色

        static Color AsphaltColor(float u, float v)
        {
            float grain = Fbm(u, v, 48, 3, 11);
            float speck = Fbm(u, v, 160, 1, 37);

            float value = 0.52f + (grain - 0.5f) * 0.26f;
            if (speck > 0.82f) value += 0.16f; // 石粒亮点

            return new Color(value, value * 0.99f, value * 1.04f);
        }

        static Color ConcreteColor(float u, float v)
        {
            float mottle = Fbm(u, v, 8, 3, 23);
            float grain = Fbm(u, v, 96, 2, 71);

            float value = 0.66f + (mottle - 0.5f) * 0.18f + (grain - 0.5f) * 0.06f;

            // 每四分之一块一道浅缝，模拟铺装板的接缝
            float seam = Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f);
            if (seam > 0.482f) value -= 0.14f;

            return new Color(value, value * 1.02f, value * 1.08f);
        }

        static Color WoodColor(float u, float v)
        {
            float warp = (Fbm(u, v, 8, 2, 5) - 0.5f) * 0.16f;
            float grain = Mathf.Sin((u * 20f + warp * 40f) * Mathf.PI) * 0.5f + 0.5f;
            float fine = Fbm(u, v, 64, 2, 91);

            float value = Mathf.Lerp(0.46f, 0.72f, grain) + (fine - 0.5f) * 0.07f;
            return new Color(value * 1.18f, value * 0.82f, value * 0.52f);
        }

        // ---------------------------------------------------------------- 构建

        static Texture2D BuildColorTexture(int size, System.Func<float, float, Color> sample)
        {
            var texture = NewTexture(size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, sample(x / (float)size, y / (float)size));
                }
            }

            texture.Apply();
            return texture;
        }

        /// <summary>由高度场求梯度，生成切线空间法线贴图。</summary>
        static Texture2D BuildNormalTexture(int size, System.Func<float, float, float> height)
        {
            var texture = NewTexture(size);
            float step = 1f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;

                    float left = height(u - step, v);
                    float right = height(u + step, v);
                    float down = height(u, v - step);
                    float up = height(u, v + step);

                    var normal = new Vector3(-(right - left) * 5f, -(up - down) * 5f, 1f).normalized;
                    texture.SetPixel(x, y, new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f));
                }
            }

            texture.Apply();
            return texture;
        }

        static Texture2D NewTexture(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
        }

        // ---------------------------------------------------------------- 噪声

        /// <summary>分形叠加值噪声：basePeriod 决定最小周期的格子密度，保证可平铺。</summary>
        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float total = 0f;
            float amplitude = 0.5f;
            int period = basePeriod;

            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(u * period, v * period, period, seed + i * 131) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }

            return sum / Mathf.Max(total, 1e-4f);
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;

            // 平滑插值（smoothstep），避免格点处的硬折线
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float v00 = Hash(x0, y0, period, seed);
            float v10 = Hash(x0 + 1, y0, period, seed);
            float v01 = Hash(x0, y0 + 1, period, seed);
            float v11 = Hash(x0 + 1, y0 + 1, period, seed);

            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        /// <summary>格点哈希：对周期取模，保证纹理左右上下可无缝平铺。</summary>
        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;

            int h = x * 374761393 + y * 668265263 + seed * 1442695040;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;

            return (h & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }
    }
}
