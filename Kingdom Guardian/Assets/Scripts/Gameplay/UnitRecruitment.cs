using System;
using System.Collections.Generic;
using KingdomGuardian.Core;
using KingdomGuardian.Navigation;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    [Serializable]
    public struct RecruitIdleFrame
    {
        [InspectorValue, Min(0f), Tooltip("从本次待机动画开始到切换为此帧的秒数。关键帧按时间从小到大排列。")]
        public float time;
        public Sprite sprite;
    }

    [Serializable]
    public sealed class RecruitOffer
    {
        [Tooltip("招募界面显示的兵种名称。")] public string title;
        [Tooltip("兵种列表中名称下方的简短定位。")] public string role;
        [Tooltip("招募详情中显示的兵种说明。")] public string description;
        [Tooltip("招募该兵种时生成的我方单位预制体。")] public UnitActor prefab;
        [InspectorValue, Min(0), Tooltip("招募一名该兵种所需的黄金，批量招募时按人数计算。")]
        public int gold;
        [InspectorValue, Min(0), Tooltip("招募一名该兵种所需的木材，批量招募时按人数计算。")]
        public int wood;
        [InspectorValue, Min(0), Tooltip("招募一名该兵种所需的羊肉，批量招募时按人数计算。")]
        public int meat;
        [InspectorValue, Min(0.01f), Tooltip("招募详情预览中，待机动画完整播放一轮的秒数，暂停游戏时仍会播放。")]
        public float idleDuration;
        [Tooltip("招募预览使用的待机动画帧，按切换时间顺序排列。")] public RecruitIdleFrame[] idleFrames;
        [InspectorValue, Min(1), Tooltip("招募预览中士兵图片的宽度和高度，单位为画布像素。只影响预览。")]
        public float displaySize;
        [InspectorValue, Tooltip("招募预览相对锚点的位置，单位为画布像素。X 向右为正，Y 向上为正。")]
        public Vector2 displayOffset;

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
        [SerializeField, Tooltip("玩家点击此建筑的碰撞框时打开招募面板。")] private BoxCollider2D archery;
        [SerializeField, Tooltip("新招募的士兵归入该物体，统计在场人数时也从这里查找。")] private Transform playerSoldier;
        [SerializeField, Tooltip("招募列表中的兵种、单人费用与待机预览设置。")] private RecruitOffer[] offers;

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
