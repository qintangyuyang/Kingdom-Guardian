using System;
using System.Collections;
using System.Collections.Generic;
using KingdomGuardian.Navigation;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 唯一允许移动单位根节点的组件。
    /// 接收世界坐标命令后，用子格 A* 规划路径，再以 Rigidbody2D 依次跟随路径点。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class UnitMovement : MonoBehaviour
    {
        private const float IntermediateWaypointTolerance = 0.01f;

        [SerializeField, Min(0.01f)] private float moveSpeed = 2.5f;
        [SerializeField, Min(0.001f)] private float arriveDistance = 0.05f;
        [SerializeField, Min(0.05f)] private float maxGoalSnapDistance = NavigationMap.DefaultGoalSnapDistance;
        [SerializeField, Min(0.05f)] private float maxStartSnapDistance = NavigationMap.DefaultStartSnapDistance;
        [SerializeField, Min(0f), Tooltip("单位中心与装饰石等静态障碍边缘的最小间距。0 表示只检查脚部。")]
        private float sceneryClearance;

        private readonly List<Vector2> _waypoints = new List<Vector2>(64);
        private Rigidbody2D _body;
        private BoxCollider2D _footprintCollider;
        private int _waypointIndex;
        private bool _missingColliderReported;

        public bool IsMoving { get; private set; }
        public Vector2 Destination { get; private set; }
        public float MoveSpeed => moveSpeed;
        public float ArriveDistance => arriveDistance;
        public float MaxGoalSnapDistance => maxGoalSnapDistance;
        public int RemainingWaypoints => Mathf.Max(0, _waypoints.Count - _waypointIndex);
        public Vector2 Position => _body != null ? _body.position : (Vector2)transform.position;

        /// <summary>最近一次水平移动方向：-1 表示向左，1 表示向右；纯竖直移动不改变该值。</summary>
        public float FacingDirectionX { get; private set; } = 1f;

        /// <summary>只在到达最终目的地时触发，调用 Stop 取消移动不会触发。</summary>
        public event Action<UnitMovement> Arrived;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Dynamic;
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Destination = _body.position;
        }

        /// <summary>在烟雾所在的世界坐标恢复物理，避免从预制体原点插值到出生格。</summary>
        public void ResumeAtSpawnPoint()
        {
            _body.interpolation = RigidbodyInterpolation2D.None;
            _body.position = transform.position;
            _body.simulated = true;
            StartCoroutine(RestoreInterpolation());
        }

        private IEnumerator RestoreInterpolation()
        {
            // 等前后两个物理采样点都更新到出生格，再恢复平滑移动。
            var step = new WaitForFixedUpdate();
            yield return step;
            yield return step;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        /// <summary>
        /// 请求移动到世界坐标。目的地会被修正到最近的可站立格；
        /// 返回 false 表示没有可用路径，单位保持停止，不会穿过红色阻挡。
        /// </summary>
        public bool MoveTo(Vector2 destination)
        {
            if (_body == null)
            {
                _body = GetComponent<Rigidbody2D>();
            }

            Destination = destination;
            if (!TryResolveFootprint(out var navigationFootprint))
            {
                Stop();
                return false;
            }

            if (!NavigationService.TryFindPath(
                    navigationFootprint,
                    _body.position,
                    destination,
                    _waypoints,
                    out var actualDestination,
                    maxGoalSnapDistance,
                    maxStartSnapDistance))
            {
                Stop();
                return false;
            }

            return ApplyPlannedPath(actualDestination);
        }

        /// <summary>
        /// 请求移动到目标周围的可站立范围，用于采集、治疗等不需要踩在目标中心上的命令。
        /// desiredDistance 用于选择最接近期望距离的站位，maxTargetDistance 是允许的最远距离。
        /// </summary>
        public bool MoveIntoRange(Vector2 targetCenter, float desiredDistance, float maxTargetDistance)
        {
            if (_body == null)
            {
                _body = GetComponent<Rigidbody2D>();
            }

            Destination = targetCenter;
            if (!TryResolveFootprint(out var navigationFootprint))
            {
                Stop();
                return false;
            }

            var away = _body.position - targetCenter;
            if (away.sqrMagnitude < 0.000001f)
            {
                away = Vector2.left;
            }
            var preferredPoint = targetCenter + away.normalized * Mathf.Max(0f, desiredDistance);
            if (!NavigationService.TryFindPathNearTarget(
                    navigationFootprint,
                    _body.position,
                    targetCenter,
                    maxTargetDistance,
                    preferredPoint,
                    _waypoints,
                    out var actualDestination,
                    maxStartSnapDistance))
            {
                Stop();
                return false;
            }

            return ApplyPlannedPath(actualDestination);
        }

        private bool ApplyPlannedPath(Vector2 actualDestination)
        {
            Destination = actualDestination;
            _waypointIndex = 0;
            AdvancePastReachedWaypoints();
            if (_waypointIndex >= _waypoints.Count)
            {
                IsMoving = false;
                _waypoints.Clear();
                _waypointIndex = 0;
                _body.velocity = Vector2.zero;
                return true;
            }

            ApplyFacing(_waypoints[_waypointIndex].x - _body.position.x);
            IsMoving = true;
            _body.WakeUp();
            return true;
        }

        /// <summary>立即取消当前移动目的地和剩余路径。</summary>
        public void Stop()
        {
            IsMoving = false;
            _waypoints.Clear();
            _waypointIndex = 0;
            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }
        }

        private void FixedUpdate()
        {
            if (_body == null)
            {
                return;
            }

            if (!IsMoving)
            {
                _body.velocity = Vector2.zero;
                return;
            }

            while (_waypointIndex < _waypoints.Count)
            {
                var toWaypoint = _waypoints[_waypointIndex] - _body.position;
                var isFinalWaypoint = _waypointIndex == _waypoints.Count - 1;
                var tolerance = isFinalWaypoint ? arriveDistance : Mathf.Min(arriveDistance, IntermediateWaypointTolerance);
                if (toWaypoint.sqrMagnitude <= tolerance * tolerance)
                {
                    _waypointIndex++;
                    continue;
                }

                ApplyFacing(toWaypoint.x);
                // 接近中间路径点时降低速度，确保实际根节点抵达格心后再转向。
                var speed = Mathf.Min(moveSpeed, toWaypoint.magnitude / Time.fixedDeltaTime);
                _body.velocity = toWaypoint.normalized * speed;
                return;
            }

            IsMoving = false;
            _waypoints.Clear();
            _waypointIndex = 0;
            _body.velocity = Vector2.zero;
            Arrived?.Invoke(this);
        }

        private void AdvancePastReachedWaypoints()
        {
            var threshold = arriveDistance * arriveDistance;
            while (_waypointIndex < _waypoints.Count)
            {
                var isFinalWaypoint = _waypointIndex == _waypoints.Count - 1;
                var tolerance = isFinalWaypoint ? threshold : Mathf.Min(threshold, IntermediateWaypointTolerance * IntermediateWaypointTolerance);
                if ((_waypoints[_waypointIndex] - _body.position).sqrMagnitude > tolerance)
                {
                    break;
                }
                _waypointIndex++;
            }
        }

        public void FaceTowards(Vector2 worldPoint)
        {
            ApplyFacing(worldPoint.x - Position.x);
        }

        private void ApplyFacing(float deltaX)
        {
            if (deltaX < -0.001f)
            {
                FacingDirectionX = -1f;
            }
            else if (deltaX > 0.001f)
            {
                FacingDirectionX = 1f;
            }
        }

        private bool TryResolveFootprint(out AgentFootprint footprint)
        {
            footprint = default;
            if (_footprintCollider == null)
            {
                _footprintCollider = GetComponent<BoxCollider2D>();
            }
            if (_footprintCollider == null)
            {
                if (!_missingColliderReported)
                {
                    _missingColliderReported = true;
                    Debug.LogError("UnitMovement 需要根节点上的 BoxCollider2D 来计算寻路通行体积。", this);
                }
                return false;
            }
            footprint = AgentFootprint.FromCollider(_footprintCollider, transform, sceneryClearance);
            return true;
        }

        private void OnDisable()
        {
            IsMoving = false;
            _waypoints.Clear();
            _waypointIndex = 0;
            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }
        }
    }
}
