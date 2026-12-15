using UnityEngine;
using AnimeDemo.Core;
using AnimeDemo.Combat;
using AnimeDemo.Player;
using AnimeDemo.UI;

namespace AnimeDemo.Spells
{
    public enum SpellType
    {
        None = 0,
        Flow = 1
    }

    /// <summary>
    /// 三个魔法槽（对应数字键 1/2/3）。
    /// 在魔法楼购买的魔法先存入空槽，按键施放后消耗该槽。
    /// </summary>
    public class PlayerSpellbook : MonoBehaviour
    {
        public const int SlotCount = 3;

        [SerializeField] SpellType[] slots = new SpellType[SlotCount];

        HUDController hud;
        PlayerStats stats;
        Health health;

        /// <summary>读取某个槽位里的魔法。</summary>
        public SpellType GetSlot(int index)
        {
            if (index < 0 || index >= SlotCount) return SpellType.None;
            return slots[index];
        }

        /// <summary>是否还有空槽。</summary>
        public bool HasEmptySlot
        {
            get
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    if (slots[i] == SpellType.None) return true;
                }
                return false;
            }
        }

        /// <summary>是否已经学会某个魔法。</summary>
        public bool HasSpell(SpellType type)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == type) return true;
            }
            return false;
        }

        /// <summary>施放某个魔法需要的精神力。</summary>
        public static float CostOf(SpellType type)
        {
            switch (type)
            {
                case SpellType.Flow: return 30f;
                default: return 0f;
            }
        }

        /// <summary>魔法的显示名。</summary>
        public static string DisplayName(SpellType type)
        {
            switch (type)
            {
                case SpellType.Flow: return "心流";
                default: return "空";
            }
        }

        /// <summary>把魔法放进第一个空槽，没有空槽返回 false。</summary>
        public bool AddSpell(SpellType type)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != SpellType.None) continue;

                slots[i] = type;
                return true;
            }

            return false;
        }

        void Awake()
        {
            stats = GetComponent<PlayerStats>();
            health = GetComponent<Health>();
        }

        void Start()
        {
            hud = FindObjectOfType<HUDController>();
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlayable) return;
            if (health != null && health.IsDead) return;

            for (int i = 0; i < SlotCount; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) TryCast(i);
            }
        }

        void TryCast(int index)
        {
            SpellType type = slots[index];
            if (type == SpellType.None || stats == null) return;

            // 魔法已永久学会，施放只消耗精神力
            float cost = CostOf(type);
            if (!stats.TrySpendSpirit(cost))
            {
                if (hud != null) hud.ShowNotice("精神力不足（需要 " + Mathf.RoundToInt(cost) + "）");
                return;
            }

            switch (type)
            {
                case SpellType.Flow:
                    stats.ApplyFlow(3f);
                    break;
            }

            if (hud != null) hud.ShowNotice("施放「" + DisplayName(type) + "」");
        }
    }
}
