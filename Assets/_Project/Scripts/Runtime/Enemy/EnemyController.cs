using UnityEngine;
using AnimeDemo.Audio;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Player;
using AnimeDemo.Visuals;

namespace AnimeDemo.Enemy
{
    /// <summary>
    /// 敌人简单状态机：待机 -> 追击 -> 起手攻击 -> 冷却。
    /// 没有烘焙 NavMesh，直接朝玩家方向移动（场景为平整竞技场，足够稳定）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class EnemyController : MonoBehaviour, IKnockbackReceiver
    {
        enum State
        {
            Idle,
            Chase,
            Attack,
            Dead
        }

        [Header("属性")]
        [SerializeField] float moveSpeed = 3.2f;
        [SerializeField] float detectionRange = 16f;
        [SerializeField] float attackRange = 2f;
        [SerializeField] float attackDamage = 12f;
        [SerializeField] float attackWindup = 0.45f;
        [SerializeField] float attackCooldown = 1.5f;
        [SerializeField] float gravity = -26f;
        [SerializeField] int experienceReward = 8;
        [SerializeField] int goldReward = 3;

        [Header("引用")]
        [SerializeField] Health health;
        [SerializeField] CharacterVisual visual;

        public float MoveSpeed01 { get; private set; }

        State state = State.Idle;
        CharacterController controller;
        Transform player;
        Health playerHealth;
        Vector3 desiredVelocity;
        Vector3 knockbackVelocity;
        float verticalVelocity;
        float cooldownTimer;
        float windupTimer;
        bool damageApplied;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (health == null) health = GetComponent<Health>();
            if (visual == null) visual = GetComponentInChildren<CharacterVisual>();
        }

        void Start()
        {
            if (health != null) health.Died += OnDied;

            var playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                player = playerObject.transform;
                playerHealth = playerObject.GetComponent<Health>();
            }
        }

        void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (state == State.Dead) return;

            if (player == null || playerHealth == null || playerHealth.IsDead)
            {
                MoveWithGravity(Vector3.zero, dt);
                return;
            }

            if (cooldownTimer > 0f) cooldownTimer -= dt;

            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            Vector3 desired = Vector3.zero;

            switch (state)
            {
                case State.Idle:
                    if (distance <= detectionRange) state = State.Chase;
                    break;

                case State.Chase:
                    if (distance > detectionRange * 1.3f)
                    {
                        state = State.Idle;
                        break;
                    }

                    FaceDirection(toPlayer, dt);

                    if (distance <= attackRange && cooldownTimer <= 0f)
                    {
                        BeginAttack();
                        break;
                    }

                    if (distance > attackRange * 0.85f)
                        desired = toPlayer.normalized * moveSpeed;
                    break;

                case State.Attack:
                    windupTimer -= dt;

                    if (!damageApplied && windupTimer <= 0f)
                    {
                        damageApplied = true;
                        TryDealDamage();
                    }

                    if (windupTimer <= -0.2f)
                    {
                        state = State.Chase;
                        cooldownTimer = attackCooldown;
                    }
                    break;
            }

            MoveWithGravity(desired, dt);
        }

        void MoveWithGravity(Vector3 desired, float dt)
        {
            desiredVelocity = Vector3.MoveTowards(desiredVelocity, desired, 28f * dt);

            if (controller.isGrounded) verticalVelocity = -2f;
            else verticalVelocity += gravity * dt;

            controller.Move((desiredVelocity + Vector3.up * verticalVelocity) * dt);

            // 击退位移：与自身移动叠加，速度快速衰减
            if (knockbackVelocity.sqrMagnitude > 0.01f)
            {
                controller.Move(knockbackVelocity * dt);
                knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, 30f * dt);
            }

            Vector3 planar = controller.velocity;
            planar.y = 0f;
            MoveSpeed01 = planar.magnitude / Mathf.Max(0.01f, moveSpeed);
            if (visual != null) visual.SetLocomotion(MoveSpeed01);
        }

        void FaceDirection(Vector3 direction, float dt)
        {
            if (direction.sqrMagnitude < 0.0001f) return;

            Quaternion look = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 480f * dt);
        }

        void BeginAttack()
        {
            state = State.Attack;
            windupTimer = attackWindup;
            damageApplied = false;
            if (visual != null) visual.PlayAttack(0, attackWindup + 0.2f);
        }

        void TryDealDamage()
        {
            if (player == null || playerHealth == null || playerHealth.IsDead) return;

            Vector3 delta = player.position - transform.position;
            delta.y = 0f;

            if (delta.magnitude > attackRange * 1.4f) return;
            if (delta.sqrMagnitude > 0.001f && Vector3.Dot(transform.forward, delta.normalized) < 0.15f) return;

            playerHealth.TakeDamage(new DamageInfo(attackDamage, player.position + Vector3.up, delta.normalized, gameObject));
            SfxPlayer.PlayHit(player.position);
        }

        /// <summary>被玩家命中时的击退：带轻微硬直，打断起手动作。</summary>
        public void ApplyKnockback(Vector3 velocity)
        {
            if (state == State.Dead) return;

            velocity.y = 0f;
            knockbackVelocity += velocity;

            if (state == State.Attack)
            {
                state = State.Chase;
                cooldownTimer = Mathf.Max(cooldownTimer, 0.4f);
            }
        }

        void OnDied()
        {
            state = State.Dead;

            // 击杀奖励经验与金币，并触发「嗜血」天赋回血
            PlayerStats.AwardExperience(experienceReward);
            PlayerStats.AwardGold(goldReward);
            PlayerStats.NotifyEnemyKilled();

            if (controller != null) controller.enabled = false;
            Destroy(gameObject, 1.3f);
        }
    }
}
