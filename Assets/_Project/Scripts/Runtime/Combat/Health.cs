using System;
using UnityEngine;

namespace AnimeDemo.Combat
{
    /// <summary>血量、护甲与死亡事件，玩家和敌人都复用这一份。</summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] float maxHealth = 100f;
        [SerializeField] float armor = 0f;
        [SerializeField] float defenseMultiplier = 1f;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }

        /// <summary>护甲值，按 100/(100+护甲) 的比例减伤。</summary>
        public float Armor => armor;

        public bool IsDead { get; private set; }

        /// <summary>冲刺无敌帧等临时无敌。</summary>
        public bool Invulnerable { get; set; }

        public event Action<float, float> HealthChanged; // 当前值, 最大值
        public event Action<DamageInfo> Damaged;
        public event Action Died;

        DamageFlash flash;

        void Awake()
        {
            CurrentHealth = maxHealth;
            flash = GetComponent<DamageFlash>();
        }

        /// <summary>在编辑器/生成器里初始化最大生命值与护甲。</summary>
        public void Configure(float max, float armorValue = 0f)
        {
            maxHealth = Mathf.Max(1f, max);
            armor = Mathf.Max(0f, armorValue);
            CurrentHealth = maxHealth;
        }

        public void SetArmor(float value)
        {
            armor = Mathf.Max(0f, value);
        }

        /// <summary>基础防御系数：受到的伤害再除以该系数（天赋「铁布衫」×1.25）。</summary>
        public float DefenseMultiplier => defenseMultiplier;

        public void SetDefenseMultiplier(float value)
        {
            defenseMultiplier = Mathf.Max(1f, value);
        }

        /// <summary>提升生命上限，healByDelta 为 true 时会同时回复等量生命。</summary>
        public void AddMaxHealth(float delta, bool healByDelta)
        {
            if (delta <= 0f) return;

            maxHealth += delta;
            if (healByDelta && !IsDead)
                CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + delta);

            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        public void AddArmor(float delta)
        {
            if (delta <= 0f) return;

            armor += delta;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || Invulnerable || info.Amount <= 0f) return;

            // 护甲减伤：护甲 100 时受到的伤害减半；再按防御系数（铁布衫）进一步降低，至少造成 1 点
            float mitigated = info.Amount * 100f / (100f + Mathf.Max(0f, armor));
            mitigated = Mathf.Max(1f, mitigated / Mathf.Max(1f, defenseMultiplier));

            CurrentHealth = Mathf.Max(0f, CurrentHealth - mitigated);
            if (flash != null) flash.Flash();

            Damaged?.Invoke(info);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f) Die();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;

            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>读档用：直接还原生命上限、当前生命、护甲与防御系数。</summary>
        public void Restore(float savedMaxHealth, float savedCurrentHealth, float savedArmor, float savedDefense)
        {
            maxHealth = Mathf.Max(1f, savedMaxHealth);
            CurrentHealth = Mathf.Clamp(savedCurrentHealth, 0f, maxHealth);
            armor = Mathf.Max(0f, savedArmor);
            defenseMultiplier = Mathf.Max(0.01f, savedDefense);
            IsDead = false;

            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        void Die()
        {
            if (IsDead) return;

            IsDead = true;
            Died?.Invoke();
        }
    }
}
