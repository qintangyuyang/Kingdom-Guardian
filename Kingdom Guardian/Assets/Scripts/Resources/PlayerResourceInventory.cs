using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingdomGuardian.Resources
{
    /// <summary>
    /// 玩家阵营的统一资源库存。UI 只读取和订阅，不直接维护资源数值。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerResourceInventory : MonoBehaviour
    {
        [Header("开局资源")]
        [SerializeField, Min(0)] private int startingGold = 100;
        [SerializeField, Min(0)] private int startingWood = 60;
        [SerializeField, Min(0)] private int startingSheep = 30;

        [Header("每击杀一名敌兵的奖励")]
        [SerializeField, InspectorName("黄金"), Min(0)] private int killGold = 50;
        [SerializeField, InspectorName("木材"), Min(0)] private int killWood = 40;
        [SerializeField, InspectorName("羊肉"), Min(0)] private int killMeat = 20;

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

        public void Add(ResourceType type, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            SetAmount(type, GetAmount(type) + amount);
        }

        public void GrantKillReward()
        {
            Add(ResourceType.Gold, killGold);
            Add(ResourceType.Wood, killWood);
            Add(ResourceType.Sheep, killMeat);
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
        }
    }
}
