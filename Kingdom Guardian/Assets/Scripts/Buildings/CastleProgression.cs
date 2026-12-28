using System;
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

        [SerializeField, InspectorName("当前等级"), Range(0, MaxLevel)] private int currentLevel;

        [Header("Lv.0（开局）")]
        [SerializeField, InspectorName("攻击总加成（%）"), Min(0)] private int level0AttackBonus;
        [SerializeField, InspectorName("总减伤（%）"), Range(0, 100)] private int level0DefenseBonus;

        [Header("Lv.0 → Lv.1")]
        [SerializeField, InspectorName("黄金"), Min(0)] private int level1GoldCost;
        [SerializeField, InspectorName("木材"), Min(0)] private int level1WoodCost;
        [SerializeField, InspectorName("羊肉"), Min(0)] private int level1SheepCost;
        [SerializeField, InspectorName("攻击总加成（%）"), Min(0)] private int level1AttackBonus;
        [SerializeField, InspectorName("总减伤（%）"), Range(0, 100)] private int level1DefenseBonus;

        [Header("Lv.1 → Lv.2")]
        [SerializeField, InspectorName("黄金"), Min(0)] private int level2GoldCost = 100;
        [SerializeField, InspectorName("木材"), Min(0)] private int level2WoodCost = 150;
        [SerializeField, InspectorName("羊肉"), Min(0)] private int level2SheepCost = 50;
        [SerializeField, InspectorName("攻击总加成（%）"), Min(0)] private int level2AttackBonus = 2;
        [SerializeField, InspectorName("总减伤（%）"), Range(0, 100)] private int level2DefenseBonus = 2;

        [Header("Lv.2 → Lv.3")]
        [SerializeField, InspectorName("黄金"), Min(0)] private int level3GoldCost = 150;
        [SerializeField, InspectorName("木材"), Min(0)] private int level3WoodCost = 250;
        [SerializeField, InspectorName("羊肉"), Min(0)] private int level3SheepCost = 100;
        [SerializeField, InspectorName("攻击总加成（%）"), Min(0)] private int level3AttackBonus = 5;
        [SerializeField, InspectorName("总减伤（%）"), Range(0, 100)] private int level3DefenseBonus = 5;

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
