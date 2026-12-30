using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingdomGuardian.UI
{
    /// <summary>目录和正文共用同一组分类。各页图文保留在场景里的预制体实例上。</summary>
    [DisallowMultipleComponent]
    public sealed class HelpPanelController : MonoBehaviour
    {
        [Serializable]
        private sealed class Section
        {
            public string title;
            [TextArea] public string tip;
            public Button button;
            public TMP_Text label;
            public GameObject marker;
            public GameObject page;
        }

        [Header("帮助面板")]
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private TMP_Text pageText;

        [Header("目录文字")]
        [SerializeField] private Color normalColor = new Color32(255, 241, 205, 255);
        [SerializeField] private Color selectedColor = new Color32(255, 219, 126, 255);

        [Header("分类与页面")]
        [SerializeField] private Section[] sections;

        private void Awake()
        {
            closeButton.onClick.AddListener(Close);
            for (var i = 0; i < sections.Length; i++)
            {
                var index = i;
                sections[i].button.onClick.AddListener(() => ShowSection(index));
            }
        }

        private void OnEnable()
        {
            GamePause.Pause(this);
            ShowSection(0);
        }

        private void OnDisable() => GamePause.Resume(this);

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void ShowSection(int index)
        {
            for (var i = 0; i < sections.Length; i++)
            {
                var section = sections[i];
                var selected = i == index;
                section.page.SetActive(selected);
                section.button.targetGraphic.enabled = selected;
                section.marker.SetActive(selected);
                section.label.color = selected ? selectedColor : normalColor;
            }

            titleText.text = sections[index].title;
            tipText.text = sections[index].tip;
            pageText.text = $"{index + 1:00} / {sections.Length:00}";
        }

        private void Close() => gameObject.SetActive(false);
    }
}
