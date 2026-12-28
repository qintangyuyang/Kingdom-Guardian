using System;
using KingdomGuardian.Core;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    public enum WavePhase
    {
        Preparation = 0,
        Combat = 1,
        Finished = 2,
    }

    /// <summary>
    /// 仅开局进入准备期，此后每次战斗倒计时结束立即增援。实际波次持续递增，刷怪器负责复用最后一波配置。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaveDirector : MonoBehaviour
    {
        [Header("倒计时")]
        [SerializeField, InspectorValue, Min(0.1f), Tooltip("游戏开始后到第一波敌兵出现的时间。只在开局倒计时一次。")]
        private float preparationDuration = 45f;
        [SerializeField, InspectorValue, Min(0.1f), Tooltip("每次战斗倒计时结束立即增援。配置用完后仍按这个间隔重复最后一波。")]
        private float combatDuration = 60f;

        [Header("波次刷怪器")]
        [SerializeField] private MonoBehaviour waveSpawnerBehaviour;

        private IWaveSpawner _waveSpawner;

        public static WaveDirector Instance { get; private set; }

        public WavePhase Phase { get; private set; } = WavePhase.Preparation;
        public int CurrentWave { get; private set; } = 1;
        public float TimeRemaining { get; private set; }
        public float PreparationDuration => preparationDuration;
        public float CombatDuration => combatDuration;

        public event Action<WavePhase, int> PhaseChanged;
        public event Action<int> WaveStarted;
        public event Action<int> WaveEnded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            _waveSpawner = waveSpawnerBehaviour as IWaveSpawner;
            if (waveSpawnerBehaviour != null && _waveSpawner == null)
            {
                Debug.LogError("WaveDirector 的刷怪引用必须实现 IWaveSpawner。", this);
            }

            Phase = WavePhase.Preparation;
            CurrentWave = 1;
            TimeRemaining = preparationDuration;
            if (_waveSpawner != null && _waveSpawner.WaveCount == 0)
            {
                CurrentWave = 0;
                FinishWaves();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (Time.timeScale == 0f || Phase == WavePhase.Finished) return;
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining > 0f)
            {
                return;
            }

            if (Phase == WavePhase.Preparation)
            {
                EnterCombat();
            }
            else
            {
                FinishCombat();
            }
        }

        private void EnterCombat()
        {
            if (_waveSpawner != null && _waveSpawner.WaveCount == 0)
            {
                FinishWaves();
                return;
            }

            Phase = WavePhase.Combat;
            TimeRemaining = combatDuration;

            _waveSpawner?.SpawnWave(CurrentWave);
            WaveStarted?.Invoke(CurrentWave);
            PhaseChanged?.Invoke(Phase, CurrentWave);
        }

        private void FinishCombat()
        {
            var endedWave = CurrentWave;
            _waveSpawner?.ClearWave(endedWave);
            WaveEnded?.Invoke(endedWave);

            CurrentWave++;
            EnterCombat();
        }

        private void FinishWaves()
        {
            Phase = WavePhase.Finished;
            TimeRemaining = 0f;
            PhaseChanged?.Invoke(Phase, CurrentWave);
        }

        private void OnValidate()
        {
            preparationDuration = Mathf.Max(0.1f, preparationDuration);
            combatDuration = Mathf.Max(0.1f, combatDuration);
        }
    }
}
