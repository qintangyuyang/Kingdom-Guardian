using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KingdomGuardian.Control
{
    /// <summary>
    /// 把触摸或鼠标输入转换成统一的地图点击事件。
    /// 它不关心单位、移动或游戏规则。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float tapMaxMovementPixels = 24f;
        [SerializeField, Min(0.05f)] private float tapMaxDurationSeconds = 0.5f;

        public event Action<Vector2, int> Tap;

        private bool _trackingMouse;
        private Vector2 _mouseStart;
        private float _mouseStartTime;
        private bool _mouseInvalid;

        private int _activeFingerId = -1;
        private Vector2 _touchStart;
        private float _touchStartTime;
        private bool _touchInvalid;

        private void Update()
        {
            if (Input.touchCount > 0)
            {
                _trackingMouse = false;
                TrackTouches();
                return;
            }

            _activeFingerId = -1;
            TrackMouse();
        }

        private void TrackMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _trackingMouse = true;
                _mouseStart = Input.mousePosition;
                _mouseStartTime = Time.unscaledTime;
                _mouseInvalid = IsPointerOverUI(-1);
            }

            if (!_trackingMouse)
            {
                return;
            }

            var current = (Vector2)Input.mousePosition;
            if (Vector2.Distance(_mouseStart, current) > tapMaxMovementPixels || Time.unscaledTime - _mouseStartTime > tapMaxDurationSeconds)
            {
                _mouseInvalid = true;
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (!_mouseInvalid)
                {
                    Tap?.Invoke(current, -1);
                }
                _trackingMouse = false;
            }
            else if (!Input.GetMouseButton(0))
            {
                _trackingMouse = false;
            }
        }

        private void TrackTouches()
        {
            if (_activeFingerId < 0)
            {
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var candidate = Input.GetTouch(i);
                    if (candidate.phase != TouchPhase.Began)
                    {
                        continue;
                    }

                    _activeFingerId = candidate.fingerId;
                    _touchStart = candidate.position;
                    _touchStartTime = Time.unscaledTime;
                    _touchInvalid = IsPointerOverUI(candidate.fingerId);
                    break;
                }
            }

            if (_activeFingerId < 0)
            {
                return;
            }

            var found = false;
            for (var i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.fingerId != _activeFingerId)
                {
                    continue;
                }

                found = true;
                if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                {
                    if (Vector2.Distance(_touchStart, touch.position) > tapMaxMovementPixels
                        || Time.unscaledTime - _touchStartTime > tapMaxDurationSeconds)
                    {
                        _touchInvalid = true;
                    }
                }
                else if (touch.phase == TouchPhase.Ended)
                {
                    if (!_touchInvalid)
                    {
                        Tap?.Invoke(touch.position, touch.fingerId);
                    }
                    _activeFingerId = -1;
                }
                else if (touch.phase == TouchPhase.Canceled)
                {
                    _activeFingerId = -1;
                }
                break;
            }

            if (!found)
            {
                _activeFingerId = -1;
            }
        }

        private static bool IsPointerOverUI(int pointerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId);
        }

        private void OnDisable()
        {
            _trackingMouse = false;
            _activeFingerId = -1;
        }
    }
}
