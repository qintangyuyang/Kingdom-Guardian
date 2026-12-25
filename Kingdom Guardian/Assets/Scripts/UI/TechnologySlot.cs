using System;
using KingdomGuardian.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>一个场景槽位对应用户摆放好的节点、指向它的箭头和顶部一格进度。</summary>
    [Serializable]
    internal sealed class TechnologySlot
    {
        [SerializeField] private RectTransform item;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private GameObject progressFill;

        private GameObject _focusBack, _focusFrame;
        private GameObject _doneFrame, _openFrame, _lockedFrame;
        private GameObject _doneBadge, _openBadge, _lockedBadge;
        private GameObject _doneArrow, _openArrow, _lockedArrow;
        private Image _nameBackground;
        private TMP_Text _name;
        private TechnologyIcon _icon;

        public void Bind(UnityAction onSelect)
        {
            _focusBack = item.Find("Focus_back").gameObject;
            _focusFrame = item.Find("Frame_focus").gameObject;
            _doneFrame = item.Find("Frame_done").gameObject;
            _openFrame = item.Find("Frame_open").gameObject;
            _lockedFrame = item.Find("Frame_locked").gameObject;
            _doneBadge = item.Find("Badge_done").gameObject;
            _openBadge = item.Find("Badge_open").gameObject;
            _lockedBadge = item.Find("Badge_locked").gameObject;
            _doneArrow = arrow.Find("Arrow_done").gameObject;
            _openArrow = arrow.Find("Arrow_open").gameObject;
            _lockedArrow = arrow.Find("Arrow_locked").gameObject;
            _nameBackground = item.Find("NameBg").GetComponent<Image>();
            _name = item.Find("NameBg/Name").GetComponent<TMP_Text>();
            _icon = new TechnologyIcon(item.Find("Image").GetComponent<Image>());

            // 根节点是空物体，统一接收整块点击，连线和装饰不抢点击。
            foreach (var graphic in arrow.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var graphic in item.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            var hitArea = item.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastPadding = new Vector4(3, 3, 3, 3);
            var button = item.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onSelect);
        }

        public void Refresh(TechnologyDefinition node, TechnologyId id, bool selected, bool done, bool ready, bool filled)
        {
            var locked = !done && !ready;
            var open = !done && ready;
            progressFill.SetActive(filled);
            _focusBack.SetActive(selected);
            _focusFrame.SetActive(selected);
            _doneFrame.SetActive(!selected && done);
            _openFrame.SetActive(!selected && open);
            _lockedFrame.SetActive(!selected && locked);
            _doneBadge.SetActive(done);
            _openBadge.SetActive(!selected && open);
            _lockedBadge.SetActive(locked);
            _doneArrow.SetActive(done);
            _openArrow.SetActive(open);
            _lockedArrow.SetActive(locked);
            _nameBackground.enabled = selected;
            _name.text = node.title;
            _name.color = selected ? new Color32(255, 240, 178, 255) :
                locked ? new Color32(124, 107, 86, 255) : new Color32(73, 55, 47, 255);
            _icon.Show(node, id, false, locked ? new Color32(160, 160, 160, 150) : Color.white);
        }
    }

    /// <summary>沿用节点与详情中现有 Image，叠图只在需要时创建一次。</summary>
    internal sealed class TechnologyIcon
    {
        private readonly Image _image;
        private readonly Vector2 _center;
        private Image _overlay;

        public TechnologyIcon(Image image)
        {
            _image = image;
            _center = image.rectTransform.anchoredPosition;
            image.rectTransform.localScale = Vector3.one;
            image.preserveAspect = true;
        }

        public void Show(TechnologyDefinition node, TechnologyId id, bool detail, Color tint)
        {
            var scale = detail ? 1.74f : 1f;
            var size = 128f;
            var offset = Vector2.zero;
            var hasOverlay = node.overlay != null;
            if (id == TechnologyId.ExplosiveArrow) size = 100f;
            else if (id == TechnologyId.Archery || id == TechnologyId.FieldMedicine) size = 108f;
            else if (id == TechnologyId.WorkerExpansion && hasOverlay)
            {
                size = 93f;
                offset = new Vector2(-14f, 7f);
            }
            else if (id == TechnologyId.EfficientHarvest && hasOverlay) offset = new Vector2(5f, -9f);

            _image.sprite = detail && node.detailIcon != null ? node.detailIcon : node.icon;
            _image.color = tint;
            _image.enabled = _image.sprite != null;
            _image.rectTransform.sizeDelta = Vector2.one * (size * scale);
            _image.rectTransform.anchoredPosition = _center + offset * scale;

            if (hasOverlay && _overlay == null)
            {
                _overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                _overlay.gameObject.layer = _image.gameObject.layer;
                _overlay.rectTransform.SetParent(_image.rectTransform, false);
                _overlay.raycastTarget = false;
                _overlay.preserveAspect = true;
            }
            if (_overlay == null) return;
            _overlay.enabled = hasOverlay;
            if (!hasOverlay) return;
            var crew = id == TechnologyId.WorkerExpansion;
            _overlay.sprite = node.overlay;
            _overlay.color = tint;
            _overlay.rectTransform.sizeDelta = Vector2.one * ((crew ? 99f : 150f) * scale);
            _overlay.rectTransform.anchoredPosition = ((crew ? new Vector2(12f, -8f) : new Vector2(-16f, 16f)) - offset) * scale;
        }
    }
}
