using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    [DisallowMultipleComponent]
    public sealed class RecruitPanelController : MonoBehaviour
    {
        [Header("名册和库存")]
        [SerializeField] private ScrollRect roster;
        [SerializeField] private TMP_Text stockGold, stockWood, stockMeat, total;
        [SerializeField] private Button closeButton;

        [Header("兵种详情")]
        [SerializeField] private Image soldierImage;
        [SerializeField] private TMP_Text title, description, life;
        [SerializeField] private TMP_Text powerLabel, power, rangeLabel, range;

        [Header("数量与消耗")]
        [SerializeField] private TMP_Text quantityLabel, quantity, costLabel;
        [SerializeField] private TMP_Text costGold, costWood, costMeat;
        [SerializeField] private Button reduce, add, confirm;
        [SerializeField] private TMP_Text confirmText;

        private UnitRecruitment _service;
        private RecruitRow[] _rows;
        private int _selected, _amount, _maximum;
        private RecruitStatus _status;
        private float _previousSpeed, _idleStart;
        private Vector2 _labelPosition, _labelSize;
        private bool _open, _purchasing;

        private void Awake()
        {
            _rows = new RecruitRow[roster.content.childCount];
            for (int i = 0; i < _rows.Length; i++)
            {
                var index = i;
                _rows[i] = new RecruitRow(roster.content.GetChild(i), () => Select(index));
            }

            _labelPosition = quantityLabel.rectTransform.anchoredPosition;
            _labelSize = quantityLabel.rectTransform.sizeDelta;
            // 工兵的三种产量共用中间属性栏，保留左右两栏的位置。
            powerLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 120f);
            power.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 120f);
            foreach (var text in new[] { stockGold, stockWood, stockMeat, total, title, description, life,
                         powerLabel, power, rangeLabel, range, quantityLabel, quantity, costGold, costWood, costMeat, confirmText })
                RecruitRow.FitLabel(text);

            soldierImage.raycastTarget = false;
            soldierImage.rectTransform.localScale = Vector3.one;
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            reduce.onClick.AddListener(() => ChangeAmount(-1));
            add.onClick.AddListener(() => ChangeAmount(1));
            confirm.onClick.AddListener(Recruit);
            DisabledButtonHint.Bind(confirm, RecruitmentHint);
            DisabledButtonHint.Bind(reduce, () => "至少招募1名士兵");
            DisabledButtonHint.Bind(add, QuantityLimitHint);
        }

        public void Open(UnitRecruitment service)
        {
            if (_open || service == null || service.Offers.Count != roster.content.childCount)
                return;

            _service = service;
            gameObject.SetActive(true);
            _previousSpeed = Time.timeScale;
            _open = true;
            Time.timeScale = 0f;
            _service.Inventory.Changed += OnResourceChanged;
            _service.Technology.Changed += Refresh;
            roster.StopMovement();
            roster.verticalNormalizedPosition = 1f;
            Select(0);
        }

        private void OnDisable()
        {
            if (!_open) return;
            _open = false;
            Time.timeScale = _previousSpeed;
            if (_service != null)
            {
                if (_service.Inventory != null) _service.Inventory.Changed -= OnResourceChanged;
                if (_service.Technology != null) _service.Technology.Changed -= Refresh;
            }
        }

        private void Select(int index)
        {
            _selected = index;
            _amount = 1;
            var offer = _service.Offers[index];
            soldierImage.rectTransform.sizeDelta = Vector2.one * offer.displaySize;
            soldierImage.rectTransform.anchoredPosition = offer.displayOffset;
            _idleStart = Time.unscaledTime;
            ShowIdle();
            Refresh();
        }

        private void Update()
        {
            if (_open) ShowIdle();
        }

        private void ShowIdle()
        {
            var offer = _service.Offers[_selected];
            var frames = offer.idleFrames;
            if (frames == null || frames.Length == 0 || offer.idleDuration <= 0f)
            {
                soldierImage.sprite = offer.prefab.Portrait;
                return;
            }
            // 原动画绑定 SpriteRenderer，界面的 Image 按同一组切片和关键帧时间播放。
            var time = (Time.unscaledTime - _idleStart) % offer.idleDuration;
            var index = 0;
            while (index + 1 < frames.Length && frames[index + 1].time <= time) index++;
            soldierImage.sprite = frames[index].sprite;
        }

        private void OnResourceChanged(ResourceType type, int amount)
        {
            if (!_purchasing) Refresh();
        }

        private void Refresh()
        {
            _service.RefreshSoldiers();
            var inventory = _service.Inventory;
            stockGold.text = inventory.Gold.ToString();
            stockWood.text = inventory.Wood.ToString();
            stockMeat.text = inventory.Sheep.ToString();
            total.text = $"在场兵力 {_service.TotalCount} 名";

            for (var i = 0; i < _rows.Length; i++)
            {
                var option = _service.Offers[i];
                var type = option.prefab.Type;
                var count = _service.Count(type).ToString();
                if (type == UnitType.Pawn) count += $" / {_service.Technology.WorkerLimit}";
                var status = _service.GetAvailability(option, out var maximum);
                _rows[i].Show(option, count, inventory, status, i == _selected);
                if (i != _selected) continue;
                _status = status;
                _maximum = maximum;
            }
            _amount = Mathf.Clamp(_amount, 1, Mathf.Max(1, _maximum));
            ShowDetails(_service.Offers[_selected]);
            ShowPrice();
        }

        private void ShowDetails(RecruitOffer offer)
        {
            title.text = offer.title;
            description.text = offer.description;
            var unit = offer.prefab;
            life.text = unit.Health.MaxHealth.ToString("0.##");
            if (unit.TryGetComponent<CombatUnitBehaviour>(out var combat))
            {
                powerLabel.text = "攻击";
                power.text = combat.AttackDamage.ToString("0.##");
                rangeLabel.text = "射程";
                range.text = $"{combat.AttackRange:0.##} 格";
            }
            else if (unit.TryGetComponent<HealerBehaviour>(out var healer))
            {
                powerLabel.text = "每秒治疗";
                power.text = healer.HealPerSecond.ToString("0.##");
                rangeLabel.text = "距离";
                range.text = $"{healer.HealRange:0.##} 格";
            }
            else if (unit.TryGetComponent<WorkerBehaviour>(out var worker))
            {
                var gold = worker.GetHarvestAmount(ResourceType.Gold);
                var wood = worker.GetHarvestAmount(ResourceType.Wood);
                var meat = worker.GetHarvestAmount(ResourceType.Sheep);
                var sameAmount = gold == wood && wood == meat;
                powerLabel.text = sameAmount ? "每趟采集" : "每趟 金/木/肉";
                power.text = sameAmount ? gold.ToString() : $"{gold}/{wood}/{meat}";
                rangeLabel.text = "耗时";
                range.text = $"{worker.GatherDuration:0.##} 秒";
            }

            var hint = GetHint(unit.Type);
            var showQuantity = hint == null;
            quantityLabel.rectTransform.anchoredPosition = showQuantity ? _labelPosition : Vector2.zero;
            quantityLabel.rectTransform.sizeDelta = showQuantity ? _labelSize : new Vector2(370, _labelSize.y);
            quantityLabel.text = hint ?? "招募数量";
            reduce.gameObject.SetActive(showQuantity);
            add.gameObject.SetActive(showQuantity);
            quantity.gameObject.SetActive(showQuantity);
            costLabel.text = showQuantity ? "合计消耗" : "单人消耗";
            confirm.interactable = _status == RecruitStatus.Available;
            confirmText.text = confirm.interactable ? "招募" + offer.title : RecruitRow.StatusText(_status);
        }

        private string GetHint(UnitType type)
        {
            var tech = _service.Technology;
            if (_status == RecruitStatus.NoSpace) return "请先移开门前的士兵";
            if (_status == RecruitStatus.Full)
            {
                if (tech.IsResearched(TechnologyId.WorkerExpansion)) return "工兵已达上限";
                var next = tech.IsResearched(TechnologyId.WorkerRecruitment)
                    ? TechnologyId.WorkerExpansion : TechnologyId.WorkerRecruitment;
                return $"需研究「{tech.Get(next).title}」";
            }
            if (_status != RecruitStatus.Locked) return null;
            var required = type == UnitType.Lancer ? TechnologyId.LancerRecruitment :
                type == UnitType.Archer ? TechnologyId.ArcherRecruitment : TechnologyId.MonkRecruitment;
            return $"需研究「{tech.Get(required).title}」";
        }

        private void ChangeAmount(int delta)
        {
            _amount = Mathf.Clamp(_amount + delta, 1, Mathf.Max(1, _maximum));
            ShowPrice();
        }

        private string RecruitmentHint()
        {
            return GetHint(_service.Offers[_selected].prefab.Type) ?? RecruitRow.StatusText(_status);
        }

        private string QuantityLimitHint()
        {
            if (_status != RecruitStatus.Available) return RecruitmentHint();
            var offer = _service.Offers[_selected];
            if (offer.prefab.Type == UnitType.Pawn &&
                _service.Count(UnitType.Pawn) + _amount >= _service.Technology.WorkerLimit)
                return "工兵已达上限";
            return _amount >= offer.AffordableCount(_service.Inventory) ? "资源不足" : "门前空位不足";
        }

        private void ShowPrice()
        {
            var offer = _service.Offers[_selected];
            var stock = _service.Inventory;
            quantity.text = _amount.ToString();
            reduce.interactable = _amount > 1;
            add.interactable = _amount < _maximum;
            ShowCost(costGold, offer.gold * _amount, stock.Gold);
            ShowCost(costWood, offer.wood * _amount, stock.Wood);
            ShowCost(costMeat, offer.meat * _amount, stock.Sheep);
        }

        private static void ShowCost(TMP_Text label, int amount, int stock)
        {
            label.text = amount.ToString();
            label.color = amount > stock ? new Color32(255, 160, 131, 255) : new Color32(255, 241, 205, 255);
        }

        private void Recruit()
        {
            if (!_open || _purchasing) return;
            var count = _amount;
            var offer = _service.Offers[_selected];
            _purchasing = true;
            bool success;
            try
            {
                success = _service.TryRecruit(_selected, count);
                if (success) _amount = 1;
            }
            finally
            {
                _purchasing = false;
            }
            Refresh();
            if (success)
                ToastPanel.Show($"已招募{count}名{offer.title}");
            else if (_status != RecruitStatus.Available)
                ToastPanel.Show(RecruitmentHint());
            else
                ToastPanel.Show(count > offer.AffordableCount(_service.Inventory) ? "资源不足" : "可招募数量已变化");
        }
    }
}
