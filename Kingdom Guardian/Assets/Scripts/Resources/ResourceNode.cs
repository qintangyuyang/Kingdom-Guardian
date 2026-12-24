using System;
using KingdomGuardian.Navigation;
using UnityEngine;

namespace KingdomGuardian.Resources
{
    /// <summary>
    /// 资源点只负责剩余储量。工兵在采集完成时取货，到达主堡后才入库。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResourceNode : MonoBehaviour
    {
        [SerializeField] private ResourceType resourceType = ResourceType.Gold;
        [SerializeField, Min(0.1f)] private float interactionDistance = 0.9f;
        [SerializeField] private bool available = true;
        [SerializeField, Min(1), Tooltip("金矿或树木的初始储量，羊不消耗储量。")]
        private int capacity = 100;

        private int _harvested;

        public ResourceType Type => resourceType;
        public float InteractionDistance => interactionDistance;
        public bool IsUnlimited => resourceType == ResourceType.Sheep;
        public int RemainingAmount => IsUnlimited ? int.MaxValue : Mathf.Max(0, capacity - _harvested);
        public bool IsAvailable => available && isActiveAndEnabled;

        public event Action<ResourceNode> Depleted;

        public void Configure(ResourceType type, float distance)
        {
            resourceType = type;
            interactionDistance = Mathf.Max(0.1f, distance);
        }

        public int Harvest(int requested)
        {
            if (!IsAvailable || requested <= 0)
            {
                return 0;
            }
            if (IsUnlimited)
            {
                return requested;
            }

            var amount = Mathf.Min(requested, RemainingAmount);
            _harvested += amount;
            if (RemainingAmount == 0)
            {
                MarkDepleted();
            }
            return amount;
        }

        public void MarkDepleted()
        {
            if (!available)
            {
                return;
            }
            available = false;
            _harvested = capacity;
            gameObject.SetActive(false);
            NavigationService.Invalidate();
            Depleted?.Invoke(this);
        }

        public void RestoreAvailability()
        {
            _harvested = 0;
            available = true;
            gameObject.SetActive(true);
            NavigationService.Invalidate();
        }

        private void OnValidate()
        {
            capacity = Mathf.Max(1, capacity);
            interactionDistance = Mathf.Max(0.1f, interactionDistance);
        }
    }
}
