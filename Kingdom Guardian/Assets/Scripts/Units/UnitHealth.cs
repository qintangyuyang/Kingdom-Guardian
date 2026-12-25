using System;
using KingdomGuardian.Buildings;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 唯一允许修改单位血量的组件。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitHealth : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float currentHealth = 100f;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public float MissingHealth => Mathf.Max(0f, maxHealth - currentHealth);
        public bool IsAlive => currentHealth > 0f;
        public bool IsFull => currentHealth >= maxHealth - 0.0001f;

        /// <summary>事件参数：本生命组件、当前血量、最大血量。</summary>
        public event Action<UnitHealth, float, float> HealthChanged;
        public event Action Damaged;
        public event Action<UnitHealth> Died;

        private void Awake()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
#if UNITY_EDITOR
            _lastHealth = currentHealth;
#endif
        }

#if UNITY_EDITOR
        // 在运行时通过 Inspector 调整血量也要触发相同的血量和死亡事件。
        private float _lastHealth;

        private void Update()
        {
            if (_lastHealth == currentHealth) return;
            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            NotifyIfChanged(_lastHealth);
        }
#endif

        /// <summary>仅在生成新实例时设置满血和上限，低于预制体默认值也不触发受击。</summary>
        internal void InitializeForSpawn(float health)
        {
            maxHealth = Mathf.Max(1f, health);
            currentHealth = maxHealth;
#if UNITY_EDITOR
            _lastHealth = currentHealth;
#endif
            HealthChanged?.Invoke(this, currentHealth, maxHealth);
        }

        public float TakeDamage(float amount)
        {
            if (amount <= 0f || !IsAlive)
            {
                return 0f;
            }

            var castle = CastleProgression.Instance;
            if (castle != null && TryGetComponent<UnitActor>(out var unit) && unit.Faction == UnitFaction.Player)
            {
                amount *= 1f - castle.DefenseBonusPercent / 100f;
            }

            var previous = currentHealth;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            NotifyIfChanged(previous);
            return previous - currentHealth;
        }

        public float Heal(float amount)
        {
            if (amount <= 0f || !IsAlive || IsFull)
            {
                return 0f;
            }

            var previous = currentHealth;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            NotifyIfChanged(previous);
            return currentHealth - previous;
        }

        /// <summary>供初始化流程、复活逻辑和测试使用。</summary>
        public void SetHealth(float newCurrentHealth)
        {
            var previous = currentHealth;
            currentHealth = Mathf.Clamp(newCurrentHealth, 0f, maxHealth);
            NotifyIfChanged(previous);
        }

        private void NotifyIfChanged(float previous)
        {
#if UNITY_EDITOR
            _lastHealth = currentHealth;
#endif
            if (!Mathf.Approximately(previous, currentHealth))
            {
                HealthChanged?.Invoke(this, currentHealth, maxHealth);
            }
            if (currentHealth < previous)
            {
                Damaged?.Invoke();
            }
            if (previous > 0f && currentHealth <= 0f)
            {
                Died?.Invoke(this);
            }
        }
    }
}
