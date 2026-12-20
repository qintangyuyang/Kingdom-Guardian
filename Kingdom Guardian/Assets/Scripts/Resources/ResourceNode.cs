using System;
using UnityEngine;

namespace KingdomGuardian.Resources
{
    /// <summary>
    /// 供工兵指令流程使用的最小可交互资源标记。
    /// 暂不实现资源数量结算和搬运入库。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResourceNode : MonoBehaviour
    {
        [SerializeField] private ResourceType resourceType = ResourceType.Gold;
        [SerializeField, Min(0.1f)] private float interactionDistance = 0.9f;
        [SerializeField] private bool available = true;

        public ResourceType Type => resourceType;
        public float InteractionDistance => interactionDistance;
        public bool IsAvailable => available && isActiveAndEnabled;

        public event Action<ResourceNode> Depleted;

        public void Configure(ResourceType type, float distance)
        {
            resourceType = type;
            interactionDistance = Mathf.Max(0.1f, distance);
        }

        public void MarkDepleted()
        {
            if (!available)
            {
                return;
            }
            available = false;
            Depleted?.Invoke(this);
        }

        public void RestoreAvailability()
        {
            available = true;
        }

        private void OnValidate()
        {
            interactionDistance = Mathf.Max(0.1f, interactionDistance);
        }
    }
}
