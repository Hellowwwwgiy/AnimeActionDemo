using UnityEngine;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Player;
using AnimeDemo.UI;

namespace AnimeDemo.Shop
{
    /// <summary>
    /// 天赋室：击败第 4 波小 Boss（序章通关）后解锁，靠近楼门按 F 打开天赋面板。
    /// 意识类「嗜血」：击杀敌人回复生命；肉身类「铁布衫」：基础防御系数 ×1.25。
    /// </summary>
    public class TalentShop : MonoBehaviour
    {
        [SerializeField] Vector3 counterPosition = Vector3.zero;
        [SerializeField] float interactRadius = 6f;
        [SerializeField] int bloodlustPrice = 20;
        [SerializeField] float bloodlustHeal = 2f;
        [SerializeField] int ironShirtPrice = 50;
        [SerializeField] float ironShirtScale = 1.25f;

        HUDController hud;
        AnimeDemo.Enemy.EnemySpawner spawner;
        bool unlocked;
        bool bloodlustOwned;
        bool ironShirtOwned;
        bool promptShown;

        public void Configure(Vector3 counter, float radius)
        {
            counterPosition = counter;
            interactRadius = radius;
        }

        public bool Unlocked => unlocked;
        public bool BloodlustOwned => bloodlustOwned;
        public bool IronShirtOwned => ironShirtOwned;

        /// <summary>读档用：恢复解锁与已购状态（天赋效果由 SaveSystem 统一还原）。</summary>
        public void RestoreState(bool unlockedState, bool bloodlustState, bool ironShirtState)
        {
            unlocked = unlockedState;
            bloodlustOwned = bloodlustState;
            ironShirtOwned = ironShirtState;
        }

        void Start()
        {
            hud = FindObjectOfType<HUDController>();
            spawner = FindObjectOfType<AnimeDemo.Enemy.EnemySpawner>();

            GameManager manager = GameManager.Instance;
            if (manager != null) manager.StateChanged += OnGameStateChanged;
        }

        void OnDestroy()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null) manager.StateChanged -= OnGameStateChanged;
        }

        /// <summary>
        /// 解锁时机严格绑定"序章通关"，也就是第 4 波小 Boss 被击败的那一刻。
        /// 不再监听清波事件，避免波次编号变化时提前解锁。
        /// </summary>
        void OnGameStateChanged(GameState state)
        {
            if (state == GameState.Completed) Unlock();
        }

        /// <summary>
        /// 解锁时机严格绑定"小 Boss 被击杀"：既要求全局状态进入通关，
        /// 也要求刷怪器记录了 Boss 的死亡，避免波次异常时提前开放。
        /// </summary>
        void Unlock()
        {
            if (unlocked) return;

            GameManager manager = GameManager.Instance;
            if (manager != null && manager.State != GameState.Completed) return;

            if (spawner != null && !spawner.BossDefeated) return;

            unlocked = true;
            Debug.Log("AnimeDemo：天赋室已解锁（BossDefeated=" +
                      (spawner != null ? spawner.BossDefeated.ToString() : "无刷怪器") + "）。");
            StartCoroutine(NotifyUnlock());
        }

        /// <summary>通关面板会先占据屏幕中心，等它自动收起后再弹提示，避免被盖住。</summary>
        System.Collections.IEnumerator NotifyUnlock()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.State == GameState.Completed)
            {
                yield return new WaitForSecondsRealtime(6.5f);
            }

            // 等待期间可能已经读档回到了更早的时间点，此时不该再提示解锁
            if (!unlocked) yield break;

            if (hud != null)
            {
                hud.ShowNotice("天赋室已解锁！\n嗜血 20 金币　铁布衫 50 金币\n靠近楼门按 F 领悟");
            }
        }

        void Update()
        {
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

            if (!unlocked)
            {
                // 未解锁时也给一句提示，方便确认自己走到的是天赋室门口
                if (near)
                {
                    hud.SetPrompt("天赋室（击败第 4 波 Boss 后开放）");
                    promptShown = true;
                }
                else
                {
                    ClearPrompt();
                }
                return;
            }

            if (near)
            {
                hud.SetPrompt("按 F 打开天赋室面板");
                promptShown = true;
            }
            else
            {
                ClearPrompt();
            }

            if (near && Input.GetKeyDown(KeyCode.F))
            {
                hud.OpenShop("天赋室", BuildLabels(), OnSelect);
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

        string[] BuildLabels()
        {
            return new[]
            {
                "① 【意识】嗜血    " + (bloodlustOwned
                    ? "已领悟    击杀敌人回复 " + bloodlustHeal + " 点生命"
                    : bloodlustPrice + " 金币    击杀敌人回复 " + bloodlustHeal + " 点生命"),
                "② 【肉身】铁布衫    " + (ironShirtOwned
                    ? "已领悟    基础防御系数 ×" + ironShirtScale
                    : ironShirtPrice + " 金币    基础防御系数 ×" + ironShirtScale)
            };
        }

        /// <summary>面板里选中天赋：0 嗜血，1 铁布衫。</summary>
        void OnSelect(int index)
        {
            PlayerStats stats = PlayerStats.Instance;
            if (stats == null || hud == null) return;

            if (index == 0) BuyBloodlust(stats);
            else if (index == 1) BuyIronShirt(stats);
        }

        void BuyBloodlust(PlayerStats stats)
        {
            if (bloodlustOwned)
            {
                hud.SetShopMessage("已经领悟「嗜血」了");
                return;
            }

            if (!stats.TrySpendGold(bloodlustPrice))
            {
                hud.SetShopMessage("金币不足，需要 " + bloodlustPrice + " 金币");
                return;
            }

            bloodlustOwned = true;
            stats.UnlockBloodlust(bloodlustHeal);

            hud.CloseShop();
            hud.ShowNotice("领悟天赋「嗜血」！\n击杀敌人回复 " + bloodlustHeal + " 点生命");
        }

        void BuyIronShirt(PlayerStats stats)
        {
            if (ironShirtOwned)
            {
                hud.SetShopMessage("已经领悟「铁布衫」了");
                return;
            }

            if (!stats.TrySpendGold(ironShirtPrice))
            {
                hud.SetShopMessage("金币不足，需要 " + ironShirtPrice + " 金币");
                return;
            }

            ironShirtOwned = true;
            Health health = stats.GetComponent<Health>();
            if (health != null) health.SetDefenseMultiplier(ironShirtScale);

            hud.CloseShop();
            hud.ShowNotice("领悟天赋「铁布衫」！\n基础防御系数 ×" + ironShirtScale + "，受到的伤害降低");
        }
    }
}
