using System;
using UnityEngine;

namespace AnimeDemo.Data
{
    /// <summary>单段攻击的参数。</summary>
    [Serializable]
    public class AttackStep
    {
        [Tooltip("招式名，仅用于调试")]
        public string name = "攻击";
        public float damage = 10f;
        [Tooltip("整段动作时长")]
        public float duration = 0.4f;
        [Tooltip("开始判定的时间点")]
        public float hitStart = 0.1f;
        [Tooltip("可缓存下一段输入的时间窗口")]
        public float comboWindowStart = 0.16f;
        public float comboWindowEnd = 0.42f;
        [Tooltip("起手时向前冲的距离")]
        public float lungeDistance = 1.1f;
        [Tooltip("球形判定半径")]
        public float hitRadius = 1.1f;
    }

    /// <summary>三段连击的配置数据。</summary>
    [CreateAssetMenu(fileName = "AttackConfig", menuName = "AnimeDemo/攻击配置")]
    public class AttackConfigSO : ScriptableObject
    {
        public AttackStep[] steps = new AttackStep[]
        {
            new AttackStep
            {
                name = "一段·横斩", damage = 10f, duration = 0.36f,
                hitStart = 0.10f, comboWindowStart = 0.16f, comboWindowEnd = 0.40f,
                lungeDistance = 1.2f, hitRadius = 1.1f
            },
            new AttackStep
            {
                name = "二段·回斩", damage = 14f, duration = 0.40f,
                hitStart = 0.12f, comboWindowStart = 0.16f, comboWindowEnd = 0.44f,
                lungeDistance = 1.0f, hitRadius = 1.1f
            },
            new AttackStep
            {
                name = "三段·终结斩", damage = 22f, duration = 0.55f,
                hitStart = 0.18f, comboWindowStart = 0.20f, comboWindowEnd = 0.60f,
                lungeDistance = 1.8f, hitRadius = 1.4f
            }
        };
    }
}
