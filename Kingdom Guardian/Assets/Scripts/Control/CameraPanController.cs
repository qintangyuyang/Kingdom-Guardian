using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace KingdomGuardian.Control
{
    /// <summary>
    /// 单指拖动正交相机平移视角，并把整个相机视口限制在地图范围内。
    /// 默认采用“抓住地图拖动”的手感：手指与地图内容同向移动，相机中心反向移动。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader))]
    public sealed class CameraPanController : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private bool dragMapWithFinger = true;
        [SerializeField] private string mapTilemapName = "Ground";
        [SerializeField] private Rect fallbackMapBounds = new Rect(-23f, -18f, 46f, 28f);

        private Rect _mapBounds;
        private bool _subscribedToInput;

        public Camera TargetCamera => targetCamera;
        public Rect MapBounds => _mapBounds;

        /// <summary>为 true 时地图内容跟随手指方向；为 false 时相机中心跟随手指方向。</summary>
        public bool DragMapWithFinger => dragMapWithFinger;

        public void Configure(Camera cameraToUse, PlayerInputReader reader, bool mapFollowsFinger = true)
        {
            Unsubscribe();
            targetCamera = cameraToUse;
            inputReader = reader;
            dragMapWithFinger = mapFollowsFinger;
            ResolveReferences();
            RefreshMapBounds();
            Subscribe();
            ClampNow();
        }

        private void Awake()
        {
            ResolveReferences();
            RefreshMapBounds();
            ClampNow();
        }

        private void OnEnable()
        {
            ResolveReferences();
            RefreshMapBounds();
            Subscribe();
            ClampNow();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void ResolveReferences()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }
            if (inputReader == null)
            {
                inputReader = GetComponent<PlayerInputReader>();
            }
        }

        private void Subscribe()
        {
            if (_subscribedToInput || inputReader == null)
            {
                return;
            }
            inputReader.DragMoved += OnDragMoved;
            inputReader.DragEnded += OnDragEnded;
            _subscribedToInput = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribedToInput || inputReader == null)
            {
                return;
            }
            inputReader.DragMoved -= OnDragMoved;
            inputReader.DragEnded -= OnDragEnded;
            _subscribedToInput = false;
        }

        private void OnDragMoved(Vector2 screenDeltaPixels, int pointerId)
        {
            PanByScreenDelta(screenDeltaPixels);
        }

        private void OnDragEnded(int pointerId)
        {
            ClampNow();
        }

        /// <summary>
        /// 以屏幕像素增量平移相机。只改变相机的 X、Y，保留 Z 轴和旋转设置。
        /// </summary>
        public void PanByScreenDelta(Vector2 screenDeltaPixels)
        {
            if (targetCamera == null || !targetCamera.orthographic)
            {
                return;
            }

            var referenceHeight = targetCamera.pixelHeight > 0 ? targetCamera.pixelHeight : Screen.height;
            var worldPerPixel = targetCamera.orthographicSize * 2f / Mathf.Max(1, referenceHeight);
            var cameraDelta = screenDeltaPixels * worldPerPixel;
            if (dragMapWithFinger)
            {
                cameraDelta = -cameraDelta;
            }
            var position = targetCamera.transform.position;
            position.x += cameraDelta.x;
            position.y += cameraDelta.y;
            targetCamera.transform.position = ClampPosition(position);
        }

        /// <summary>在屏幕尺寸或方向变化后重新把视口收进地图边界。</summary>
        public void ClampNow()
        {
            if (targetCamera == null || !targetCamera.orthographic)
            {
                return;
            }
            targetCamera.transform.position = ClampPosition(targetCamera.transform.position);
        }

        private void LateUpdate()
        {
            // 屏幕旋转或 Game 视图尺寸变化时，宽高比会变；每帧末尾再次收边。
            ClampNow();
        }

        private Vector3 ClampPosition(Vector3 position)
        {
            var halfHeight = targetCamera.orthographicSize;
            var halfWidth = halfHeight * targetCamera.aspect;
            var centerX = _mapBounds.center.x;
            var centerY = _mapBounds.center.y;
            var minX = _mapBounds.xMin + halfWidth;
            var maxX = _mapBounds.xMax - halfWidth;
            var minY = _mapBounds.yMin + halfHeight;
            var maxY = _mapBounds.yMax - halfHeight;
            position.x = minX > maxX ? centerX : Mathf.Clamp(position.x, minX, maxX);
            position.y = minY > maxY ? centerY : Mathf.Clamp(position.y, minY, maxY);
            return position;
        }

        /// <summary>
        /// 地图的镜头活动范围取 Ground 上所有非水瓦片的外接矩形；
        /// 找不到地图时使用 Inspector 中配置的备用边界。
        /// </summary>
        public void RefreshMapBounds()
        {
            var grid = GameObject.Find("Grid");
            var tilemap = grid != null ? grid.transform.Find(mapTilemapName)?.GetComponent<Tilemap>() : null;
            if (tilemap == null)
            {
                _mapBounds = fallbackMapBounds;
                return;
            }

            var bounds = tilemap.cellBounds;
            var found = false;
            var minX = int.MaxValue;
            var minY = int.MaxValue;
            var maxX = int.MinValue;
            var maxY = int.MinValue;
            foreach (var cell in bounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(cell);
                if (tile == null || tile.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                found = true;
                minX = Mathf.Min(minX, cell.x);
                maxX = Mathf.Max(maxX, cell.x);
                minY = Mathf.Min(minY, cell.y);
                maxY = Mathf.Max(maxY, cell.y);
            }

            if (!found)
            {
                _mapBounds = fallbackMapBounds;
                return;
            }

            var bottomLeft = tilemap.CellToWorld(new Vector3Int(minX, minY, 0));
            var topRight = tilemap.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0));
            _mapBounds = Rect.MinMaxRect(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);
        }
    }
}
