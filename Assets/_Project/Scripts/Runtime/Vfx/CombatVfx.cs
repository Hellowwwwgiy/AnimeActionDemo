using UnityEngine;

namespace AnimeDemo.Vfx
{
    /// <summary>
    /// 战斗特效：命中火花与冲刺残影。
    /// 全部由代码生成（粒子 + 网格克隆），不依赖任何美术资源。
    /// </summary>
    public static class CombatVfx
    {
        static ParticleSystem sparkSystem;

        /// <summary>在命中点沿指定方向喷射火花。</summary>
        public static void EmitImpact(Vector3 position, Vector3 direction, Color color)
        {
            EnsureSparkSystem();
            if (sparkSystem == null) return;

            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            direction.Normalize();

            const int sparkCount = 10;
            for (int i = 0; i < sparkCount; i++)
            {
                Vector3 spread = Random.insideUnitSphere * 0.45f;
                Vector3 velocity = (direction + spread).normalized * Random.Range(3.5f, 7.5f);

                var emitParams = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = velocity,
                    startLifetime = Random.Range(0.14f, 0.3f),
                    startSize = Random.Range(0.05f, 0.12f),
                    startColor = color
                };

                sparkSystem.Emit(emitParams, 1);
            }
        }

        /// <summary>克隆一次角色网格，生成半透明残影并淡出。</summary>
        public static void SpawnDashGhost(Transform visualRoot)
        {
            if (visualRoot == null) return;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;

            var ghostRoot = new GameObject("DashGhost");
            ghostRoot.transform.SetPositionAndRotation(visualRoot.position, visualRoot.rotation);

            MeshFilter[] filters = visualRoot.GetComponentsInChildren<MeshFilter>();
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null) continue;

                var part = new GameObject(filter.gameObject.name + "_Ghost");
                part.transform.SetParent(ghostRoot.transform, false);
                part.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                part.transform.localScale = filter.transform.lossyScale;

                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;

                var renderer = part.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var material = new Material(shader) { mainTexture = Texture2D.whiteTexture };
                material.color = new Color(0.35f, 0.8f, 1f, 0.35f);
                renderer.sharedMaterial = material;
            }

            ghostRoot.AddComponent<GhostFader>();
        }

        static void EnsureSparkSystem()
        {
            if (sparkSystem != null) return;

            var go = new GameObject("CombatVfx_Spark");
            Object.DontDestroyOnLoad(go);

            sparkSystem = go.AddComponent<ParticleSystem>();
            sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparkSystem.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = 0.25f;
            main.startSpeed = 0f;
            main.startSize = 0.08f;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 3.5f;

            // 只通过代码 Emit，不自动喷射
            var emission = sparkSystem.emission;
            emission.enabled = false;

            var renderer = sparkSystem.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.2f;
            renderer.velocityScale = 0.06f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = CreateSparkMaterial();

            sparkSystem.Play();
        }

        static Material CreateSparkMaterial()
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var material = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            return material;
        }
    }

    /// <summary>残影淡出：按时间降低透明度，结束后销毁。</summary>
    public class GhostFader : MonoBehaviour
    {
        [SerializeField] float duration = 0.28f;
        [SerializeField] float baseAlpha = 0.35f;

        Renderer[] renderers;
        MaterialPropertyBlock block;
        float timer;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            timer += Time.deltaTime;
            float alpha = Mathf.Clamp01(1f - timer / duration) * baseAlpha;

            if (block == null) block = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;

                block.SetColor("_Color", new Color(0.35f, 0.8f, 1f, alpha));
                renderers[i].SetPropertyBlock(block);
            }

            if (timer >= duration) Destroy(gameObject);
        }
    }
}
