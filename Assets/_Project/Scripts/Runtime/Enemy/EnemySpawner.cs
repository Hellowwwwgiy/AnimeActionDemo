using System.Collections.Generic;
using UnityEngine;
using AnimeDemo.Combat;
using AnimeDemo.Core;

namespace AnimeDemo.Enemy
{
    /// <summary>
    /// 波次刷怪：每波敌人全部阵亡后，等待一段时间刷新下一波，数量逐波增加。
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [SerializeField] GameObject enemyPrefab;
        [SerializeField] GameObject bossPrefab;
        [SerializeField] int bossWave = 4;
        [SerializeField] int finalWave = 4;
        [SerializeField] Transform[] spawnPoints;
        [SerializeField] int baseCount = 2;
        [SerializeField] int maxCount = 6;
        [SerializeField] float spawnDelay = 30f;

        public int Wave { get; private set; }
        public int AliveCount => alive.Count;

        /// <summary>下一波倒计时，未在倒计时时返回 -1。</summary>
        public float CountdownRemaining => nextWaveTimer;

        /// <summary>每波之间的准备时间（秒）。</summary>
        public float SpawnDelay => spawnDelay;

        /// <summary>序章最后一波。</summary>
        public int FinalWave => finalWave;

        /// <summary>小 Boss 是否已经被真正击杀（通关判定用）。</summary>
        public bool BossDefeated { get; private set; }

        public event System.Action<int> WaveStarted;

        /// <summary>某一波敌人全部阵亡时触发，参数为刚清完的波次。</summary>
        public event System.Action<int> WaveCleared;

        readonly List<Health> alive = new List<Health>();
        Health bossHealthRef;
        float nextWaveTimer = -1f;

        public void Configure(GameObject prefab, Transform[] points, int startCount, int maxEnemies, float delay)
        {
            enemyPrefab = prefab;
            spawnPoints = points;
            baseCount = Mathf.Max(1, startCount);
            maxCount = Mathf.Max(baseCount, maxEnemies);
            spawnDelay = Mathf.Max(0.5f, delay);
        }

        /// <summary>把指定波次替换成小 Boss（该波只刷这一只）。</summary>
        public void ConfigureBoss(GameObject prefab, int wave)
        {
            bossPrefab = prefab;
            bossWave = Mathf.Max(1, wave);
        }

        /// <summary>序章的最后一波：该波清完即结束序章。</summary>
        public void ConfigureFinalWave(int wave)
        {
            finalWave = Mathf.Max(1, wave);
        }

        void Start()
        {
            SpawnWave();
        }

        void Update()
        {
            if (nextWaveTimer >= 0f)
            {
                nextWaveTimer -= Time.deltaTime;
                if (nextWaveTimer <= 0f)
                {
                    nextWaveTimer = -1f;
                    SpawnWave();
                }
                return;
            }

            if (alive.Count == 0) return;

            // 兜底清理：敌人若被直接销毁（掉出地图等）不会触发 Died，
            // 残留引用会让波次永远卡住、下一波倒计时也不会出现
            bool removed = false;
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (alive[i] == null || alive[i].IsDead)
                {
                    alive.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed && alive.Count == 0) HandleAllEnemiesGone();
        }

        /// <summary>
        /// 读档用：把波次恢复到存档那一刻（波数、准备倒计时、场上敌人的位置与血量）。
        /// 会先清掉当前场上的敌人，再按存档重新生成。
        /// </summary>
        public void RestoreState(int savedWave, bool inCountdown, float remaining, List<EnemySnapshot> enemies)
        {
            for (int i = 0; i < alive.Count; i++)
            {
                if (alive[i] != null) Destroy(alive[i].gameObject);
            }
            alive.Clear();

            nextWaveTimer = -1f;
            Wave = Mathf.Max(0, savedWave);

            // 读档回到过去的时间点：Boss 的"已击杀"记录必须一并清空，
            // 否则重打第 4 波时会被当成 Boss 已经死过，直接判定通关
            BossDefeated = false;
            bossHealthRef = null;

            // 存档时正处在两波之间的准备时间：只恢复倒计时，不刷怪
            if (inCountdown)
            {
                nextWaveTimer = Mathf.Max(0.5f, remaining);
                return;
            }

            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemySnapshot snapshot = enemies[i];
                    GameObject prefab = snapshot.boss ? bossPrefab : enemyPrefab;
                    if (prefab == null) continue;

                    GameObject instance = Instantiate(prefab,
                        new Vector3(snapshot.x, snapshot.y, snapshot.z), Quaternion.identity);
                    instance.name = snapshot.boss ? "Enemy_Boss_Wave" + Wave : "Enemy_" + Wave + "_" + i;

                    Health enemyHealth = instance.GetComponent<Health>();
                    if (enemyHealth == null) continue;

                    // 血量按存档还原：已经打掉的血不会满血回来
                    enemyHealth.Restore(
                        snapshot.maxHealth > 0f ? snapshot.maxHealth : enemyHealth.MaxHealth,
                        snapshot.hp, snapshot.armor, 1f);

                    alive.Add(enemyHealth);
                    enemyHealth.Died += () => OnEnemyDied(enemyHealth);
                }
            }

            // 存档时场上恰好没有敌人（例如刚清完波）：直接进入准备时间，避免卡住
            if (alive.Count == 0 && Wave < finalWave) nextWaveTimer = spawnDelay;
        }

        void SpawnWave()
        {
            if (enemyPrefab == null || spawnPoints == null || spawnPoints.Length == 0) return;

            Wave++;

            // 第 4 波：只刷一只小 Boss
            if (bossPrefab != null && Wave == bossWave)
            {
                SpawnBoss();
                return;
            }

            int count = Mathf.Min(baseCount + (Wave - 1), maxCount);

            for (int i = 0; i < count; i++)
            {
                Transform point = spawnPoints[i % spawnPoints.Length];
                GameObject instance = Instantiate(enemyPrefab, point.position, point.rotation);
                instance.name = "Enemy_" + Wave + "_" + i;

                var enemyHealth = instance.GetComponent<Health>();
                if (enemyHealth == null) continue;

                alive.Add(enemyHealth);
                enemyHealth.Died += () => OnEnemyDied(enemyHealth);
            }

            WaveStarted?.Invoke(Wave);
        }

        void SpawnBoss()
        {
            Transform point = spawnPoints[0];
            GameObject instance = Instantiate(bossPrefab, point.position, point.rotation);
            instance.name = "Enemy_Boss_Wave" + Wave;

            var bossHealth = instance.GetComponent<Health>();
            if (bossHealth != null)
            {
                bossHealthRef = bossHealth;
                alive.Add(bossHealth);
                bossHealth.Died += () => OnEnemyDied(bossHealth);
            }

            WaveStarted?.Invoke(Wave);
        }

        void OnEnemyDied(Health enemyHealth)
        {
            // 记录 Boss 的死亡：通关判定只认这一条，避免存活列表异常为空时误判为通关
            if (enemyHealth != null && enemyHealth == bossHealthRef) BossDefeated = true;

            alive.Remove(enemyHealth);

            if (alive.Count == 0) HandleAllEnemiesGone();
        }

        /// <summary>本波敌人全部清空：最后一波结束序章，否则进入准备倒计时。</summary>
        void HandleAllEnemiesGone()
        {
            // 先广播清波事件（商店靠它解锁），最后一波也广播
            WaveCleared?.Invoke(Wave);

            if (Wave >= finalWave)
            {
                if (BossDefeated)
                {
                    nextWaveTimer = -1f;
                    Debug.Log("AnimeDemo：小 Boss 已击杀，第 " + Wave + " 波结束，序章通关。");
                    if (GameManager.Instance != null) GameManager.Instance.CompletePrologue();
                    return;
                }

                // 最后一波还没真正打死 Boss（例如 Boss 意外被销毁）：
                // 不能判定通关，重新召唤一次，避免直接跳到结算界面
                Debug.LogWarning("AnimeDemo：第 " + Wave + " 波场上已无敌人，但小 Boss 尚未被击杀，重新召唤。");
                SpawnBoss();
                return;
            }

            nextWaveTimer = spawnDelay;
        }
    }
}
