using System;
using System.Collections.Generic;
using KingdomGuardian.Resources;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace KingdomGuardian.Navigation
{
    /// <summary>
    /// 把地面与 DontMove 的红色像素遮罩转换成细粒度可走网格。
    /// 每个瓦片切成 20×20 个采样格，红色 Sprite 的透明部分仍可通行。
    /// 寻路只读取 Tilemap 与 Sprite 数据，不读取 TilemapRenderer 的显示状态。
    /// </summary>
    public sealed class NavigationMap
    {
        public const int SamplesPerTile = 20;
        public const float SampleSize = 1f / SamplesPerTile;
        public const float DefaultGoalSnapDistance = 1.5f;
        public const float DefaultStartSnapDistance = 0.5f;
        private const int ClearanceSafetySamples = 1;

        private sealed class AgentSpace
        {
            public bool[] Passable;
            public int[] Component;
            public List<int> ComponentSizes;
            public int PassableCount;
        }

        private readonly int _width;
        private readonly int _height;
        private readonly int _minCellX;
        private readonly int _minCellY;
        private readonly bool[] _rawBlocked;
        private readonly int[] _integral;
        private readonly List<Bounds> _scenery = new List<Bounds>();
        private readonly Dictionary<AgentFootprint, AgentSpace> _spaces = new Dictionary<AgentFootprint, AgentSpace>();
        private readonly List<int> _heapNodes = new List<int>();
        private readonly List<int> _heapF = new List<int>();

        // A* 的临时数组在同类查询之间复用，用递增的 stamp 避免每次清零。
        private int[] _gScore;
        private int[] _parent;
        private int[] _seenStamp;
        private int[] _closedStamp;
        private int _generation;

        public int Width => _width;
        public int Height => _height;
        public int MinCellX => _minCellX;
        public int MinCellY => _minCellY;
        public float MinWorldX => _minCellX;
        public float MinWorldY => _minCellY;
        public int TerrainFreeSamples { get; private set; }
        public int FreeSamples { get; private set; }
        public int StaticObstacleSamples { get; private set; }
        public int ExpandedNodes { get; private set; }

        private NavigationMap(Tilemap ground, Tilemap dontMove)
        {
            var bounds = ground.cellBounds;
            _minCellX = bounds.xMin;
            _minCellY = bounds.yMin;
            _width = bounds.size.x * SamplesPerTile;
            _height = bounds.size.y * SamplesPerTile;
            if (_width <= 0 || _height <= 0)
            {
                throw new InvalidOperationException("Ground Tilemap 没有可用的格子范围。");
            }

            _rawBlocked = new bool[_width * _height];
            for (var i = 0; i < _rawBlocked.Length; i++)
            {
                _rawBlocked[i] = true;
            }

            for (var y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (var x = bounds.xMin; x < bounds.xMax; x++)
                {
                    var tile = ground.GetTile(new Vector3Int(x, y, 0));
                    if (tile == null || tile.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    FillSamples(x, y, false);
                }
            }

            ApplyDontMoveMasks(dontMove);

            TerrainFreeSamples = 0;
            for (var i = 0; i < _rawBlocked.Length; i++)
            {
                if (!_rawBlocked[i])
                {
                    TerrainFreeSamples++;
                }
            }
            ApplyStaticColliderMasks();
            FreeSamples = 0;
            for (var i = 0; i < _rawBlocked.Length; i++)
            {
                if (!_rawBlocked[i])
                {
                    FreeSamples++;
                }
            }
            StaticObstacleSamples = TerrainFreeSamples - FreeSamples;
            _integral = BuildIntegral(_rawBlocked, _width, _height);
        }

        public static NavigationMap BuildFromScene()
        {
            Tilemap ground = null;
            Tilemap dontMove = null;

            for (var sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
            {
                var scene = SceneManager.GetSceneAt(sceneIndex);
                if (!scene.isLoaded)
                {
                    continue;
                }

                var roots = scene.GetRootGameObjects();
                for (var rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                {
                    var maps = roots[rootIndex].GetComponentsInChildren<Tilemap>(true);
                    for (var mapIndex = 0; mapIndex < maps.Length; mapIndex++)
                    {
                        if (maps[mapIndex].name == "Ground")
                        {
                            ground = maps[mapIndex];
                        }
                        else if (maps[mapIndex].name == "DontMove")
                        {
                            dontMove = maps[mapIndex];
                        }
                    }
                }
            }

            if (ground == null || dontMove == null)
            {
                throw new InvalidOperationException("当前场景缺少 Grid/Ground 或 Grid/DontMove Tilemap。");
            }

            return new NavigationMap(ground, dontMove);
        }

        private void FillSamples(int cellX, int cellY, bool value)
        {
            var col = (cellX - _minCellX) * SamplesPerTile;
            var row = (cellY - _minCellY) * SamplesPerTile;
            for (var y = 0; y < SamplesPerTile; y++)
            {
                var index = (row + y) * _width + col;
                for (var x = 0; x < SamplesPerTile; x++)
                {
                    _rawBlocked[index + x] = value;
                }
            }
        }

        private void ApplyDontMoveMasks(Tilemap dontMove)
        {
            var pixelCache = new Dictionary<TileBase, Vector3[]>();
            var bounds = dontMove.cellBounds;
            for (var y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (var x = bounds.xMin; x < bounds.xMax; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    var tileBase = dontMove.GetTile(cell);
                    if (tileBase == null)
                    {
                        continue;
                    }

                    if (!(tileBase is Tile tile) || tile.sprite == null)
                    {
                        FillSamples(x, y, true);
                        continue;
                    }

                    if (!pixelCache.TryGetValue(tileBase, out var localPoints))
                    {
                        localPoints = ReadOpaquePixels(tile);
                        pixelCache.Add(tileBase, localPoints);
                    }

                    var cellCenter = dontMove.GetCellCenterWorld(cell);
                    var cellMatrix = dontMove.GetTransformMatrix(cell);
                    for (var i = 0; i < localPoints.Length; i++)
                    {
                        var tileLocal = tile.transform.MultiplyPoint3x4(localPoints[i]);
                        var offset = cellMatrix.MultiplyVector(tileLocal);
                        var world = new Vector2(cellCenter.x + offset.x, cellCenter.y + offset.y);
                        var ix = Mathf.RoundToInt(world.x / SampleSize - 0.5f);
                        var iy = Mathf.RoundToInt(world.y / SampleSize - 0.5f);
                        var col = ix - _minCellX * SamplesPerTile;
                        var row = iy - _minCellY * SamplesPerTile;
                        if ((uint)row < (uint)_height && (uint)col < (uint)_width)
                        {
                            _rawBlocked[row * _width + col] = true;
                        }
                    }
                }
            }
        }

        private static Vector3[] ReadOpaquePixels(Tile tile)
        {
            var sprite = tile.sprite;
            var texture = sprite.texture;
            if (texture == null)
            {
                throw new InvalidOperationException("DontMove 瓦片缺少 Sprite 贴图：" + tile.name);
            }

            if (!texture.isReadable)
            {
                throw new InvalidOperationException(
                    "无法读取碰撞遮罩贴图 " + texture.name + "：请在 Texture Import Settings 中启用 Read/Write。");
            }

            var rect = sprite.rect;
            var rx = Mathf.RoundToInt(rect.x);
            var ry = Mathf.RoundToInt(rect.y);
            var rw = Mathf.RoundToInt(rect.width);
            var rh = Mathf.RoundToInt(rect.height);
            var pixels = texture.GetPixels32();
            var result = new List<Vector3>(rw * rh);
            var pivot = sprite.pivot;
            var ppu = sprite.pixelsPerUnit;
            for (var py = 0; py < rh; py++)
            {
                var texY = ry + py;
                for (var px = 0; px < rw; px++)
                {
                    var texX = rx + px;
                    if (pixels[texY * texture.width + texX].a == 0)
                    {
                        continue;
                    }

                    result.Add(new Vector3((px + 0.5f - pivot.x) / ppu, (py + 0.5f - pivot.y) / ppu, 0f));
                }
            }
            return result.ToArray();
        }

        /// <summary>
        /// 资源点等静态碰撞体也会挡住动态刚体，提前写入阻挡图，避免规划出撞上资源的路线。
        /// 单位自己的 Rigidbody2D 不参与烘焙，其他移动单位由局部避让处理。
        /// </summary>
        private void ApplyStaticColliderMasks()
        {
            Physics2D.SyncTransforms();
            var colliders = UnityEngine.Object.FindObjectsOfType<Collider2D>();
            for (var i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (!collider.enabled || collider.isTrigger)
                {
                    continue;
                }
                if (collider.GetComponentInParent<Tilemap>() != null)
                {
                    continue;
                }
                // 羊等自主移动的资源不能烘焙成静态障碍，否则它们离开后原位置仍被寻路视为被占。
                if (collider.GetComponentInParent<SheepBehaviour>() != null)
                {
                    continue;
                }
                var attachedBody = collider.attachedRigidbody;
                if (attachedBody != null && attachedBody.bodyType == RigidbodyType2D.Dynamic)
                {
                    continue;
                }

                var bounds = collider.bounds;
                // 装饰石按静态方形障碍记录。采集点保留原来的脚部判定，以免挡住交互站位。
                if (attachedBody == null && collider is BoxCollider2D && collider.GetComponentInParent<ResourceNode>() == null)
                {
                    _scenery.Add(bounds);
                }
                var minIx = Mathf.CeilToInt(bounds.min.x / SampleSize - 0.5f);
                var maxIx = Mathf.FloorToInt(bounds.max.x / SampleSize - 0.5f);
                var minIy = Mathf.CeilToInt(bounds.min.y / SampleSize - 0.5f);
                var maxIy = Mathf.FloorToInt(bounds.max.y / SampleSize - 0.5f);
                for (var iy = minIy; iy <= maxIy; iy++)
                {
                    var row = iy - _minCellY * SamplesPerTile;
                    if ((uint)row >= (uint)_height)
                    {
                        continue;
                    }
                    for (var ix = minIx; ix <= maxIx; ix++)
                    {
                        var col = ix - _minCellX * SamplesPerTile;
                        if ((uint)col >= (uint)_width)
                        {
                            continue;
                        }
                        var index = row * _width + col;
                        if (_rawBlocked[index])
                        {
                            continue;
                        }
                        var sample = new Vector2((ix + 0.5f) * SampleSize, (iy + 0.5f) * SampleSize);
                        if (collider.OverlapPoint(sample))
                        {
                            _rawBlocked[index] = true;
                        }
                    }
                }
            }
        }

        private static int[] BuildIntegral(bool[] blocked, int width, int height)
        {
            var stride = width + 1;
            var integral = new int[(height + 1) * stride];
            for (var y = 0; y < height; y++)
            {
                var rowSum = 0;
                var source = y * width;
                var above = y * stride;
                var current = (y + 1) * stride;
                for (var x = 0; x < width; x++)
                {
                    rowSum += blocked[source + x] ? 1 : 0;
                    integral[current + x + 1] = integral[above + x + 1] + rowSum;
                }
            }
            return integral;
        }

        /// <summary>判断某个根节点位置是否能让指定脚部矩形完全处于可走区域。</summary>
        public bool IsFootprintClear(AgentFootprint footprint, Vector2 rootPosition)
        {
            var left = rootPosition.x + footprint.OffsetX - footprint.Width * 0.5f;
            var right = rootPosition.x + footprint.OffsetX + footprint.Width * 0.5f;
            var bottom = rootPosition.y + footprint.OffsetY - footprint.Height * 0.5f;
            var top = rootPosition.y + footprint.OffsetY + footprint.Height * 0.5f;
            var globalMinX = (int)Math.Floor(left / SampleSize);
            var globalMaxX = (int)Math.Ceiling(right / SampleSize) - 1;
            var globalMinY = (int)Math.Floor(bottom / SampleSize);
            var globalMaxY = (int)Math.Ceiling(top / SampleSize) - 1;
            var minCol = globalMinX - _minCellX * SamplesPerTile;
            var maxCol = globalMaxX - _minCellX * SamplesPerTile;
            var minRow = globalMinY - _minCellY * SamplesPerTile;
            var maxRow = globalMaxY - _minCellY * SamplesPerTile;
            if (minCol < 0 || minRow < 0 || maxCol >= _width || maxRow >= _height)
            {
                return false;
            }
            return SumBlocked(minCol, minRow, maxCol, maxRow) == 0;
        }

        private int SumBlocked(int minCol, int minRow, int maxCol, int maxRow)
        {
            var stride = _width + 1;
            var x0 = minCol;
            var x1 = maxCol + 1;
            var y0 = minRow;
            var y1 = maxRow + 1;
            return _integral[y1 * stride + x1] - _integral[y0 * stride + x1]
                - _integral[y1 * stride + x0] + _integral[y0 * stride + x0];
        }

        /// <summary>仅供测试检查某个世界坐标的最近采样格是否被地形或红色遮罩覆盖。</summary>
        public bool IsRawBlocked(Vector2 worldPoint)
        {
            var ix = Mathf.RoundToInt(worldPoint.x / SampleSize - 0.5f);
            var iy = Mathf.RoundToInt(worldPoint.y / SampleSize - 0.5f);
            var col = ix - _minCellX * SamplesPerTile;
            var row = iy - _minCellY * SamplesPerTile;
            if ((uint)row >= (uint)_height || (uint)col >= (uint)_width)
            {
                return true;
            }
            return _rawBlocked[row * _width + col];
        }

        public Vector2 SampleToWorld(int col, int row)
        {
            var ix = col + _minCellX * SamplesPerTile;
            var iy = row + _minCellY * SamplesPerTile;
            return new Vector2((ix + 0.5f) * SampleSize, (iy + 0.5f) * SampleSize);
        }

        public int PassableSampleCount(AgentFootprint footprint)
        {
            return GetOrCreateSpace(footprint).PassableCount;
        }

        public int ComponentCount(AgentFootprint footprint)
        {
            return GetOrCreateSpace(footprint).ComponentSizes.Count;
        }

        public int[] GetComponentSizes(AgentFootprint footprint)
        {
            return GetOrCreateSpace(footprint).ComponentSizes.ToArray();
        }

        private AgentSpace GetOrCreateSpace(AgentFootprint footprint)
        {
            if (_spaces.TryGetValue(footprint, out var existing))
            {
                return existing;
            }

            var space = BuildAgentSpace(footprint);
            _spaces.Add(footprint, space);
            return space;
        }

        private AgentSpace BuildAgentSpace(AgentFootprint footprint)
        {
            var total = _width * _height;
            var passable = new bool[total];
            var relXLo = Mathf.FloorToInt(0.5f + (footprint.OffsetX - footprint.Width * 0.5f) / SampleSize);
            var relXHi = Mathf.CeilToInt(0.5f + (footprint.OffsetX + footprint.Width * 0.5f) / SampleSize) - 1;
            var relYLo = Mathf.FloorToInt(0.5f + (footprint.OffsetY - footprint.Height * 0.5f) / SampleSize);
            var relYHi = Mathf.CeilToInt(0.5f + (footprint.OffsetY + footprint.Height * 0.5f) / SampleSize) - 1;
            // 额外保留一个采样格的转向余量，让路径点跟随和浮点误差不会把脚部碰到红色边缘。
            relXLo -= ClearanceSafetySamples;
            relXHi += ClearanceSafetySamples;
            relYLo -= ClearanceSafetySamples;
            relYHi += ClearanceSafetySamples;
            var rowStart = Mathf.Max(0, -relYLo);
            var rowEnd = Mathf.Min(_height, _height - relYHi);
            var colStart = Mathf.Max(0, -relXLo);
            var colEnd = Mathf.Min(_width, _width - relXHi);
            var passableCount = 0;
            for (var row = rowStart; row < rowEnd; row++)
            {
                for (var col = colStart; col < colEnd; col++)
                {
                    if (SumBlocked(col + relXLo, row + relYLo, col + relXHi, row + relYHi) == 0)
                    {
                        // 第 row 行的脚部矩形覆盖的是“候选根节点所在采样行 + 采样偏移”的范围。
                        var index = row * _width + col;
                        passable[index] = true;
                        passableCount++;
                    }
                }
            }

            if (footprint.SceneryClearance > 0f)
            {
                passableCount -= BlockScenery(passable, footprint.SceneryClearance);
            }

            var component = new int[total];
            var sizes = new List<int>();
            var queue = new int[passableCount];
            for (var seed = 0; seed < total; seed++)
            {
                if (!passable[seed] || component[seed] != 0)
                {
                    continue;
                }

                var id = sizes.Count + 1;
                var head = 0;
                var tail = 0;
                queue[tail++] = seed;
                component[seed] = id;
                while (head < tail)
                {
                    var current = queue[head++];
                    var row = current / _width;
                    var col = current - row * _width;
                    if (col > 0) Visit(component, passable, queue, ref tail, current - 1, id);
                    if (col + 1 < _width) Visit(component, passable, queue, ref tail, current + 1, id);
                    if (row > 0) Visit(component, passable, queue, ref tail, current - _width, id);
                    if (row + 1 < _height) Visit(component, passable, queue, ref tail, current + _width, id);
                }
                sizes.Add(tail);
            }

            return new AgentSpace
            {
                Passable = passable,
                Component = component,
                ComponentSizes = sizes,
                PassableCount = passableCount,
            };
        }

        // 以单位根节点为中心预留身体和工具的空间。只在建立该单位的通行网格时计算一次。
        private int BlockScenery(bool[] passable, float clearance)
        {
            var blocked = 0;
            foreach (var bounds in _scenery)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((bounds.min.x - clearance - MinWorldX) / SampleSize));
                var x1 = Mathf.Min(_width, Mathf.CeilToInt((bounds.max.x + clearance - MinWorldX) / SampleSize));
                var y0 = Mathf.Max(0, Mathf.FloorToInt((bounds.min.y - clearance - MinWorldY) / SampleSize));
                var y1 = Mathf.Min(_height, Mathf.CeilToInt((bounds.max.y + clearance - MinWorldY) / SampleSize));
                for (var y = y0; y < y1; y++)
                {
                    for (var x = x0; x < x1; x++)
                    {
                        var index = y * _width + x;
                        if (!passable[index]) continue;
                        passable[index] = false;
                        blocked++;
                    }
                }
            }
            return blocked;
        }

        private static void Visit(int[] component, bool[] passable, int[] queue, ref int tail, int index, int id)
        {
            if (!passable[index] || component[index] != 0)
            {
                return;
            }
            component[index] = id;
            queue[tail++] = index;
        }

        /// <summary>
        /// 在子格上运行四方向 A*，返回从起点附近到最近可站立终点的路径点。
        /// 路径已做直线可行性平滑。
        /// </summary>
        public bool TryFindPath(AgentFootprint footprint, Vector2 start, Vector2 requestedDestination,
            List<Vector2> waypoints, out Vector2 actualDestination,
            float maxGoalSnapDistance = DefaultGoalSnapDistance, float maxStartSnapDistance = DefaultStartSnapDistance)
        {
            waypoints.Clear();
            actualDestination = requestedDestination;
            var space = GetOrCreateSpace(footprint);
            if (!TryFindNearestPassable(space, start, maxStartSnapDistance, 0, out var startIndex))
            {
                return false;
            }

            var startComponent = space.Component[startIndex];
            if (!TryFindNearestPassable(space, requestedDestination, maxGoalSnapDistance, startComponent, out var goalIndex))
            {
                return false;
            }

            actualDestination = IndexToWorld(goalIndex);
            if (startIndex == goalIndex)
            {
                waypoints.Add(actualDestination);
                ExpandedNodes = 0;
                return true;
            }

            EnsureSearchBuffers(_width * _height);
            _generation++;
            var stamp = _generation;
            var startF = Heuristic(startIndex, goalIndex);
            _seenStamp[startIndex] = stamp;
            _gScore[startIndex] = 0;
            _parent[startIndex] = -1;
            _heapNodes.Clear();
            _heapF.Clear();
            HeapPush(startIndex, startF);
            var expanded = 0;
            var found = false;
            while (_heapNodes.Count > 0)
            {
                var current = HeapPop();
                if (_closedStamp[current] == stamp)
                {
                    continue;
                }
                _closedStamp[current] = stamp;
                expanded++;
                if (current == goalIndex)
                {
                    found = true;
                    break;
                }

                var row = current / _width;
                var col = current - row * _width;
                var nextG = _gScore[current] + 1;
                if (col > 0) Relax(current - 1, current, nextG, goalIndex, stamp, space);
                if (col + 1 < _width) Relax(current + 1, current, nextG, goalIndex, stamp, space);
                if (row > 0) Relax(current - _width, current, nextG, goalIndex, stamp, space);
                if (row + 1 < _height) Relax(current + _width, current, nextG, goalIndex, stamp, space);
            }
            ExpandedNodes = expanded;
            if (!found)
            {
                return false;
            }

            var raw = new List<int>();
            for (var node = goalIndex; node != -1; node = _parent[node])
            {
                raw.Add(node);
            }
            raw.Reverse();
            var simplified = SimplifyPath(footprint, raw, footprint.SceneryClearance > 0f ? space.Passable : null);
            for (var i = 0; i < simplified.Count; i++)
            {
                waypoints.Add(IndexToWorld(simplified[i]));
            }
            return waypoints.Count > 0;
        }

        /// <summary>
        /// 在目标周围的可站立范围内选一个可达终点并规划路径。
        /// 用于工兵采集、治疗兵接近等“不必站在目标中心”的场合；
        /// preferredPoint 通常是一致方向上距离目标 desiredDistance 的期望站位。
        /// </summary>
        public bool TryFindPathNearTarget(AgentFootprint footprint, Vector2 start, Vector2 targetCenter,
            float maxTargetDistance, Vector2 preferredPoint, List<Vector2> waypoints, out Vector2 actualDestination,
            float maxStartSnapDistance = DefaultStartSnapDistance)
        {
            waypoints.Clear();
            actualDestination = targetCenter;
            if (maxTargetDistance < 0f)
            {
                return false;
            }
            var space = GetOrCreateSpace(footprint);
            if (!TryFindNearestPassable(space, start, maxStartSnapDistance, 0, out var startIndex))
            {
                return false;
            }
            var component = space.Component[startIndex];
            var centerCol = Mathf.RoundToInt(targetCenter.x / SampleSize - 0.5f) - _minCellX * SamplesPerTile;
            var centerRow = Mathf.RoundToInt(targetCenter.y / SampleSize - 0.5f) - _minCellY * SamplesPerTile;
            var radius = Mathf.CeilToInt(maxTargetDistance / SampleSize) + 1;
            var maxDistanceSquared = maxTargetDistance * maxTargetDistance;
            var bestScore = float.PositiveInfinity;
            var bestIndex = -1;
            for (var row = centerRow - radius; row <= centerRow + radius; row++)
            {
                if ((uint)row >= (uint)_height)
                {
                    continue;
                }
                for (var col = centerCol - radius; col <= centerCol + radius; col++)
                {
                    if ((uint)col >= (uint)_width)
                    {
                        continue;
                    }
                    var index = row * _width + col;
                    if (!space.Passable[index] || space.Component[index] != component)
                    {
                        continue;
                    }
                    var position = IndexToWorld(index);
                    if ((position - targetCenter).sqrMagnitude > maxDistanceSquared)
                    {
                        continue;
                    }
                    var score = (position - preferredPoint).sqrMagnitude;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIndex = index;
                    }
                }
            }
            if (bestIndex < 0)
            {
                return false;
            }

            return TryFindPath(footprint, start, IndexToWorld(bestIndex), waypoints, out actualDestination, 0.001f, maxStartSnapDistance);
        }

        private void EnsureSearchBuffers(int total)
        {
            if (_gScore != null)
            {
                return;
            }
            _gScore = new int[total];
            _parent = new int[total];
            _seenStamp = new int[total];
            _closedStamp = new int[total];
        }

        private void Relax(int next, int current, int nextG, int goalIndex, int stamp, AgentSpace space)
        {
            if (!space.Passable[next] || _closedStamp[next] == stamp)
            {
                return;
            }
            if (_seenStamp[next] == stamp && nextG >= _gScore[next])
            {
                return;
            }
            _seenStamp[next] = stamp;
            _gScore[next] = nextG;
            _parent[next] = current;
            HeapPush(next, nextG + Heuristic(next, goalIndex));
        }

        private int Heuristic(int from, int goal)
        {
            var fromRow = from / _width;
            var fromCol = from - fromRow * _width;
            var goalRow = goal / _width;
            var goalCol = goal - goalRow * _width;
            return Math.Abs(fromRow - goalRow) + Math.Abs(fromCol - goalCol);
        }

        private bool TryFindNearestPassable(AgentSpace space, Vector2 worldPoint, float maxDistance,
            int componentFilter, out int result)
        {
            result = -1;
            if (maxDistance < 0f)
            {
                return false;
            }
            var centerCol = Mathf.RoundToInt(worldPoint.x / SampleSize - 0.5f) - _minCellX * SamplesPerTile;
            var centerRow = Mathf.RoundToInt(worldPoint.y / SampleSize - 0.5f) - _minCellY * SamplesPerTile;
            var radius = Mathf.CeilToInt(maxDistance / SampleSize) + 1;
            var bestDistance = maxDistance * maxDistance;
            for (var row = centerRow - radius; row <= centerRow + radius; row++)
            {
                if ((uint)row >= (uint)_height)
                {
                    continue;
                }
                for (var col = centerCol - radius; col <= centerCol + radius; col++)
                {
                    if ((uint)col >= (uint)_width)
                    {
                        continue;
                    }
                    var index = row * _width + col;
                    if (!space.Passable[index] || (componentFilter != 0 && space.Component[index] != componentFilter))
                    {
                        continue;
                    }
                    var delta = IndexToWorld(index) - worldPoint;
                    var distance = delta.sqrMagnitude;
                    if (distance <= bestDistance)
                    {
                        bestDistance = distance;
                        result = index;
                    }
                }
            }
            return result >= 0;
        }

        private Vector2 IndexToWorld(int index)
        {
            var row = index / _width;
            var col = index - row * _width;
            return SampleToWorld(col, row);
        }

        private List<int> SimplifyPath(AgentFootprint footprint, List<int> raw, bool[] clearanceGrid)
        {
            if (raw.Count <= 2)
            {
                return raw;
            }

            // 合并路径点时保留与 BuildAgentSpace 一致的余量，避免直线路段擦过石头卡住刚体。
            var padding = ClearanceSafetySamples * SampleSize * 2f;
            var paddedFootprint = new AgentFootprint(footprint.OffsetX, footprint.OffsetY,
                footprint.Width + padding, footprint.Height + padding);
            var simplified = new List<int> { raw[0] };
            var anchor = 0;
            while (anchor < raw.Count - 1)
            {
                var next = anchor + 1;
                var from = IndexToWorld(raw[anchor]);
                for (var candidate = raw.Count - 1; candidate > anchor + 1; candidate--)
                {
                    var to = IndexToWorld(raw[candidate]);
                    if (!IsStraightLineClear(paddedFootprint, from, to, clearanceGrid))
                    {
                        continue;
                    }
                    next = candidate;
                    break;
                }
                simplified.Add(raw[next]);
                anchor = next;
            }
            return simplified;
        }

        private bool IsStraightLineClear(AgentFootprint footprint, Vector2 from, Vector2 to, bool[] clearanceGrid)
        {
            var distance = Vector2.Distance(from, to);
            if (distance <= SampleSize)
            {
                return true;
            }
            var steps = Mathf.CeilToInt(distance / (SampleSize * 0.2f));
            for (var i = 1; i < steps; i++)
            {
                var point = Vector2.LerpUnclamped(from, to, (float)i / steps);
                // 拉直路线时也要检查同一张通行网格，避免抄近路切过石头。
                if (clearanceGrid != null)
                {
                    var col = Mathf.FloorToInt((point.x - MinWorldX) / SampleSize);
                    var row = Mathf.FloorToInt((point.y - MinWorldY) / SampleSize);
                    if (!clearanceGrid[row * _width + col])
                    {
                        return false;
                    }
                }
                if (!IsFootprintClear(footprint, point))
                {
                    return false;
                }
            }
            return true;
        }

        private void HeapPush(int node, int f)
        {
            var index = _heapNodes.Count;
            _heapNodes.Add(node);
            _heapF.Add(f);
            while (index > 0)
            {
                var parent = (index - 1) >> 1;
                if (_heapF[parent] <= f)
                {
                    break;
                }
                _heapNodes[index] = _heapNodes[parent];
                _heapF[index] = _heapF[parent];
                index = parent;
            }
            _heapNodes[index] = node;
            _heapF[index] = f;
        }

        private int HeapPop()
        {
            var result = _heapNodes[0];
            var lastIndex = _heapNodes.Count - 1;
            var lastNode = _heapNodes[lastIndex];
            var lastF = _heapF[lastIndex];
            _heapNodes.RemoveAt(lastIndex);
            _heapF.RemoveAt(lastIndex);
            if (_heapNodes.Count == 0)
            {
                return result;
            }

            var index = 0;
            var count = _heapNodes.Count;
            while (true)
            {
                var left = index * 2 + 1;
                if (left >= count)
                {
                    break;
                }
                var right = left + 1;
                var child = right < count && _heapF[right] < _heapF[left] ? right : left;
                if (_heapF[child] >= lastF)
                {
                    break;
                }
                _heapNodes[index] = _heapNodes[child];
                _heapF[index] = _heapF[child];
                index = child;
            }
            _heapNodes[index] = lastNode;
            _heapF[index] = lastF;
            return result;
        }
    }
}
