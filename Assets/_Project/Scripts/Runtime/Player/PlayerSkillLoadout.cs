using UnityEngine;
using AnimeDemo.UI;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 技能槽系统：两个槽位（默认 Q / E），每个槽位装一个已学会的技能，按键可以随时改。
    /// 操作：角色面板（Tab）里按 1 / 2 选中槽位，按 K 进入改键，再按下目标按键完成绑定，ESC 取消。
    /// </summary>
    public class PlayerSkillLoadout : MonoBehaviour
    {
        public const int SlotCount = 2;

        [SerializeField] KeyCode[] slotKeys = { KeyCode.Q, KeyCode.E };

        readonly StaffSkill[] slotSkills = new StaffSkill[SlotCount];

        HUDController hud;
        int selectedSlot = -1;
        bool rebinding;
        float rebindHintTimer;
        string rebindMessage;

        public bool Rebinding => rebinding;
        public int SelectedSlot => selectedSlot;

        void Awake()
        {
            // 目前只有棍系技能，放进第一个槽位；后续新增技能在这里登记即可
            var staff = GetComponent<StaffSkill>();
            if (staff != null) slotSkills[0] = staff;

            if (slotKeys == null || slotKeys.Length < SlotCount) slotKeys = new[] { KeyCode.Q, KeyCode.E };
        }

        void Start()
        {
            hud = FindObjectOfType<HUDController>();
        }

        public KeyCode GetKey(int slot)
        {
            return slot >= 0 && slot < SlotCount ? slotKeys[slot] : KeyCode.None;
        }

        public StaffSkill GetSkill(int slot)
        {
            return slot >= 0 && slot < SlotCount ? slotSkills[slot] : null;
        }

        void Update()
        {
            bool panelOpen = hud != null && hud.CharacterPanelOpen;

            if (panelOpen)
            {
                UpdatePanelInput();
                return;
            }

            rebinding = false;
            selectedSlot = -1;

            // 关闭面板后正常触发技能
            for (int i = 0; i < SlotCount; i++)
            {
                if (slotSkills[i] == null) continue;
                if (Input.GetKeyDown(slotKeys[i])) slotSkills[i].Activate();
            }
        }

        /// <summary>面板里的改键流程：1/2 选槽位 → K 开始改键 → 按下目标键。</summary>
        void UpdatePanelInput()
        {
            if (rebinding)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { rebinding = false; return; }

                foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
                {
                    if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) continue;
                    if (key == KeyCode.Escape || key == KeyCode.None) continue;
                    if (!Input.GetKeyDown(key)) continue;

                    slotKeys[selectedSlot] = key;
                    rebindMessage = "技能槽 " + (selectedSlot + 1) + " 已绑定到 " + KeyLabel(key);
                    rebindHintTimer = 2f;
                    rebinding = false;
                    return;
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1)) selectedSlot = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) selectedSlot = 1;

            if (Input.GetKeyDown(KeyCode.K) && selectedSlot >= 0) rebinding = true;
        }

        /// <summary>角色面板右栏的技能槽文本（每个槽位单独一行，避免长文本挤在一起）。</summary>
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("技能槽位");

            for (int i = 0; i < SlotCount; i++)
            {
                StaffSkill skill = slotSkills[i];
                string skillName = skill != null && skill.Learned ? skill.DisplayName : "——";
                if (skill != null && skill.Learned && skill.CooldownRemaining > 0f)
                {
                    skillName += "（冷却 " + Mathf.CeilToInt(skill.CooldownRemaining) + "s）";
                }

                sb.Append(i + 1).Append("   [").Append(KeyLabel(slotKeys[i])).Append("]   ")
                  .Append(skillName)
                  .AppendLine(selectedSlot == i ? "   ◀" : string.Empty);
            }

            if (rebinding)
            {
                sb.Append("改键中：按下要绑定的按键（ESC 取消）");
            }
            else if (rebindHintTimer > 0f)
            {
                rebindHintTimer -= Time.unscaledDeltaTime;
                sb.Append(rebindMessage);
            }
            else
            {
                sb.Append("1 / 2 选中槽位　K 改键");
            }

            return sb.ToString();
        }

        /// <summary>按键显示名（把 Alpha1 之类转成 1）。</summary>
        public static string KeyLabel(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Alpha0: return "0";
                case KeyCode.Alpha1: return "1";
                case KeyCode.Alpha2: return "2";
                case KeyCode.Alpha3: return "3";
                case KeyCode.Alpha4: return "4";
                case KeyCode.Alpha5: return "5";
                case KeyCode.Alpha6: return "6";
                case KeyCode.Alpha7: return "7";
                case KeyCode.Alpha8: return "8";
                case KeyCode.Alpha9: return "9";
                case KeyCode.LeftShift: return "LShift";
                case KeyCode.RightShift: return "RShift";
                case KeyCode.Space: return "空格";
                case KeyCode.LeftAlt: return "Alt";
                case KeyCode.RightControl: return "RCtrl";
                default: return key.ToString();
            }
        }
    }
}
