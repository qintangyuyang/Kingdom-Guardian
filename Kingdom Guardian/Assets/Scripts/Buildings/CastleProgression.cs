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

        [SerializeField, Range(1, MaxLevel)] private int currentLevel = 1;

        [Header("Lv.1 → Lv.2")]
        [SerializeField, Min(0)] private int level2GoldCost = 100;
        [SerializeField, Min(0)] private int level2WoodCost = 150;
        [SerializeField, Min(0)] private int level2SheepCost = 50;

        [Header("Lv.2 → Lv.3")]
        [SerializeField, Min(0)] private int level3GoldCost = 150;
        [SerializeField, Min(0)] private int level3WoodCost = 250;
        [SerializeField, Min(0)] private int level3SheepCost = 100;

        public static CastleProgression Instance { get; private set; }

        public int CurrentLevel => currentLevel;
        public bool IsMaxLevel => currentLevel >= MaxLevel;
        public int AttackBonusPercent => BonusPercentForLevel(currentLevel);
        public int DefenseBonusPercent => BonusPercentForLevel(currentLevel);
        public float AttackMultiplier => 1f + AttackBonusPercent / 100f;
        public float DefenseMultiplier => 1f + DefenseBonusPercent / 100f;

        public int NextGoldCost => CostGoldForLevel(currentLevel);
        public int NextWoodCost => CostWoodForLevel(currentLevel);
        public int NextSheepCost => CostSheepForLevel(currentLevel);

        public event Action<int, int> LevelChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            currentLevel = Mathf.Clamp(currentLevel, 1, MaxLevel);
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

        public static int BonusPercentForLevel(int level)
        {
            switch (Mathf.Clamp(level, 1, MaxLevel))
            {
                case 2:
                    return 2;
                case 3:
                    return 5;
                default:
                    return 0;
            }
        }

        private int CostGoldForLevel(int level)
        {
            return level == 1 ? level2GoldCost : level == 2 ? level3GoldCost : 0;
        }

        private int CostWoodForLevel(int level)
        {
            return level == 1 ? level2WoodCost : level == 2 ? level3WoodCost : 0;
        }

        private int CostSheepForLevel(int level)
        {
            return level == 1 ? level2SheepCost : level == 2 ? level3SheepCost : 0;
        }

        private void OnValidate()
        {
            currentLevel = Mathf.Clamp(currentLevel, 1, MaxLevel);
            level2GoldCost = Mathf.Max(0, level2GoldCost);
            level2WoodCost = Mathf.Max(0, level2WoodCost);
            level2SheepCost = Mathf.Max(0, level2SheepCost);
            level3GoldCost = Mathf.Max(0, level3GoldCost);
            level3WoodCost = Mathf.Max(0, level3WoodCost);
            level3SheepCost = Mathf.Max(0, level3SheepCost);
        }
    }
}
