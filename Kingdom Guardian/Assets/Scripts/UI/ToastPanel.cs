using TMPro;
using UnityEngine;

namespace KingdomGuardian.UI
{
    /// <summary>全局短提示。新提示替换上一条，暂停或变速时仍按实际时间淡出。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ToastPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text messageText;

        [Header("飘窗表现")]
        [SerializeField, Min(0f), Tooltip("文字完全显示的时间，单位为秒。")]
        private float holdSeconds = 1.15f;
        [SerializeField, Min(0.01f), Tooltip("从完全显示到消失的时间，单位为秒。")]
        private float fadeSeconds = 0.45f;
        [SerializeField, Min(0f), Tooltip("提示消失前向上移动的距离，单位为画布像素。")]
        private float riseDistance = 24f;

        private static ToastPanel _instance;
        private RectTransform _rect;
        private CanvasGroup _group;
        private Vector2 _origin;
        private float _shownAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => _instance = null;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _origin = _rect.anchoredPosition;
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
        }

        private void OnEnable() => _instance = this;

        private void OnDisable()
        {
            if (_instance == this) _instance = null;
            _shownAt = -1f;
            _group.alpha = 0f;
        }

        public static void Show(string message)
        {
            if (_instance != null) _instance.ShowMessage(message);
        }

        // 也可以从 Inspector 的 Button.onClick 直接绑定固定文案。
        public void ShowMessage(string message)
        {
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            messageText.text = message;
            var width = Mathf.Clamp(messageText.preferredWidth + 128f, 300f, 800f);
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(width));
            _rect.anchoredPosition = _origin;
            _rect.SetAsLastSibling();
            _shownAt = Time.unscaledTime;
            _group.alpha = 1f;
        }

        private void Update()
        {
            if (_shownAt < 0f) return;
            var age = Time.unscaledTime - _shownAt;
            var fade = Mathf.Clamp01((age - holdSeconds) / fadeSeconds);
            _rect.anchoredPosition = _origin + Vector2.up * (riseDistance * fade);
            _group.alpha = 1f - fade;
            if (fade >= 1f) _shownAt = -1f;
        }
    }
}
