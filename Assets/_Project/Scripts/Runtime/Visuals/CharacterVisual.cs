using System.Collections.Generic;
using UnityEngine;
using AnimeDemo.Combat;

namespace AnimeDemo.Visuals
{
    /// <summary>
    /// 程序化角色动作（没有骨骼动画资源时的替代方案）：
    /// 跑动上下起伏 + 前倾、攻击挥砍、受击抖动、死亡倒地。
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        [Header("身体部件")]
        [SerializeField] Transform body;
        [SerializeField] Transform head;
        [SerializeField] Transform weapon;

        [Header("动作参数")]
        [SerializeField] float bobHeight = 0.07f;
        [SerializeField] float leanAngle = 9f;

        Vector3 bodyBasePosition;
        Vector3 headBasePosition;
        Quaternion weaponBaseRotation;
        Vector3 weaponRestPosition;
        Vector3 visualBasePosition;
        Quaternion visualBaseRotation;

        Health health;
        float speed01;
        float bobPhase;
        float attackTimer = -1f;
        float attackDuration = 0.35f;
        int attackIndex;
        // 长棍第二套普攻（右键下压前戳）：自己一条时间轴，前摇后摇都很长
        float heavyTimer = -1f;
        float heavyDuration = 0.95f;
        float heavyLean;
        float shakeTimer;
        float deathTimer = -1f;
        TrailRenderer weaponTrail;
        float trailTimer;

        // 程序化生成的武器部件（购买木棍/进阶长棍时整体替换）
        readonly List<GameObject> weaponParts = new List<GameObject>();

        // 长棍：双手握持（两根前臂 + 两只手，每帧对准棍身上的握点）
        bool staffEquipped;
        Transform armR, armL, handR, handL;
        Material armMaterial;
        readonly Vector3 shoulderR = new Vector3(0.30f, 1.40f, 0.06f);
        readonly Vector3 shoulderL = new Vector3(-0.30f, 1.40f, 0.06f);
        // 两个握点在棍身局部坐标下的中点与半间距（重击突刺时整体滑向棍尾）
        float staffGripCenter;
        float staffGripSpan = 0.40f;

        const float DeathDuration = 0.7f;

        public void Configure(Transform bodyTransform, Transform headTransform, Transform weaponTransform)
        {
            body = bodyTransform;
            head = headTransform;
            weapon = weaponTransform;
        }

        /// <summary>是否已经有程序化生成的武器部件（木棍或长棍）。</summary>
        public bool HasProgrammaticWeapon => weaponParts.Count > 0;

        /// <summary>购买木棍后，把原来的剑替换成程序化建模的木棍。</summary>
        public void EquipStick()
        {
            if (weapon == null || weaponParts.Count > 0) return;

            // 隐藏原来的剑身（挥砍动画仍然作用在 weapon 父节点上）
            MeshRenderer originalRenderer = weapon.GetComponent<MeshRenderer>();
            if (originalRenderer != null) originalRenderer.enabled = false;

            Collider originalCollider = weapon.GetComponent<Collider>();
            if (originalCollider != null) originalCollider.enabled = false;

            weapon.localScale = Vector3.one;

            Material woodMaterial = CreateMaterial(new Color(0.78f, 0.58f, 0.34f));

            // 木纹：运行时程序生成的木纹贴图，不依赖美术资源
            Texture2D woodTexture = AnimeDemo.Rendering.ProceduralTextures.WoodAlbedo(128);
            woodMaterial.SetColor("_Color", new Color(0.92f, 0.9f, 0.86f));
            woodMaterial.mainTexture = woodTexture;
            woodMaterial.mainTextureScale = new Vector2(1f, 3f);

            Material gripMaterial = CreateMaterial(new Color(0.24f, 0.17f, 0.13f));
            Material bandMaterial = CreateMaterial(new Color(0.75f, 0.78f, 0.84f));

            // 棍身（两段拼出上粗下细的锥形）
            CreateWeaponPart("BatShaft", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f),
                new Vector3(0.098f, 0.42f, 0.098f), woodMaterial);
            CreateWeaponPart("BatUpper", PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f),
                new Vector3(0.115f, 0.1f, 0.115f), woodMaterial);
            CreateWeaponPart("BatTip", PrimitiveType.Sphere, new Vector3(0f, 0.6f, 0f),
                new Vector3(0.125f, 0.07f, 0.125f), woodMaterial);

            // 握把 + 末端圆头 + 金属箍
            CreateWeaponPart("BatGrip", PrimitiveType.Cylinder, new Vector3(0f, -0.36f, 0f),
                new Vector3(0.104f, 0.1f, 0.104f), gripMaterial);
            CreateWeaponPart("BatPommel", PrimitiveType.Sphere, new Vector3(0f, -0.47f, 0f),
                new Vector3(0.13f, 0.085f, 0.13f), gripMaterial);
            CreateWeaponPart("BatBand", PrimitiveType.Cylinder, new Vector3(0f, -0.26f, 0f),
                new Vector3(0.114f, 0.02f, 0.114f), bandMaterial);
        }

        /// <summary>
        /// 木棍进阶为长棍：清掉木棍部件，重新程序化建模一根与角色身高相同的 PC 硬塑长棍，
        /// 并生成两条前臂做双手握持。
        /// 材质按聚碳酸酯（PC）硬塑设定：冷调深灰本体 + 锐利硬边高光（塑料的镜面反射），
        /// 握把为磨砂 PC，两端与装饰环为青蓝着色 PC。
        /// </summary>
        public void UpgradeToStaff()
        {
            if (weapon == null) return;

            for (int i = 0; i < weaponParts.Count; i++)
            {
                if (weaponParts[i] == null) continue;

                // Destroy 要到帧末才真正生效：先关掉渲染，避免新旧武器同时出现一帧
                MeshRenderer partRenderer = weaponParts[i].GetComponent<MeshRenderer>();
                if (partRenderer != null) partRenderer.enabled = false;
                Destroy(weaponParts[i]);
            }
            weaponParts.Clear();

            // 棍长先取角色身高（视觉头顶高度，取不到时退回 CharacterController 高度），
            // 再乘 1.35 拉长：长棍要比人高出一截才有分量感，
            // 最后换算成武器层级下的局部长度
            float staffLength = 1.85f;
            if (head != null)
            {
                // 头顶 = 头部中心高度 + 球半径（球体缩放为直径）
                staffLength = head.localPosition.y + head.localScale.y * 0.5f;
            }
            else
            {
                CharacterController bodyController = GetComponentInParent<CharacterController>();
                if (bodyController != null) staffLength = bodyController.height;
            }
            staffLength *= 1.35f;

            float worldPerLocal = Mathf.Max(0.01f, weapon.lossyScale.y);
            float half = staffLength / worldPerLocal * 0.5f;

            Material pcBody = CreatePlasticMaterial(new Color(0.15f, 0.16f, 0.19f), 0.88f);
            Material pcGrip = CreatePlasticMaterial(new Color(0.27f, 0.28f, 0.31f), 0.97f);
            Material pcAccent = CreatePlasticMaterial(new Color(0.24f, 0.58f, 0.80f), 0.86f);

            // 棍身：贯穿的长圆柱（Unity 圆柱默认直径 1，x/z 缩放即棍身直径）
            CreateWeaponPart("StaffShaft", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f),
                new Vector3(0.105f, half, 0.105f), pcBody);

            // 两端端帽：塑料棍的封头，避免细长圆柱看起来像铁丝
            CreateWeaponPart("StaffCapTop", PrimitiveType.Cylinder, new Vector3(0f, half, 0f),
                new Vector3(0.128f, 0.05f, 0.128f), pcBody);
            CreateWeaponPart("StaffCapBottom", PrimitiveType.Sphere, new Vector3(0f, -half, 0f),
                new Vector3(0.136f, 0.09f, 0.136f), pcAccent);

            // 握把：覆盖双手握持的区间（-0.52 ~ +0.52），磨砂 PC
            CreateWeaponPart("StaffGrip", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f),
                new Vector3(0.114f, 0.52f, 0.114f), pcGrip);

            // 两道装饰环，强化工业塑料棍的赛博感
            CreateWeaponPart("StaffRingA", PrimitiveType.Cylinder, new Vector3(0f, half - 0.34f, 0f),
                new Vector3(0.12f, 0.016f, 0.12f), pcAccent);
            CreateWeaponPart("StaffRingB", PrimitiveType.Cylinder, new Vector3(0f, -half + 0.34f, 0f),
                new Vector3(0.12f, 0.016f, 0.12f), pcAccent);

            // 双手持棍姿态：棍身斜跨在身前，棍头指向左上、棍尾指向右下（绕 Z 轴 58°），
            // 两手沿棍身一上一下展开握持（见 UpdateStaffArms 的 ±0.40），双臂自然舒展不夹在身体里。
            // 棍心略微偏左、并推到身体前方，这样左右两条前臂长度接近，不会出现一只手顶在肩膀上。
            weapon.localScale = Vector3.one;
            weaponRestPosition = new Vector3(-0.14f, 1.14f, 0.32f);
            weapon.localPosition = weaponRestPosition;
            weaponBaseRotation = Quaternion.Euler(0f, 0f, 58f);
            weapon.localRotation = weaponBaseRotation;
            attackTimer = -1f;
            heavyTimer = -1f;
            staffGripCenter = 0f;
            staffGripSpan = 0.40f;

            staffEquipped = true;
            CreateStaffArms();
        }

        /// <summary>双手握持：两条前臂 + 两只手，每帧由 UpdateStaffArms 对准棍身握点。</summary>
        void CreateStaffArms()
        {
            if (armR != null) return;
            if (armMaterial == null && body != null)
            {
                MeshRenderer bodyRenderer = body.GetComponent<MeshRenderer>();
                if (bodyRenderer != null) armMaterial = bodyRenderer.sharedMaterial;
            }

            armR = CreateArmPart("Arm_R");
            armL = CreateArmPart("Arm_L");
            handR = CreateHandPart("Hand_R");
            handL = CreateHandPart("Hand_L");
        }

        Transform CreateArmPart(string partName)
        {
            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            arm.name = partName;
            arm.transform.SetParent(transform, false);
            Destroy(arm.GetComponent<Collider>());
            if (armMaterial != null) arm.GetComponent<MeshRenderer>().sharedMaterial = armMaterial;
            return arm.transform;
        }

        Transform CreateHandPart(string partName)
        {
            GameObject hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hand.name = partName;
            hand.transform.SetParent(transform, false);
            hand.transform.localScale = Vector3.one * 0.15f;
            Destroy(hand.GetComponent<Collider>());
            if (armMaterial != null) hand.GetComponent<MeshRenderer>().sharedMaterial = armMaterial;
            return hand.transform;
        }

        /// <summary>把两条前臂摆到"双手持棍"的姿态：左手握斜上端，右手握斜下端。</summary>
        void UpdateStaffArms()
        {
            if (!staffEquipped || armR == null || weapon == null) return;

            // 握点：沿棍身一上一下分布（默认 ±0.40）。
            // 打重击时棍身往前送、双手顺势滑向棍尾，所以握点位置逐帧变化
            Vector3 gripUpper = weapon.TransformPoint(new Vector3(0f, staffGripCenter + staffGripSpan, 0f));
            Vector3 gripLower = weapon.TransformPoint(new Vector3(0f, staffGripCenter - staffGripSpan, 0f));

            PoseArm(armL, handL, shoulderL, gripUpper);
            PoseArm(armR, handR, shoulderR, gripLower);
        }

        void PoseArm(Transform arm, Transform hand, Vector3 shoulderLocal, Vector3 targetWorld)
        {
            Vector3 targetLocal = transform.InverseTransformPoint(targetWorld);
            Vector3 dir = targetLocal - shoulderLocal;
            float length = dir.magnitude;
            if (length < 0.001f) return;

            arm.localPosition = shoulderLocal + dir * 0.5f;
            arm.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            // 圆柱默认高 2：y 缩放为长度的一半
            arm.localScale = new Vector3(0.1f, length * 0.5f, 0.1f);
            if (hand != null) hand.localPosition = targetLocal;
        }

        /// <summary>
        /// PC 硬塑材质：highlightCut 越大高光越小（0.88 为清亮的塑料反光，0.97 接近磨砂）。
        /// </summary>
        Material CreatePlasticMaterial(Color color, float highlightCut)
        {
            Material material = CreateMaterial(color);
            material.SetColor("_ShadowColor",
                new Color(color.r * 0.5f, color.g * 0.55f, color.b * 0.7f, 1f));
            material.SetColor("_HighlightColor", Color.white);
            material.SetFloat("_HighlightSize", highlightCut);
            material.SetFloat("_RimIntensity", 0.25f);
            material.SetColor("_RimColor", new Color(0.55f, 0.8f, 1f, 1f));
            return material;
        }

        Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("AnimeDemo/AnimeToon");
            if (shader == null) shader = Shader.Find("Standard");

            var material = new Material(shader);
            material.SetColor("_Color", color);
            material.SetColor("_ShadowColor",
                new Color(color.r * 0.45f, color.g * 0.45f, color.b * 0.55f, 1f));
            material.SetFloat("_OutlineWidth", 0.02f);
            return material;
        }

        void CreateWeaponPart(string partName, PrimitiveType type, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.transform.SetParent(weapon, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            // 去掉自带的碰撞体，避免影响角色的 CharacterController
            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null) Destroy(partCollider);

            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            weaponParts.Add(part);
        }

        void Awake()
        {
            if (body != null) bodyBasePosition = body.localPosition;
            if (head != null) headBasePosition = head.localPosition;
            if (weapon != null) weaponBaseRotation = weapon.localRotation;
            if (weapon != null) weaponRestPosition = weapon.localPosition;
            visualBasePosition = transform.localPosition;
            visualBaseRotation = transform.localRotation;
        }

        void Start()
        {
            health = GetComponentInParent<Health>();
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += PlayDeath;
            }

            CreateWeaponTrail();
        }

        /// <summary>武器拖尾：只在挥砍期间发射。</summary>
        void CreateWeaponTrail()
        {
            if (weapon == null) return;

            weaponTrail = weapon.GetComponent<TrailRenderer>();
            if (weaponTrail == null) weaponTrail = weapon.gameObject.AddComponent<TrailRenderer>();

            weaponTrail.time = 0.12f;
            weaponTrail.minVertexDistance = 0.08f;
            weaponTrail.numCapVertices = 2;
            weaponTrail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.24f), new Keyframe(1f, 0.02f));

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.45f, 0.85f, 1f), 0f),
                    new GradientColorKey(new Color(0.72f, 0.96f, 1f), 0.45f),
                    new GradientColorKey(new Color(0.3f, 0.6f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.8f, 0f),
                    new GradientAlphaKey(0.35f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            weaponTrail.colorGradient = gradient;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                weaponTrail.material = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            }

            weaponTrail.emitting = false;
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= PlayDeath;
            }
        }

        public void SetLocomotion(float normalizedSpeed)
        {
            speed01 = Mathf.Clamp01(normalizedSpeed);
        }

        public void PlayAttack(int index, float duration)
        {
            attackIndex = index;
            attackDuration = Mathf.Max(0.1f, duration);
            attackTimer = 0f;

            // 只在挥砍期间输出拖尾
            trailTimer = attackDuration + 0.12f;
            if (weaponTrail != null) weaponTrail.emitting = true;
        }

        /// <summary>长棍第二套普攻（右键下压前戳）：前摇长、戳出猛、后摇更长。</summary>
        public void PlayHeavyAttack(float duration)
        {
            heavyDuration = Mathf.Max(0.3f, duration);
            heavyTimer = 0f;
            attackTimer = -1f;

            trailTimer = heavyDuration + 0.12f;
            if (weaponTrail != null) weaponTrail.emitting = true;
        }

        public void PlayDeath()
        {
            if (deathTimer < 0f) deathTimer = 0f;
        }

        void OnDamaged(DamageInfo info)
        {
            shakeTimer = 0.15f;
        }

        void LateUpdate()
        {
            if (trailTimer > 0f)
            {
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f && weaponTrail != null) weaponTrail.emitting = false;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // 死亡：向侧面倒地
            if (deathTimer >= 0f)
            {
                deathTimer += dt;
                float t = Mathf.Clamp01(deathTimer / DeathDuration);
                transform.localRotation = visualBaseRotation * Quaternion.Euler(0f, 0f, 90f * Mathf.SmoothStep(0f, 1f, t));
                transform.localPosition = visualBasePosition;
                return;
            }

            // 跑动起伏
            bobPhase += dt * Mathf.Lerp(4f, 13f, speed01);
            float bob = Mathf.Sin(bobPhase) * bobHeight * speed01;

            if (body != null)
            {
                Vector3 target = bodyBasePosition + Vector3.up * bob;
                body.localPosition = Vector3.Lerp(body.localPosition, target, 12f * dt);
            }

            if (head != null)
            {
                Vector3 target = headBasePosition + Vector3.up * (bob * 0.7f);
                head.localPosition = Vector3.Lerp(head.localPosition, target, 12f * dt);
            }

            // 武器动作：右键重击 > 左键连击 > 回到持握姿态
            if (weapon != null)
            {
                if (heavyTimer >= 0f)
                {
                    heavyTimer += dt;
                    float t = Mathf.Clamp01(heavyTimer / heavyDuration);

                    // 与 PlayerCombat 的重击时间轴一一对应（HeavyDuration = 0.8 秒）：
                    // 0~10%    端平：把斜持的棍快速端到水平前指
                    // 10%~27%  往后收：整根棍连着双手一起后撤（0.12 秒收完，之后停住不动）
                    // 27%~32%  蓄势停顿：前后间隔之一，姿态定住，等的是"威势"不是慢动作
                    // 32%~42%  一口气戳出：只占 0.08 秒，和普通攻击一样快，角度锁死走直线
                    // 42%~57%  顶在最前端定格（配合顿帧与震屏）
                    // 57%~100% 快速收回
                    float level = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.10f));
                    float draw = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 0.10f) / 0.12f), 2f);
                    float thrust = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 0.26f) / 0.08f), 3f);
                    float back = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 0.46f) / 0.34f), 2f);
                    float hold = level * (1f - back);

                    // 棍身压平前指，同时整根棍向前送出去、重心随之下沉，
                    // 这样棍尾始终贴在身体侧面，不会从胸口穿过去
                    float push = Mathf.Lerp(1.42f, 0.96f, draw) + 0.58f * thrust;
                    weapon.localRotation = weaponBaseRotation * Quaternion.Euler(82f * hold, 0f, 0f);
                    weapon.localPosition = weaponRestPosition
                        + Vector3.forward * (push * hold) + Vector3.down * (0.10f * hold);

                    // 端平的同时双手滑到棍尾附近，往后收和往前戳都由棍身带着手走
                    staffGripCenter = -1.05f * hold;
                    staffGripSpan = Mathf.Lerp(0.40f, 0.16f, hold);

                    // 身体配合：往后收时后坐 14°，捅出时压成前倾 16°，让这一下带得住力
                    heavyLean = (-14f * draw + 30f * thrust * draw) * (1f - back);

                    if (heavyTimer >= heavyDuration) heavyTimer = -1f;
                }
                else if (attackTimer >= 0f)
                {
                    attackTimer += dt;
                    float t = Mathf.Clamp01(attackTimer / attackDuration);
                    weapon.localPosition = weaponRestPosition;
                    staffGripCenter = 0f;
                    staffGripSpan = 0.40f;
                    heavyLean = 0f;

                    if (staffEquipped)
                    {
                        // 双手长棍专用动作：举棍过顶 → 下砸（命中在 strike 中段）→ 回收
                        // 相位与攻击配置的 hitStart（约 28% 处）对齐，保证命中瞬间正好是砸下的那一刻
                        float raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.28f));
                        float strike = Mathf.Clamp01((t - 0.28f) / 0.32f);
                        float recover = Mathf.Clamp01((t - 0.60f) / 0.40f);
                        float pitch = Mathf.Lerp(0f, -115f, raise) + Mathf.Lerp(0f, 158f, strike * strike);
                        pitch -= Mathf.Lerp(0f, 43f, recover);

                        // 左右两段交替带一点腰胯扭转，避免三段动作完全一样
                        float twist = Mathf.Sin(t * Mathf.PI) * (attackIndex % 2 == 0 ? 7f : -7f);
                        weapon.localRotation = weaponBaseRotation * Quaternion.Euler(pitch, twist, 0f);
                    }
                    else
                    {
                        float swing = Mathf.Sin(t * Mathf.PI);
                        float mirror = attackIndex % 2 == 0 ? 1f : -1f;
                        weapon.localRotation = weaponBaseRotation * Quaternion.Euler(swing * 140f, 0f, mirror * swing * 35f);
                    }

                    if (t >= 1f) attackTimer = -1f;
                }
                else
                {
                    weapon.localRotation = Quaternion.Slerp(weapon.localRotation, weaponBaseRotation, 8f * dt);
                    weapon.localPosition = Vector3.Lerp(weapon.localPosition, weaponRestPosition, 8f * dt);
                    staffGripCenter = 0f;
                    staffGripSpan = 0.40f;
                    heavyLean = 0f;
                }
            }

            // 双手握持：前臂始终跟着棍身握点走
            UpdateStaffArms();

            // 受击抖动
            Vector3 shake = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                shake = Random.insideUnitSphere * 0.05f;
            }

            transform.localPosition = visualBasePosition + shake;
            Quaternion lean = visualBaseRotation * Quaternion.Euler(leanAngle * speed01 + heavyLean, 0f, 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, lean, 8f * dt);
        }
    }
}
