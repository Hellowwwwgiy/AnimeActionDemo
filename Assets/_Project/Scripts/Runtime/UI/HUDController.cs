using UnityEngine;
using UnityEngine.UI;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Enemy;
using AnimeDemo.Player;
using AnimeDemo.Spells;

namespace AnimeDemo.UI
{
    /// <summary>
    /// HUD 全部用代码搭建（血条、连击数、波次、操作提示、暂停/失败提示），
    /// 避免手写大量 UGUI 的 YAML。
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [SerializeField] Health playerHealth;
        [SerializeField] PlayerCombat combat;
        [SerializeField] EnemySpawner spawner;
        [SerializeField] PlayerStats stats;
        PlayerSpellbook spellbook;
        [SerializeField] string levelTitle = "序章 · 霓虹街口";

        Font font;
        Image hpFill;
        Image xpFill;
        Text hpText;
        Text levelText;
        Text armorText;
        Text spiritText;
        Text xpText;
        Text goldText;
        Text fpsText;
        float fpsTimer;
        int fpsFrames;
        Text comboText;
        Text waveText;
        Text titleText;
        Text stateText;
        Text levelUpText;
        Text levelUpDetailText;
        Text goldGainText;
        Text noticeText;
        Text promptText;
        float noticeTimer;
        // 提示排队：同一帧里可能同时有"通关""解锁"等多条提示，逐条播放避免互相覆盖
        readonly System.Collections.Generic.Queue<string> noticeQueue =
            new System.Collections.Generic.Queue<string>();
        GameObject shopPanel;
        Text shopTitleText;
        Text shopGoldText;
        Text shopMessageText;
        Image[] shopRows = new Image[0];
        Text[] shopRowTexts = new Text[0];
        System.Action<int> shopSelectHandler;
        int shopItemCount;
        bool shopOpen;
        bool shopPausedGame;

        /// <summary>商店面板是否打开。</summary>
        public bool ShopOpen => shopOpen;
        GameObject characterPanel;
        Text panelAttributes;
        Text panelSkills;
        Text[] saveSlotTexts;
        bool needSlotRefresh = true;
        bool characterPanelOpen;
        PlayerSkillLoadout loadout;

        /// <summary>角色面板是否打开（技能槽改键需要用到）。</summary>
        public bool CharacterPanelOpen => characterPanelOpen;
        bool panelPausedGame;
        float levelUpTimer;
        float goldGainTimer;
        int lastGold = -1;

        public void Configure(Health health, PlayerCombat playerCombat, EnemySpawner enemySpawner,
            string title = null, PlayerStats playerStats = null)
        {
            playerHealth = health;
            combat = playerCombat;
            spawner = enemySpawner;
            stats = playerStats;
            if (!string.IsNullOrEmpty(title)) levelTitle = title;

            if (spawner != null) spawner.WaveCleared += OnWaveClearedNotice;
        }

        /// <summary>每波清完时弹出准备提示，避免玩家没注意到顶部条上的倒计时。</summary>
        void OnWaveClearedNotice(int wave)
        {
            if (spawner == null || wave >= spawner.FinalWave) return;

            ShowNotice("第 " + wave + " 波清完！\n" + Mathf.RoundToInt(spawner.SpawnDelay) + " 秒后刷新下一波");
        }

        /// <summary>屏幕中上方弹出通用通知（解锁、购买结果等）。正在显示时会自动排队。</summary>
        public void ShowNotice(string message)
        {
            if (noticeText == null) return;

            if (noticeTimer > 0f && noticeText.enabled)
            {
                // 队列兜底，避免异常情况下堆积过多提示
                if (noticeQueue.Count < 4) noticeQueue.Enqueue(message);
                return;
            }

            DisplayNotice(message);
        }

        void DisplayNotice(string message)
        {
            if (noticeText == null) return;

            noticeText.text = message;
            noticeText.color = new Color(noticeText.color.r, noticeText.color.g, noticeText.color.b, 1f);
            noticeText.rectTransform.anchoredPosition = new Vector2(0f, 150f);
            noticeTimer = 3f;
            noticeText.enabled = true;

            // 通关面板等后创建的 UI 会盖在提示上层，这里把提示提到最前，保证一定看得见
            noticeText.transform.SetAsLastSibling();
        }

        /// <summary>屏幕下方的交互提示，传 null 隐藏。</summary>
        public void SetPrompt(string message)
        {
            if (promptText == null) return;

            bool show = !string.IsNullOrEmpty(message);
            promptText.enabled = show;
            if (show) promptText.text = message;
        }

        /// <summary>打开商店面板：items 为每行商品文案，onSelect 返回被选中行的下标。</summary>
        public void OpenShop(string title, string[] itemLabels, System.Action<int> onSelect)
        {
            if (shopPanel == null) return;

            shopTitleText.text = title;
            shopSelectHandler = onSelect;
            shopItemCount = itemLabels == null ? 0 : Mathf.Min(itemLabels.Length, shopRows.Length);

            for (int i = 0; i < shopRows.Length; i++)
            {
                bool used = i < shopItemCount;
                shopRows[i].gameObject.SetActive(used);
                if (used) shopRowTexts[i].text = itemLabels[i];
            }

            if (shopGoldText != null && stats != null) shopGoldText.text = "持有金币 " + stats.Gold;
            if (shopMessageText != null) shopMessageText.text = string.Empty;

            shopPanel.SetActive(true);
            shopOpen = true;

            if (characterPanelOpen) SetCharacterPanel(false);
            SetPrompt(null);

            GameManager manager = GameManager.Instance;
            if (manager != null && manager.IsPlayable)
            {
                manager.SetState(GameState.Paused);
                shopPausedGame = true;
            }
        }

        /// <summary>关闭商店面板并恢复游戏。</summary>
        public void CloseShop()
        {
            CloseShop(true);
        }

        void CloseShop(bool resume)
        {
            if (!shopOpen) return;

            shopOpen = false;
            if (shopPanel != null) shopPanel.SetActive(false);

            bool wasPaused = shopPausedGame;
            shopPausedGame = false;

            if (resume && wasPaused)
            {
                GameManager manager = GameManager.Instance;
                if (manager != null) manager.ResumeFromPause();
            }
        }

        /// <summary>在商店面板底部显示一行提示，例如金币不足。</summary>
        public void SetShopMessage(string message)
        {
            if (shopMessageText != null) shopMessageText.text = message;
        }

        /// <summary>通关面板停留时间（秒），之后自动收起，玩家可以继续自由活动。</summary>
        [SerializeField] float completedPanelSeconds = 6f;

        float completedTimer;
        bool completedPanelStarted;

        /// <summary>创建一个面板内的小按钮（角色面板的保存 / 读取进度）。</summary>
        Button CreatePanelButton(Transform parent, string name, string label, Vector2 anchoredPosition,
            Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;

            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            Text text = CreateText(go.transform, "Label", label, 20, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);

            return button;
        }

        void Awake()
        {
            try
            {
                Build();
            }
            catch (System.Exception e)
            {
                // HUD 是在运行时用代码搭建的，一旦中途抛异常，后面的 UI 会整体缺失，
                // 这里把错误打出来，避免"界面莫名消失"却查不到原因
                Debug.LogError("[HUD] 构建失败：" + e);
            }

            spellbook = stats != null ? stats.GetComponent<PlayerSpellbook>() : null;
            loadout = stats != null ? stats.GetComponent<PlayerSkillLoadout>() : null;

            if (stats != null)
            {
                lastGold = stats.Gold;
                stats.LeveledUp += OnLeveledUp;
            }
        }

        void OnDestroy()
        {
            if (stats != null) stats.LeveledUp -= OnLeveledUp;
        }

        void OnLeveledUp()
        {
            levelUpTimer = 1.8f;

            if (levelUpText != null)
            {
                levelUpText.text = "LEVEL UP!   Lv." + stats.Level;
                levelUpText.enabled = true;
            }

            if (levelUpDetailText != null)
            {
                levelUpDetailText.text =
                    "生命上限 +" + Mathf.RoundToInt(stats.HealthPerLevel) +
                    "    护甲 +" + Mathf.RoundToInt(stats.ArmorPerLevel) +
                    "    攻击 +" + Mathf.RoundToInt(stats.AttackPerLevel) +
                    "    精神力上限 +" + Mathf.RoundToInt(stats.SpiritPerLevel);
                levelUpDetailText.enabled = true;
            }
        }

        void Update()
        {
            UpdateFps();

            if (hpFill != null && playerHealth != null)
            {
                float ratio = playerHealth.MaxHealth > 0f
                    ? playerHealth.CurrentHealth / playerHealth.MaxHealth
                    : 0f;

                hpFill.fillAmount = Mathf.Lerp(hpFill.fillAmount, ratio, Time.unscaledDeltaTime * 12f);

                if (hpText != null)
                    hpText.text = Mathf.CeilToInt(playerHealth.CurrentHealth) + " / " + Mathf.CeilToInt(playerHealth.MaxHealth);
            }

            if (comboText != null && combat != null)
                comboText.text = combat.IsAttacking && combat.ComboIndex > 0 ? "COMBO  x" + (combat.ComboIndex + 1) : string.Empty;

            // ---------- 等级 / 经验 / 护甲 ----------
            if (stats != null)
            {
                if (levelText != null) levelText.text = "Lv." + stats.Level;
                if (xpFill != null) xpFill.fillAmount = stats.Experience01;
                if (xpText != null) xpText.text = "EXP " + stats.Experience + " / " + stats.ExperienceToNext;
                if (armorText != null && playerHealth != null)
                    armorText.text = "护甲 " + Mathf.RoundToInt(playerHealth.Armor);
                if (goldText != null)
                    goldText.text = "金币 " + stats.Gold;
                if (spiritText != null)
                    spiritText.text = "精神力 " + Mathf.CeilToInt(stats.Spirit) + " / " +
                                      Mathf.RoundToInt(stats.MaxSpirit);

                // 金币增加时弹出“+N 金币”
                if (lastGold >= 0 && stats.Gold > lastGold)
                {
                    goldGainTimer = 1.2f;
                    if (goldGainText != null)
                    {
                        goldGainText.text = "+" + (stats.Gold - lastGold) + " 金币";
                        goldGainText.enabled = true;
                    }
                }
                lastGold = stats.Gold;
            }

            // ---------- 角色信息面板（Tab 开关，打开时暂停游戏） ----------
            GameManager manager = GameManager.Instance;

            // 面板暂停期间按 Esc 恢复游戏时，自动收起面板
            if (characterPanelOpen && panelPausedGame &&
                manager != null && manager.State != GameState.Paused)
            {
                SetCharacterPanel(false);
            }

            if (Input.GetKeyDown(KeyCode.Tab) && !shopOpen &&
                (manager == null || manager.State != GameState.GameOver))
            {
                SetCharacterPanel(!characterPanelOpen);
            }

            // ---------- 商店面板输入 ----------
            if (shopOpen)
            {
                // 被外部恢复（例如按 Esc）时自动收起面板
                if (manager != null && manager.State != GameState.Paused)
                {
                    CloseShop(false);
                }
                else
                {
                    if (Input.GetKeyDown(KeyCode.Escape))
                    {
                        // 恢复交给 GameManager 处理，这里只收起面板
                        CloseShop(false);
                    }
                    else
                    {
                        for (int i = 0; i < shopItemCount; i++)
                        {
                            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                            {
                                if (shopSelectHandler != null) shopSelectHandler(i);
                                break;
                            }
                        }
                    }

                    if (shopGoldText != null && stats != null)
                        shopGoldText.text = "持有金币 " + stats.Gold;
                }
            }

            if (characterPanelOpen) RefreshCharacterPanel();

            // ---------- 升级提示淡出 ----------
            if (levelUpTimer > 0f)
            {
                levelUpTimer -= Time.unscaledDeltaTime;

                float alpha = Mathf.Clamp01(levelUpTimer / 1.8f);
                float rise = (1.8f - levelUpTimer) * 24f;

                if (levelUpText != null)
                {
                    levelUpText.enabled = true;

                    Color color = levelUpText.color;
                    color.a = alpha;
                    levelUpText.color = color;

                    levelUpText.rectTransform.anchoredPosition = new Vector2(0f, -150f + rise);
                }

                if (levelUpDetailText != null)
                {
                    levelUpDetailText.enabled = true;

                    Color color = levelUpDetailText.color;
                    color.a = alpha;
                    levelUpDetailText.color = color;

                    levelUpDetailText.rectTransform.anchoredPosition = new Vector2(0f, -198f + rise);
                }
            }
            else
            {
                if (levelUpText != null) levelUpText.enabled = false;
                if (levelUpDetailText != null) levelUpDetailText.enabled = false;
            }

            // ---------- 金币获取提示 ----------
            if (goldGainTimer > 0f)
            {
                goldGainTimer -= Time.unscaledDeltaTime;

                if (goldGainText != null)
                {
                    goldGainText.enabled = true;

                    Color color = goldGainText.color;
                    color.a = Mathf.Clamp01(goldGainTimer / 1.2f);
                    goldGainText.color = color;

                    goldGainText.rectTransform.anchoredPosition =
                        new Vector2(560f, -102f + (1.2f - goldGainTimer) * 22f);
                }
            }
            else if (goldGainText != null)
            {
                goldGainText.enabled = false;
            }

            // ---------- 通用通知淡出 ----------
            if (noticeTimer > 0f)
            {
                noticeTimer -= Time.unscaledDeltaTime;

                if (noticeText != null)
                {
                    noticeText.enabled = true;

                    Color color = noticeText.color;
                    color.a = Mathf.Clamp01(noticeTimer / 3f);
                    noticeText.color = color;

                    noticeText.rectTransform.anchoredPosition = new Vector2(0f, 150f + (3f - noticeTimer) * 10f);
                }
            }
            else if (noticeText != null)
            {
                // 上一条播完，接着播排队中的提示
                if (noticeQueue.Count > 0) DisplayNotice(noticeQueue.Dequeue());
                else noticeText.enabled = false;
            }

            // 暂停 / 结束时隐藏交互提示，避免残留在画面上
            if (promptText != null && promptText.enabled &&
                manager != null && !manager.IsPlayable)
            {
                promptText.enabled = false;
            }

            if (waveText != null && spawner != null)
            {
                waveText.text = spawner.CountdownRemaining > 0f
                    ? "WAVE " + spawner.Wave + "    下一波 " + Mathf.CeilToInt(spawner.CountdownRemaining) + "s"
                    : "WAVE " + spawner.Wave + "    敌人 " + spawner.AliveCount;
            }

            if (stateText != null)
            {
                if (manager != null && manager.State == GameState.Paused && !characterPanelOpen)
                {
                    stateText.text = "已暂停\n\nESC 继续";
                    stateText.enabled = true;
                }
                else if (manager != null && manager.State == GameState.Completed)
                {
                    if (!completedPanelStarted)
                    {
                        completedPanelStarted = true;
                        completedTimer = completedPanelSeconds;
                    }

                    completedTimer -= Time.unscaledDeltaTime;
                    if (completedTimer > 0f)
                    {
                        stateText.text = "序章 · 完\n\n击败「炽焰行刑者」，序章「霓虹街口」通关\n\n可继续在街区自由活动    按 R 重新开始";
                        stateText.enabled = true;
                    }
                    else
                    {
                        // 数秒后自动收起，不把玩家卡在结算界面
                        stateText.enabled = false;
                    }
                }
                else if (manager != null && manager.State == GameState.GameOver)
                {
                    stateText.text = "你被击败了\n\n按 R 重新开始";
                    stateText.enabled = true;
                }
                else
                {
                    stateText.enabled = false;
                }
            }
        }

        /// <summary>打开 / 关闭角色面板，打开时把游戏切到暂停。</summary>
        void SetCharacterPanel(bool open)
        {
            if (characterPanelOpen == open) return;

            characterPanelOpen = open;
            if (characterPanel != null) characterPanel.SetActive(open);
            if (open) needSlotRefresh = true;

            GameManager manager = GameManager.Instance;

            if (open)
            {
                // 可操作状态下（含通关后的自由活动）接管暂停，避免覆盖 GameOver 等状态
                if (manager != null && manager.IsPlayable)
                {
                    manager.SetState(GameState.Paused);
                    panelPausedGame = true;
                }
            }
            else if (panelPausedGame)
            {
                panelPausedGame = false;
                if (manager != null) manager.ResumeFromPause();
            }
        }

        /// <summary>角色面板的文本内容，每帧刷新以跟随战斗变化。</summary>
        /// <summary>刷新角色面板两栏内容（每帧调用，实时反映属性与技能冷却）。</summary>
        void RefreshCharacterPanel()
        {
            if (panelAttributes != null) panelAttributes.text = BuildAttributeReport();
            if (panelSkills != null) panelSkills.text = BuildSkillReport();

            // 存档栏位只在打开面板或存/读之后刷新，避免每帧读文件
            if (needSlotRefresh && saveSlotTexts != null)
            {
                needSlotRefresh = false;
                for (int i = 0; i < saveSlotTexts.Length; i++)
                {
                    string summary = SaveSystem.Summary(i + 1);
                    saveSlotTexts[i].text = "存档 " + (i + 1) + "　" + (summary ?? "（空）");
                }
            }
        }

        /// <summary>左栏：基础属性。标签按显示宽度补空格，数值竖向对齐。</summary>
        string BuildAttributeReport()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("基础属性\n\n");

            if (stats != null) sb.Append(Row("等级", "Lv." + stats.Level));

            if (playerHealth != null)
            {
                sb.Append(Row("生命", Mathf.CeilToInt(playerHealth.CurrentHealth) + " / " +
                                      Mathf.CeilToInt(playerHealth.MaxHealth)));
                sb.Append(Row("护甲", Mathf.RoundToInt(playerHealth.Armor).ToString()));
            }

            if (stats != null)
            {
                sb.Append(Row("攻击加成", "+" + Mathf.RoundToInt(stats.AttackBonus)));
                sb.Append(Row("精神力", Mathf.CeilToInt(stats.Spirit) + " / " +
                                      Mathf.RoundToInt(stats.MaxSpirit)));
                sb.Append(Row("经验", stats.Experience + " / " + stats.ExperienceToNext));
                sb.Append(Row("金币", stats.Gold.ToString()));
            }

            return sb.ToString();
        }

        /// <summary>右栏：魔法槽与技能槽。</summary>
        string BuildSkillReport()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("魔法槽位　（面板外按 1-3 施放）\n\n");

            for (int i = 0; i < PlayerSpellbook.SlotCount; i++)
            {
                string name = spellbook != null ? PlayerSpellbook.DisplayName(spellbook.GetSlot(i)) : "——";
                sb.Append("  ").Append(i + 1).Append("    ").Append(name).Append('\n');
            }

            sb.Append('\n');
            sb.Append(loadout != null ? loadout.Describe() : "技能槽位\n\n  未解锁");
            return sb.ToString();
        }

        /// <summary>一行属性：把标签补到固定显示宽度（汉字算两个半角），数值才会对齐。</summary>
        static string Row(string label, string value)
        {
            int width = 0;
            for (int i = 0; i < label.Length; i++) width += label[i] > 0x2E7F ? 2 : 1;

            const int targetWidth = 11;
            int fill = Mathf.Max(0, targetWidth - width);
            string padding = new string('\u3000', fill / 2);
            if (fill % 2 == 1) padding += " ";

            return label + padding + value + "\n";
        }

        /// <summary>每 0.25 秒统计一次真实帧率，并用颜色区分性能区间。</summary>
        void UpdateFps()
        {
            if (fpsText == null) return;

            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer < 0.25f) return;

            float fps = fpsFrames / fpsTimer;
            fpsText.text = "FPS " + Mathf.RoundToInt(fps);

            if (fps >= 55f)
                fpsText.color = new Color(0.6f, 0.9f, 0.75f, 0.8f);
            else if (fps >= 30f)
                fpsText.color = new Color(0.98f, 0.85f, 0.45f, 0.9f);
            else
                fpsText.color = new Color(1f, 0.45f, 0.45f, 0.95f);

            fpsFrames = 0;
            fpsTimer = 0f;
        }

        void Build()
        {
            font = LoadFont();

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true; // 文字与边框对齐到像素，减少发虚

            // 用代码新建的 Canvas 在某些分辨率下 RectTransform 尺寸可能还是 0，
            // 这会让四角锚定的元素（左上属性、右下 FPS）全部塌到中心甚至跑到屏幕外
            var canvasRect = canvasObject.GetComponent<RectTransform>();
            if (Screen.width > 0 && Screen.height > 0)
            {
                canvasRect.sizeDelta = new Vector2(Screen.width, Screen.height);
            }

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            // ---------- FPS 计数（右下角，颜色随帧率变化） ----------
            fpsText = CreateText(canvasObject.transform, "FPS", "FPS 60", 18,
                TextAnchor.LowerRight, new Color(0.6f, 0.9f, 0.75f, 0.8f));
            RectTransform fpsRect = fpsText.rectTransform;
            fpsRect.anchorMin = new Vector2(1f, 0f);
            fpsRect.anchorMax = new Vector2(1f, 0f);
            fpsRect.pivot = new Vector2(1f, 0f);
            fpsRect.anchoredPosition = new Vector2(-28f, 22f);
            fpsRect.sizeDelta = new Vector2(180f, 30f);

            // ---------- 血条 ----------
            Image barBackground = CreateImage(canvasObject.transform, "HPBar", new Color(0.05f, 0.06f, 0.12f, 0.78f));
            RectTransform barRect = barBackground.rectTransform;
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 1f);
            barRect.anchoredPosition = new Vector2(40f, -40f);
            barRect.sizeDelta = new Vector2(420f, 30f);

            hpFill = CreateImage(barBackground.transform, "HPFill", new Color(0.95f, 0.38f, 0.58f, 1f));
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFill.fillAmount = 1f;

            RectTransform fillRect = hpFill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);

            hpText = CreateText(barBackground.transform, "HPText", "120 / 120", 18, TextAnchor.MiddleCenter, Color.white);
            Stretch(hpText.rectTransform);

            // ---------- 等级 ----------
            levelText = CreateText(canvasObject.transform, "LevelText", "Lv.1", 24,
                TextAnchor.UpperLeft, new Color(0.45f, 0.95f, 1f));
            RectTransform levelRect = levelText.rectTransform;
            levelRect.anchorMin = new Vector2(0f, 1f);
            levelRect.anchorMax = new Vector2(0f, 1f);
            levelRect.pivot = new Vector2(0f, 1f);
            levelRect.anchoredPosition = new Vector2(40f, -8f);
            levelRect.sizeDelta = new Vector2(200f, 30f);

            // ---------- 护甲 ----------
            armorText = CreateText(canvasObject.transform, "ArmorText", "护甲 0", 20,
                TextAnchor.UpperLeft, new Color(0.7f, 0.85f, 1f, 0.9f));
            RectTransform armorRect = armorText.rectTransform;
            armorRect.anchorMin = new Vector2(0f, 1f);
            armorRect.anchorMax = new Vector2(0f, 1f);
            armorRect.pivot = new Vector2(0f, 1f);
            armorRect.anchoredPosition = new Vector2(472f, -42f);
            armorRect.sizeDelta = new Vector2(200f, 26f);

            // ---------- 经验条 ----------
            Image xpBackground = CreateImage(canvasObject.transform, "XPBar", new Color(0.05f, 0.06f, 0.12f, 0.78f));
            RectTransform xpRect = xpBackground.rectTransform;
            xpRect.anchorMin = new Vector2(0f, 1f);
            xpRect.anchorMax = new Vector2(0f, 1f);
            xpRect.pivot = new Vector2(0f, 1f);
            xpRect.anchoredPosition = new Vector2(40f, -76f);
            xpRect.sizeDelta = new Vector2(420f, 10f);

            xpFill = CreateImage(xpBackground.transform, "XPFill", new Color(0.35f, 0.9f, 1f, 1f));
            xpFill.type = Image.Type.Filled;
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            xpFill.fillAmount = 0f;

            RectTransform xpFillRect = xpFill.rectTransform;
            xpFillRect.anchorMin = Vector2.zero;
            xpFillRect.anchorMax = Vector2.one;
            xpFillRect.offsetMin = new Vector2(2f, 2f);
            xpFillRect.offsetMax = new Vector2(-2f, -2f);

            xpText = CreateText(canvasObject.transform, "XPText", "EXP 0 / 20", 18,
                TextAnchor.UpperLeft, new Color(0.6f, 0.85f, 1f, 0.9f));
            RectTransform xpTextRect = xpText.rectTransform;
            xpTextRect.anchorMin = new Vector2(0f, 1f);
            xpTextRect.anchorMax = new Vector2(0f, 1f);
            xpTextRect.pivot = new Vector2(0f, 1f);
            xpTextRect.anchoredPosition = new Vector2(472f, -74f);
            xpTextRect.sizeDelta = new Vector2(240f, 24f);

            // ---------- 金币 ----------
            goldText = CreateText(canvasObject.transform, "GoldText", "金币 0", 20,
                TextAnchor.UpperLeft, new Color(1f, 0.82f, 0.3f));
            RectTransform goldRect = goldText.rectTransform;
            goldRect.anchorMin = new Vector2(0f, 1f);
            goldRect.anchorMax = new Vector2(0f, 1f);
            goldRect.pivot = new Vector2(0f, 1f);
            goldRect.anchoredPosition = new Vector2(472f, -102f);
            goldRect.sizeDelta = new Vector2(200f, 26f);

            // 金币获取的浮动提示
            goldGainText = CreateText(canvasObject.transform, "GoldGainText", "+3 金币", 20,
                TextAnchor.UpperLeft, new Color(1f, 0.9f, 0.45f));
            RectTransform goldGainRect = goldGainText.rectTransform;
            goldGainRect.anchorMin = new Vector2(0f, 1f);
            goldGainRect.anchorMax = new Vector2(0f, 1f);
            goldGainRect.pivot = new Vector2(0f, 1f);
            goldGainRect.anchoredPosition = new Vector2(560f, -102f);
            goldGainRect.sizeDelta = new Vector2(200f, 26f);
            goldGainText.enabled = false;

            var goldGainGlow = goldGainText.gameObject.AddComponent<Outline>();
            goldGainGlow.effectColor = new Color(0.7f, 0.45f, 0f, 0.9f);
            goldGainGlow.effectDistance = new Vector2(1.5f, -1.5f);

            // ---------- 精神力 ----------
            spiritText = CreateText(canvasObject.transform, "SpiritText", "精神力 100 / 100", 20,
                TextAnchor.UpperLeft, new Color(0.6f, 0.82f, 1f));
            RectTransform spiritRect = spiritText.rectTransform;
            spiritRect.anchorMin = new Vector2(0f, 1f);
            spiritRect.anchorMax = new Vector2(0f, 1f);
            spiritRect.pivot = new Vector2(0f, 1f);
            spiritRect.anchoredPosition = new Vector2(472f, -128f);
            spiritRect.sizeDelta = new Vector2(260f, 26f);

            // ---------- 通用通知（解锁 / 购买结果） ----------
            noticeText = CreateText(canvasObject.transform, "NoticeText", string.Empty, 32,
                TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f));
            RectTransform noticeRect = noticeText.rectTransform;
            noticeRect.anchorMin = new Vector2(0.5f, 0.5f);
            noticeRect.anchorMax = new Vector2(0.5f, 0.5f);
            noticeRect.pivot = new Vector2(0.5f, 0.5f);
            noticeRect.anchoredPosition = new Vector2(0f, 150f);
            noticeRect.sizeDelta = new Vector2(1100f, 60f);
            noticeText.enabled = false;

            var noticeGlow = noticeText.gameObject.AddComponent<Outline>();
            noticeGlow.effectColor = new Color(0.6f, 0.25f, 0f, 0.9f);
            noticeGlow.effectDistance = new Vector2(2f, -2f);

            // ---------- 交互提示（靠近商店） ----------
            promptText = CreateText(canvasObject.transform, "PromptText", string.Empty, 24,
                TextAnchor.LowerCenter, new Color(0.75f, 1f, 0.85f));
            RectTransform promptRect = promptText.rectTransform;
            promptRect.anchorMin = new Vector2(0.5f, 0f);
            promptRect.anchorMax = new Vector2(0.5f, 0f);
            promptRect.pivot = new Vector2(0.5f, 0f);
            promptRect.anchoredPosition = new Vector2(0f, 110f);
            promptRect.sizeDelta = new Vector2(1000f, 40f);
            promptText.enabled = false;

            // ---------- 升级提示 ----------
            levelUpText = CreateText(canvasObject.transform, "LevelUpText", "LEVEL UP!", 42,
                TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.35f));
            RectTransform levelUpRect = levelUpText.rectTransform;
            levelUpRect.anchorMin = new Vector2(0.5f, 1f);
            levelUpRect.anchorMax = new Vector2(0.5f, 1f);
            levelUpRect.pivot = new Vector2(0.5f, 0.5f);
            levelUpRect.anchoredPosition = new Vector2(0f, -150f);
            levelUpRect.sizeDelta = new Vector2(600f, 60f);
            levelUpText.enabled = false;

            var levelUpGlow = levelUpText.gameObject.AddComponent<Outline>();
            levelUpGlow.effectColor = new Color(0.9f, 0.4f, 0f, 0.9f);
            levelUpGlow.effectDistance = new Vector2(2f, -2f);

            // 升级时显示本次获得的属性加成
            levelUpDetailText = CreateText(canvasObject.transform, "LevelUpDetail",
                "生命上限 +12    护甲 +4    攻击 +2    精神力上限 +5", 24,
                TextAnchor.MiddleCenter, new Color(0.75f, 1f, 0.85f));
            RectTransform detailRect = levelUpDetailText.rectTransform;
            detailRect.anchorMin = new Vector2(0.5f, 1f);
            detailRect.anchorMax = new Vector2(0.5f, 1f);
            detailRect.pivot = new Vector2(0.5f, 1f);
            detailRect.anchoredPosition = new Vector2(0f, -198f);
            detailRect.sizeDelta = new Vector2(900f, 36f);
            levelUpDetailText.enabled = false;

            // ---------- 关卡标题（序章） ----------
            titleText = CreateText(canvasObject.transform, "LevelTitle", levelTitle, 32,
                TextAnchor.UpperCenter, new Color(0.45f, 0.95f, 1f));
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -16f);
            titleRect.sizeDelta = new Vector2(900f, 46f);

            var titleGlow = titleText.gameObject.AddComponent<Outline>();
            titleGlow.effectColor = new Color(0.1f, 0.5f, 0.9f, 0.9f);
            titleGlow.effectDistance = new Vector2(1.5f, -1.5f);

            // ---------- 波次 ----------
            waveText = CreateText(canvasObject.transform, "WaveText", "WAVE 1", 26, TextAnchor.UpperCenter, new Color(0.85f, 0.95f, 1f));
            RectTransform waveRect = waveText.rectTransform;
            waveRect.anchorMin = new Vector2(0.5f, 1f);
            waveRect.anchorMax = new Vector2(0.5f, 1f);
            waveRect.pivot = new Vector2(0.5f, 1f);
            waveRect.anchoredPosition = new Vector2(0f, -62f);
            waveRect.sizeDelta = new Vector2(700f, 40f);

            // ---------- 连击数 ----------
            comboText = CreateText(canvasObject.transform, "ComboText", string.Empty, 46, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.4f));
            RectTransform comboRect = comboText.rectTransform;
            comboRect.anchorMin = new Vector2(1f, 0.5f);
            comboRect.anchorMax = new Vector2(1f, 0.5f);
            comboRect.pivot = new Vector2(1f, 0.5f);
            comboRect.anchoredPosition = new Vector2(-60f, 40f);
            comboRect.sizeDelta = new Vector2(520f, 80f);

            // ---------- 操作提示 ----------
            Text hint = CreateText(canvasObject.transform, "HintText",
                "WASD 移动   空格 跳跃   Shift 冲刺   左键 三段连击   右键 下压前戳（长棍）   1-3 魔法   Tab 角色信息（可存档）   Esc 暂停",
                20, TextAnchor.LowerLeft, new Color(0.8f, 0.85f, 0.95f, 0.85f));
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = Vector2.zero;
            hintRect.anchorMax = Vector2.zero;
            hintRect.pivot = Vector2.zero;
            hintRect.anchoredPosition = new Vector2(40f, 30f);
            hintRect.sizeDelta = new Vector2(1500f, 40f);

            // ---------- 角色信息面板（Tab 开关）----------
            // 布局：标题栏 + 左右两栏（左＝基础属性，右＝魔法与技能）+ 底部操作提示。
            // 两栏各自是独立 Text，且开启横向溢出，长文本不会自动换行挤到别的行上。
            Image panel = CreateImage(canvasObject.transform, "CharacterPanel",
                new Color(0.42f, 0.05f, 0.08f, 0.78f));
            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(1000f, 680f);

            // 霓虹边框
            Image panelBorder = CreateImage(panel.transform, "PanelBorder",
                new Color(1f, 0.3f, 0.32f, 0.9f));
            Stretch(panelBorder.rectTransform);
            panelBorder.rectTransform.offsetMin = new Vector2(-4f, -4f);
            panelBorder.rectTransform.offsetMax = new Vector2(4f, 4f);
            panelBorder.transform.SetAsFirstSibling();

            Text panelTitle = CreateText(panel.transform, "PanelTitle", "角色信息", 32,
                TextAnchor.MiddleCenter, new Color(1f, 0.78f, 0.78f));
            RectTransform panelTitleRect = panelTitle.rectTransform;
            panelTitleRect.anchorMin = new Vector2(0f, 1f);
            panelTitleRect.anchorMax = new Vector2(1f, 1f);
            panelTitleRect.pivot = new Vector2(0.5f, 1f);
            panelTitleRect.anchoredPosition = new Vector2(0f, -26f);
            panelTitleRect.sizeDelta = new Vector2(0f, 44f);

            // 标题下分隔线
            Image titleLine = CreateImage(panel.transform, "TitleLine", new Color(1f, 0.35f, 0.38f, 0.5f));
            RectTransform titleLineRect = titleLine.rectTransform;
            titleLineRect.anchorMin = new Vector2(0f, 1f);
            titleLineRect.anchorMax = new Vector2(1f, 1f);
            titleLineRect.pivot = new Vector2(0.5f, 1f);
            titleLineRect.anchoredPosition = new Vector2(0f, -82f);
            titleLineRect.sizeDelta = new Vector2(-88f, 2f);

            // 两栏之间的竖分隔线
            Image columnLine = CreateImage(panel.transform, "ColumnLine", new Color(1f, 0.35f, 0.38f, 0.3f));
            RectTransform columnLineRect = columnLine.rectTransform;
            columnLineRect.anchorMin = new Vector2(0.5f, 0f);
            columnLineRect.anchorMax = new Vector2(0.5f, 1f);
            columnLineRect.pivot = new Vector2(0.5f, 0.5f);
            columnLineRect.anchoredPosition = Vector2.zero;
            columnLineRect.sizeDelta = new Vector2(2f, -310f);

            // 左栏：基础属性
            panelAttributes = CreateText(panel.transform, "PanelAttributes", string.Empty, 22,
                TextAnchor.UpperLeft, new Color(1f, 0.94f, 0.94f));
            panelAttributes.lineSpacing = 1.45f;
            panelAttributes.horizontalOverflow = HorizontalWrapMode.Overflow;
            panelAttributes.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform attributesRect = panelAttributes.rectTransform;
            attributesRect.anchorMin = new Vector2(0f, 0f);
            attributesRect.anchorMax = new Vector2(0.5f, 1f);
            attributesRect.offsetMin = new Vector2(56f, 152f);
            attributesRect.offsetMax = new Vector2(-16f, -108f);

            // 右栏：魔法与技能
            panelSkills = CreateText(panel.transform, "PanelSkills", string.Empty, 22,
                TextAnchor.UpperLeft, new Color(0.82f, 0.93f, 1f));
            panelSkills.lineSpacing = 1.45f;
            panelSkills.horizontalOverflow = HorizontalWrapMode.Overflow;
            panelSkills.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform skillsRect = panelSkills.rectTransform;
            skillsRect.anchorMin = new Vector2(0.5f, 0f);
            skillsRect.anchorMax = new Vector2(1f, 1f);
            skillsRect.offsetMin = new Vector2(40f, 152f);
            skillsRect.offsetMax = new Vector2(-56f, -108f);

            Text panelHint = CreateText(panel.transform, "PanelHint",
                "再次按 Tab 关闭", 18,
                TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.75f));
            RectTransform panelHintRect = panelHint.rectTransform;
            panelHintRect.anchorMin = new Vector2(0f, 0f);
            panelHintRect.anchorMax = new Vector2(1f, 0f);
            panelHintRect.pivot = new Vector2(0.5f, 0f);
            panelHintRect.anchoredPosition = new Vector2(0f, 28f);
            panelHintRect.sizeDelta = new Vector2(0f, 30f);

            // ---------- 三个存档栏位：鼠标点击保存 / 读取 ----------
            saveSlotTexts = new Text[SaveSystem.SlotCount];
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                int slot = i + 1;
                float centerX = (i - 1) * 330f;

                Text slotText = CreateText(panel.transform, "SaveSlot" + slot, "存档 " + slot, 18,
                    TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.86f));
                RectTransform slotRect = slotText.rectTransform;
                slotRect.anchorMin = new Vector2(0.5f, 0f);
                slotRect.anchorMax = new Vector2(0.5f, 0f);
                slotRect.pivot = new Vector2(0.5f, 0f);
                slotRect.anchoredPosition = new Vector2(centerX, 106f);
                slotRect.sizeDelta = new Vector2(310f, 26f);
                saveSlotTexts[i] = slotText;

                CreatePanelButton(panel.transform, "SaveBtn" + slot, "保存", new Vector2(centerX - 56f, 62f),
                    new Vector2(104f, 34f), new Color(0.18f, 0.44f, 0.32f, 0.95f), () =>
                    {
                        SaveSystem.Save(slot);
                        needSlotRefresh = true;
                        RefreshCharacterPanel();
                    });

                CreatePanelButton(panel.transform, "LoadBtn" + slot, "读取", new Vector2(centerX + 56f, 62f),
                    new Vector2(104f, 34f), new Color(0.22f, 0.32f, 0.55f, 0.95f), () =>
                    {
                        SaveSystem.Load(slot);
                        needSlotRefresh = true;
                        RefreshCharacterPanel();
                    });
            }

            characterPanel = panel.gameObject;
            characterPanel.SetActive(false);

            // ---------- 商店面板（靠近建筑按 F 打开，可点选商品） ----------
            Image shop = CreateImage(canvasObject.transform, "ShopPanel",
                new Color(0.06f, 0.08f, 0.15f, 0.92f));
            RectTransform shopRect = shop.rectTransform;
            shopRect.anchorMin = new Vector2(0.5f, 0.5f);
            shopRect.anchorMax = new Vector2(0.5f, 0.5f);
            shopRect.pivot = new Vector2(0.5f, 0.5f);
            shopRect.anchoredPosition = Vector2.zero;
            shopRect.sizeDelta = new Vector2(760f, 520f);

            Image shopBorder = CreateImage(shop.transform, "ShopBorder",
                new Color(1f, 0.72f, 0.28f, 0.9f));
            Stretch(shopBorder.rectTransform);
            shopBorder.rectTransform.offsetMin = new Vector2(-4f, -4f);
            shopBorder.rectTransform.offsetMax = new Vector2(4f, 4f);
            shopBorder.transform.SetAsFirstSibling();

            shopTitleText = CreateText(shop.transform, "ShopTitle", "武器店", 30,
                TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.5f));
            RectTransform shopTitleRect = shopTitleText.rectTransform;
            shopTitleRect.anchorMin = new Vector2(0f, 1f);
            shopTitleRect.anchorMax = new Vector2(1f, 1f);
            shopTitleRect.pivot = new Vector2(0.5f, 1f);
            shopTitleRect.anchoredPosition = new Vector2(0f, -24f);
            shopTitleRect.sizeDelta = new Vector2(0f, 40f);

            shopGoldText = CreateText(shop.transform, "ShopGold", "持有金币 0", 20,
                TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.3f));
            RectTransform shopGoldRect = shopGoldText.rectTransform;
            shopGoldRect.anchorMin = new Vector2(0f, 1f);
            shopGoldRect.anchorMax = new Vector2(1f, 1f);
            shopGoldRect.pivot = new Vector2(0.5f, 1f);
            shopGoldRect.anchoredPosition = new Vector2(0f, -66f);
            shopGoldRect.sizeDelta = new Vector2(0f, 30f);

            const int maxShopRows = 4;
            shopRows = new Image[maxShopRows];
            shopRowTexts = new Text[maxShopRows];

            for (int i = 0; i < maxShopRows; i++)
            {
                var row = new GameObject("ShopRow" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                row.transform.SetParent(shop.transform, false);

                var rowImage = row.GetComponent<Image>();
                rowImage.color = new Color(0.12f, 0.16f, 0.26f, 0.95f);
                rowImage.raycastTarget = true;

                RectTransform rowRect = rowImage.rectTransform;
                rowRect.anchorMin = new Vector2(0.5f, 1f);
                rowRect.anchorMax = new Vector2(0.5f, 1f);
                rowRect.pivot = new Vector2(0.5f, 1f);
                rowRect.anchoredPosition = new Vector2(0f, -108f - i * 78f);
                rowRect.sizeDelta = new Vector2(620f, 68f);

                var button = row.GetComponent<Button>();
                button.targetGraphic = rowImage;
                int index = i;
                button.onClick.AddListener(() =>
                {
                    if (shopSelectHandler != null) shopSelectHandler(index);
                });

                Text label = CreateText(row.transform, "Label", string.Empty, 24,
                    TextAnchor.MiddleLeft, new Color(0.95f, 0.97f, 1f));
                RectTransform labelRect = label.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(24f, 0f);
                labelRect.offsetMax = new Vector2(-24f, 0f);

                shopRows[i] = rowImage;
                shopRowTexts[i] = label;
                row.SetActive(false);
            }

            shopMessageText = CreateText(shop.transform, "ShopMessage", string.Empty, 20,
                TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f));
            RectTransform shopMessageRect = shopMessageText.rectTransform;
            shopMessageRect.anchorMin = new Vector2(0f, 0f);
            shopMessageRect.anchorMax = new Vector2(1f, 0f);
            shopMessageRect.pivot = new Vector2(0.5f, 0f);
            shopMessageRect.anchoredPosition = new Vector2(0f, 56f);
            shopMessageRect.sizeDelta = new Vector2(0f, 30f);

            Text shopHintText = CreateText(shop.transform, "ShopHint",
                "点击商品购买    数字键 1-4 选择    Esc 关闭", 18,
                TextAnchor.MiddleCenter, new Color(0.7f, 0.8f, 0.95f, 0.9f));
            RectTransform shopHintRect = shopHintText.rectTransform;
            shopHintRect.anchorMin = new Vector2(0f, 0f);
            shopHintRect.anchorMax = new Vector2(1f, 0f);
            shopHintRect.pivot = new Vector2(0.5f, 0f);
            shopHintRect.anchoredPosition = new Vector2(0f, 24f);
            shopHintRect.sizeDelta = new Vector2(0f, 26f);

            shopPanel = shop.gameObject;
            shopPanel.SetActive(false);

            // ---------- 暂停 / 失败 ----------
            stateText = CreateText(canvasObject.transform, "StateText", string.Empty, 54, TextAnchor.MiddleCenter, Color.white);
            Stretch(stateText.rectTransform);
            stateText.enabled = false;

            var outline = stateText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            // ---------- 事件系统（商店面板用鼠标点击需要） ----------
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem",
                    typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.EventSystems.StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }
        }

        Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        Text CreateText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);

            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = content;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static Font LoadFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 32);
                if (osFont != null) return osFont;
            }
            catch
            {
                // 忽略：回退到内置字体
            }

            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
