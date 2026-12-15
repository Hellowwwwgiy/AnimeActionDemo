using System.Collections.Generic;
using UnityEngine;

namespace AnimeDemo.Combat
{
    /// <summary>
    /// 近战判定：用球形重叠查询找出目标，同一次挥砍对同一个目标只结算一次。
    /// 不依赖 Trigger，因此不需要额外配置 Rigidbody。
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        [SerializeField] LayerMask targetMask = ~0;

        readonly Collider[] buffer = new Collider[32];
        readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

        /// <summary>每段攻击开始时调用，清空已命中列表。</summary>
        public void BeginSwing()
        {
            hitTargets.Clear();
        }

        public int Strike(Vector3 center, float radius, DamageInfo info, List<Collider> hitResults = null)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, buffer, targetMask, QueryTriggerInteraction.Ignore);
            int hits = 0;

            for (int i = 0; i < count; i++)
            {
                Collider col = buffer[i];
                if (col == null) continue;
                if (col.transform.root == transform.root) continue;

                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead) continue;
                if (hitTargets.Contains(target)) continue;

                hitTargets.Add(target);
                target.TakeDamage(info);
                if (hitResults != null) hitResults.Add(col);
                hits++;
            }

            return hits;
        }
    }
}
