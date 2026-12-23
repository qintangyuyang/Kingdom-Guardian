using System;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    public enum WavePhase
    {
        Preparation = 0,
        Combat = 1,
    }

    /// <summary>
    /// 单营地波次流程：发育倒计时 → 90 秒战斗窗口 → 下一轮发育倒计时。
    /// 当前只维护计时与接口事件，不实际生成怪物。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaveDirector : MonoBehaviour
    {
        [Header("倒计时")]
        [SerializeField, Min(0.1f)] private float preparationDuration = 45f;
        [SerializeField, Min(0.1f)] private float combatDuration = 90f;

        [Header("刷怪接口（当前可留空）")]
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
                FinishCombatAndBeginNextPreparation();
            }
        }

        private void EnterCombat()
        {
            Phase = WavePhase.Combat;
            TimeRemaining = combatDuration;

            _waveSpawner?.SpawnWave(CurrentWave);
            WaveStarted?.Invoke(CurrentWave);
            PhaseChanged?.Invoke(Phase, CurrentWave);
        }

        private void FinishCombatAndBeginNextPreparation()
        {
            var endedWave = CurrentWave;
            _waveSpawner?.ClearWave(endedWave);
            WaveEnded?.Invoke(endedWave);

            CurrentWave++;
            Phase = WavePhase.Preparation;
            TimeRemaining = preparationDuration;
            PhaseChanged?.Invoke(Phase, CurrentWave);
        }

        private void OnValidate()
        {
            preparationDuration = Mathf.Max(0.1f, preparationDuration);
            combatDuration = Mathf.Max(0.1f, combatDuration);
        }
    }
}
