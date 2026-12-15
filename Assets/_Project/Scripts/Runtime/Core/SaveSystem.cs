using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using AnimeDemo.Combat;
using AnimeDemo.Enemy;
using AnimeDemo.Player;
using AnimeDemo.Shop;
using AnimeDemo.Spells;
using AnimeDemo.UI;
using AnimeDemo.Visuals;

namespace AnimeDemo.Core
{
    /// <summary>存档数据：只保存角色成长、已购内容与商店解锁状态。</summary>
    [Serializable]
    public class SaveData
    {
        public int level = 1;
        public int experience;
        public int gold;
        public float maxSpirit = 100f;
        public float spirit = 100f;
        public float weaponBonus;
        public float bloodlustHeal;

        public float maxHealth = 100f;
        public float currentHealth = 100f;
        public float armor;
        public float defenseMultiplier = 1f;

        public int[] spells = new int[PlayerSpellbook.SlotCount];

        public bool hasBat;
        public bool hasStaff;
        public bool hasStaffSkill;

        public bool weaponShopUnlocked;
        public bool weaponSkillUnlocked;
        public bool weaponStaffUpgradeAvailable;
        public bool magicShopUnlocked;
        public bool talentShopUnlocked;
        public bool talentBloodlust;
        public bool talentIronShirt;

        // ---------- 时间点快照：位置、波次、场上敌人 ----------
        public float posX;
        public float posY;
        public float posZ;
        public float yaw;

        public int wave;
        public bool inCountdown;
        public float countdown;

        public EnemySnapshot[] enemies;
    }

    /// <summary>存档里的单个敌人：位置、血量、是否小 Boss。</summary>
    [Serializable]
    public class EnemySnapshot
    {
        public float x;
        public float y;
        public float z;
        public float hp;
        public float maxHealth;
        public float armor;
        public bool boss;
    }

    /// <summary>
    /// 存档 / 读档：写到 Application.persistentDataPath/prologue_save.json。
    /// 快捷键 F5 保存、F9 读取（见 SaveController）。
    /// </summary>
    public static class SaveSystem
    {
        /// <summary>存档栏位数量。</summary>
        public const int SlotCount = 3;

        const string FilePrefix = "prologue_save_slot";
        const string FileSuffix = ".json";

        public static string PathOf(int slot)
        {
            int index = Mathf.Clamp(slot, 1, SlotCount);
            return Path.Combine(Application.persistentDataPath, FilePrefix + index + FileSuffix);
        }

        public static bool HasSave(int slot) => File.Exists(PathOf(slot));

        /// <summary>存档摘要，用于在面板里显示该栏位的状态；空栏位返回 null。</summary>
        public static string Summary(int slot)
        {
            if (!HasSave(slot)) return null;

            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOf(slot)));
                if (data == null) return null;

                return "第 " + data.wave + " 波　Lv." + data.level + "　" + data.gold + " 金币";
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool Save(int slot = 1)
        {
            PlayerStats stats = PlayerStats.Instance;
            if (stats == null) return false;

            Health health = stats.GetComponent<Health>();
            PlayerSpellbook book = stats.GetComponent<PlayerSpellbook>();
            StaffSkill skill = stats.GetComponent<StaffSkill>();
            WeaponShop weaponShop = UnityEngine.Object.FindObjectOfType<WeaponShop>();
            MagicShop magicShop = UnityEngine.Object.FindObjectOfType<MagicShop>();
            TalentShop talentShop = UnityEngine.Object.FindObjectOfType<TalentShop>();

            var data = new SaveData
            {
                level = stats.Level,
                experience = stats.Experience,
                gold = stats.Gold,
                maxSpirit = stats.MaxSpirit,
                spirit = stats.Spirit,
                weaponBonus = stats.AttackBonus - (stats.Level - 1) * stats.AttackPerLevel,
                bloodlustHeal = stats.BloodlustUnlocked ? 2f : 0f,

                hasBat = weaponShop != null && weaponShop.BatSold,
                hasStaff = weaponShop != null && weaponShop.StaffOwned,
                hasStaffSkill = skill != null && skill.Learned,

                weaponShopUnlocked = weaponShop != null && weaponShop.Unlocked,
                weaponSkillUnlocked = weaponShop != null && weaponShop.SkillUnlocked,
                weaponStaffUpgradeAvailable = weaponShop != null && weaponShop.StaffUpgradeAvailable,
                magicShopUnlocked = magicShop != null && magicShop.Unlocked,
                talentShopUnlocked = talentShop != null && talentShop.Unlocked,
                talentBloodlust = talentShop != null && talentShop.BloodlustOwned,
                talentIronShirt = talentShop != null && talentShop.IronShirtOwned
            };

            if (health != null)
            {
                data.maxHealth = health.MaxHealth;
                data.currentHealth = health.CurrentHealth;
                data.armor = health.Armor;
                data.defenseMultiplier = health.DefenseMultiplier;
            }

            if (book != null)
            {
                for (int i = 0; i < PlayerSpellbook.SlotCount; i++)
                {
                    data.spells[i] = (int)book.GetSlot(i);
                }
            }

            // ---------- 时间点快照 ----------
            Vector3 playerPosition = stats.transform.position;
            data.posX = playerPosition.x;
            data.posY = playerPosition.y;
            data.posZ = playerPosition.z;
            data.yaw = stats.transform.eulerAngles.y;

            EnemySpawner spawner = UnityEngine.Object.FindObjectOfType<EnemySpawner>();
            if (spawner != null)
            {
                data.wave = spawner.Wave;
                data.inCountdown = spawner.CountdownRemaining > 0f;
                data.countdown = Mathf.Max(0f, spawner.CountdownRemaining);
            }

            var monsters = new List<EnemySnapshot>();
            foreach (Health candidate in UnityEngine.Object.FindObjectsOfType<Health>())
            {
                if (candidate == health || candidate == null || candidate.IsDead) continue;

                bool isBoss = candidate.GetComponentInParent<EnemyBoss>() != null;
                if (!isBoss && candidate.GetComponentInParent<EnemyController>() == null) continue;

                Vector3 position = candidate.transform.position;
                monsters.Add(new EnemySnapshot
                {
                    x = position.x,
                    y = position.y,
                    z = position.z,
                    hp = candidate.CurrentHealth,
                    maxHealth = candidate.MaxHealth,
                    armor = candidate.Armor,
                    boss = isBoss
                });
            }
            data.enemies = monsters.ToArray();

            try
            {
                File.WriteAllText(PathOf(slot), JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("存档写入失败：" + e.Message);
                return false;
            }

            ShowNotice("已保存到存档 " + Mathf.Clamp(slot, 1, SlotCount));
            return true;
        }

        public static bool Load(int slot = 1)
        {
            if (!HasSave(slot))
            {
                ShowNotice("存档 " + Mathf.Clamp(slot, 1, SlotCount) + " 是空的");
                return false;
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOf(slot)));
            }
            catch (Exception e)
            {
                Debug.LogWarning("存档读取失败：" + e.Message);
                ShowNotice("存档已损坏");
                return false;
            }

            PlayerStats stats = PlayerStats.Instance;
            if (stats == null || data == null) return false;

            stats.Restore(data.level, data.experience, data.gold, data.maxSpirit,
                data.spirit, data.weaponBonus, data.bloodlustHeal);

            Health health = stats.GetComponent<Health>();
            if (health != null)
            {
                health.Restore(data.maxHealth, data.currentHealth, data.armor, data.defenseMultiplier);
            }

            // 魔法槽
            PlayerSpellbook book = stats.GetComponent<PlayerSpellbook>();
            if (book != null)
            {
                for (int i = 0; i < data.spells.Length && i < PlayerSpellbook.SlotCount; i++)
                {
                    var spell = (SpellType)data.spells[i];
                    if (spell != SpellType.None && !book.HasSpell(spell)) book.AddSpell(spell);
                }
            }

            // 木棍已购：只补视觉与手感，攻击加成已在 Restore 里还原
            if (data.hasBat)
            {
                CharacterVisual visual = stats.GetComponentInChildren<CharacterVisual>();
                if (visual != null) visual.EquipStick();

                PlayerCombat combat = stats.GetComponent<PlayerCombat>();
                if (combat != null) combat.EquipBat();
            }

            // 长棍已进阶：在木棍基础上替换模型并切到长棍手感
            if (data.hasStaff)
            {
                CharacterVisual visual = stats.GetComponentInChildren<CharacterVisual>();
                if (visual != null)
                {
                    if (!visual.HasProgrammaticWeapon) visual.EquipStick();
                    visual.UpgradeToStaff();
                }

                PlayerCombat combat = stats.GetComponent<PlayerCombat>();
                if (combat != null) combat.EquipStaff();
            }

            // 棍系技能
            StaffSkill skill = stats.GetComponent<StaffSkill>();
            if (skill != null && data.hasStaffSkill) skill.Learn();

            // 商店解锁与购买状态
            WeaponShop weaponShop = UnityEngine.Object.FindObjectOfType<WeaponShop>();
            if (weaponShop != null)
            {
                weaponShop.RestoreState(data.weaponShopUnlocked, data.hasBat,
                    data.weaponSkillUnlocked, data.hasStaffSkill,
                    data.weaponStaffUpgradeAvailable, data.hasStaff);
            }

            MagicShop magicShop = UnityEngine.Object.FindObjectOfType<MagicShop>();
            if (magicShop != null) magicShop.RestoreState(data.magicShopUnlocked);

            TalentShop talentShop = UnityEngine.Object.FindObjectOfType<TalentShop>();
            if (talentShop != null)
            {
                talentShop.RestoreState(data.talentShopUnlocked, data.talentBloodlust, data.talentIronShirt);
            }

            // ---------- 还原存档时刻：波次、场上敌人、玩家位置 ----------
            EnemySpawner spawner = UnityEngine.Object.FindObjectOfType<EnemySpawner>();
            if (spawner != null)
            {
                var monsters = new List<EnemySnapshot>();
                if (data.enemies != null) monsters.AddRange(data.enemies);
                spawner.RestoreState(data.wave, data.inCountdown, data.countdown, monsters);
            }

            CharacterController controller = stats.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            stats.transform.position = new Vector3(data.posX, data.posY, data.posZ);
            stats.transform.rotation = Quaternion.Euler(0f, data.yaw, 0f);
            if (controller != null) controller.enabled = true;

            // 回到存档那一刻的流程状态：清掉通关/失败等残留，否则读档后会停在"已通关"
            GameManager manager = GameManager.Instance;
            if (manager != null) manager.ResumeAfterLoad();

            ShowNotice("已读取存档 " + Mathf.Clamp(slot, 1, SlotCount));
            return true;
        }

        public static void Delete(int slot)
        {
            if (!HasSave(slot)) return;

            try
            {
                File.Delete(PathOf(slot));
            }
            catch (Exception e)
            {
                Debug.LogWarning("存档删除失败：" + e.Message);
            }
        }

        static void ShowNotice(string message)
        {
            HUDController hud = UnityEngine.Object.FindObjectOfType<HUDController>();
            if (hud != null) hud.ShowNotice(message);
        }
    }
}
