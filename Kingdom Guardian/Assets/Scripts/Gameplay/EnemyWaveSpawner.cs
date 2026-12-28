using System.Collections.Generic;
using KingdomGuardian.Navigation;
using KingdomGuardian.Units;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace KingdomGuardian.Gameplay
{
    /// <summary>按波次配置生成增援。可用格子不足时保留尚未入场的敌兵。</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyWaveSpawner : MonoBehaviour, IWaveSpawner
    {
        [SerializeField] private Tilemap spawnArea;
        [SerializeField] private Transform enemyParent;
        [SerializeField] private UnitActor warriorPrefab;
        [SerializeField] private UnitActor lancerPrefab;
        [SerializeField] private UnitActor archerPrefab;
        [SerializeField] private EnemyWave[] waves = { new EnemyWave() };

        private sealed class PendingGroup
        {
            public UnitActor Prefab;
            public AgentFootprint Footprint;
            public int WaveNumber;
            public int Health;
            public int Remaining;
        }

        private readonly Queue<PendingGroup> _pending = new Queue<PendingGroup>();
        private readonly HashSet<Vector3Int> _occupied = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> _available = new List<Vector3Int>();
        private readonly Collider2D[] _overlap = new Collider2D[1];
        private float _nextRetry;

        public int WaveCount => waves?.Length ?? 0;

        public void SpawnWave(int waveNumber)
        {
            if (waveNumber < 1 || WaveCount == 0) return;
            if (spawnArea == null)
            {
                Debug.LogWarning("未配置敌方出生区域。", this);
                return;
            }

            var groups = waves[Mathf.Min(waveNumber, WaveCount) - 1]?.groups;
            if (groups == null) return;
            foreach (var group in groups)
            {
                if (group == null || group.count <= 0) continue;
                var prefab = PrefabFor(group.type);
                if (prefab == null || prefab.Faction != UnitFaction.Enemy ||
                    !prefab.TryGetComponent<BoxCollider2D>(out var box))
                {
                    Debug.LogWarning($"第 {waveNumber} 波的 {group.type} 未配置有效的敌方士兵预制体。", this);
                    continue;
                }

                // 入队时记录本组数值，后续修改配置不会影响正在等待的士兵。
                _pending.Enqueue(new PendingGroup
                {
                    Prefab = prefab,
                    Footprint = AgentFootprint.FromCollider(box, prefab.transform),
                    WaveNumber = waveNumber,
                    Health = Mathf.Max(1, group.health),
                    Remaining = group.count,
                });
            }

            if (_pending.Count > 0) SpawnAvailable();
        }

        private UnitActor PrefabFor(WaveEnemyType type)
        {
            switch (type)
            {
                case WaveEnemyType.Warrior: return warriorPrefab;
                case WaveEnemyType.Lancer: return lancerPrefab;
                case WaveEnemyType.Archer: return archerPrefab;
                default: return null;
            }
        }

        private void Update()
        {
            if (Time.timeScale > 0f && _pending.Count > 0 && spawnArea != null && Time.time >= _nextRetry)
            {
                SpawnAvailable();
            }
        }

        private void SpawnAvailable()
        {
            _nextRetry = Time.time + 0.2f;
            Physics2D.SyncTransforms();
            // 出生烟雾期间碰撞体尚未生效，仍要为这些士兵保留格子。
            _occupied.Clear();
            foreach (var unit in FindObjectsByType<UnitActor>(FindObjectsSortMode.None))
            {
                _occupied.Add(spawnArea.WorldToCell(unit.transform.position));
            }

            _available.Clear();
            foreach (var cell in spawnArea.cellBounds.allPositionsWithin)
            {
                if (spawnArea.HasTile(cell) && !_occupied.Contains(cell))
                {
                    _available.Add(cell);
                }
            }

            for (int i = _available.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (_available[i], _available[j]) = (_available[j], _available[i]);
            }

            // 每组只检查一次，较大兵种放不下的格子仍可留给后面的兵种。
            var groups = _pending.Count;
            for (int g = 0; g < groups; g++)
            {
                var group = _pending.Dequeue();
                for (int i = _available.Count - 1; i >= 0 && group.Remaining > 0; i--)
                {
                    var position = spawnArea.GetCellCenterWorld(_available[i]);
                    if (!CanSpawn(group.Footprint, position)) continue;
                    _available.RemoveAt(i);
                    var unit = Instantiate(group.Prefab, position, Quaternion.identity, enemyParent);
                    unit.InitializeForWave(group.WaveNumber, group.Health);
                    group.Remaining--;
                }

                if (group.Remaining > 0) _pending.Enqueue(group);
            }
        }

        private bool CanSpawn(AgentFootprint footprint, Vector2 position)
        {
            if (!NavigationService.Map.IsFootprintClear(footprint, position)) return false;

            var center = position + new Vector2(footprint.OffsetX, footprint.OffsetY);
            var size = new Vector2(footprint.Width, footprint.Height);
            return Physics2D.OverlapBox(center, size, 0f, new ContactFilter2D { useTriggers = false }, _overlap) == 0;
        }

        public void ClearWave(int waveNumber)
        {
            // 保留存活敌兵和因出生格不足而等待入场的敌兵。
        }
    }
}
