using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AnimeDemo.Core
{
    public enum GameState
    {
        Playing,
        Paused,
        GameOver,
        /// <summary>序章通关（第 4 波小 Boss 被击败后）。</summary>
        Completed
    }

    /// <summary>
    /// 全局流程控制：暂停、游戏结束、重开，并负责鼠标指针锁定。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Playing;
        public event Action<GameState> StateChanged;

        // 暂停前的状态：用于从暂停恢复到"游玩中"或"通关后自由活动"
        GameState stateBeforePause = GameState.Playing;

        /// <summary>当前是否允许玩家操作：正常游玩，或序章通关后的自由活动。</summary>
        public bool IsPlayable => State == GameState.Playing || State == GameState.Completed;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            SetCursorLocked(true);
        }

        void Start()
        {
            // 玩家死亡 => 进入 GameOver
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                var health = player.GetComponent<AnimeDemo.Combat.Health>();
                if (health != null)
                {
                    health.Died += OnPlayerDied;
                    health.Damaged += OnPlayerDamaged;
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            switch (State)
            {
                case GameState.Playing:
                    if (Input.GetKeyDown(KeyCode.Escape)) SetState(GameState.Paused);
                    break;
                case GameState.Paused:
                    if (Input.GetKeyDown(KeyCode.Escape)) ResumeFromPause();
                    break;
                case GameState.GameOver:
                    if (Input.GetKeyDown(KeyCode.R)) Restart();
                    break;
                case GameState.Completed:
                    // 通关后不强制重开：可以继续在街区里走动，也能暂停或自行重开
                    if (Input.GetKeyDown(KeyCode.Escape)) SetState(GameState.Paused);
                    if (Input.GetKeyDown(KeyCode.R)) Restart();
                    break;
            }
        }

        void OnPlayerDied()
        {
            SetState(GameState.GameOver);
        }

        /// <summary>序章通关：停在本关完成界面，按 R 重新开始。</summary>
        public void CompletePrologue()
        {
            if (State == GameState.Completed) return;

            SetState(GameState.Completed);
        }

        /// <summary>玩家受击时轻微震屏，强化受击反馈。</summary>
        void OnPlayerDamaged(AnimeDemo.Combat.DamageInfo info)
        {
            AnimeDemo.CameraRig.ThirdPersonCamera.Shake(0.12f);
        }

        public void SetState(GameState state)
        {
            if (State == state) return;

            if (state == GameState.Paused) stateBeforePause = State;

            State = state;
            Time.timeScale = state == GameState.Paused ? 0f : 1f;
            SetCursorLocked(state == GameState.Playing || state == GameState.Completed);
            StateChanged?.Invoke(state);
        }

        /// <summary>从暂停恢复到暂停前的可操作状态（正常游玩，或通关后的自由活动）。</summary>
        public void ResumeFromPause()
        {
            if (State != GameState.Paused) return;

            SetState(stateBeforePause == GameState.Paused ? GameState.Playing : stateBeforePause);
        }

        /// <summary>
        /// 读档用：无论之前是通关、失败还是暂停，都回到"正常游玩"，
        /// 并清除暂停前的状态，避免读档后又跳回通关界面。
        /// </summary>
        public void ResumeAfterLoad()
        {
            stateBeforePause = GameState.Playing;
            SetState(GameState.Playing);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
