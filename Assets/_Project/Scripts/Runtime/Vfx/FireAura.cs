using UnityEngine;

namespace AnimeDemo.Vfx
{
    /// <summary>
    /// 小 Boss 身上的火焰光环：代码生成的粒子系统，贴着身体向上舔舐的小簇火焰。
    /// 进入狂暴时可以调高强度（更密、更大）。
    /// </summary>
    public class FireAura : MonoBehaviour
    {
        [SerializeField] float radius = 0.45f;
        [SerializeField] float heightOffset = 0.2f;
        [SerializeField] float baseRate = 55f;

        ParticleSystem flames;
        ParticleSystemRenderer flameRenderer;

        void Start()
        {
            Build();
        }

        void Build()
        {
            if (flames != null) return;

            var go = new GameObject("FlameAura");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, heightOffset, 0f);

            flames = go.AddComponent<ParticleSystem>();
            flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = flames.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.62f, 0.12f, 0.9f), new Color(1f, 0.22f, 0.05f, 0.8f));
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.45f; // 负重力：火焰向上飘

            var emission = flames.emission;
            emission.rateOverTime = baseRate;

            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 1f; // 只从体表喷出

            // 颜色：橙黄 -> 红 -> 暗红消散
            var colorOverLifetime = flames.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.45f),
                    new GradientColorKey(new Color(0.55f, 0.06f, 0.02f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.55f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = gradient;

            var sizeOverLifetime = flames.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.15f)));

            flameRenderer = go.GetComponent<ParticleSystemRenderer>();
            flameRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            flameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flameRenderer.receiveShadows = false;
            flameRenderer.material = CreateFlameMaterial();

            flames.Play();
        }

        Material CreateFlameMaterial()
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var material = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            return material;
        }

        /// <summary>狂暴时火焰变旺（倍率 1 为常态）。</summary>
        public void SetIntensity(float multiplier)
        {
            if (flames == null) return;

            var emission = flames.emission;
            emission.rateOverTime = baseRate * Mathf.Max(0.2f, multiplier);

            var main = flames.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f * multiplier, 0.34f * multiplier);
        }
    }
}
