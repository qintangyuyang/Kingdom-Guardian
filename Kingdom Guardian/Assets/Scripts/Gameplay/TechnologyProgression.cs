using System;
using KingdomGuardian.Buildings;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    // 顺序与科技页三行三列一一对应。显示名可以改，不用名称判断科技效果。
    public enum TechnologyId
    {
        [InspectorName("主堡满级")] Castle = -1,
        [InspectorName("1-1 增募工兵")] WorkerRecruitment = 0,
        [InspectorName("1-2 工兵扩编")] WorkerExpansion = 1,
        [InspectorName("1-3 高效采集")] EfficientHarvest = 2,
        [InspectorName("2-1 弓手招募")] ArcherRecruitment = 3,
        [InspectorName("2-2 箭术精研")] Archery = 4,
        [InspectorName("2-3 炸裂箭")] ExplosiveArrow = 5,
        [InspectorName("3-1 枪兵招募")] LancerRecruitment = 6,
        [InspectorName("3-2 治疗兵招募")] MonkRecruitment = 7,
        [InspectorName("3-3 战地医术")] FieldMedicine = 8
    }

    [Serializable]
    public sealed class TechnologyDefinition
    {
        [InspectorName("名称")] public string title;
        [InspectorName("图标")] public Sprite icon;
        [InspectorName("详情图标（留空沿用图标）")] public Sprite detailIcon;
        [InspectorName("叠加图标（可选）")] public Sprite overlay;
        [InspectorName("前置科技")] public TechnologyId prerequisite = TechnologyId.Castle;
        [InspectorName("黄金"), Min(0)] public int gold;
        [InspectorName("木材"), Min(0)] public int wood;
        [InspectorName("羊肉"), Min(0)] public int meat;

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
        [SerializeField, InspectorName("增募后工兵上限"), Min(1)] private int firstWorkerLimit = 2;
        [SerializeField, InspectorName("扩编后工兵上限"), Min(1)] private int secondWorkerLimit = 3;
        [SerializeField, InspectorName("每趟额外采集"), Min(0)] private int harvestBonus = 2;
        [SerializeField, InspectorName("弓箭基础伤害加成"), Min(0)] private float arrowBonus = 2f;
        [SerializeField, InspectorName("爆炸半径（格）"), Min(0)] private float splashRadius = 1.5f;
        [SerializeField, InspectorName("溅射伤害百分比"), Range(0, 100)] private int splashPercent = 50;
        [SerializeField, InspectorName("每秒额外治疗"), Min(0)] private float healBonus = 3f;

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
