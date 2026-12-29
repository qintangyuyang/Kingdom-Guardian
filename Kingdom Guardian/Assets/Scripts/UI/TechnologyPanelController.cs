using System;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    [DisallowMultipleComponent]
    public sealed class TechnologyPanelController : MonoBehaviour
    {
        [Header("科技树（按行排列）")]
        [SerializeField] private TechnologySlot[] slots;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text woodText;
        [SerializeField] private TMP_Text meatText;
        [SerializeField] private Button closeButton;

        [Header("科技详情")]
        [SerializeField] private TMP_Text categoryText;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text prerequisite;
        [SerializeField] private GameObject prerequisiteDone;
        [SerializeField] private GameObject prerequisiteLocked;
        [SerializeField] private TMP_Text goldCost;
        [SerializeField] private TMP_Text woodCost;
        [SerializeField] private TMP_Text meatCost;
        [SerializeField] private Button researchButton;
        [SerializeField] private TMP_Text researchText;

        private static readonly string[] Branches = { "发展", "远程", "军备" };
        private static readonly string[] Stages = { "基础", "进阶", "专精" };
        private static readonly Color Shortage = new Color32(255, 145, 122, 255);

        private TechnologyProgression _progress;
        private TechnologyId _selected;
        private TechnologyIcon _detailIcon;
        private Action _returnToCastle;
        private float _previousTimeScale;
        private bool _isOpen;

        private void Awake()
        {
            foreach (var number in new[] { goldText, woodText, meatText, goldCost, woodCost, meatCost })
            {
                number.enableWordWrapping = false;
                number.fontSizeMax = number.fontSize;
                number.fontSizeMin = Mathf.Min(14f, number.fontSize);
                number.enableAutoSizing = true;
            }
            _detailIcon = new TechnologyIcon(icon);
            for (var i = 0; i < slots.Length; i++)
            {
                var id = (TechnologyId)i;
                slots[i].Bind(() => Select(id));
            }
            closeButton.onClick.AddListener(Close);
            researchButton.onClick.AddListener(Research);
            DisabledButtonHint.Bind(researchButton, ResearchHint);
        }

        public bool Open(Action returnToCastle)
        {
            var progress = TechnologyProgression.Instance;
            if (_isOpen || progress == null || !progress.Unlocked) return false;
            _progress = progress;
            _returnToCastle = returnToCastle;
            gameObject.SetActive(true);
            _previousTimeScale = Time.timeScale;
            _isOpen = true;
            Time.timeScale = 0f;
            _progress.Inventory.Changed += OnResourceChanged;
            _progress.Changed += Refresh;
            Refresh();
            return true;
        }

        private void OnDisable()
        {
            if (!_isOpen) return;
            _isOpen = false;
            Time.timeScale = _previousTimeScale;
            if (_progress != null)
            {
                _progress.Changed -= Refresh;
                if (_progress.Inventory != null) _progress.Inventory.Changed -= OnResourceChanged;
            }
            _returnToCastle = null;
        }

        private void Close()
        {
            var onClosed = _returnToCastle;
            gameObject.SetActive(false);
            onClosed?.Invoke();
        }

        private void Select(TechnologyId id)
        {
            _selected = id;
            Refresh();
        }

        private void Research()
        {
            if (!_isOpen) return;
            if (_progress.TryResearch(_selected))
            {
                ToastPanel.Show($"已研究「{_progress.Get(_selected).title}」");
                return;
            }
            Refresh();
            ToastPanel.Show(ResearchHint());
        }

        private string ResearchHint()
        {
            if (_progress.IsResearched(_selected)) return "该科技已研究";
            if (!_progress.MeetsPrerequisite(_selected)) return $"需先研究「{prerequisite.text}」";
            return "资源不足";
        }

        private void OnResourceChanged(ResourceType type, int amount) => RefreshDetails();

        private void Refresh()
        {
            progressText.text = $"{_progress.ResearchCount}/{slots.Length}";
            for (var i = 0; i < slots.Length; i++)
            {
                var id = (TechnologyId)i;
                slots[i].Refresh(_progress.Get(id), id, _selected == id, _progress.IsResearched(id),
                    _progress.MeetsPrerequisite(id), i < _progress.ResearchCount);
            }
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            var inventory = _progress.Inventory;
            var node = _progress.Get(_selected);
            var done = _progress.IsResearched(_selected);
            var ready = _progress.MeetsPrerequisite(_selected);
            var index = (int)_selected;
            categoryText.text = $"{Branches[index / 3]}·{Stages[index % 3]}";
            titleText.text = node.title;
            description.text = _progress.GetDescription(_selected);
            _detailIcon.Show(node, _selected, true, Color.white);
            prerequisite.text = node.prerequisite == TechnologyId.Castle
                ? "主堡 Lv.3" : _progress.Get(node.prerequisite).title;
            prerequisite.color = ready ? new Color32(184, 235, 200, 255) : Shortage;
            prerequisiteDone.SetActive(ready);
            prerequisiteLocked.SetActive(!ready);

            goldText.text = inventory.Gold.ToString();
            woodText.text = inventory.Wood.ToString();
            meatText.text = inventory.Sheep.ToString();
            ShowCost(goldCost, node.gold, inventory.Gold, done);
            ShowCost(woodCost, node.wood, inventory.Wood, done);
            ShowCost(meatCost, node.meat, inventory.Sheep, done);
            researchButton.interactable = _progress.CanResearch(_selected);
            researchText.text = done ? "已研究" : !ready ? "前置未满足" :
                !node.CanAfford(inventory) ? "资源不足" : "研究科技";
        }

        private static void ShowCost(TMP_Text label, int cost, int stock, bool done)
        {
            label.text = cost.ToString();
            label.color = !done && stock < cost ? Shortage : Color.white;
        }
    }
}
