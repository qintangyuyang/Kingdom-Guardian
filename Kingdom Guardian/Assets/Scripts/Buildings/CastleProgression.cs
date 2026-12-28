using System;
using KingdomGuardian.Core;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Buildings
{
    /// <summary>
    /// 主堡等级、升级扣费与全队士兵攻防增益。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CastleProgression : MonoBehaviour
    {
        public const int MaxLevel = 3;

        [SerializeField, InspectorValue, Range(0, MaxLevel), Tooltip("本局主堡的起始等级，范围为 0 到 3。升至 3 级开放科技树。")]
        private int currentLevel;

        [Header("Lv.0（开局）")]
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡 0 级时我方士兵的攻击增幅。填 10 表示伤害提高 10%，各级独立生效。")]
        private int level0AttackBonus;
        [SerializeField, InspectorValue, Range(0, 100), Tooltip("主堡 0 级时我方士兵受到的伤害降低百分比。填 10 表示少受 10% 伤害，上限为 100%。")]
        private int level0DefenseBonus;

        [Header("Lv.0 → Lv.1")]
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 0 级升至 1 级所需的黄金。填 0 表示不消耗黄金。")]
        private int level1GoldCost;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 0 级升至 1 级所需的木材。填 0 表示不消耗木材。")]
        private int level1WoodCost;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 0 级升至 1 级所需的羊肉。填 0 表示不消耗羊肉。")]
        private int level1SheepCost;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡 1 级时我方士兵的攻击增幅。填 10 表示伤害提高 10%，各级独立生效。")]
        private int level1AttackBonus;
        [SerializeField, InspectorValue, Range(0, 100), Tooltip("主堡 1 级时我方士兵受到的伤害降低百分比。填 10 表示少受 10% 伤害，上限为 100%。")]
        private int level1DefenseBonus;

        [Header("Lv.1 → Lv.2")]
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 1 级升至 2 级所需的黄金。填 0 表示不消耗黄金。")]
        private int level2GoldCost = 100;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 1 级升至 2 级所需的木材。填 0 表示不消耗木材。")]
        private int level2WoodCost = 150;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 1 级升至 2 级所需的羊肉。填 0 表示不消耗羊肉。")]
        private int level2SheepCost = 50;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡 2 级时我方士兵的攻击增幅。填 10 表示伤害提高 10%，各级独立生效。")]
        private int level2AttackBonus = 2;
        [SerializeField, InspectorValue, Range(0, 100), Tooltip("主堡 2 级时我方士兵受到的伤害降低百分比。填 10 表示少受 10% 伤害，上限为 100%。")]
        private int level2DefenseBonus = 2;

        [Header("Lv.2 → Lv.3")]
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 2 级升至 3 级所需的黄金。填 0 表示不消耗黄金。")]
        private int level3GoldCost = 150;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 2 级升至 3 级所需的木材。填 0 表示不消耗木材。")]
        private int level3WoodCost = 250;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡从 2 级升至 3 级所需的羊肉。填 0 表示不消耗羊肉。")]
        private int level3SheepCost = 100;
        [SerializeField, InspectorValue, Min(0), Tooltip("主堡 3 级时我方士兵的攻击增幅。填 10 表示伤害提高 10%，各级独立生效。")]
        private int level3AttackBonus = 5;
        [SerializeField, InspectorValue, Range(0, 100), Tooltip("主堡 3 级时我方士兵受到的伤害降低百分比。填 10 表示少受 10% 伤害，上限为 100%。")]
        private int level3DefenseBonus = 5;

        public static CastleProgression Instance { get; private set; }

        public int CurrentLevel => currentLevel;
        public bool IsMaxLevel => currentLevel >= MaxLevel;
        // 每级直接配置该等级生效的总增益，不与前一级叠加。
        private (int attack, int defense) CurrentBonus => currentLevel switch
        {
            1 => (level1AttackBonus, level1DefenseBonus),
            2 => (level2AttackBonus, level2DefenseBonus),
            3 => (level3AttackBonus, level3DefenseBonus),
            _ => (level0AttackBonus, level0DefenseBonus)
        };

        public int AttackBonusPercent => Mathf.Max(0, CurrentBonus.attack);
        public int DefenseBonusPercent => Mathf.Clamp(CurrentBonus.defense, 0, 100);
        public float AttackMultiplier => 1f + AttackBonusPercent / 100f;
        public float DamageTakenMultiplier => 1f - DefenseBonusPercent / 100f;

        private (int gold, int wood, int sheep) NextCost => currentLevel switch
        {
            0 => (level1GoldCost, level1WoodCost, level1SheepCost),
            1 => (level2GoldCost, level2WoodCost, level2SheepCost),
            2 => (level3GoldCost, level3WoodCost, level3SheepCost),
            _ => (0, 0, 0)
        };

        public int NextGoldCost => NextCost.gold;
        public int NextWoodCost => NextCost.wood;
        public int NextSheepCost => NextCost.sheep;

        public event Action<int, int> LevelChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            currentLevel = Mathf.Clamp(currentLevel, 0, MaxLevel);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool CanUpgrade(PlayerResourceInventory inventory)
        {
            if (inventory == null)
            {
                inventory = PlayerResourceInventory.Instance;
            }
            if (inventory == null || IsMaxLevel)
            {
                return false;
            }

            return inventory.Gold >= NextGoldCost
                && inventory.Wood >= NextWoodCost
                && inventory.Sheep >= NextSheepCost;
        }

        public bool TryUpgrade(PlayerResourceInventory inventory)
        {
            if (inventory == null)
            {
                inventory = PlayerResourceInventory.Instance;
            }
            if (!CanUpgrade(inventory))
            {
                return false;
            }

            if (!inventory.TrySpend(NextGoldCost, NextWoodCost, NextSheepCost))
            {
                return false;
            }

            var previousLevel = currentLevel;
            currentLevel++;
            LevelChanged?.Invoke(previousLevel, currentLevel);
            return true;
        }

        private void OnValidate()
        {
            currentLevel = Mathf.Clamp(currentLevel, 0, MaxLevel);
            level1GoldCost = Mathf.Max(0, level1GoldCost);
            level1WoodCost = Mathf.Max(0, level1WoodCost);
            level1SheepCost = Mathf.Max(0, level1SheepCost);
            level2GoldCost = Mathf.Max(0, level2GoldCost);
            level2WoodCost = Mathf.Max(0, level2WoodCost);
            level2SheepCost = Mathf.Max(0, level2SheepCost);
            level3GoldCost = Mathf.Max(0, level3GoldCost);
            level3WoodCost = Mathf.Max(0, level3WoodCost);
            level3SheepCost = Mathf.Max(0, level3SheepCost);
        }
    }
}
