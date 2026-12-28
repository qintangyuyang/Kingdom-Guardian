using System;
using System.Collections.Generic;
using KingdomGuardian.Core;
using UnityEngine;

namespace KingdomGuardian.Resources
{
    /// <summary>
    /// 玩家阵营的统一资源库存。UI 只读取和订阅，不直接维护资源数值。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerResourceInventory : MonoBehaviour
    {
        public const int DefaultHarvestAmount = 10;

        [Header("开局资源")]
        [SerializeField, InspectorValue, Min(0), Tooltip("新开一局时库存中的黄金数量。")]
        private int startingGold = 100;
        [SerializeField, InspectorValue, Min(0), Tooltip("新开一局时库存中的木材数量。")]
        private int startingWood = 60;
        [SerializeField, InspectorValue, Min(0), Tooltip("新开一局时库存中的羊肉数量。")]
        private int startingSheep = 30;

        [Header("工兵采集（每趟基础数量）")]
        [SerializeField, InspectorValue, Min(1), Tooltip("每名工兵挖矿一趟可带回的黄金。高效采集额外增加产量，矿石不足时只取剩余量。")]
        private int goldPerTrip = DefaultHarvestAmount;
        [SerializeField, InspectorValue, Min(1), Tooltip("每名工兵砍树一趟可带回的木材。高效采集额外增加产量，木材不足时只取剩余量。")]
        private int woodPerTrip = DefaultHarvestAmount;
        [SerializeField, InspectorValue, Min(1), Tooltip("每名工兵采羊一趟可带回的羊肉。高效采集额外增加产量，羊的储量无限。")]
        private int meatPerTrip = DefaultHarvestAmount;

        [Header("击杀奖励（首波每名敌兵）")]
        [SerializeField, InspectorValue, Min(0), Tooltip("击杀一名首波敌兵立即获得的黄金。后续波次以此为基数。")]
        private int killGold = 50;
        [SerializeField, InspectorValue, Min(0), Tooltip("击杀一名首波敌兵立即获得的木材。后续波次以此为基数。")]
        private int killWood = 40;
        [SerializeField, InspectorValue, Min(0), Tooltip("击杀一名首波敌兵立即获得的羊肉。后续波次以此为基数。")]
        private int killMeat = 20;
        [SerializeField, InspectorValue, Min(0f)]
        [Tooltip("按敌兵所属波次，每波增加首波奖励的该百分比，累计后四舍五入。")]
        private float killRewardGrowthPercent = 5f;

        private readonly Dictionary<ResourceType, int> _amounts = new Dictionary<ResourceType, int>();

        public static PlayerResourceInventory Instance { get; private set; }

        public event Action<ResourceType, int> Changed;

        public int Gold => GetAmount(ResourceType.Gold);
        public int Wood => GetAmount(ResourceType.Wood);
        public int Sheep => GetAmount(ResourceType.Sheep);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            ResetToStartingValues(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public int GetAmount(ResourceType type)
        {
            return _amounts.TryGetValue(type, out var amount) ? amount : 0;
        }

        public int GetBaseHarvestAmount(ResourceType type) => type switch
        {
            ResourceType.Gold => goldPerTrip,
            ResourceType.Wood => woodPerTrip,
            ResourceType.Sheep => meatPerTrip,
            _ => 0
        };

        public void Add(ResourceType type, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            SetAmount(type, (int)Math.Min(int.MaxValue, (long)GetAmount(type) + amount));
        }

        public void GrantKillReward(int waveNumber = 1)
        {
            var percent = 100d + (Math.Max(1, waveNumber) - 1) * (double)killRewardGrowthPercent;
            AddKillReward(ResourceType.Gold, killGold, percent);
            AddKillReward(ResourceType.Wood, killWood, percent);
            AddKillReward(ResourceType.Sheep, killMeat, percent);
        }

        private void AddKillReward(ResourceType type, int baseAmount, double percent)
        {
            // 只对最终奖励取整，确保 52.5 按 53 入库。无限增援时避免库存溢出。
            var amount = Math.Round(baseAmount * percent / 100d, MidpointRounding.AwayFromZero);
            Add(type, (int)Math.Min(amount, int.MaxValue));
        }

        public bool TrySpend(ResourceType type, int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            var current = GetAmount(type);
            if (current < amount)
            {
                return false;
            }

            SetAmount(type, current - amount);
            return true;
        }

        /// <summary>一次性校验并扣除三类资源，避免升级流程出现部分扣费。</summary>
        public bool TrySpend(int goldCost, int woodCost, int sheepCost)
        {
            goldCost = Mathf.Max(0, goldCost);
            woodCost = Mathf.Max(0, woodCost);
            sheepCost = Mathf.Max(0, sheepCost);

            if (Gold < goldCost || Wood < woodCost || Sheep < sheepCost)
            {
                return false;
            }

            var changedTypes = new List<ResourceType>(3);

            if (goldCost > 0)
            {
                _amounts[ResourceType.Gold] = Gold - goldCost;
                changedTypes.Add(ResourceType.Gold);
            }
            if (woodCost > 0)
            {
                _amounts[ResourceType.Wood] = Wood - woodCost;
                changedTypes.Add(ResourceType.Wood);
            }
            if (sheepCost > 0)
            {
                _amounts[ResourceType.Sheep] = Sheep - sheepCost;
                changedTypes.Add(ResourceType.Sheep);
            }

            for (var i = 0; i < changedTypes.Count; i++)
            {
                var type = changedTypes[i];
                Changed?.Invoke(type, GetAmount(type));
            }

            return true;
        }

        public void SetAmount(ResourceType type, int amount)
        {
            amount = Mathf.Max(0, amount);
            if (GetAmount(type) == amount)
            {
                return;
            }

            _amounts[type] = amount;
            Changed?.Invoke(type, amount);
        }

        public void ResetToStartingValues(bool notify = true)
        {
            SetStartingAmount(ResourceType.Gold, startingGold, notify);
            SetStartingAmount(ResourceType.Wood, startingWood, notify);
            SetStartingAmount(ResourceType.Sheep, startingSheep, notify);
        }

        private void SetStartingAmount(ResourceType type, int amount, bool notify)
        {
            amount = Mathf.Max(0, amount);
            if (notify)
            {
                SetAmount(type, amount);
                return;
            }

            _amounts[type] = amount;
        }

        private void OnValidate()
        {
            startingGold = Mathf.Max(0, startingGold);
            startingWood = Mathf.Max(0, startingWood);
            startingSheep = Mathf.Max(0, startingSheep);
            goldPerTrip = Mathf.Max(1, goldPerTrip);
            woodPerTrip = Mathf.Max(1, woodPerTrip);
            meatPerTrip = Mathf.Max(1, meatPerTrip);
        }
    }
}
