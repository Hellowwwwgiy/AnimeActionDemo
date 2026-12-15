using System;
using UnityEngine;
using AnimeDemo.Combat;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 玩家成长：击杀敌人获得经验，升级提升生命上限、护甲与攻击力。
    /// 经验条、等级等数值由 HUD 轮询读取。
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Header("成长参数")]
        [SerializeField] int level = 1;
        [SerializeField] int experience = 0;
        [SerializeField] float healthPerLevel = 12f;
        [SerializeField] float armorPerLevel = 4f;
        [SerializeField] float attackPerLevel = 2f;
        [SerializeField] float baseArmor = 0f;
        [SerializeField] int gold = 0;
        [SerializeField] float weaponBonus = 0f;
        [Header("精神力")]
        [SerializeField] float maxSpirit = 100f;
        [SerializeField] float spiritPerLevel = 5f;
        [SerializeField] float spiritRegen = 2.5f;
        [Header("天赋")]
        [SerializeField] float bloodlustHeal = 0f;

        public static PlayerStats Instance { get; private set; }

        public int Level => level;
        public int Experience => experience;
        public int ExperienceToNext => NeededFor(level);
        public float Experience01 => (float)experience / Mathf.Max(1, ExperienceToNext);
        public float AttackBonus => (level - 1) * attackPerLevel + weaponBonus;

        // 每级成长值，供 HUD 显示
        public float HealthPerLevel => healthPerLevel;
        public float ArmorPerLevel => armorPerLevel;
        public float AttackPerLevel => attackPerLevel;

        /// <summary>当前金币数量。</summary>
        public int Gold => gold;

        /// <summary>精神力上限（初始 100，每级 +5）。</summary>
        public float MaxSpirit => maxSpirit;

        /// <summary>当前精神力。</summary>
        public float Spirit => spirit;

        /// <summary>精神力百分比，供 UI 读取。</summary>
        public float Spirit01 => maxSpirit > 0f ? Mathf.Clamp01(spirit / maxSpirit) : 0f;

        /// <summary>每级精神力成长。</summary>
        public float SpiritPerLevel => spiritPerLevel;

        /// <summary>「心流」是否生效。</summary>
        public bool FlowActive => flowTimer > 0f;

        /// <summary>移动速度倍率（心流生效时大幅提升）。</summary>
        public float MoveSpeedMultiplier => FlowActive ? 1.6f : 1f;

        /// <summary>攻击速度倍率（心流生效时大幅提升）。</summary>
        public float AttackSpeedMultiplier => FlowActive ? 1.45f : 1f;

        /// <summary>剩余的心流时间。</summary>
        public float FlowRemaining => Mathf.Max(0f, flowTimer);

        /// <summary>施加「心流」：持续 duration 秒，重复施放时取较长的时间。</summary>
        public void ApplyFlow(float duration)
        {
            flowTimer = Mathf.Max(flowTimer, duration);
        }

        void Update()
        {
            if (flowTimer > 0f) flowTimer -= Time.deltaTime;

            // 精神力随时间缓慢恢复
            if (spirit < maxSpirit)
                spirit = Mathf.Min(maxSpirit, spirit + spiritRegen * Time.deltaTime);
        }

        /// <summary>尝试消耗精神力，不足返回 false。</summary>
        public bool TrySpendSpirit(float amount)
        {
            if (amount <= 0f) return true;
            if (spirit < amount) return false;

            spirit -= amount;
            return true;
        }

        public event Action LeveledUp;
        public event Action ExperienceChanged;
        public event Action GoldChanged;

        Health health;
        float flowTimer;
        float spirit;

        void Awake()
        {
            Instance = this;

            spirit = maxSpirit;

            health = GetComponent<Health>();
            if (health != null)
            {
                // 以场景里配置的初始护甲为基础值
                health.SetArmor(baseArmor);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>给玩家加经验，可能连续触发多次升级。</summary>
        public void AddExperience(int amount)
        {
            if (amount <= 0) return;

            experience += amount;
            while (experience >= NeededFor(level))
            {
                experience -= NeededFor(level);
                LevelUp();
            }

            ExperienceChanged?.Invoke();
        }

        /// <summary>敌人死亡时调用，找不到玩家实例时安全忽略。</summary>
        public static void AwardExperience(int amount)
        {
            if (Instance != null) Instance.AddExperience(amount);
        }

        /// <summary>增加金币，用于商店购买等后续玩法。</summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;

            gold += amount;
            GoldChanged?.Invoke();
        }

        /// <summary>敌人死亡时调用，找不到玩家实例时安全忽略。</summary>
        public static void AwardGold(int amount)
        {
            if (Instance != null) Instance.AddGold(amount);
        }

        /// <summary>是否已领悟「嗜血」天赋。</summary>
        public bool BloodlustUnlocked => bloodlustHeal > 0f;

        /// <summary>领悟「嗜血」：此后每击杀一名敌人回复指定生命值。</summary>
        public void UnlockBloodlust(float healPerKill)
        {
            bloodlustHeal = Mathf.Max(0f, healPerKill);
        }

        /// <summary>敌人死亡时调用：触发「嗜血」回血，未领悟时什么也不做。</summary>
        public static void NotifyEnemyKilled()
        {
            if (Instance != null) Instance.HealFromBloodlust();
        }

        void HealFromBloodlust()
        {
            if (bloodlustHeal <= 0f || health == null) return;

            health.Heal(bloodlustHeal);
        }

        /// <summary>读档用：直接还原成长数值（等级、经验、金币、精神力、武器加成、嗜血回复）。</summary>
        public void Restore(int savedLevel, int savedExperience, int savedGold, float savedMaxSpirit,
            float savedSpirit, float savedWeaponBonus, float savedBloodlustHeal)
        {
            level = Mathf.Max(1, savedLevel);
            experience = Mathf.Max(0, savedExperience);
            gold = Mathf.Max(0, savedGold);
            maxSpirit = Mathf.Max(1f, savedMaxSpirit);
            spirit = Mathf.Clamp(savedSpirit, 0f, maxSpirit);
            weaponBonus = Mathf.Max(0f, savedWeaponBonus);
            bloodlustHeal = Mathf.Max(0f, savedBloodlustHeal);

            ExperienceChanged?.Invoke();
            GoldChanged?.Invoke();
        }

        /// <summary>尝试扣除金币，余额不足返回 false。</summary>
        public bool TrySpendGold(int amount)
        {
            if (amount <= 0) return true;
            if (gold < amount) return false;

            gold -= amount;
            GoldChanged?.Invoke();
            return true;
        }

        /// <summary>购买武器后叠加的攻击力。</summary>
        public void AddWeaponBonus(float bonus)
        {
            weaponBonus += bonus;
        }

        void LevelUp()
        {
            level++;

            if (health != null)
            {
                health.AddMaxHealth(healthPerLevel, true);
                health.AddArmor(armorPerLevel);
            }

            // 升级同时提升精神力上限并回满
            maxSpirit += spiritPerLevel;
            spirit = maxSpirit;

            LeveledUp?.Invoke();
        }

        /// <summary>升到下一级所需经验：20、30、40……</summary>
        static int NeededFor(int lv)
        {
            return 20 + (lv - 1) * 10;
        }
    }
}
