using System;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 唯一允许移动单位根节点的组件。
    /// 当前移动实现为基于 Rigidbody2D 的直线移动。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class UnitMovement : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float moveSpeed = 2.5f;
        [SerializeField, Min(0.001f)] private float arriveDistance = 0.05f;

        private Rigidbody2D _body;

        public bool IsMoving { get; private set; }
        public Vector2 Destination { get; private set; }
        public float MoveSpeed => moveSpeed;
        public float ArriveDistance => arriveDistance;
        public Vector2 Position => _body != null ? _body.position : (Vector2)transform.position;

        /// <summary>最近一次水平移动方向：-1 表示向左，1 表示向右；纯竖直移动不改变该值。</summary>
        public float FacingDirectionX { get; private set; } = 1f;

        /// <summary>只在到达目的地时触发，调用 Stop 取消移动不会触发。</summary>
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

        public void MoveTo(Vector2 destination)
        {
            if (_body == null)
            {
                _body = GetComponent<Rigidbody2D>();
            }

            Destination = destination;
            var delta = destination - _body.position;
            if (delta.sqrMagnitude <= arriveDistance * arriveDistance)
            {
                Stop();
                return;
            }

            if (delta.x < -0.001f)
            {
                FacingDirectionX = -1f;
            }
            else if (delta.x > 0.001f)
            {
                FacingDirectionX = 1f;
            }
            IsMoving = true;
            _body.WakeUp();
        }

        /// <summary>立即取消当前移动目的地。</summary>
        public void Stop()
        {
            IsMoving = false;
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

            var toDestination = Destination - _body.position;
            var distance = toDestination.magnitude;
            if (distance <= arriveDistance)
            {
                IsMoving = false;
                _body.velocity = Vector2.zero;
                Arrived?.Invoke(this);
                return;
            }

            _body.velocity = (toDestination / distance) * moveSpeed;
        }

        private void OnDisable()
        {
            IsMoving = false;
            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }
        }
    }
}
