using System.Collections.Generic;
using KingdomGuardian.Navigation;
using KingdomGuardian.Units;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace KingdomGuardian.Gameplay
{
    /// <summary>在指定图层画出的空格里同时生成本波增援。</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyWaveSpawner : MonoBehaviour, IWaveSpawner
    {
        [SerializeField] private Tilemap spawnArea;
        [SerializeField] private Transform enemyParent;
        [SerializeField, Tooltip("每个元素生成一名敌兵，可重复指定同一预制体。")]
        private UnitActor[] waveUnits;

        private readonly Collider2D[] _overlap = new Collider2D[1];

        public void SpawnWave(int waveNumber)
        {
            if (spawnArea == null || waveUnits == null || waveUnits.Length == 0)
            {
                Debug.LogWarning("未配置敌方出生区域或本波兵种。", this);
                return;
            }

            Physics2D.SyncTransforms();
            // 出生烟雾期间碰撞体尚未生效，仍要为这些士兵保留格子。
            var occupied = new HashSet<Vector3Int>();
            foreach (var unit in FindObjectsByType<UnitActor>(FindObjectsSortMode.None))
            {
                occupied.Add(spawnArea.WorldToCell(unit.transform.position));
            }

            var available = new List<Vector3Int>();
            foreach (var cell in spawnArea.cellBounds.allPositionsWithin)
            {
                if (spawnArea.HasTile(cell) && !occupied.Contains(cell))
                {
                    available.Add(cell);
                }
            }

            // 随机打乱一次，同一波每个格子最多使用一次。
            for (int i = available.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (available[i], available[j]) = (available[j], available[i]);
            }

            foreach (var prefab in waveUnits)
            {
                if (prefab == null || prefab.Faction != UnitFaction.Enemy ||
                    !prefab.TryGetComponent<BoxCollider2D>(out var box))
                {
                    Debug.LogWarning("波次预制体需要是带有脚部碰撞体的敌方士兵。", this);
                    continue;
                }

                var footprint = AgentFootprint.FromCollider(box, prefab.transform);
                var index = available.FindIndex(cell => CanSpawn(footprint, spawnArea.GetCellCenterWorld(cell)));
                if (index < 0)
                {
                    Debug.LogWarning($"第 {waveNumber} 波没有空位生成 {prefab.name}。", this);
                    continue;
                }

                var position = spawnArea.GetCellCenterWorld(available[index]);
                available.RemoveAt(index);
                Instantiate(prefab, position, Quaternion.identity, enemyParent);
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
            // 战斗计时结束后保留存活敌兵，下一波继续增援。
        }
    }
}
