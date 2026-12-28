using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>复用场景里已有的 RecrutItem 和 SoldieHeadItem，整行只负责选择。</summary>
    internal sealed class RecruitRow
    {
        private readonly Image _portrait;
        private readonly GameObject _focus, _normal, _locked, _badge, _background;
        private readonly TMP_Text _title, _role, _count, _gold, _wood, _meat, _unavailableText;
        private readonly Button _available, _selected, _unavailable, _lockButton;
        private readonly CanvasGroup _costs;

        public RecruitRow(Transform row, UnityAction select)
        {
            var head = row.Find("SoldieHeadItem");
            _portrait = head.Find("SoldierImage").GetComponent<Image>();
            _focus = head.Find("Frame_focus").gameObject;
            _normal = head.Find("Frame_done").gameObject;
            _locked = head.Find("Frame_locked").gameObject;
            _badge = head.Find("Badge_locked").gameObject;
            _background = row.Find("SelectBg").gameObject;
            _title = row.Find("SoldierText").GetComponent<TMP_Text>();
            _role = row.Find("SoldieDes").GetComponent<TMP_Text>();
            _count = row.Find("SoldieNum").GetComponent<TMP_Text>();
            _count.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 48f);
            var costs = row.Find("ResCom");
            _costs = costs.gameObject.AddComponent<CanvasGroup>();
            _gold = costs.Find("GoldNum").GetComponent<TMP_Text>();
            _wood = costs.Find("WoodNum").GetComponent<TMP_Text>();
            _meat = costs.Find("MeatNum").GetComponent<TMP_Text>();
            _available = row.Find("CanRecruitUnSelectedBtn").GetComponent<Button>();
            _selected = row.Find("CanRecruitSelectedBtn").GetComponent<Button>();
            _unavailable = row.Find("FullBtn").GetComponent<Button>();
            _unavailableText = _unavailable.GetComponentInChildren<TMP_Text>(true);
            _lockButton = row.Find("LockBtn").GetComponent<Button>();

            foreach (var label in row.GetComponentsInChildren<TMP_Text>(true))
                FitLabel(label);

            var hitArea = row.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            foreach (var target in new[] { button, _available, _selected, _unavailable, _lockButton })
                target.onClick.AddListener(select);
        }

        internal static void FitLabel(TMP_Text label)
        {
            label.enableWordWrapping = false;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(15f, label.fontSize);
            label.enableAutoSizing = true;
        }

        public void Show(RecruitOffer offer, string count, PlayerResourceInventory stock, RecruitStatus status, bool selected)
        {
            var locked = status == RecruitStatus.Locked;
            var available = status == RecruitStatus.Available;
            _background.SetActive(selected);
            _focus.SetActive(selected);
            _normal.SetActive(!selected && !locked);
            _locked.SetActive(!selected && locked);
            _badge.SetActive(locked);
            _portrait.sprite = offer.prefab.Portrait;
            _portrait.color = new Color(1, 1, 1, locked ? 0.47f : 1f);
            _title.text = offer.title;
            _role.text = offer.role;
            _count.text = count;
            var ink = locked ? new Color32(139, 117, 82, 255) : new Color32(73, 55, 47, 255);
            _title.color = selected ? new Color32(128, 57, 30, 255) : ink;
            _role.color = _count.color = ink;
            _costs.alpha = locked ? 0.6f : 1f;
            var shortage = new Color32(180, 59, 41, 255);
            _gold.text = offer.gold.ToString();
            _wood.text = offer.wood.ToString();
            _meat.text = offer.meat.ToString();
            _gold.color = !locked && offer.gold > stock.Gold ? shortage : ink;
            _wood.color = !locked && offer.wood > stock.Wood ? shortage : ink;
            _meat.color = !locked && offer.meat > stock.Sheep ? shortage : ink;
            _available.gameObject.SetActive(available && !selected);
            _selected.gameObject.SetActive(available && selected);
            _lockButton.gameObject.SetActive(locked);
            _unavailable.gameObject.SetActive(!available && !locked);
            _unavailableText.text = StatusText(status);
        }

        internal static string StatusText(RecruitStatus status)
        {
            switch (status)
            {
                case RecruitStatus.Locked: return "未解锁";
                case RecruitStatus.Full: return "已满员";
                case RecruitStatus.Insufficient: return "资源不足";
                case RecruitStatus.NoSpace: return "无空位";
                default: return "可招募";
            }
        }
    }
}
