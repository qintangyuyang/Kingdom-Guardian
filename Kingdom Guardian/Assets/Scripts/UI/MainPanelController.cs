using KingdomGuardian.Control;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>
    /// 主界面显示库存、波次与选中单位，并处理暂停和快进操作。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainPanelController : MonoBehaviour
    {
        [Header("资源")]
        [SerializeField] private TMP_Text goldNumText;
        [SerializeField] private TMP_Text woodNumText;
        [SerializeField] private TMP_Text meatNumText;

        [Header("波次与计时")]
        [SerializeField] private TMP_Text phaseTitleText;
        [SerializeField] private TMP_Text phaseDetailText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text waveNumberText;

        [Header("暂停按钮")]
        [SerializeField] private TMP_Text pauseText;

        [Header("左下提示")]
        [SerializeField] private TMP_Text objectiveTitleText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField, Min(1f)] private float tipRefreshInterval = 6f;

        [Header("选中单位面板")]
        [SerializeField] private GameObject unitPanel;
        [SerializeField] private Image chooseImage;
        [SerializeField] private TMP_Text unitNameText;
        [SerializeField] private Slider healthSlider;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private GameObject toolBlock;
        [SerializeField] private TMP_Text toolText;

        private static readonly string[] RandomTips =
        {
            "点击单位可以查看状态并下达指令。",
            "拖动地图空白区域可以平移视角。",
            "工兵只会采集金矿、树木和羊。",
            "点击石头不会给工兵下达指令。",
            "治疗兵需要点击受伤的友军进行治疗。",
            "发育倒计时结束后，将进入本波战斗阶段。",
        };

        private PlayerResourceInventory _inventory;
        private WaveDirector _waveDirector;
        private UnitSelection _unitSelection;
        private UnitActor _boundUnit;

        private int _lastDisplayedSecond = int.MinValue;
        private int _lastWave = -1;
        private WavePhase _lastPhase = (WavePhase)(-1);
        private int _lastTipIndex = -1;
        private float _tipTimer;

        private int _lastHp = -1;
        private int _lastMaxHp = -1;
        private string _lastTarget = string.Empty;
        private string _lastState = string.Empty;
        private string _lastTool = string.Empty;

        private void Start()
        {
            _inventory = PlayerResourceInventory.Instance ?? FindObjectOfType<PlayerResourceInventory>();
            _waveDirector = WaveDirector.Instance ?? FindObjectOfType<WaveDirector>();
            _unitSelection = FindObjectOfType<UnitSelection>();

            if (_inventory != null)
            {
                _inventory.Changed += OnResourceChanged;
                RefreshAllResources();
            }
            else
            {
                Debug.LogError("MainPanelController 找不到 PlayerResourceInventory。", this);
            }

            if (_unitSelection == null)
            {
                Debug.LogError("MainPanelController 找不到 UnitSelection。", this);
            }

            if (_waveDirector != null)
            {
                RefreshWaveDisplay(true);
            }
            else
            {
                Debug.LogError("MainPanelController 找不到 WaveDirector。", this);
            }

            RefreshSelection(true);
        }

        private void OnDisable()
        {
            GamePause.Resume(this);
            SetText(pauseText, "暂停");
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.Changed -= OnResourceChanged;
            }
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.T)) ToggleSpeed();
#endif
            if (_waveDirector != null)
            {
                RefreshWaveDisplay(false);
            }

            if (_unitSelection != null)
            {
                RefreshSelection(false);
            }

            UpdateRandomTip();
        }

        public void TogglePause()
        {
            if (!isActiveAndEnabled) return;

            if (Time.timeScale > 0f)
            {
                GamePause.Pause(this);
                SetText(pauseText, "继续");
                ToastPanel.Show("游戏已暂停");
            }
            else if (GamePause.IsOnlyOwner(this))
            {
                GamePause.Resume(this);
                SetText(pauseText, "暂停");
                ToastPanel.Show(Time.timeScale == 2f ? "已恢复2倍速" : "已继续游戏");
            }
        }

        public void ToggleSpeed()
        {
            // 快进按钮和编辑器快捷键都不能解除暂停。
            if (Time.timeScale <= 0f) return;
            var fast = Time.timeScale != 2f;
            Time.timeScale = fast ? 2f : 1f;
            ToastPanel.Show(fast ? "快进2倍" : "恢复正常速度");
        }

        private void OnResourceChanged(ResourceType type, int amount)
        {
            switch (type)
            {
                case ResourceType.Gold:
                    SetText(goldNumText, amount.ToString());
                    break;
                case ResourceType.Wood:
                    SetText(woodNumText, amount.ToString());
                    break;
                case ResourceType.Sheep:
                    SetText(meatNumText, amount.ToString());
                    break;
            }
        }

        private void RefreshAllResources()
        {
            if (_inventory == null)
            {
                return;
            }

            SetText(goldNumText, _inventory.Gold.ToString());
            SetText(woodNumText, _inventory.Wood.ToString());
            SetText(meatNumText, _inventory.Sheep.ToString());
        }

        private void RefreshWaveDisplay(bool force)
        {
            if (_waveDirector == null)
            {
                return;
            }

            var phase = _waveDirector.Phase;
            var wave = _waveDirector.CurrentWave;

            if (force || phase != _lastPhase || wave != _lastWave)
            {
                _lastPhase = phase;
                _lastWave = wave;
                SetText(waveNumberText, wave.ToString("00"));

                if (phase == WavePhase.Finished)
                {
                    SetText(phaseTitleText, "波次结束");
                    SetText(phaseDetailText, "没有后续波次");
                    SetText(objectiveTitleText, "当前目标：守卫营地");
                }
                else if (phase == WavePhase.Preparation)
                {
                    SetText(phaseTitleText, "准备守卫王国");
                    SetText(phaseDetailText, "下一波敌军即将到来");
                    SetText(objectiveTitleText, "当前目标：发展营地");
                }
                else
                {
                    SetText(phaseTitleText, "抵御敌军进攻");
                    SetText(phaseDetailText, "请在本波时间内清理敌军");
                    SetText(objectiveTitleText, "当前目标：清理来袭敌军");
                }
            }

            var remainingSeconds = Mathf.Max(0, Mathf.CeilToInt(_waveDirector.TimeRemaining));
            if (force || remainingSeconds != _lastDisplayedSecond)
            {
                _lastDisplayedSecond = remainingSeconds;
                SetText(
                    timeText,
                    $"{remainingSeconds / 60:00}:{remainingSeconds % 60:00}");
            }
        }

        private void RefreshSelection(bool force)
        {
            var unit = _unitSelection != null ? _unitSelection.Current : null;
            if (unit == null || !unit.IsAlive)
            {
                unit = null;
            }

            // 已销毁的 Unity 对象也会与 null 相等，仍需清除上一个单位的面板。
            if (force || !ReferenceEquals(unit, _boundUnit))
            {
                BindSelectedUnit(unit);
            }

            if (_boundUnit == null)
            {
                return;
            }

            RefreshSelectedUnitValues(_boundUnit);
        }

        private void BindSelectedUnit(UnitActor unit)
        {
            _boundUnit = unit;

            if (chooseImage != null)
            {
                chooseImage.sprite = unit != null ? unit.Portrait : null;
                chooseImage.enabled = chooseImage.sprite != null;
            }

            if (unit == null)
            {
                if (unitPanel != null)
                {
                    unitPanel.SetActive(false);
                }

                PickRandomTip();
                return;
            }

            if (unitPanel != null)
            {
                unitPanel.SetActive(true);
            }

            SetText(unitNameText, GetUnitDisplayName(unit.Type));
            SetText(tipText, GetUnitIntroduction(unit.Type));
            _lastHp = -1;
            _lastMaxHp = -1;
            _lastTarget = string.Empty;
            _lastState = string.Empty;
            _lastTool = string.Empty;
            RefreshSelectedUnitValues(unit);
        }

        private void RefreshSelectedUnitValues(UnitActor unit)
        {
            var health = unit.Health;
            if (health != null)
            {
                if (healthSlider != null)
                {
                    healthSlider.value = health.MaxHealth > 0f
                        ? health.CurrentHealth / health.MaxHealth
                        : 0f;
                }

                var hp = Mathf.CeilToInt(health.CurrentHealth);
                var maxHp = Mathf.CeilToInt(health.MaxHealth);
                if (hp != _lastHp || maxHp != _lastMaxHp)
                {
                    _lastHp = hp;
                    _lastMaxHp = maxHp;
                    SetText(hpText, $"{hp}/{maxHp}");
                }
            }

            var target = FormatTarget(unit);
            if (target != _lastTarget)
            {
                _lastTarget = target;
                SetText(targetText, target);
            }

            var state = FormatState(unit.Behaviour != null ? unit.Behaviour.State : UnitState.Idle);
            if (state != _lastState)
            {
                _lastState = state;
                SetText(stateText, state);
            }

            var showTool = unit.Type == UnitType.Pawn;
            if (toolBlock != null && toolBlock.activeSelf != showTool)
            {
                toolBlock.SetActive(showTool);
            }

            if (showTool)
            {
                var tool = FormatTool(unit);
                if (tool != _lastTool)
                {
                    _lastTool = tool;
                    SetText(toolText, tool);
                }
            }
        }

        private string FormatTarget(UnitActor unit)
        {
            if (unit.Behaviour is CombatUnitBehaviour combat)
            {
                if (combat.State == UnitState.ReturningToGuard) return "目标：警戒位置";
                var enemy = combat.AttackTarget;
                if (enemy != null && enemy.IsAlive) return $"目标：敌方{GetUnitDisplayName(enemy.Type)}";
            }

            if (unit.Behaviour is WorkerBehaviour worker)
            {
                if (worker.State == UnitState.ReturningToCastle)
                {
                    return "目标：主堡";
                }

                var target = worker.GatherTarget;
                return target != null && target.IsAvailable
                    ? $"目标：{GetResourceDisplayName(target.Type)}"
                    : "目标：无";
            }

            if (unit.Behaviour is HealerBehaviour healer)
            {
                var target = healer.HealTarget;
                return target != null && target.IsAlive
                    ? $"目标：{GetUnitDisplayName(target.Type)}"
                    : "目标：无";
            }

            if (unit.Behaviour != null
                && unit.Behaviour.State == UnitState.Moving
                && unit.Movement != null
                && unit.Movement.IsMoving)
            {
                return "目标：指定地点";
            }

            return "目标：无";
        }

        private static string FormatState(UnitState state)
        {
            switch (state)
            {
                case UnitState.Idle:
                    return "状态：待机";
                case UnitState.Moving:
                    return "状态：移动中";
                case UnitState.Pursuing:
                    return "状态：追击中";
                case UnitState.Attacking:
                    return "状态：攻击中";
                case UnitState.ReturningToGuard:
                    return "状态：返回警戒位置";
                case UnitState.ApproachingHealTarget:
                    return "状态：接近伤员";
                case UnitState.Healing:
                    return "状态：治疗中";
                case UnitState.MovingToResource:
                    return "状态：前往资源";
                case UnitState.Gathering:
                    return "状态：采集中";
                case UnitState.ReturningToCastle:
                    return "状态：返回主堡";
                default:
                    return "状态：待机";
            }
        }

        private static string FormatTool(UnitActor unit)
        {
            if (unit.Behaviour is WorkerBehaviour worker)
            {
                if (worker.CargoAmount > 0)
                {
                    switch (worker.CargoType)
                    {
                        case ResourceType.Gold:
                            return "携带：黄金";
                        case ResourceType.Wood:
                            return "携带：木材";
                        case ResourceType.Sheep:
                            return "携带：羊肉";
                    }
                }

                switch (worker.GatherTarget?.Type)
                {
                    case ResourceType.Gold:
                        return "工具：镐";
                    case ResourceType.Wood:
                        return "工具：斧";
                    case ResourceType.Sheep:
                        return "工具：刀";
                }
            }

            return "工具：未选择";
        }

        private void UpdateRandomTip()
        {
            if (_boundUnit != null || tipText == null)
            {
                return;
            }

            _tipTimer += Time.deltaTime;
            if (_tipTimer >= tipRefreshInterval || string.IsNullOrEmpty(tipText.text))
            {
                PickRandomTip();
            }
        }

        private void PickRandomTip()
        {
            if (RandomTips.Length == 0 || tipText == null)
            {
                return;
            }

            var index = Random.Range(0, RandomTips.Length);
            if (RandomTips.Length > 1 && index == _lastTipIndex)
            {
                index = (index + 1) % RandomTips.Length;
            }

            _lastTipIndex = index;
            _tipTimer = 0f;
            SetText(tipText, RandomTips[index]);
        }

        private static string GetUnitDisplayName(UnitType type)
        {
            switch (type)
            {
                case UnitType.Pawn:
                    return "工兵";
                case UnitType.Archer:
                    return "弓箭手";
                case UnitType.Monk:
                    return "治疗";
                case UnitType.Warrior:
                    return "战士";
                case UnitType.Lancer:
                    return "枪兵";
                default:
                    return type.ToString();
            }
        }

        private static string GetUnitIntroduction(UnitType type)
        {
            switch (type)
            {
                case UnitType.Pawn:
                    return "工兵：开局自动采金。点击金矿、树木或羊可改派，资源送回主堡后入库。";
                case UnitType.Archer:
                    return "弓箭手：点击敌兵射击，空闲时自动警戒。";
                case UnitType.Monk:
                    return "治疗：点击受伤友军后会自动接近并持续恢复生命。";
                case UnitType.Warrior:
                    return "战士：点击敌兵近身斩击，空闲时自动警戒。";
                case UnitType.Lancer:
                    return "枪兵：点击敌兵突刺，空闲时自动警戒。";
                default:
                    return string.Empty;
            }
        }

        private static string GetResourceDisplayName(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Gold:
                    return "金矿";
                case ResourceType.Wood:
                    return "树木";
                case ResourceType.Sheep:
                    return "羊";
                default:
                    return "无";
            }
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }
    }
}
