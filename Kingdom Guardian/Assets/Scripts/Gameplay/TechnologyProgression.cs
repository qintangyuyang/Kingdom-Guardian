using System;
using KingdomGuardian.Buildings;
using KingdomGuardian.Core;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    // 顺序与科技页三行三列一一对应。显示名可以改，不用名称判断科技效果。
    public enum TechnologyId
    {
        [InspectorName("Max Castle Level")] Castle = -1,
        [InspectorName("1-1 Worker Recruitment")] WorkerRecruitment = 0,
        [InspectorName("1-2 Worker Expansion")] WorkerExpansion = 1,
        [InspectorName("1-3 Efficient Harvest")] EfficientHarvest = 2,
        [InspectorName("2-1 Archer Recruitment")] ArcherRecruitment = 3,
        [InspectorName("2-2 Archery")] Archery = 4,
        [InspectorName("2-3 Explosive Arrow")] ExplosiveArrow = 5,
        [InspectorName("3-1 Lancer Recruitment")] LancerRecruitment = 6,
        [InspectorName("3-2 Monk Recruitment")] MonkRecruitment = 7,
        [InspectorName("3-3 Field Medicine")] FieldMedicine = 8
    }

    [Serializable]
    public sealed class TechnologyDefinition
    {
        [Tooltip("科技节点在游戏中显示的名称。")] public string title;
        [Tooltip("科技树节点显示的图标。")] public Sprite icon;
        [Tooltip("科技详情使用的图标。留空时沿用节点图标。")] public Sprite detailIcon;
        [Tooltip("叠加在主图标上的装饰，可留空。")] public Sprite overlay;
        [InspectorValue, Tooltip("主堡满级后，需要先完成这项研究。选择主堡满级时可以直接研究。")]
        public TechnologyId prerequisite = TechnologyId.Castle;
        [InspectorValue, Min(0), Tooltip("研究该项科技一次需要消耗的黄金。")]
        public int gold;
        [InspectorValue, Min(0), Tooltip("研究该项科技一次需要消耗的木材。")]
        public int wood;
        [InspectorValue, Min(0), Tooltip("研究该项科技一次需要消耗的羊肉。")]
        public int meat;

        public bool CanAfford(PlayerResourceInventory inventory)
        {
            return inventory != null && inventory.Gold >= gold && inventory.Wood >= wood && inventory.Sheep >= meat;
        }
    }

    /// <summary>随 GameSystems 管理本局已研究科技，关闭或重载 UI 不会丢失进度。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CastleProgression), typeof(PlayerResourceInventory))]
    public sealed class TechnologyProgression : MonoBehaviour
    {
        public const int Count = 9;
        [SerializeField] private TechnologyDefinition[] nodes = new TechnologyDefinition[Count];

        [Header("研究效果（仅我方）")]
        [SerializeField, InspectorValue, Min(1), Tooltip("研究增募工兵后，允许同时在场的工兵总人数，包含开局工兵。")]
        private int firstWorkerLimit = 2;
        [SerializeField, InspectorValue, Min(1), Tooltip("研究工兵扩编后，允许同时在场的工兵总人数。")]
        private int secondWorkerLimit = 3;
        [SerializeField, InspectorValue, Min(0), Tooltip("研究高效采集后，工兵在每种资源的每趟基础数量上额外采集的单位数。")]
        private int harvestBonus = 2;
        [SerializeField, InspectorValue, Min(0), Tooltip("研究箭术精研后，每支我方箭矢增加的基础伤害，之后再计算主堡增幅。")]
        private float arrowBonus = 2f;
        [SerializeField, InspectorValue, Min(0), Tooltip("研究炸裂箭后，以箭矢命中位置为中心，对此半径内的其他敌兵造成溅射伤害。")]
        private float splashRadius = 1.5f;
        [SerializeField, InspectorValue, Range(0, 100), Tooltip("其他敌兵受到的伤害占箭矢直接伤害的比例。填 50 表示一半伤害。")]
        private int splashPercent = 50;
        [SerializeField, InspectorValue, Min(0), Tooltip("研究战地医术后，每名我方治疗兵每秒额外恢复的生命值。")]
        private float healBonus = 3f;

        private readonly bool[] _researched = new bool[Count];
        private CastleProgression _castle;
        private bool _spending;
        public static TechnologyProgression Instance { get; private set; }
        public PlayerResourceInventory Inventory { get; private set; }
        public int ResearchCount { get; private set; }
        public bool Unlocked => _castle != null && _castle.IsMaxLevel;
        public event Action Changed;

        public int WorkerLimit => IsResearched(TechnologyId.WorkerExpansion) ? secondWorkerLimit :
            IsResearched(TechnologyId.WorkerRecruitment) ? firstWorkerLimit : 1;
        public int HarvestBonus => IsResearched(TechnologyId.EfficientHarvest) ? harvestBonus : 0;
        public float ArrowBonus => IsResearched(TechnologyId.Archery) ? arrowBonus : 0f;
        public float HealBonus => IsResearched(TechnologyId.FieldMedicine) ? healBonus : 0f;
        public float SplashRadius => IsResearched(TechnologyId.ExplosiveArrow) ? splashRadius : 0f;
        public float SplashRatio => IsResearched(TechnologyId.ExplosiveArrow) ? splashPercent / 100f : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            _castle = GetComponent<CastleProgression>();
            Inventory = GetComponent<PlayerResourceInventory>();
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public TechnologyDefinition Get(TechnologyId id) => nodes[(int)id];

        public bool IsResearched(TechnologyId id)
        {
            return (int)id >= 0 && (int)id < Count && _researched[(int)id];
        }

        public bool MeetsPrerequisite(TechnologyId id)
        {
            if (!Unlocked || (int)id < 0 || (int)id >= Count) return false;
            var required = Get(id).prerequisite;
            return required == TechnologyId.Castle || IsResearched(required);
        }

        public bool CanResearch(TechnologyId id)
        {
            return !_spending && MeetsPrerequisite(id) && !IsResearched(id) && Get(id).CanAfford(Inventory);
        }

        public bool TryResearch(TechnologyId id)
        {
            if (!CanResearch(id)) return false;
            var node = Get(id);
            // TrySpend 会同步通知库存监听者，扣费期间禁止重入。
            _spending = true;
            try
            {
                if (!Inventory.TrySpend(node.gold, node.wood, node.meat)) return false;
                _researched[(int)id] = true;
                ResearchCount++;
            }
            finally
            {
                _spending = false;
            }
            Changed?.Invoke();
            return true;
        }

        public bool IsRecruitmentUnlocked(UnitType type)
        {
            switch (type)
            {
                case UnitType.Warrior:
                case UnitType.Pawn: return true;
                case UnitType.Archer: return IsResearched(TechnologyId.ArcherRecruitment);
                case UnitType.Lancer: return IsResearched(TechnologyId.LancerRecruitment);
                case UnitType.Monk: return IsResearched(TechnologyId.MonkRecruitment);
                default: return false;
            }
        }

        public string GetDescription(TechnologyId id)
        {
            switch (id)
            {
                case TechnologyId.WorkerRecruitment: return $"工兵招募上限提升至 {firstWorkerLimit} 名。";
                case TechnologyId.WorkerExpansion: return $"工兵招募上限提升至 {secondWorkerLimit} 名。";
                case TechnologyId.EfficientHarvest: return $"工兵每趟可多采集 {harvestBonus} 单位资源。";
                case TechnologyId.ArcherRecruitment: return "解锁弓箭手招募。\n在远处攻击来袭的敌军。";
                case TechnologyId.Archery: return $"弓箭手的基础攻击伤害\n增加 {arrowBonus:0.##} 点。";
                case TechnologyId.ExplosiveArrow: return $"命中时对半径 {splashRadius:0.##} 格内的\n其他敌人造成 {splashPercent}% 伤害。";
                case TechnologyId.LancerRecruitment: return "解锁枪兵招募。\n用长枪抵挡近身的敌人。";
                case TechnologyId.MonkRecruitment: return "解锁治疗兵招募。\n为受伤的友军恢复生命值。";
                case TechnologyId.FieldMedicine: return $"治疗兵每秒额外恢复\n{healBonus:0.##} 点生命值。";
                default: return string.Empty;
            }
        }

        private void OnValidate()
        {
            secondWorkerLimit = Mathf.Max(firstWorkerLimit, secondWorkerLimit);
        }
    }
}
