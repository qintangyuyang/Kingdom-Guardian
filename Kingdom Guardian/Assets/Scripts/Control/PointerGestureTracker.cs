using System;
using UnityEngine;

namespace KingdomGuardian.Control
{
    /// <summary>
    /// 单个指针的短按/拖动手势状态机，不直接读取 Unity Input，便于在编辑器中验证。
    /// 指针位移越过轻触阈值后只触发拖动事件；只有未拖动且仍满足轻触条件才在抬起时触发 Tap。
    /// </summary>
    public sealed class PointerGestureTracker
    {
        public float TapMaxMovementPixels { get; set; } = 24f;
        public float TapMaxDurationSeconds { get; set; } = 0.5f;
        public bool IsTracking { get; private set; }
        public bool IsDragging { get; private set; }
        public int PointerId { get; private set; } = -1;

        public event Action<int> DragStarted;
        public event Action<Vector2, int> DragMoved;
        public event Action<int> DragEnded;
        public event Action<Vector2, int> Tap;

        private Vector2 _startPosition;
        private Vector2 _lastPosition;
        private float _startTime;
        private bool _pointerOverUI;
        private bool _tapInvalid;

        public void Begin(int pointerId, Vector2 position, bool pointerOverUI, float unscaledTime)
        {
            PointerId = pointerId;
            _startPosition = position;
            _lastPosition = position;
            _startTime = unscaledTime;
            _pointerOverUI = pointerOverUI;
            _tapInvalid = pointerOverUI;
            IsTracking = true;
            IsDragging = false;
        }

        public void Move(Vector2 position, float unscaledTime)
        {
            if (!IsTracking)
            {
                return;
            }

            if (!_pointerOverUI)
            {
                UpdateDrag(position);
            }
            if (Vector2.Distance(_startPosition, position) > TapMaxMovementPixels
                || unscaledTime - _startTime > TapMaxDurationSeconds)
            {
                _tapInvalid = true;
            }
        }

        public void End(Vector2 position, float unscaledTime)
        {
            if (!IsTracking)
            {
                return;
            }

            if (!_pointerOverUI)
            {
                UpdateDrag(position);
            }

            var pointer = PointerId;
            if (IsDragging)
            {
                IsDragging = false;
                IsTracking = false;
                DragEnded?.Invoke(pointer);
            }
            else
            {
                var validTap = !_tapInvalid
                    && unscaledTime - _startTime <= TapMaxDurationSeconds
                    && Vector2.Distance(_startPosition, position) <= TapMaxMovementPixels
                    && !_pointerOverUI;
                IsTracking = false;
                if (validTap)
                {
                    Tap?.Invoke(position, pointer);
                }
            }
        }

        public void Cancel()
        {
            if (!IsTracking)
            {
                return;
            }
            var wasDragging = IsDragging;
            var pointer = PointerId;
            IsDragging = false;
            IsTracking = false;
            if (wasDragging)
            {
                DragEnded?.Invoke(pointer);
            }
        }

        private void UpdateDrag(Vector2 current)
        {
            if (!IsDragging)
            {
                if (Vector2.Distance(_startPosition, current) <= TapMaxMovementPixels)
                {
                    _lastPosition = current;
                    return;
                }

                IsDragging = true;
                _tapInvalid = true;
                DragStarted?.Invoke(PointerId);
                var initialDelta = current - _startPosition;
                _lastPosition = current;
                if (initialDelta.sqrMagnitude > 0.000001f)
                {
                    DragMoved?.Invoke(initialDelta, PointerId);
                }
                return;
            }

            var delta = current - _lastPosition;
            _lastPosition = current;
            if (delta.sqrMagnitude > 0.000001f)
            {
                DragMoved?.Invoke(delta, PointerId);
            }
        }
    }
}
