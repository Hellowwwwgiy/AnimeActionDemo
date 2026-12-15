using UnityEngine;

namespace AnimeDemo.Combat
{
    /// <summary>
    /// 受击闪白：通过 MaterialPropertyBlock 修改着色器里的 _Flash，
    /// 不产生材质实例，多个敌人共用一个材质也没问题。
    /// </summary>
    public class DamageFlash : MonoBehaviour
    {
        [SerializeField] float duration = 0.12f;
        [SerializeField] Color flashColor = Color.white;

        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        Renderer[] renderers;
        MaterialPropertyBlock block;
        float timer;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(block);
                block.SetFloat(FlashId, 0f);
                renderers[i].SetPropertyBlock(block);
            }
        }

        public void Flash()
        {
            timer = duration;
        }

        void Update()
        {
            if (timer <= 0f) return;

            timer -= Time.deltaTime;
            float value = Mathf.Clamp01(timer / duration);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(block);
                block.SetFloat(FlashId, value);
                block.SetColor(FlashColorId, flashColor);
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
