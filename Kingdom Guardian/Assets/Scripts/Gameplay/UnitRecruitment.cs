using System;
using System.Collections.Generic;
using KingdomGuardian.Navigation;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    [Serializable]
    public struct RecruitIdleFrame
    {
        public float time;
        public Sprite sprite;
    }

    [Serializable]
    public sealed class RecruitOffer
    {
        [InspectorName("兵种名称")] public string title;
        [InspectorName("定位")] public string role;
        [InspectorName("说明")] public string description;
        [InspectorName("我方预制体")] public UnitActor prefab;
        [InspectorName("黄金"), Min(0)] public int gold;
        [InspectorName("木材"), Min(0)] public int wood;
        [InspectorName("羊肉"), Min(0)] public int meat;
        [InspectorName("待机时长"), Min(0.01f)] public float idleDuration;
        [InspectorName("待机关键帧")] public RecruitIdleFrame[] idleFrames;
        [InspectorName("展示尺寸"), Min(1)] public float displaySize;
        [InspectorName("展示偏移")] public Vector2 displayOffset;

        public int AffordableCount(PlayerResourceInventory inventory)
        {
            var count = int.MaxValue;
            if (gold > 0) count = Math.Min(count, inventory.Gold / gold);
            if (wood > 0) count = Math.Min(count, inventory.Wood / wood);
            if (meat > 0) count = Math.Min(count, inventory.Sheep / meat);
            return count;
        }
    }

    public enum RecruitStatus { Available, Locked, Full, Insufficient, NoSpace }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(TechnologyProgression), typeof(PlayerResourceInventory))]
    public sealed class UnitRecruitment : MonoBehaviour
    {
        [SerializeField, InspectorName("招募入口")] private BoxCollider2D archery;
        [SerializeField, InspectorName("我方士兵父物体")] private Transform playerSoldier;
        [SerializeField, InspectorName("兵种与单人费用")] private RecruitOffer[] offers;

        private readonly List<Vector2> _places = new List<Vector2>();
        private readonly List<UnitActor> _soldiers = new List<UnitActor>();
        private bool _recruiting;

        public IReadOnlyList<RecruitOffer> Offers => offers;
        public PlayerResourceInventory Inventory { get; private set; }
        public TechnologyProgression Technology { get; private set; }
        public int TotalCount => _soldiers.Count;

        private void Awake()
        {
            Inventory = GetComponent<PlayerResourceInventory>();
            Technology = GetComponent<TechnologyProgression>();
        }

        public bool ContainsEntrance(Vector2 point) => archery != null && archery.OverlapPoint(point);

        public void RefreshSoldiers()
        {
            playerSoldier.GetComponentsInChildren(false, _soldiers);
            _soldiers.RemoveAll(unit => unit.Faction != UnitFaction.Player || !unit.IsAlive);
            Physics2D.SyncTransforms();
        }

        public int Count(UnitType type)
        {
            var count = 0;
            foreach (var unit in _soldiers)
                if (unit.Type == type) count++;
            return count;
        }

        public RecruitStatus GetAvailability(RecruitOffer offer, out int maximum)
        {
            maximum = 0;
            var type = offer.prefab.Type;
            if (!Technology.IsRecruitmentUnlocked(type)) return RecruitStatus.Locked;
            var limit = type == UnitType.Pawn ? Technology.WorkerLimit - Count(type) : int.MaxValue;
            if (limit <= 0) return RecruitStatus.Full;
            limit = Math.Min(limit, offer.AffordableCount(Inventory));
            if (limit <= 0) return RecruitStatus.Insufficient;
            FindPlaces(offer.prefab);
            maximum = Math.Min(limit, _places.Count);
            return maximum > 0 ? RecruitStatus.Available : RecruitStatus.NoSpace;
        }

        private void FindPlaces(UnitActor prefab)
        {
            _places.Clear();
            if (archery == null || !archery.isActiveAndEnabled || !prefab.TryGetComponent<BoxCollider2D>(out var box)) return;
            var footprint = AgentFootprint.FromCollider(box, prefab.transform);
            var bounds = archery.bounds;
            var door = new Vector2(bounds.center.x + 0.4f, bounds.min.y - 0.35f);
            // 正门在建筑右下方。只在门前和相邻平台找位置，避开楼体、已有单位和资源。
            const float step = 0.8f;
            for (var y = -1; y <= 2; y++)
            for (var x = -1; x <= 3; x++)
            {
                var point = door + new Vector2(x, y) * step;
                if (bounds.Contains(point) || !NavigationService.Map.IsFootprintClear(footprint, point)) continue;
                var feet = point + new Vector2(footprint.OffsetX, footprint.OffsetY);
                if (Physics2D.OverlapBox(feet, new Vector2(step, step), 0f) != null) continue;
                _places.Add(point);
            }
            _places.Sort((a, b) => (a - door).sqrMagnitude.CompareTo((b - door).sqrMagnitude));
        }

        public bool TryRecruit(int index, int count)
        {
            if (_recruiting || count < 1 || index < 0 || index >= offers.Length) return false;
            var offer = offers[index];
            if (offer.prefab == null || offer.prefab.Faction != UnitFaction.Player || playerSoldier == null) return false;
            RefreshSoldiers();
            if (GetAvailability(offer, out var maximum) != RecruitStatus.Available || count > maximum) return false;

            // 库存变化会同步通知 UI，先固定本批位置，避免刷新其他兵种时改写候选列表。
            var positions = _places.GetRange(0, count);
            _recruiting = true;
            try
            {
                if (!Inventory.TrySpend(offer.gold * count, offer.wood * count, offer.meat * count)) return false;
                foreach (var point in positions)
                {
                    var unit = Instantiate(offer.prefab, point, Quaternion.identity, playerSoldier);
                    _soldiers.Add(unit);
                }
                return true;
            }
            finally
            {
                _recruiting = false;
            }
        }
    }
}
