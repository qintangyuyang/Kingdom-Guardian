using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>开始菜单只加载玩法场景，由玩法场景的 UISceneLoader 叠加对局界面。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class StartMenuController : MonoBehaviour
    {
        [Header("开始游戏")]
        [SerializeField] private Button startButton;
        [SerializeField] private string gameplaySceneName = "SampleScene";

        [Header("设置和帮助")]
        [SerializeField] private Button settingButton, helpButton;
        [SerializeField] private GameObject settingPanel, helpPanel;
        [SerializeField] private Selectable settingFirstSelection, helpFirstSelection;

        [Header("退出确认")]
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject exitPanel;
        [SerializeField] private Button cancelButton, confirmButton;

        private CanvasGroup _menu;
        private GameObject _openPanel;
        private Button _opener;

        private void Awake()
        {
            _menu = GetComponent<CanvasGroup>();
            startButton.onClick.AddListener(StartGame);
            settingButton.onClick.AddListener(() => Open(settingPanel, settingButton, settingFirstSelection));
            helpButton.onClick.AddListener(() => Open(helpPanel, helpButton, helpFirstSelection));
            exitButton.onClick.AddListener(OpenExit);
            cancelButton.onClick.AddListener(() => exitPanel.SetActive(false));
            confirmButton.onClick.AddListener(ConfirmExit);
        }

        private void StartGame()
        {
            if (!_menu.interactable) return;
            if (!Application.CanStreamedLevelBeLoaded(gameplaySceneName))
            {
                Debug.LogError($"无法加载玩法场景 {gameplaySceneName}，请检查 Build Settings。", this);
                ToastPanel.Show("游戏场景未就绪");
                return;
            }

            _menu.interactable = false;
            Time.timeScale = 1f;
            ToastPanel.Show("正在加载游戏…");
            SceneManager.LoadSceneAsync(gameplaySceneName, LoadSceneMode.Single);
        }

        private void OpenExit() => Open(exitPanel, exitButton, cancelButton);

        private void Open(GameObject panel, Button opener, Selectable firstSelection)
        {
            if (!_menu.interactable) return;
            _menu.interactable = false;
            _openPanel = panel;
            _opener = opener;
            panel.SetActive(true);
            firstSelection.Select();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (exitPanel.activeSelf) exitPanel.SetActive(false);
            else if (exitButton.IsInteractable()) OpenExit();
        }

        // 设置、帮助自行处理关闭和 Esc。等它们处理完输入再恢复菜单，避免同一次 Esc 又打开退出框。
        private void LateUpdate()
        {
            if (_openPanel == null || _openPanel.activeSelf) return;
            _openPanel = null;
            _menu.interactable = true;
            _opener.Select();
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
