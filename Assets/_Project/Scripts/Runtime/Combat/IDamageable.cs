using UnityEngine;

namespace AnimeDemo.Combat
{
    /// <summary>可受击对象统一接口。</summary>
    public interface IDamageable
    {
        bool IsDead { get; }
        void TakeDamage(DamageInfo info);
    }

    /// <summary>可被玩家攻击击退的目标（小兵与 Boss 共用）。</summary>
    public interface IKnockbackReceiver
    {
        void ApplyKnockback(Vector3 velocity);
    }

    /// <summary>一次伤害的数据载体。</summary>
    public struct DamageInfo
    {
        public float Amount;
        public Vector3 HitPoint;
        public Vector3 HitDirection;
        public GameObject Source;

        public DamageInfo(float amount, Vector3 hitPoint, Vector3 hitDirection, GameObject source)
        {
            Amount = amount;
            HitPoint = hitPoint;
            HitDirection = hitDirection;
            Source = source;
        }
    }
}
