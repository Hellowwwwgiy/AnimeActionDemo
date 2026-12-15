using UnityEngine;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Visuals;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 玩家移动：CharacterController 驱动，相机相对移动、跳跃、冲刺（带无敌帧）。
    /// 攻击期间移动速度大幅降低，由 PlayerCombat 控制。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动")]
        [SerializeField] float moveSpeed = 6f;
        [SerializeField] float acceleration = 40f;
        [SerializeField] float rotationSpeed = 720f;
        [SerializeField] float gravity = -26f;
        [SerializeField] float jumpHeight = 1.7f;

        [Header("冲刺")]
        [SerializeField] float dashSpeed = 16f;
        [SerializeField] float dashDuration = 0.22f;
        [SerializeField] float dashCooldown = 0.6f;

        [Header("引用")]
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlayerCombat combat;
        [SerializeField] Health health;
        [SerializeField] CharacterVisual visual;

        public CharacterController Controller { get; private set; }
        public bool IsDashing { get; private set; }

        Vector3 velocity;
        Vector3 impulse;
        Vector3 dashDirection;
        float dashTimer;
        float dashCooldownTimer;
        Transform cam;
        PlayerStats stats;

        void Awake()
        {
            Controller = GetComponent<CharacterController>();
            if (input == null) input = GetComponent<PlayerInputReader>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (health == null) health = GetComponent<Health>();
            if (visual == null) visual = GetComponentInChildren<CharacterVisual>();
            stats = GetComponent<PlayerStats>();
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlayable) return;
            if (health != null && health.IsDead) return;

            if (cam == null)
            {
                var main = Camera.main;
                if (main != null) cam = main.transform;
            }

            float dt = Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;

            // ---------------- 冲刺 ----------------
            if (IsDashing)
            {
                dashTimer -= dt;
                Controller.Move(dashDirection * (dashSpeed * dt) + Vector3.down * (2f * dt));
                if (visual != null) visual.SetLocomotion(1f);

                if (dashTimer <= 0f)
                {
                    IsDashing = false;
                    if (health != null) health.Invulnerable = false;
                }
                return;
            }

            // ---------------- 水平移动 ----------------
            Vector2 rawInput = input != null ? input.Move : Vector2.zero;
            Vector3 moveDirection = CameraRelative(rawInput);
            bool attacking = combat != null && (combat.IsAttacking || combat.IsHeavyAttacking);

            // 「心流」等增益会提升移动速度
            float speedMultiplier = stats != null ? stats.MoveSpeedMultiplier : 1f;
            float targetSpeed = moveDirection.sqrMagnitude > 0.001f ? moveSpeed * speedMultiplier : 0f;
            // 长棍前戳：整段动作原地不动，只把棍捅出去；其余攻击保留一点挪动
            if (combat != null && combat.IsHeavyAttacking) targetSpeed = 0f;
            else if (attacking) targetSpeed *= 0.15f;

            Vector3 targetVelocity = moveDirection.normalized * targetSpeed;
            velocity.x = Mathf.MoveTowards(velocity.x, targetVelocity.x, acceleration * dt);
            velocity.z = Mathf.MoveTowards(velocity.z, targetVelocity.z, acceleration * dt);

            if (moveDirection.sqrMagnitude > 0.01f && !attacking)
            {
                Quaternion lookRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, rotationSpeed * dt);
            }

            // ---------------- 跳跃 / 重力 ----------------
            if (Controller.isGrounded)
            {
                if (velocity.y < 0f) velocity.y = -2f;

                if (input != null && input.JumpPressed)
                    velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            velocity.y += gravity * dt;

            // ---------------- 合并位移 ----------------
            impulse = Vector3.MoveTowards(impulse, Vector3.zero, 30f * dt);
            Controller.Move((velocity + impulse) * dt);

            if (visual != null)
            {
                Vector3 planar = Controller.velocity;
                planar.y = 0f;
                visual.SetLocomotion(planar.magnitude / Mathf.Max(0.01f, moveSpeed));
            }

            // ---------------- 冲刺输入 ----------------
            if (input != null && input.DashPressed && dashCooldownTimer <= 0f && !attacking)
                StartDash(moveDirection);
        }

        /// <summary>攻击前冲等外部冲量。</summary>
        public void AddImpulse(Vector3 value)
        {
            value.y = 0f;
            impulse += value;
        }

        void StartDash(Vector3 direction)
        {
            dashDirection = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);

            IsDashing = true;
            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;
            velocity = Vector3.zero;
            impulse = Vector3.zero;

            // 冲刺残影：克隆当前姿态的网格，短暂淡出
            AnimeDemo.Vfx.CombatVfx.SpawnDashGhost(visual != null ? visual.transform : transform);

            if (health != null) health.Invulnerable = true;
        }

        Vector3 CameraRelative(Vector2 raw)
        {
            if (raw.sqrMagnitude < 0.001f) return Vector3.zero;

            Vector3 forward = cam != null ? cam.forward : Vector3.forward;
            Vector3 right = cam != null ? cam.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector3 direction = forward * raw.y + right * raw.x;
            if (direction.sqrMagnitude > 1f) direction.Normalize();
            return direction;
        }
    }
}
