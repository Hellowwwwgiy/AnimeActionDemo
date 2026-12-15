using UnityEngine;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 读取传统 Input Manager 的输入（使用 Unity 默认输入轴，无需额外资源）。
    /// 若后续要换成新版 Input System，只需替换这一个类。
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool DashPressed { get; private set; }
        public bool AttackPressed { get; private set; }

        /// <summary>鼠标右键：长棍的第二套普攻（下压前戳）。</summary>
        public bool HeavyPressed { get; private set; }

        void Update()
        {
            Move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            Look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            JumpPressed = Input.GetButtonDown("Jump");
            DashPressed = Input.GetKeyDown(KeyCode.LeftShift);
            AttackPressed = Input.GetMouseButtonDown(0);
            HeavyPressed = Input.GetMouseButtonDown(1);
        }
    }
}
