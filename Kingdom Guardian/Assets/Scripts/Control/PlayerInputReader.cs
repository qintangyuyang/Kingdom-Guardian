using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KingdomGuardian.Control
{
    /// <summary>
    /// 把触摸或鼠标输入转换成统一的地图点击与拖动事件。
    /// 单指短按产生 Tap；越过轻触阈值后改为拖动并停止产生 Tap。多指时只跟踪第一根有效手指。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float tapMaxMovementPixels = 24f;
        [SerializeField, Min(0.05f)] private float tapMaxDurationSeconds = 0.5f;

        /// <summary>指针短按地图；参数为屏幕坐标和指针编号。</summary>
        public event Action<Vector2, int> Tap;

        /// <summary>指针开始拖动；参数为指针编号。</summary>
        public event Action<int> DragStarted;

        /// <summary>拖动中的本次屏幕像素增量与指针编号。</summary>
        public event Action<Vector2, int> DragMoved;

        /// <summary>指针拖动结束；参数为指针编号。</summary>
        public event Action<int> DragEnded;

        private readonly PointerGestureTracker _mouseTracker = new PointerGestureTracker();
        private readonly PointerGestureTracker _touchTracker = new PointerGestureTracker();

        public bool IsDragging => _mouseTracker.IsDragging || _touchTracker.IsDragging;
        public float DragStartThresholdPixels => tapMaxMovementPixels;

        private void Awake()
        {
            ApplyGestureSettings();
            _mouseTracker.DragStarted += ForwardDragStarted;
            _mouseTracker.DragMoved += ForwardDragMoved;
            _mouseTracker.DragEnded += ForwardDragEnded;
            _mouseTracker.Tap += ForwardTap;
            _touchTracker.DragStarted += ForwardDragStarted;
            _touchTracker.DragMoved += ForwardDragMoved;
            _touchTracker.DragEnded += ForwardDragEnded;
            _touchTracker.Tap += ForwardTap;
        }

        private void OnValidate()
        {
            ApplyGestureSettings();
        }

        private void ApplyGestureSettings()
        {
            _mouseTracker.TapMaxMovementPixels = tapMaxMovementPixels;
            _mouseTracker.TapMaxDurationSeconds = tapMaxDurationSeconds;
            _touchTracker.TapMaxMovementPixels = tapMaxMovementPixels;
            _touchTracker.TapMaxDurationSeconds = tapMaxDurationSeconds;
        }

        private void Update()
        {
#if UNITY_EDITOR
            // 科技页暂停时忽略快捷键，关闭后由面板恢复原来的速度。
            if (Input.GetKeyDown(KeyCode.T) && Time.timeScale > 0f)
            {
                Time.timeScale = Time.timeScale == 2f ? 1f : 2f;
                Debug.Log($"游戏速度已切换至 {Time.timeScale} 倍", this);
            }
#endif

            if (Input.touchCount > 0)
            {
                // 鼠标在编辑器里模拟触摸时只保留触摸通道，避免同一指针被处理两次。
                _mouseTracker.Cancel();
                TrackTouches();
                return;
            }

            _touchTracker.Cancel();
            TrackMouse();
        }

        private void TrackMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _mouseTracker.Begin(-1, Input.mousePosition, IsPointerOverUI(-1), Time.unscaledTime);
            }

            if (!_mouseTracker.IsTracking)
            {
                return;
            }

            var current = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonUp(0))
            {
                _mouseTracker.End(current, Time.unscaledTime);
            }
            else if (Input.GetMouseButton(0))
            {
                _mouseTracker.Move(current, Time.unscaledTime);
            }
            else
            {
                _mouseTracker.Cancel();
            }
        }

        private void TrackTouches()
        {
            if (!_touchTracker.IsTracking)
            {
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var candidate = Input.GetTouch(i);
                    if (candidate.phase == TouchPhase.Began)
                    {
                        _touchTracker.Begin(candidate.fingerId, candidate.position,
                            IsPointerOverUI(candidate.fingerId), Time.unscaledTime);
                        break;
                    }
                }
            }

            if (!_touchTracker.IsTracking)
            {
                return;
            }

            var pointerId = _touchTracker.PointerId;
            var found = false;
            for (var i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.fingerId != pointerId)
                {
                    continue;
                }

                found = true;
                if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                {
                    _touchTracker.Move(touch.position, Time.unscaledTime);
                }
                else if (touch.phase == TouchPhase.Ended)
                {
                    _touchTracker.End(touch.position, Time.unscaledTime);
                }
                else if (touch.phase == TouchPhase.Canceled)
                {
                    _touchTracker.Cancel();
                }
                break;
            }

            if (!found)
            {
                _touchTracker.Cancel();
            }
        }

        private void ForwardTap(Vector2 position, int pointerId)
        {
            Tap?.Invoke(position, pointerId);
        }

        private void ForwardDragStarted(int pointerId)
        {
            DragStarted?.Invoke(pointerId);
        }

        private void ForwardDragMoved(Vector2 delta, int pointerId)
        {
            DragMoved?.Invoke(delta, pointerId);
        }

        private void ForwardDragEnded(int pointerId)
        {
            DragEnded?.Invoke(pointerId);
        }

        private static bool IsPointerOverUI(int pointerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId);
        }

        private void OnDisable()
        {
            _mouseTracker.Cancel();
            _touchTracker.Cancel();
        }

        private void OnDestroy()
        {
            _mouseTracker.DragStarted -= ForwardDragStarted;
            _mouseTracker.DragMoved -= ForwardDragMoved;
            _mouseTracker.DragEnded -= ForwardDragEnded;
            _mouseTracker.Tap -= ForwardTap;
            _touchTracker.DragStarted -= ForwardDragStarted;
            _touchTracker.DragMoved -= ForwardDragMoved;
            _touchTracker.DragEnded -= ForwardDragEnded;
            _touchTracker.Tap -= ForwardTap;
        }
    }
}
