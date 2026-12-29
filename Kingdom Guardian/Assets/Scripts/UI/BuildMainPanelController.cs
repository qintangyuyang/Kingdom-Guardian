using KingdomGuardian.Buildings;
using KingdomGuardian.Control;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>
    /// BuildMainPanel 运行时控制器：展示主堡等级、升级成本、士兵增益与按钮状态。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildMainPanelController : MonoBehaviour
    {
        [Header("面板")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text buildNameText;
        [SerializeField] private TMP_Text castleLevelText;
        [SerializeField] private TMP_Text buildDescriptionText;
        [SerializeField] private TMP_Text buffDescriptionText;
        [SerializeField] private TMP_Text goldNumText;
        [SerializeField] private TMP_Text woodNumText;
        [SerializeField] private TMP_Text meatNumText;

        [Header("按钮")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text upgradeButtonText;
        [SerializeField] private Button technologyButton;
        [SerializeField] private Color disabledButtonColor =
            new Color(0.45f, 0.45f, 0.45f, 0.75f);

        [SerializeField] private TechnologyPanelController technologyPanel;
        [SerializeField] private RecruitPanelController recruitPanel;

        private const string CastleDescription =
            "主堡是王国的核心。升级后可为全部士兵提高攻击力与防御力，最高升至 3 级；后续增益由科技树提供。";

        private PlayerResourceInventory _inventory;
        private CastleProgression _progression;
        private MainCastle _mainCastle;
        private UnitSelection _unitSelection;
        private PlayerControlRouter _router;

        private void Start()
        {
            _inventory = PlayerResourceInventory.Instance ?? FindObjectOfType<PlayerResourceInventory>();
            _progression = CastleProgression.Instance ?? FindObjectOfType<CastleProgression>();
            _mainCastle = MainCastle.Instance ?? FindObjectOfType<MainCastle>();
            _unitSelection = FindObjectOfType<UnitSelection>();
            _router = FindObjectOfType<PlayerControlRouter>();
            if (_router != null) _router.RecruitRequested += OnRecruitRequested;

            if (_inventory != null)
            {
                _inventory.Changed += OnResourceChanged;
            }
            if (_progression != null)
            {
                _progression.LevelChanged += OnLevelChanged;
            }
            if (_mainCastle != null)
            {
                _mainCastle.Clicked += OnMainCastleClicked;
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(ClosePanel);
            }
            if (upgradeButton != null)
            {
                upgradeButton.onClick.AddListener(OnUpgradeClicked);
                DisabledButtonHint.Bind(upgradeButton, UpgradeHint);
            }
            if (technologyButton != null)
            {
                technologyButton.onClick.AddListener(OnTechnologyClicked);
                DisabledButtonHint.Bind(technologyButton, () => $"主堡升至{CastleProgression.MaxLevel}级后开放科技树");
            }

            if (_inventory == null)
            {
                Debug.LogError("BuildMainPanelController 找不到 PlayerResourceInventory。", this);
            }
            if (_progression == null)
            {
                Debug.LogError("BuildMainPanelController 找不到 CastleProgression。", this);
            }
            if (_mainCastle == null)
            {
                Debug.LogError("BuildMainPanelController 找不到 MainCastle。", this);
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_router != null) _router.RecruitRequested -= OnRecruitRequested;
            if (_inventory != null)
            {
                _inventory.Changed -= OnResourceChanged;
            }
            if (_progression != null)
            {
                _progression.LevelChanged -= OnLevelChanged;
            }
            if (_mainCastle != null)
            {
                _mainCastle.Clicked -= OnMainCastleClicked;
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(ClosePanel);
            }
            if (upgradeButton != null)
            {
                upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
            }
            if (technologyButton != null)
            {
                technologyButton.onClick.RemoveListener(OnTechnologyClicked);
            }
        }

        private void OnRecruitRequested(UnitRecruitment recruitment)
        {
            if (recruitPanel == null) return;
            ClosePanel();
            recruitPanel.Open(recruitment);
        }

        private void OnMainCastleClicked(MainCastle castle)
        {
            if (_unitSelection != null)
            {
                _unitSelection.Clear();
            }

            OpenPanel();
        }

        private void OpenPanel()
        {
            if (panelRoot == null)
            {
                return;
            }

            panelRoot.SetActive(true);
            RefreshAll();
        }

        private void ClosePanel()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnResourceChanged(ResourceType type, int amount)
        {
            if (panelRoot != null && panelRoot.activeSelf)
            {
                RefreshResourceRequirements();
                RefreshButtons();
            }
        }

        private void OnLevelChanged(int previousLevel, int currentLevel)
        {
            if (panelRoot != null && panelRoot.activeSelf)
            {
                RefreshAll();
            }
        }

        private void OnUpgradeClicked()
        {
            if (_progression == null)
            {
                return;
            }

            ToastPanel.Show(_progression.TryUpgrade(_inventory)
                ? $"主堡已升至{_progression.CurrentLevel}级" : UpgradeHint());
        }

        private string UpgradeHint()
        {
            return _progression != null && _progression.IsMaxLevel ? "主堡已满级" : "资源不足";
        }

        private void OnTechnologyClicked()
        {
            if (_progression == null || !_progression.IsMaxLevel)
            {
                return;
            }

            if (technologyPanel != null && technologyPanel.Open(OpenPanel))
            {
                ClosePanel();
            }
        }

        private void RefreshAll()
        {
            if (_progression == null)
            {
                return;
            }

            SetText(buildNameText, "主堡");
            SetText(castleLevelText, $"Lv.{_progression.CurrentLevel}");
            SetText(buildDescriptionText, CastleDescription);
            RefreshBuffDescription();
            RefreshResourceRequirements();
            RefreshButtons();
        }

        private void RefreshBuffDescription()
        {
            if (_progression == null || buffDescriptionText == null)
            {
                return;
            }

            SetText(
                buffDescriptionText,
                $"当前士兵增益：攻击力 +{_progression.AttackBonusPercent}% / 防御力 +{_progression.DefenseBonusPercent}%");
        }

        private void RefreshResourceRequirements()
        {
            var gold = _inventory != null ? _inventory.Gold : 0;
            var wood = _inventory != null ? _inventory.Wood : 0;
            var meat = _inventory != null ? _inventory.Sheep : 0;

            if (_progression != null && _progression.IsMaxLevel)
            {
                SetText(goldNumText, $"{gold}/--");
                SetText(woodNumText, $"{wood}/--");
                SetText(meatNumText, $"{meat}/--");
                return;
            }

            if (_progression == null)
            {
                SetText(goldNumText, gold.ToString());
                SetText(woodNumText, wood.ToString());
                SetText(meatNumText, meat.ToString());
                return;
            }

            SetText(goldNumText, $"{gold}/{_progression.NextGoldCost}");
            SetText(woodNumText, $"{wood}/{_progression.NextWoodCost}");
            SetText(meatNumText, $"{meat}/{_progression.NextSheepCost}");
        }

        private void RefreshButtons()
        {
            if (_progression == null)
            {
                return;
            }

            var isMaxLevel = _progression.IsMaxLevel;
            var canUpgrade = !isMaxLevel && _progression.CanUpgrade(_inventory);

            SetButtonInteractable(upgradeButton, canUpgrade);
            SetText(upgradeButtonText, isMaxLevel ? "已满级" : $"升至{_progression.CurrentLevel + 1}级");
            SetButtonInteractable(technologyButton, isMaxLevel);
        }

        private void SetButtonInteractable(Button button, bool interactable)
        {
            if (button == null)
            {
                return;
            }

            button.interactable = interactable;
            var colors = button.colors;
            colors.disabledColor = disabledButtonColor;
            button.colors = colors;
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
