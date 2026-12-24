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
        [SerializeField] private UnitType unitType = UnitType.Warrior;
        [SerializeField] private UnitFaction faction = UnitFaction.Player;
        [SerializeField, Tooltip("选中该单位时在主面板显示的头像。")] private Sprite portrait;

        private UnitHealth _health;
        private UnitMovement _movement;
        private UnitAnimationPresenter _presenter;
        private UnitSelectionHighlight _selectionHighlight;

        public UnitType Type => unitType;
        public UnitFaction Faction => faction;
        public Sprite Portrait => portrait;
        public UnitBehaviourBase Behaviour { get; private set; }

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

        public bool IsAlive => Health != null && Health.IsAlive;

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
