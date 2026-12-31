using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>开始菜单的退出确认。弹窗显示时，底层按钮不参与点击或键盘导航。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ExitPanelController : MonoBehaviour
    {
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject exitPanel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button confirmButton;

        private CanvasGroup _menu;

        private void Awake()
        {
            _menu = GetComponent<CanvasGroup>();
            exitButton.onClick.AddListener(Open);
            cancelButton.onClick.AddListener(Close);
            confirmButton.onClick.AddListener(ConfirmExit);
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (exitPanel.activeSelf) Close();
            else if (exitButton.IsInteractable()) Open();
        }

        private void Open()
        {
            _menu.interactable = false;
            exitPanel.SetActive(true);
            cancelButton.Select();
        }

        private void Close()
        {
            exitPanel.SetActive(false);
            _menu.interactable = true;
            exitButton.Select();
        }

        private static void ConfirmExit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}