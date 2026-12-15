using UnityEngine;
using AnimeDemo.Core;
using AnimeDemo.Enemy;
using AnimeDemo.Player;
using AnimeDemo.Spells;
using AnimeDemo.UI;

namespace AnimeDemo.Shop
{
    /// <summary>
    /// 魔法楼：第 2 波敌人清完后解锁，靠近楼门按 F 打开魔法面板，
    /// 花金币施放「心流」——短时间内大幅提升移速与攻速。
    /// </summary>
    public class MagicShop : MonoBehaviour
    {
        [SerializeField] Vector3 counterPosition = Vector3.zero;
        [SerializeField] float interactRadius = 6f;
        [SerializeField] int flowPrice = 8;
        [SerializeField] float flowDuration = 3f;

        EnemySpawner spawner;
        HUDController hud;
        bool unlocked;
        bool promptShown;

        public void Configure(Vector3 counter, float radius)
        {
            counterPosition = counter;
            interactRadius = radius;
        }

        public bool Unlocked => unlocked;

        /// <summary>读档用：恢复解锁状态。</summary>
        public void RestoreState(bool unlockedState)
        {
            unlocked = unlockedState;
        }

        void Start()
        {
            hud = FindObjectOfType<HUDController>();
            spawner = FindObjectOfType<EnemySpawner>();

            if (spawner != null) spawner.WaveCleared += OnWaveCleared;
        }

        void OnDestroy()
        {
            if (spawner != null) spawner.WaveCleared -= OnWaveCleared;
        }

        void OnWaveCleared(int wave)
        {
            // 只在第 2 波清完时解锁
            if (wave != 2 || unlocked) return;

            unlocked = true;
            if (hud != null) hud.ShowNotice("魔法楼已解锁！\n靠近楼门按 F 查看魔法");
        }

        void Update()
        {
            if (!unlocked) return;

            PlayerStats stats = PlayerStats.Instance;
            if (stats == null) return;

            GameManager manager = GameManager.Instance;
            if (manager != null && !manager.IsPlayable)
            {
                ClearPrompt();
                return;
            }

            if (hud == null || hud.ShopOpen) return;

            float distance = Vector3.Distance(stats.transform.position, counterPosition);
            bool near = distance <= interactRadius;

            if (near)
            {
                hud.SetPrompt("按 F 打开魔法楼面板");
                promptShown = true;
            }
            else
            {
                ClearPrompt();
            }

            if (near && Input.GetKeyDown(KeyCode.F))
            {
                hud.OpenShop("魔法楼", new[]
                {
                    "① 心流    " + flowPrice + " 金币    移速 +60% · 攻速 +45% · " +
                    flowDuration + " 秒 · 消耗 30 精神力"
                }, OnSelect);
                promptShown = false;
            }
        }

        /// <summary>只清除自己显示的提示，避免把其他建筑的提示一起清掉。</summary>
        void ClearPrompt()
        {
            if (!promptShown) return;

            promptShown = false;
            if (hud != null) hud.SetPrompt(null);
        }

        /// <summary>商店面板里选中魔法（第 0 项：心流，可重复购买）。</summary>
        void OnSelect(int index)
        {
            if (index != 0) return;

            PlayerStats stats = PlayerStats.Instance;
            if (stats == null || hud == null) return;

            PlayerSpellbook spellbook = stats.GetComponent<PlayerSpellbook>();

            // 魔法永久学会，同一魔法不重复出售
            if (spellbook != null && spellbook.HasSpell(SpellType.Flow))
            {
                hud.SetShopMessage("已经学会「心流」了");
                return;
            }

            // 槽位满了就不再扣钱
            if (spellbook != null && !spellbook.HasEmptySlot)
            {
                hud.SetShopMessage("魔法槽已满（1-3 都被占用）");
                return;
            }

            if (!stats.TrySpendGold(flowPrice))
            {
                hud.SetShopMessage("金币不足，需要 " + flowPrice + " 金币");
                return;
            }

            if (spellbook != null) spellbook.AddSpell(SpellType.Flow);

            hud.CloseShop();
            hud.ShowNotice("学会「心流」！\n按 1-3 施放（消耗 " +
                Mathf.RoundToInt(PlayerSpellbook.CostOf(SpellType.Flow)) + " 精神力）");
        }
    }
}
