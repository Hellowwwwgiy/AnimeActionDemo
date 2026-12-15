using UnityEngine;
using AnimeDemo.Player;

namespace AnimeDemo.Rendering
{
    /// <summary>
    /// 雨夜氛围：跟随玩家的雨丝、地面积水飞溅、移动时的脚步溅射。
    /// 全部用代码创建的粒子系统，不依赖美术资源。
    /// </summary>
    public class RainController : MonoBehaviour
    {
        [Header("降雨范围")]
        [SerializeField] float areaSize = 50f;
        [SerializeField] float rainHeight = 15f;
        [SerializeField] float rainSpeed = 20f;
        [SerializeField] float rainSlant = 2.2f;

        ParticleSystem rain;
        ParticleSystem groundSplash;
        ParticleSystem footstepSplash;
        Transform player;
        float footstepTimer;
        Texture2D rainTexture;
        Texture2D splashTexture;

        /// <summary>雨丝相对玩家的覆盖范围。</summary>
        public float AreaSize => areaSize;

        void Start()
        {
            rainTexture = CreateRainTexture();
            splashTexture = CreateSplashTexture();

            rain = CreateRain();
            groundSplash = CreateGroundSplash();
            footstepSplash = CreateFootstepSplash();
        }

        void Update()
        {
            if (player == null && PlayerStats.Instance != null)
                player = PlayerStats.Instance.transform;
            if (player == null || rain == null) return;

            // 降雨范围跟着玩家走，保证任何位置都有雨
            Vector3 center = player.position;
            rain.transform.position = center + Vector3.up * rainHeight;
            groundSplash.transform.position = new Vector3(center.x, 0.06f, center.z);

            UpdateFootstepSplash(center);
        }

        void UpdateFootstepSplash(Vector3 center)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer > 0f) return;

            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller == null) return;

            Vector3 planarVelocity = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
            bool moving = planarVelocity.sqrMagnitude > 1.5f;
            if (!controller.isGrounded || !moving) return;

            footstepTimer = 0.3f;
            EmitAt(footstepSplash, new Vector3(center.x, 0.05f, center.z), 3);
        }

        static void EmitAt(ParticleSystem system, Vector3 worldPosition, int count)
        {
            var emitParams = new ParticleSystem.EmitParams
            {
                position = worldPosition,
                applyShapeToPosition = false
            };

            system.Emit(emitParams, count);
        }

        ParticleSystem CreateRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);

            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            // 寿命刻意短于“落到地面”所需时间：雨丝在离地约 1 米处淡出，
            // 否则粒子穿过地面平面会被裁切成地面上的白色闪线
            main.startLifetime = 0.68f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new Color(0.62f, 0.76f, 1f, 0.18f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 500f;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(areaSize, 0.5f, areaSize);

            // 斜向下落，带一点横向风
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-rainSlant, -rainSlant * 0.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(-rainSpeed, -rainSpeed * 0.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.2f;
            renderer.velocityScale = 0.045f;
            // 雨幕跟随玩家移动，若参与阴影投射会在地面留下一团随人走动的暗斑
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = CreateParticleMaterial(rainTexture);

            system.Play();
            return system;
        }

        ParticleSystem CreateGroundSplash()
        {
            var go = new GameObject("GroundSplash");
            go.transform.SetParent(transform, false);

            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            main.startColor = new Color(0.72f, 0.86f, 1f, 0.38f);
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.8f;

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 50f;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(areaSize * 0.5f, 0.05f, areaSize * 0.5f);

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = CreateParticleMaterial(splashTexture);

            system.Play();
            return system;
        }

        ParticleSystem CreateFootstepSplash()
        {
            var go = new GameObject("FootstepSplash");
            go.transform.SetParent(transform, false);

            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.startColor = new Color(0.78f, 0.9f, 1f, 0.5f);
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 2.2f;

            // 只通过代码 Emit，不自动喷射
            var emission = system.emission;
            emission.enabled = false;

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = CreateParticleMaterial(splashTexture);

            system.Play();
            return system;
        }

        static Material CreateParticleMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

            var material = new Material(shader);
            material.mainTexture = texture;
            return material;
        }

        /// <summary>细长条纹理：两端淡出，做雨丝。</summary>
        static Texture2D CreateRainTexture()
        {
            var texture = new Texture2D(2, 16, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < 16; y++)
            {
                float alpha = Mathf.Sin((y / 15f) * Mathf.PI);
                for (int x = 0; x < 2; x++)
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }

            texture.Apply();
            return texture;
        }

        /// <summary>柔和圆点纹理：做水花。</summary>
        static Texture2D CreateSplashTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float alpha = Mathf.Clamp01(1f - distance);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }

            texture.Apply();
            return texture;
        }

        void OnDestroy()
        {
            if (rainTexture != null) Destroy(rainTexture);
            if (splashTexture != null) Destroy(splashTexture);
        }
    }
}
