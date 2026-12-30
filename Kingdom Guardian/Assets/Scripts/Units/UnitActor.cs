using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 每个士兵根 GameObject 上的统一入口。
    /// 同一根节点上的各组件只负责自己的职责，Visual 子节点只负责显示。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitHealth), typeof(UnitMovement), typeof(UnitAnimationPresenter))]
    public sealed class UnitActor : MonoBehaviour
    {
        /// <summary>敌兵受到攻击时的命中位置和实际扣血量，包含致命一击。</summary>
        public static event System.Action<Vector3, float> EnemyDamaged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents() => EnemyDamaged = null;

        [SerializeField] private UnitType unitType = UnitType.Warrior;
        [SerializeField] private UnitFaction faction = UnitFaction.Player;
        [SerializeField, Tooltip("选中该单位时在主面板显示的头像。")] private Sprite portrait;
        [SerializeField] private DustEffect dustEffect;

        private UnitHealth _health;
        private UnitMovement _movement;
        private UnitAnimationPresenter _presenter;
        private UnitSelectionHighlight _selectionHighlight;
        private bool _dying;
        private int _spawnWave = 1;

        public UnitType Type => unitType;
        public UnitFaction Faction => faction;
        public Sprite Portrait => portrait;
        public UnitBehaviourBase Behaviour { get; private set; }
        // 只在实际治疗时占用目标，走近途中的治疗兵不会阻止其他人施救。
        internal HealerBehaviour ActiveHealer { get; set; }

        public UnitHealth Health
        {
            get
            {
                if (_health == null) _health = GetComponent<UnitHealth>();
                return _health;
            }
        }

        public UnitMovement Movement
        {
            get
            {
                if (_movement == null) _movement = GetComponent<UnitMovement>();
                return _movement;
            }
        }

        public UnitAnimationPresenter Presenter
        {
            get
            {
                if (_presenter == null) _presenter = GetComponent<UnitAnimationPresenter>();
                return _presenter;
            }
        }

        public UnitSelectionHighlight SelectionHighlight
        {
            get
            {
                if (_selectionHighlight == null) _selectionHighlight = GetComponent<UnitSelectionHighlight>();
                return _selectionHighlight;
            }
        }

        public bool IsAlive => !_dying && Health != null && Health.IsAlive;
        public bool IsSpawning { get; private set; }

        private void Awake()
        {
            _health = GetComponent<UnitHealth>();
            _movement = GetComponent<UnitMovement>();
            _presenter = GetComponent<UnitAnimationPresenter>();
            _selectionHighlight = GetComponent<UnitSelectionHighlight>();
            Behaviour = GetComponent<UnitBehaviourBase>();
            if (_presenter != null)
            {
                _presenter.Initialize(this);
            }
            if (Behaviour != null)
            {
                Behaviour.Initialize(this);
            }

            if (faction == UnitFaction.Enemy)
            {
                _health.Damaged += _presenter.PlayHitFlash;
            }
            _health.Died += OnDied;
            if (!_health.IsAlive)
            {
                OnDied(_health);
            }
            else if (faction == UnitFaction.Enemy && dustEffect != null)
            {
                IsSpawning = true;
                SetUnitActive(false);
                dustEffect.Play(FinishSpawn);
            }
        }

        // 记录原定的增援波次，排队补出和跨波存活都不改变击杀奖励。
        internal void InitializeForWave(int waveNumber, int health)
        {
            _spawnWave = waveNumber;
            Health.InitializeForSpawn(health);
        }

        private void FinishSpawn()
        {
            IsSpawning = false;
            if (IsAlive)
            {
                SetUnitActive(true);
            }
        }

        // 只结算本次攻击造成的击杀。直接调整血量或移除单位不会发奖。
        internal void ReceiveAttack(float damage, UnitFaction attacker)
        {
            if (!IsAlive) return;
            var lostHealth = Health.TakeDamage(damage);
            if (faction != UnitFaction.Enemy || lostHealth <= 0f) return;
            if (!Health.IsAlive && attacker == UnitFaction.Player)
            {
                var inventory = PlayerResourceInventory.Instance;
                if (inventory != null) inventory.GrantKillReward(_spawnWave);
            }
            EnemyDamaged?.Invoke(transform.position, lostHealth);
        }

        private void OnDied(UnitHealth health)
        {
            if (_dying) return;
            _dying = true;
            IsSpawning = false;
            SetSelected(false);
            SetUnitActive(false);
            if (dustEffect != null && gameObject.activeInHierarchy)
            {
                dustEffect.Play(RemoveUnit);
            }
            else
            {
                RemoveUnit();
            }
        }

        private void RemoveUnit()
        {
            Destroy(gameObject);
        }

        private void SetUnitActive(bool active)
        {
            _presenter.SetVisible(active);
            if (Behaviour != null) Behaviour.enabled = active;
            _movement.enabled = active;
            if (active)
            {
                _movement.ResumeAtSpawnPoint();
            }
            else
            {
                GetComponent<Rigidbody2D>().simulated = false;
            }
        }

        /// <summary>供编辑器 Prefab 配置和后续生成单位的代码调用。</summary>
        public void Configure(UnitType type)
        {
            unitType = type;
        }

        public void SetSelected(bool selected)
        {
            if (SelectionHighlight != null)
            {
                SelectionHighlight.SetSelected(selected);
            }
        }
    }
}
