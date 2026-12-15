using System.Collections.Generic;
using UnityEngine;
using AnimeDemo.Audio;
using AnimeDemo.Vfx;
using AnimeDemo.CameraRig;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Data;
using AnimeDemo.Enemy;
using AnimeDemo.Visuals;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 三段连击：左键攻击，在窗口内再次按下会缓存下一段；
    /// 每一段只在 hitStart 时刻做一次球形判定。
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] AttackConfigSO config;
        [SerializeField] PlayerInputReader input;
        [SerializeField] Hitbox hitbox;
        [SerializeField] PlayerController controller;
        [SerializeField] Transform attackOrigin;
        [SerializeField] CharacterVisual visual;

        public bool IsAttacking { get; private set; }
        public int ComboIndex { get; private set; }

        /// <summary>是否手持木棍（影响攻速、手感与音效）。</summary>
        public bool IsBat { get; private set; }

        /// <summary>购买木棍后切换到木棍的攻击参数。</summary>
        public void EquipBat()
        {
            IsBat = true;
        }

        /// <summary>木棍进阶为长棍：更长、更重，攻速与判定范围都略高于木棍。</summary>
        public void EquipStaff()
        {
            IsBat = true;
            IsStaff = true;
        }

        /// <summary>是否已进阶为长棍（影响攻速、判定半径、伤害与手感）。</summary>
        public bool IsStaff { get; private set; }

        /// <summary>正在打长棍的重击（右键下压前戳）。</summary>
        public bool IsHeavyAttacking { get; private set; }

        // 长棍第二套普攻：右键「下压前戳」。伤害高、判定远，但前后摇都长，打空要挨打
        const float HeavyDuration = 0.80f;     // 整段时长：动作本身很快，只在前后各留了一段间隔
        const float HeavyHitStart = 0.34f;     // 正好捅到底的判定时刻（前戳只占 0.08 秒，和普攻一样快）
        const float HeavyRecoverInterval = 0.28f; // 收招后的间隔：这段时间不能出手，但可以自由移动
        const float HeavyDamageScale = 3.2f;   // 相对普攻首段的伤害倍率
        const float HeavyRadius = 1.35f;       // 判定半径
        const float HeavyRange = 1.15f;        // 判定中心前移距离（长棍捅得远）
        const float StaffAttackInterval = 0.26f; // 长棍打完一套后的出手间隔（不是把动作放慢）

        readonly List<Collider> hitResults = new List<Collider>(8);
        float timer;
        bool queuedNext;
        bool hitApplied;
        float heavyTimer;
        bool heavyHitApplied;
        float attackCooldown;
        Health health;
        PlayerStats stats;

        void Awake()
        {
            if (input == null) input = GetComponent<PlayerInputReader>();
            if (hitbox == null) hitbox = GetComponent<Hitbox>();
            if (controller == null) controller = GetComponent<PlayerController>();
            if (visual == null) visual = GetComponentInChildren<CharacterVisual>();
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
        }

        /// <summary>由场景生成器注入配置与判定原点。</summary>
        public void Configure(AttackConfigSO attackConfig, Transform origin)
        {
            config = attackConfig;
            attackOrigin = origin;
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlayable) return;
            if (health != null && health.IsDead) return;
            if (config == null || config.steps == null || config.steps.Length == 0) return;

            if (!IsAttacking && !IsHeavyAttacking)
            {
                if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;

                // 长棍解锁第二套普攻：右键下压前戳（伤害高、前后摇长）
                if (attackCooldown <= 0f)
                {
                    if (IsStaff && input != null && input.HeavyPressed) StartHeavyAttack();
                    else if (input != null && input.AttackPressed) StartAttack(0);
                }
                return;
            }

            if (IsHeavyAttacking)
            {
                UpdateHeavyAttack();
                return;
            }

            // 木棍更轻（+18%），长棍随手一抡也很快（+12%）；
            // 长棍「出手慢」不体现在动作上，而是体现在打完之后更长的出手间隔（attackCooldown）；
            // 「心流」期间再额外加速
            float weaponSpeed = WeaponSpeed;
            float speedMul = weaponSpeed * (stats != null ? stats.AttackSpeedMultiplier : 1f);
            timer += Time.deltaTime * speedMul;
            AttackStep step = config.steps[Mathf.Clamp(ComboIndex, 0, config.steps.Length - 1)];

            // 命中判定
            if (!hitApplied && timer >= step.hitStart)
            {
                hitApplied = true;

                Vector3 center = attackOrigin != null ? attackOrigin.position : transform.position + Vector3.up;
                center += transform.forward * 0.65f;

                // 等级带来的攻击力加成
                float damage = step.damage + (stats != null ? stats.AttackBonus : 0f);
                // 长棍是木棍的进阶形态：棍身又长又重，单下伤害与判定半径明显提升
                if (IsStaff) damage *= 1.55f;
                var info = new DamageInfo(damage, center, transform.forward, gameObject);

                hitResults.Clear();
                float radius = step.hitRadius * (IsStaff ? 1.35f : 1f);
                int hits = hitbox != null ? hitbox.Strike(center, radius, info, hitResults) : 0;

                if (hits > 0)
                {
                    // 打击手感：长棍最沉，木棍轻快，剑居中
                    if (IsStaff)
                    {
                        HitStop.Play(0.05f + ComboIndex * 0.016f);
                        ThirdPersonCamera.Shake(0.034f + ComboIndex * 0.016f);
                        SfxPlayer.PlayBatHit(center);
                    }
                    else if (IsBat)
                    {
                        HitStop.Play(0.032f + ComboIndex * 0.012f);
                        ThirdPersonCamera.Shake(0.02f + ComboIndex * 0.012f);
                        SfxPlayer.PlayBatHit(center);
                    }
                    else
                    {
                        HitStop.Play(0.045f + ComboIndex * 0.015f);
                        ThirdPersonCamera.Shake(0.025f + ComboIndex * 0.015f);
                        SfxPlayer.PlayHit(center);
                    }

                    // 命中火花：剑为青白，木棍为暖黄，长棍为塑料撞击的冷白
                    Color sparkColor = IsStaff
                        ? new Color(0.78f, 0.95f, 1f)
                        : (IsBat ? new Color(1f, 0.84f, 0.48f) : new Color(0.6f, 0.95f, 1f));
                    CombatVfx.EmitImpact(center, transform.forward, sparkColor);

                    // 击退：靠后的连段推得更远；长棍最重，木棍最轻
                    float force = IsStaff
                        ? 8f + ComboIndex * 4f
                        : (IsBat ? 5f + ComboIndex * 3f : 6f + ComboIndex * 3.5f);

                    for (int i = 0; i < hitResults.Count; i++)
                    {
                        var enemy = hitResults[i].GetComponentInParent<IKnockbackReceiver>();
                        if (enemy == null) continue;

                        Vector3 push = hitResults[i].transform.position - transform.position;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.0001f) push = transform.forward;
                        enemy.ApplyKnockback(push.normalized * force);
                    }
                }
            }

            // 缓存下一段输入
            if (input != null && input.AttackPressed &&
                timer >= step.comboWindowStart && timer <= step.comboWindowEnd)
            {
                queuedNext = true;
            }

            // 收招 / 接下一段
            if (timer >= step.duration)
            {
                if (queuedNext && ComboIndex + 1 < config.steps.Length)
                {
                    StartAttack(ComboIndex + 1);
                }
                else
                {
                    IsAttacking = false;
                    ComboIndex = 0;
                    // 连段收尾才算一次完整出手：长棍每套打完要多等一会儿才能再起手
                    attackCooldown = IsStaff ? StaffAttackInterval : 0f;
                }
            }
        }

        void StartAttack(int index)
        {
            ComboIndex = index;
            IsAttacking = true;
            timer = 0f;
            queuedNext = false;
            hitApplied = false;

            if (hitbox != null) hitbox.BeginSwing();

            AttackStep step = config.steps[index];

            // 起手朝向：朝相机前方，保证攻击方向符合玩家预期
            var main = Camera.main;
            Vector3 face = main != null ? main.transform.forward : transform.forward;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

            // 小步前冲
            if (controller != null && step.lungeDistance > 0f)
                controller.AddImpulse(transform.forward * (step.lungeDistance * 6f));

            // 动画时长按武器节奏缩放，保证挥砍动作和判定同步
            float animScale = 1f / WeaponSpeed;
            if (visual != null) visual.PlayAttack(index, step.duration * animScale);
        }

        /// <summary>武器节奏：攻击时间轴的推进速度（越大出手越快）。</summary>
        float WeaponSpeed => IsStaff ? 1.12f : (IsBat ? 1.18f : 1f);

        /// <summary>长棍第二套普攻：下压棍子向前戳。伤害高、判定远，但前后摇都很长。</summary>
        void StartHeavyAttack()
        {
            IsHeavyAttacking = true;
            heavyTimer = 0f;
            heavyHitApplied = false;

            if (hitbox != null) hitbox.BeginSwing();

            // 起手朝向与普攻一致：朝相机前方，避免戳向侧面
            var main = Camera.main;
            Vector3 face = main != null ? main.transform.forward : transform.forward;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

            // 动作时长与时间轴同步（「心流」的攻速加成会让整段动作一起加快）
            float speedMul = stats != null ? stats.AttackSpeedMultiplier : 1f;
            if (visual != null) visual.PlayHeavyAttack(HeavyDuration / Mathf.Max(0.1f, speedMul));
        }

        void UpdateHeavyAttack()
        {
            // 重击不吃武器攻速，只吃「心流」的攻速加成
            float speedMul = stats != null ? stats.AttackSpeedMultiplier : 1f;
            heavyTimer += Time.deltaTime * speedMul;

            if (!heavyHitApplied && heavyTimer >= HeavyHitStart)
            {
                heavyHitApplied = true;

                Vector3 center = (attackOrigin != null ? attackOrigin.position : transform.position + Vector3.up)
                    + transform.forward * HeavyRange;
                float damage = (config.steps[0].damage + (stats != null ? stats.AttackBonus : 0f)) * HeavyDamageScale;
                var info = new DamageInfo(damage, center, transform.forward, gameObject);

                hitResults.Clear();
                int hits = hitbox != null ? hitbox.Strike(center, HeavyRadius, info, hitResults) : 0;

                if (hits > 0)
                {
                    // 戳中：顿帧、震屏、击退都拉到最重，和普攻区分开
                    HitStop.Play(0.09f);
                    ThirdPersonCamera.Shake(0.07f);
                    SfxPlayer.PlayBatHit(center);
                    CombatVfx.EmitImpact(center, transform.forward, new Color(0.78f, 0.95f, 1f));

                    for (int i = 0; i < hitResults.Count; i++)
                    {
                        var enemy = hitResults[i].GetComponentInParent<IKnockbackReceiver>();
                        if (enemy == null) continue;

                        // 前戳是直线捅出去的，主要沿玩家朝向推
                        Vector3 push = hitResults[i].transform.position - transform.position;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.0001f) push = transform.forward;
                        enemy.ApplyKnockback(push.normalized * 13f);
                    }
                }

                // 戳空时给一点点前摇惩罚感：没有命中就没有顿帧
            }

            if (heavyTimer >= HeavyDuration)
            {
                IsHeavyAttacking = false;
                heavyTimer = 0f;
                // 收招之后还要再等一会儿才能再出手（前后的间隔靠这里撑开，动作本身不变慢）
                attackCooldown = HeavyRecoverInterval;
            }
        }
    }
}
