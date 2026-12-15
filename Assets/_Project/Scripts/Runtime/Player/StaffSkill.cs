using System.Collections.Generic;
using UnityEngine;
using AnimeDemo.Audio;
using AnimeDemo.CameraRig;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Player;
using AnimeDemo.Vfx;
using AnimeDemo.Visuals;

namespace AnimeDemo.Player
{
    /// <summary>
    /// 棍系技能「流星赶月」：按 Q 化作流星向前突进，沿途撞飞所有敌人，终点再炸开一圈气浪。
    /// 机制：突进期间无敌、持续判定（同一目标只吃一次突进伤害），终点冲击波再结算一次。
    /// 数值：消耗 20 精神力、冷却 7 秒、突进伤害 40 + 等级加成、冲击波 30 + 等级加成。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class StaffSkill : MonoBehaviour
    {
        [Header("解锁状态")]
        [SerializeField] bool learned;

        [Header("消耗与冷却")]
        [SerializeField] float cooldown = 7f;
        [SerializeField] float spiritCost = 20f;

        [Header("突进")]
        [SerializeField] float dashSpeed = 26f;
        [SerializeField] float dashDuration = 0.3f;
        [SerializeField] float dashDamage = 40f;
        [SerializeField] float dashHitRadius = 2.4f;

        [Header("终点冲击波")]
        [SerializeField] float burstDamage = 30f;
        [SerializeField] float burstRadius = 4.5f;
        [SerializeField] float burstKnockback = 11f;

        CharacterController controller;
        PlayerController mover;
        PlayerCombat combat;
        CharacterVisual visual;
        Health health;
        PlayerStats stats;
        Hitbox hitbox;

        readonly List<Collider> hits = new List<Collider>();
        float cooldownTimer;
        float dashTimer;
        float ghostTimer;
        float sparkTimer;
        bool dashing;
        bool firstHit;
        bool dashedHitAny;

        public bool Learned => learned;
        public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);
        public string DisplayName => "流星赶月";

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            mover = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
            visual = GetComponentInChildren<CharacterVisual>();
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
            hitbox = GetComponent<Hitbox>();
        }

        /// <summary>解锁技能（第 3 波清完后在武器店花 10 金币购买）。</summary>
        public void Learn()
        {
            learned = true;
            cooldownTimer = 0f;
        }

        void Update()
        {
            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            if (dashing) DashStep();
        }

        /// <summary>由技能槽系统在按下绑定键时调用（默认 Q，可在角色面板里改键）。</summary>
        public void Activate()
        {
            if (dashing || !learned) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlayable) return;
            if (health != null && health.IsDead) return;
            if (combat != null && (combat.IsAttacking || combat.IsHeavyAttacking)) return;
            if (mover != null && mover.IsDashing) return;
            if (cooldownTimer > 0f) return;
            if (stats == null || !stats.TrySpendSpirit(spiritCost)) return;

            StartDash();
        }

        void StartDash()
        {
            dashing = true;
            firstHit = true;
            dashedHitAny = false;
            dashTimer = dashDuration;
            ghostTimer = 0f;
            sparkTimer = 0f;
            cooldownTimer = cooldown;

            // 突进期间无敌，可硬穿敌人的扑击
            if (health != null) health.Invulnerable = true;
            if (hitbox != null) hitbox.BeginSwing();
            if (visual != null) visual.PlayAttack(2, dashDuration + 0.25f);

            // 起手定格：短促顿帧 + 震屏，让技能"压得住"手感
            HitStop.Play(0.05f);
            ThirdPersonCamera.Shake(0.05f);
            SfxPlayer.PlayBatHit(transform.position + transform.forward);
            CombatVfx.SpawnDashGhost(visual != null ? visual.transform : transform);
        }

        void DashStep()
        {
            float dt = Time.deltaTime;
            dashTimer -= dt;

            if (controller != null) controller.Move(transform.forward * (dashSpeed * dt));

            // 沿途持续判定：Hitbox 内部对同一目标只结算一次
            StrikeDash();

            ghostTimer -= dt;
            if (ghostTimer <= 0f)
            {
                ghostTimer = 0.045f;
                CombatVfx.SpawnDashGhost(visual != null ? visual.transform : transform);
            }

            sparkTimer -= dt;
            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.05f;
                Vector3 trail = transform.position + Vector3.up + -transform.forward * 0.8f;
                CombatVfx.EmitImpact(trail, Vector3.up, new Color(1f, 0.72f, 0.28f));
            }

            if (dashTimer <= 0f) EndDash();
        }

        void StrikeDash()
        {
            Vector3 center = transform.position + Vector3.up + transform.forward * 0.9f;
            var info = new DamageInfo(dashDamage + (stats != null ? stats.AttackBonus : 0f),
                center, transform.forward, gameObject);

            hits.Clear();
            int count = hitbox != null ? hitbox.Strike(center, dashHitRadius, info, hits) : 0;
            if (count <= 0) return;

            dashedHitAny = true;
            ApplyKnockback(hits, 7f);

            if (firstHit)
            {
                firstHit = false;
                HitStop.Play(0.05f);
                ThirdPersonCamera.Shake(0.06f);
            }
        }

        void EndDash()
        {
            dashing = false;
            if (health != null) health.Invulnerable = false;

            Burst();
        }

        /// <summary>终点冲击波：重新开一次挥砍，允许突进中撞过的敌人再吃一次爆发伤害。</summary>
        void Burst()
        {
            if (hitbox != null) hitbox.BeginSwing();

            Vector3 center = transform.position + Vector3.up * 1.1f;
            var info = new DamageInfo(burstDamage + (stats != null ? stats.AttackBonus : 0f),
                center, transform.forward, gameObject);

            hits.Clear();
            int count = hitbox != null ? hitbox.Strike(center, burstRadius, info, hits) : 0;
            ApplyKnockback(hits, burstKnockback);

            // 视觉效果：一圈金色火花向外炸开
            for (int i = 0; i < 14; i++)
            {
                float angle = i * Mathf.PI * 2f / 14f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.55f, Mathf.Sin(angle)).normalized;
                CombatVfx.EmitImpact(transform.position + dir * 1.1f, dir, new Color(1f, 0.8f, 0.35f));
            }

            CombatVfx.SpawnDashGhost(visual != null ? visual.transform : transform);

            HitStop.Play(0.08f);
            ThirdPersonCamera.Shake(0.15f);
            SfxPlayer.PlayBatHit(transform.position + transform.forward * 2f);

            if (count > 0 && !dashedHitAny) ThirdPersonCamera.Shake(0.05f);
        }

        void ApplyKnockback(List<Collider> targets, float strength)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                var receiver = targets[i].GetComponentInParent<IKnockbackReceiver>();
                if (receiver == null) continue;

                Vector3 push = targets[i].transform.position - transform.position;
                push.y = 0f;
                if (push.sqrMagnitude < 0.01f) push = transform.forward;

                receiver.ApplyKnockback((push.normalized + transform.forward).normalized * strength + Vector3.up * 2f);
            }
        }
    }
}
