using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>置灰的按钮不会触发 onClick，仅在完整点击后解释不可用的原因。</summary>
    [DisallowMultipleComponent]
    public sealed class DisabledButtonHint : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        private Button _button;
        private Func<string> _getMessage;
        private int? _blockedPointer;

        public static void Bind(Button button, Func<string> getMessage)
        {
            var hint = button.gameObject.AddComponent<DisabledButtonHint>();
            hint._button = button;
            hint._getMessage = getMessage;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // 成功扣费后按钮可能立即变灰，不能在同一次松手时再报资源不足。
            if (eventData.button == PointerEventData.InputButton.Left)
                _blockedPointer = _button.interactable ? (int?)null : eventData.pointerId;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _blockedPointer != eventData.pointerId)
                return;
            _blockedPointer = null;
            if (!_button.interactable) ToastPanel.Show(_getMessage());
        }
    }
}
