using UnityEngine;
using AnimeDemo.Audio;
using AnimeDemo.CameraRig;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Player;
using AnimeDemo.UI;
using AnimeDemo.Vfx;
using AnimeDemo.Visuals;

namespace AnimeDemo.Enemy
{
    /// <summary>
    /// 小 Boss「炽焰行刑者」：第 4 波的唯一敌人。
    /// 与小兵同一套程序化形体，火红配色 + 身周火焰粒子；机制：
    /// 1. 近身重击：起手比小兵长，但伤害高、会小幅击退
    /// 2. 烈焰震地：站定蓄力后以自身为圆心爆发火焰冲击波
    /// 3. 狂暴：生命低于 40% 后移速、伤害提升，震地频率翻倍，火焰变旺
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class EnemyBoss : MonoBehaviour, IKnockbackReceiver
    {
        enum State
        {
            Idle,
            Chase,
            Attack,
            Nova,
            Dead
        }

        [Header("移动与近战")]
        [SerializeField] float moveSpeed = 2.6f;
        [SerializeField] float detectionRange = 30f;
        [SerializeField] float attackRange = 2.8f;
        [SerializeField] float attackDamage = 18f;
        [SerializeField] float attackWindup = 0.6f;
        [SerializeField] float attackCooldown = 2.4f;

        [Header("烈焰震地")]
        [SerializeField] float novaRadius = 6.5f;
        [SerializeField] float novaDamage = 14f;
        [SerializeField] float novaWindup = 0.9f;
        [SerializeField] float novaInterval = 9f;

        [Header("奖励")]
        [SerializeField] int experienceReward = 60;
        [SerializeField] int goldReward = 30;

        [Header("击退抗性 (0~1)")]
        [SerializeField] float knockbackResistance = 0.4f;

        [Header("引用")]
        [SerializeField] Health health;
        [SerializeField] CharacterVisual visual;
        [SerializeField] FireAura aura;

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
        float novaTimer;
        bool damageApplied;
        bool enraged;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (health == null) health = GetComponent<Health>();
            if (visual == null) visual = GetComponentInChildren<CharacterVisual>();
            if (aura == null) aura = GetComponentInChildren<FireAura>();

            novaTimer = novaInterval * 0.6f;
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

            HUDController hud = FindObjectOfType<HUDController>();
            if (hud != null) hud.ShowNotice("小 Boss「炽焰行刑者」出现！\n小心它的烈焰震地");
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
            if (novaTimer > 0f) novaTimer -= dt;

            CheckEnrage();

            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            float speed = enraged ? moveSpeed * 1.35f : moveSpeed;
            Vector3 desired = Vector3.zero;

            switch (state)
            {
                case State.Idle:
                    if (distance <= detectionRange) state = State.Chase;
                    break;

                case State.Chase:
                    FaceDirection(toPlayer, dt);

                    // 烈焰震地：距离合适且冷却完毕，优先站定爆发
                    if (novaTimer <= 0f && distance <= novaRadius * 1.25f)
                    {
                        BeginNova();
                        break;
                    }

                    if (distance <= attackRange && cooldownTimer <= 0f)
                    {
                        BeginAttack();
                        break;
                    }

                    if (distance > attackRange * 0.85f) desired = toPlayer.normalized * speed;
                    break;

                case State.Attack:
                    windupTimer -= dt;
                    FaceDirection(toPlayer, dt);

                    if (!damageApplied && windupTimer <= 0f)
                    {
                        damageApplied = true;
                        TryDealMeleeDamage();
                    }

                    if (windupTimer <= -0.25f)
                    {
                        state = State.Chase;
                        cooldownTimer = attackCooldown;
                    }
                    break;

                case State.Nova:
                    windupTimer -= dt;

                    // 蓄力期间原地不动，起手动作与火焰爆发同帧结束
                    if (!damageApplied && windupTimer <= 0f)
                    {
                        damageApplied = true;
                        FireNova();
                    }

                    if (windupTimer <= -0.3f) state = State.Chase;
                    break;
            }

            MoveWithGravity(desired, dt);
        }

        void CheckEnrage()
        {
            if (enraged || health == null) return;
            if (health.CurrentHealth > health.MaxHealth * 0.4f) return;

            enraged = true;
            if (aura != null) aura.SetIntensity(1.6f);

            HUDController hud = FindObjectOfType<HUDController>();
            if (hud != null) hud.ShowNotice("「炽焰行刑者」进入狂暴状态！");
        }

        void MoveWithGravity(Vector3 desired, float dt)
        {
            desiredVelocity = Vector3.MoveTowards(desiredVelocity, desired, 24f * dt);

            if (controller.isGrounded) verticalVelocity = -2f;
            else verticalVelocity += -26f * dt;

            controller.Move((desiredVelocity + Vector3.up * verticalVelocity) * dt);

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
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 300f * dt);
        }

        void BeginAttack()
        {
            state = State.Attack;
            windupTimer = attackWindup;
            damageApplied = false;
            if (visual != null) visual.PlayAttack(0, attackWindup + 0.25f);
        }

        void TryDealMeleeDamage()
        {
            if (player == null || playerHealth == null || playerHealth.IsDead) return;

            Vector3 delta = player.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude > attackRange * 1.45f) return;

            float damage = enraged ? attackDamage * 1.2f : attackDamage;
            playerHealth.TakeDamage(new DamageInfo(damage, player.position + Vector3.up,
                delta.normalized, gameObject));

            SfxPlayer.PlayHit(player.position);
            ThirdPersonCamera.Shake(0.08f);
        }

        void BeginNova()
        {
            state = State.Nova;
            windupTimer = novaWindup;
            damageApplied = false;
            if (visual != null) visual.PlayAttack(1, novaWindup + 0.2f);
            if (aura != null) aura.SetIntensity(enraged ? 2.2f : 1.7f);
        }

        /// <summary>蓄力结束：以自身为圆心爆发火焰冲击波。</summary>
        void FireNova()
        {
            if (aura != null) aura.SetIntensity(enraged ? 1.6f : 1f);

            // 下一次震地的冷却：狂暴后间隔更短
            novaTimer = enraged ? novaInterval * 0.55f : novaInterval;

            // 火焰环：沿圆周喷出火花，形成一圈可见的冲击波
            Vector3 center = transform.position;
            const int ringCount = 26;
            for (int i = 0; i < ringCount; i++)
            {
                float angle = i * Mathf.PI * 2f / ringCount;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 point = center + direction * 1.1f + Vector3.up * 0.35f;
                CombatVfx.EmitImpact(point, direction, new Color(1f, 0.45f, 0.08f));
            }

            ThirdPersonCamera.Shake(0.12f);
            SfxPlayer.PlayHit(center);

            if (player == null || playerHealth == null || playerHealth.IsDead) return;

            Vector3 delta = player.position - center;
            delta.y = 0f;
            if (delta.magnitude > novaRadius) return;

            float damage = enraged ? novaDamage * 1.2f : novaDamage;
            playerHealth.TakeDamage(new DamageInfo(damage, player.position + Vector3.up,
                delta.normalized, gameObject));
        }

        public void ApplyKnockback(Vector3 velocity)
        {
            if (state == State.Dead) return;

            velocity.y = 0f;
            knockbackVelocity += velocity * (1f - Mathf.Clamp01(knockbackResistance));
        }

        void OnDied()
        {
            state = State.Dead;

            PlayerStats.AwardExperience(experienceReward);
            PlayerStats.AwardGold(goldReward);
            PlayerStats.NotifyEnemyKilled();

            // 死亡火焰爆发
            Vector3 center = transform.position + Vector3.up;
            for (int i = 0; i < 3; i++)
            {
                CombatVfx.EmitImpact(center + Random.insideUnitSphere * 0.4f,
                    Vector3.up, new Color(1f, 0.5f, 0.1f));
            }

            HUDController hud = FindObjectOfType<HUDController>();
            if (hud != null) hud.ShowNotice("击败小 Boss「炽焰行刑者」！\n+" + goldReward + " 金币");

            if (aura != null) aura.SetIntensity(0.2f);
            if (controller != null) controller.enabled = false;
            Destroy(gameObject, 1.8f);
        }
    }
}
