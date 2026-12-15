using System.Collections.Generic;
using UnityEngine;
using AnimeDemo.Core;
using AnimeDemo.Enemy;
using AnimeDemo.Player;
using AnimeDemo.UI;
using AnimeDemo.Visuals;

namespace AnimeDemo.Shop
{
    /// <summary>
    /// 武器店：
    /// - 第 1 波清完后开门，可购买木棍；
    /// - 第 3 波清完后上架棍系技能「流星赶月」（购买后按 Q 释放）；
    /// - 序章通关后赠送一次武器进阶机会：木棍 → 长棍（PC 硬塑材质，免费）。
    /// </summary>
    public class WeaponShop : MonoBehaviour
    {
        [SerializeField] Vector3 counterPosition = Vector3.zero;
        [SerializeField] float interactRadius = 6f;
        [SerializeField] int stickPrice = 5;
        [SerializeField] float stickAttackBonus = 3f;
        [SerializeField] int skillPrice = 10;
        [SerializeField] float staffAttackBonus = 8f;

        EnemySpawner spawner;
        HUDController hud;
        bool unlocked;
        bool sold;
        bool skillUnlocked;
        bool skillOwned;
        bool staffUpgradeAvailable;
        bool staffOwned;
        bool promptShown;

        readonly List<string> labels = new List<string>();
        readonly List<int> actions = new List<int>();

        public bool Unlocked => unlocked;
        public bool BatSold => sold;
        public bool SkillUnlocked => skillUnlocked;
        public bool SkillOwned => skillOwned;
        public bool StaffUpgradeAvailable => staffUpgradeAvailable;
        public bool StaffOwned => staffOwned;

        /// <summary>读档用：直接恢复店铺与商品的购买状态（属性效果由 SaveSystem 统一还原）。</summary>
        public void RestoreState(bool unlockedState, bool soldState, bool skillUnlockedState,
            bool skillOwnedState, bool staffAvailableState, bool staffOwnedState)
        {
            unlocked = unlockedState;
            sold = soldState;
            skillUnlocked = skillUnlockedState;
            skillOwned = skillOwnedState;
            staffUpgradeAvailable = staffAvailableState;
            staffOwned = staffOwnedState;
        }

        public void Configure(Vector3 counter, float radius)
        {
            counterPosition = counter;
            interactRadius = radius;
        }

        void Start()
        {
            hud = FindObjectOfType<HUDController>();
            spawner = FindObjectOfType<EnemySpawner>();

            if (spawner != null) spawner.WaveCleared += OnWaveCleared;

            GameManager manager = GameManager.Instance;
            if (manager != null) manager.StateChanged += OnGameStateChanged;
        }

        void OnDestroy()
        {
            if (spawner != null) spawner.WaveCleared -= OnWaveCleared;

            GameManager manager = GameManager.Instance;
            if (manager != null) manager.StateChanged -= OnGameStateChanged;
        }

        /// <summary>序章通关（小 Boss 被击败）后，赠送一次武器进阶机会。</summary>
        void OnGameStateChanged(GameState state)
        {
            if (state != GameState.Completed || staffUpgradeAvailable || staffOwned) return;

            staffUpgradeAvailable = true;
            if (hud != null)
            {
                hud.ShowNotice(sold
                    ? "序章达成！武器店赠送一次武器进阶\n可将木棍进阶为「长棍」，回店免费领取"
                    : "序章达成！武器店赠送一次武器进阶\n购买木棍后可免费进阶为「长棍」");
            }
        }

        void OnWaveCleared(int wave)
        {
            // 第 1 波清完：武器店开门营业
            if (wave == 1 && !unlocked)
            {
                unlocked = true;
                if (hud != null) hud.ShowNotice("武器店已解锁！\n靠近店门按 F 购买木棍");
                return;
            }

            // 第 3 波清完：上架棍系技能「流星赶月」的购买资格
            if (wave == 3 && !skillUnlocked)
            {
                skillUnlocked = true;
                if (hud != null) hud.ShowNotice("武器店上架棍系技能「流星赶月」！\n靠近店门按 F 购买");
            }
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
                hud.SetPrompt("按 F 打开武器店面板");
                promptShown = true;
            }
            else
            {
                ClearPrompt();
            }

            if (near && Input.GetKeyDown(KeyCode.F))
            {
                OpenShop();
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

        void OpenShop()
        {
            labels.Clear();
            actions.Clear();

            AddRow("① 木棍", stickPrice + " 金币    攻击 +" + stickAttackBonus + " · 攻速 +18%",
                sold ? "已购买" : null, sold ? -1 : 0);

            if (skillUnlocked)
            {
                AddRow("② 流星赶月", skillPrice + " 金币    棍系技能 · 按 Q 释放（消耗 15 精神力）",
                    skillOwned ? "已领悟" : null, skillOwned ? -1 : 1);
            }

            // 序章通关后赠送的一次武器进阶（仅限木棍 → 长棍，免费）
            if (sold && (staffUpgradeAvailable || staffOwned))
            {
                AddRow("③ 长棍（进阶）",
                    "免费赠送    攻击 +" + staffAttackBonus + " · 伤害 +55% · 判定 +35% · 解锁右键前戳",
                    staffOwned ? "已进阶" : null, staffOwned ? -1 : 2);
            }

            hud.OpenShop("武器店", labels.ToArray(), OnSelect);
        }

        /// <summary>追加一行：state 非空时显示为已购买状态，action 为 -1 表示不可再买。</summary>
        void AddRow(string name, string detail, string state, int action)
        {
            labels.Add(state == null
                ? name + "    " + detail
                : name + "    " + state);
            actions.Add(action);
        }

        void OnSelect(int index)
        {
            if (index < 0 || index >= actions.Count || hud == null) return;

            switch (actions[index])
            {
                case -1:
                    hud.SetShopMessage("已经买过了");
                    break;
                case 0:
                    BuyStick();
                    break;
                case 1:
                    BuySkill();
                    break;
                case 2:
                    BuyStaffUpgrade();
                    break;
            }
        }

        /// <summary>免费把木棍进阶为长棍（序章通关赠送，仅一次）。</summary>
        void BuyStaffUpgrade()
        {
            if (!sold)
            {
                hud.SetShopMessage("需要先购买木棍");
                return;
            }

            if (staffOwned)
            {
                hud.SetShopMessage("长棍已经进阶完成");
                return;
            }

            if (!staffUpgradeAvailable)
            {
                hud.SetShopMessage("通关序章后可免费进阶");
                return;
            }

            PlayerStats stats = PlayerStats.Instance;
            if (stats == null) return;

            staffUpgradeAvailable = false;
            staffOwned = true;
            stats.AddWeaponBonus(staffAttackBonus);

            CharacterVisual visual = stats.GetComponentInChildren<CharacterVisual>();
            if (visual != null)
            {
                if (!visual.HasProgrammaticWeapon) visual.EquipStick();
                visual.UpgradeToStaff();
            }

            PlayerCombat combat = stats.GetComponent<PlayerCombat>();
            if (combat != null) combat.EquipStaff();

            hud.CloseShop();
            hud.ShowNotice("木棍已进阶为「长棍」！\nPC 硬塑棍身，攻击 +" + staffAttackBonus +
                "，普攻更重\n鼠标右键可下压前戳");
        }

        void BuyStick()
        {
            PlayerStats stats = PlayerStats.Instance;
            if (stats == null) return;

            if (!stats.TrySpendGold(stickPrice))
            {
                hud.SetShopMessage("金币不足，需要 " + stickPrice + " 金币");
                return;
            }

            sold = true;
            stats.AddWeaponBonus(stickAttackBonus);

            CharacterVisual visual = stats.GetComponentInChildren<CharacterVisual>();
            if (visual != null) visual.EquipStick();

            // 木棍有自己的攻速、手感与音效
            PlayerCombat combat = stats.GetComponent<PlayerCombat>();
            if (combat != null) combat.EquipBat();

            hud.CloseShop();
            hud.ShowNotice("获得「木棍」！攻击力 +" + stickAttackBonus + "，攻速提升");
        }

        void BuySkill()
        {
            PlayerStats stats = PlayerStats.Instance;
            if (stats == null) return;

            if (!stats.TrySpendGold(skillPrice))
            {
                hud.SetShopMessage("金币不足，需要 " + skillPrice + " 金币");
                return;
            }

            skillOwned = true;

            var skill = stats.GetComponent<StaffSkill>();
            if (skill != null) skill.Learn();

            hud.CloseShop();
            hud.ShowNotice("领悟棍系技能「流星赶月」！\n按 Q 释放（消耗 15 精神力）");
        }
    }
}
