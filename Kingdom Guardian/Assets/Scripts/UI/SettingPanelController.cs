using KingdomGuardian.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    [DisallowMultipleComponent]
    public sealed class SettingPanelController : MonoBehaviour
    {
        [Header("声音设置")]
        [SerializeField] private Slider musicVolume, soundVolume;
        [SerializeField] private TMP_Text musicPercent, soundPercent;

        [Header("战斗显示")]
        [SerializeField] private Toggle hitFlash, damageNumbers;

        [Header("按钮")]
        [SerializeField] private Button closeButton, defaultButton, saveButton;

        private float _previousSpeed;

        private void Awake()
        {
            BindVolume(musicVolume, musicPercent);
            BindVolume(soundVolume, soundPercent);
            BindSwitch(hitFlash);
            BindSwitch(damageNumbers);
            closeButton.onClick.AddListener(Close);
            defaultButton.onClick.AddListener(() =>
            {
                Display(GameSettings.Defaults);
                ToastPanel.Show("已恢复默认，保存后生效");
            });
            saveButton.onClick.AddListener(Save);
        }

        private void OnEnable()
        {
            _previousSpeed = Time.timeScale;
            Time.timeScale = 0f;
            Display(GameSettings.Current);
        }

        private void OnDisable()
        {
            Time.timeScale = _previousSpeed;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private static void BindVolume(Slider slider, TMP_Text label)
        {
            void Refresh(float value) => label.SetText("{0}%", value);
            slider.onValueChanged.AddListener(Refresh);
            Refresh(slider.value);
        }

        private static void BindSwitch(Toggle toggle)
        {
            var on = toggle.transform.Find("OnState").gameObject;
            var off = toggle.transform.Find("OffState").gameObject;
            void Refresh(bool enabled)
            {
                on.SetActive(enabled);
                off.SetActive(!enabled);
            }
            toggle.onValueChanged.AddListener(Refresh);
            Refresh(toggle.isOn);
        }

        // 控件保存本次编辑的草稿，关闭后再次打开会重新读取已保存值。
        private void Display(GameSettings settings)
        {
            musicVolume.value = settings.MusicVolume;
            soundVolume.value = settings.SoundVolume;
            hitFlash.isOn = settings.HitFlash;
            damageNumbers.isOn = settings.DamageNumbers;
        }

        private void Save()
        {
            new GameSettings(Mathf.RoundToInt(musicVolume.value), Mathf.RoundToInt(soundVolume.value),
                hitFlash.isOn, damageNumbers.isOn).Save();
            Close();
            ToastPanel.Show("设置已保存");
        }

        private void Close() => gameObject.SetActive(false);
    }
}
