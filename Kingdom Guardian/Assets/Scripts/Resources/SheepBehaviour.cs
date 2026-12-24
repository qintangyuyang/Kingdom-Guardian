using System;
using System.Collections.Generic;
using KingdomGuardian.Navigation;
using UnityEngine;

namespace KingdomGuardian.Resources
{
    /// <summary>
    /// 羊的随机状态机：待机、吃草、移动三种状态随机交替。
    /// 移动时沿细粒度寻路路径行走，并且每一步都必须留在 Inspector 配置的草地区域内。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SheepBehaviour : MonoBehaviour
    {
        public enum SheepState
        {
            Idle = 0,
            Graze = 1,
            Move = 2,
        }

        private static readonly int IdleStateHash = Animator.StringToHash("Sheep_Idle");
        private static readonly int MoveStateHash = Animator.StringToHash("Sheep_Move");
        private static readonly int GrassStateHash = Animator.StringToHash("Sheep_Grass");

        [Header("显示组件")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("活动范围（世界坐标）")]
        [SerializeField] private Rect roamArea = new Rect(-16.75f, -12f, 6.125f, 4.5f);
        [SerializeField, Min(0.1f)] private float navigationFootprintSize = 0.5f;

        [Header("移动")]
        [SerializeField, Min(0.05f)] private float moveSpeed = 0.45f;
        [SerializeField, Min(0.005f)] private float arriveDistance = 0.03f;
        [SerializeField, Min(0.05f)] private float minMoveDistance = 0.45f;
        [SerializeField, Min(0.05f)] private float maxMoveDistance = 1.8f;

        [Header("随机状态时长（秒）")]
        [SerializeField, Min(0.05f)] private float idleMinDuration = 1.2f;
        [SerializeField, Min(0.05f)] private float idleMaxDuration = 3f;
        [SerializeField, Min(0.05f)] private float grazeMinDuration = 1.8f;
        [SerializeField, Min(0.05f)] private float grazeMaxDuration = 4.2f;

        [Header("随机")]
        [SerializeField] private int randomSeed = 0;

        private readonly List<Vector2> _waypoints = new List<Vector2>(32);
        private System.Random _random;
        private float _stateTimeRemaining;
        private int _waypointIndex;
        private bool _initialized;
        private int _gatherers;

        public SheepState CurrentState { get; private set; }
        public string CurrentAnimationName { get; private set; }
        public int Transitions { get; private set; }
        public Vector2 MoveDestination { get; private set; }
        public Rect RoamArea => roamArea;
        public int RemainingWaypoints => Mathf.Max(0, _waypoints.Count - _waypointIndex);
        public float NavigationFootprintSize => navigationFootprintSize;

        public AgentFootprint Footprint => new AgentFootprint(0f, 0f, navigationFootprintSize, navigationFootprintSize);

        private System.Random RandomSource
        {
            get
            {
                if (_random == null)
                {
                    InitializeRandom();
                }
                return _random;
            }
        }

        private void Awake()
        {
            EnsureReferences();
            InitializeRandom();
        }

        private void Start()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            ChooseNextState(null);
        }

        private void Update()
        {
            if (!_initialized || _gatherers > 0)
            {
                return;
            }

            var deltaTime = Time.deltaTime;
            if (CurrentState == SheepState.Move)
            {
                TickMove(deltaTime);
                return;
            }

            _stateTimeRemaining -= deltaTime;
            if (_stateTimeRemaining <= 0f)
            {
                ChooseNextState(CurrentState);
            }
        }

        // 工兵实际开始采集后才停下。最后一名工兵离开时恢复自由游荡。
        public void BeginGathering()
        {
            _gatherers++;
            if (_gatherers == 1 && CurrentState != SheepState.Idle)
            {
                _waypoints.Clear();
                _waypointIndex = 0;
                EnterState(SheepState.Idle);
            }
        }

        public void EndGathering()
        {
            _gatherers = Mathf.Max(0, _gatherers - 1);
        }

        /// <summary>固定随机种子并重新开始随机状态序列，便于复现同一只羊的行为。</summary>
        public void SetRandomSeed(int seed)
        {
            _random = new System.Random(seed);
            _waypoints.Clear();
            _waypointIndex = 0;
            Transitions = 0;
            if (_initialized)
            {
                ChooseNextState(null);
            }
        }

        private void EnsureReferences()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
            }
        }

        private void InitializeRandom()
        {
            _random = randomSeed != 0
                ? new System.Random(randomSeed)
                : new System.Random(unchecked(Environment.TickCount * 397 ^ GetInstanceID()));
        }

        private void ChooseNextState(SheepState? previous)
        {
            var next = PickDifferentState(previous);
            if (next == SheepState.Move && !TryBeginMovePath())
            {
                // 当前没有合法可走方向时，改去播放另外两种原地动画中的一种。
                if (previous == SheepState.Idle)
                {
                    next = SheepState.Graze;
                }
                else if (previous == SheepState.Graze)
                {
                    next = SheepState.Idle;
                }
                else
                {
                    next = RandomSource.Next(2) == 0 ? SheepState.Idle : SheepState.Graze;
                }
            }
            EnterState(next);
        }

        private SheepState PickDifferentState(SheepState? previous)
        {
            if (!previous.HasValue)
            {
                return (SheepState)RandomSource.Next(3);
            }

            // 从另外两种状态中等概率选一个，因此同一动画不会连续重复。
            var previousIndex = (int)previous.Value;
            var pick = RandomSource.Next(2);
            if (pick >= previousIndex)
            {
                pick++;
            }
            return (SheepState)pick;
        }

        private void EnterState(SheepState state)
        {
            CurrentState = state;
            Transitions++;
            switch (state)
            {
                case SheepState.Idle:
                    PlayAnimation("Sheep_Idle", IdleStateHash);
                    _stateTimeRemaining = RandomRange(idleMinDuration, idleMaxDuration);
                    break;
                case SheepState.Graze:
                    PlayAnimation("Sheep_Grass", GrassStateHash);
                    _stateTimeRemaining = RandomRange(grazeMinDuration, grazeMaxDuration);
                    break;
                case SheepState.Move:
                    PlayAnimation("Sheep_Move", MoveStateHash);
                    _stateTimeRemaining = 0f;
                    break;
            }
        }

        private void PlayAnimation(string stateName, int stateHash)
        {
            CurrentAnimationName = stateName;
            if (animator == null)
            {
                EnsureReferences();
            }
            if (animator != null)
            {
                animator.Play(stateHash, 0, 0f);
            }
        }

        private bool TryBeginMovePath()
        {
            var map = NavigationService.Map;
            var footprint = Footprint;
            var current = (Vector2)transform.position;
            for (var attempt = 0; attempt < 16; attempt++)
            {
                var direction = (float)(RandomSource.NextDouble() * Math.PI * 2.0);
                var distance = RandomRange(minMoveDistance, maxMoveDistance);
                var requested = current + new Vector2(Mathf.Cos((float)direction), Mathf.Sin((float)direction)) * distance;
                if (requested.x < roamArea.xMin || requested.x > roamArea.xMax
                    || requested.y < roamArea.yMin || requested.y > roamArea.yMax)
                {
                    continue;
                }

                if (!map.TryFindPath(footprint, current, requested, _waypoints, out var actualDestination,
                        0.9f, 0.35f))
                {
                    continue;
                }
                if (!IsInsideRoamArea(actualDestination) || Vector2.Distance(actualDestination, current) < Mathf.Min(0.25f, minMoveDistance))
                {
                    continue;
                }

                var allInside = true;
                for (var i = 0; i < _waypoints.Count; i++)
                {
                    if (!IsInsideRoamArea(_waypoints[i]))
                    {
                        allInside = false;
                        break;
                    }
                }
                if (!allInside)
                {
                    continue;
                }

                _waypointIndex = 0;
                AdvancePastReachedWaypoints();
                if (_waypointIndex >= _waypoints.Count)
                {
                    continue;
                }
                MoveDestination = actualDestination;
                return true;
            }

            _waypoints.Clear();
            _waypointIndex = 0;
            return false;
        }

        private bool IsInsideRoamArea(Vector2 point)
        {
            const float tolerance = 0.0001f;
            return point.x >= roamArea.xMin - tolerance && point.x <= roamArea.xMax + tolerance
                && point.y >= roamArea.yMin - tolerance && point.y <= roamArea.yMax + tolerance;
        }

        private void TickMove(float deltaTime)
        {
            var current = (Vector2)transform.position;
            while (_waypointIndex < _waypoints.Count)
            {
                var target = _waypoints[_waypointIndex];
                var delta = target - current;
                var distance = delta.magnitude;
                var isFinal = _waypointIndex == _waypoints.Count - 1;
                var tolerance = isFinal ? arriveDistance : Mathf.Min(arriveDistance, 0.015f);
                if (distance <= tolerance)
                {
                    _waypointIndex++;
                    continue;
                }

                var step = Mathf.Min(moveSpeed * deltaTime, distance);
                current += delta / distance * step;
                transform.position = new Vector3(current.x, current.y, transform.position.z);
                if (spriteRenderer != null && Mathf.Abs(delta.x) > 0.001f)
                {
                    spriteRenderer.flipX = delta.x < 0f;
                }
                return;
            }

            _waypoints.Clear();
            _waypointIndex = 0;
            ChooseNextState(SheepState.Move);
        }

        private void AdvancePastReachedWaypoints()
        {
            while (_waypointIndex < _waypoints.Count)
            {
                var isFinal = _waypointIndex == _waypoints.Count - 1;
                var tolerance = isFinal ? arriveDistance : Mathf.Min(arriveDistance, 0.015f);
                if ((_waypoints[_waypointIndex] - (Vector2)transform.position).sqrMagnitude > tolerance * tolerance)
                {
                    break;
                }
                _waypointIndex++;
            }
        }

        private float RandomRange(float minimum, float maximum)
        {
            if (maximum <= minimum)
            {
                return minimum;
            }
            return minimum + (float)RandomSource.NextDouble() * (maximum - minimum);
        }

        private void OnValidate()
        {
            navigationFootprintSize = Mathf.Max(0.1f, navigationFootprintSize);
            moveSpeed = Mathf.Max(0.05f, moveSpeed);
            arriveDistance = Mathf.Max(0.005f, arriveDistance);
            minMoveDistance = Mathf.Max(0.05f, minMoveDistance);
            maxMoveDistance = Mathf.Max(minMoveDistance, maxMoveDistance);
            idleMinDuration = Mathf.Max(0.05f, idleMinDuration);
            idleMaxDuration = Mathf.Max(idleMinDuration, idleMaxDuration);
            grazeMinDuration = Mathf.Max(0.05f, grazeMinDuration);
            grazeMaxDuration = Mathf.Max(grazeMinDuration, grazeMaxDuration);
        }

        private void OnDisable()
        {
            _waypoints.Clear();
            _waypointIndex = 0;
        }
    }
}
