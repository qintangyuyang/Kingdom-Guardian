using System.Collections.Generic;
using System.Globalization;
using KingdomGuardian.Core;
using KingdomGuardian.Units;
using TMPro;
using UnityEngine;

namespace KingdomGuardian.UI
{
    /// <summary>在主界面下方复用飘字，敌兵死亡后仍可播完最后一次伤害。</summary>
    [DisallowMultipleComponent]
    public sealed class DamageNumberDisplay : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        private const float Duration = 0.75f;

        private sealed class Number
        {
            public TextMeshProUGUI Label;
            public Vector3 WorldPosition;
            public float StartTime;
        }

        private readonly List<Number> _numbers = new List<Number>();
        private Camera _camera;

        private void OnEnable() => UnitActor.EnemyDamaged += Show;

        private void OnDisable()
        {
            UnitActor.EnemyDamaged -= Show;
            foreach (var number in _numbers)
                if (number.Label != null) number.Label.gameObject.SetActive(false);
        }

        private void Show(Vector3 position, float amount)
        {
            if (!GameSettings.Current.DamageNumbers) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            var number = _numbers.Find(n => !n.Label.gameObject.activeSelf) ?? CreateNumber();
            number.WorldPosition = position + Vector3.up * 0.65f;
            number.StartTime = Time.time;
            number.Label.text = "-" + amount.ToString("0.##", CultureInfo.InvariantCulture);
            number.Label.gameObject.SetActive(true);
            UpdateNumber(number);
        }

        private Number CreateNumber()
        {
            var obj = new GameObject("DamageNumber", typeof(RectTransform)) { layer = gameObject.layer };
            obj.transform.SetParent(transform, false);
            obj.transform.SetAsFirstSibling();
            var label = obj.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 32f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(255, 214, 105, 255);
            label.outlineColor = new Color32(72, 26, 28, 255);
            label.outlineWidth = 0.2f;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(220f, 52f);
            var number = new Number { Label = label };
            _numbers.Add(number);
            return number;
        }

        private void LateUpdate()
        {
            foreach (var number in _numbers)
                if (number.Label.gameObject.activeSelf) UpdateNumber(number);
        }

        private void UpdateNumber(Number number)
        {
            var t = (Time.time - number.StartTime) / Duration;
            var label = number.Label;
            if (t >= 1f || _camera == null || !GameSettings.Current.DamageNumbers)
            {
                label.gameObject.SetActive(false);
                return;
            }

            // MainCanvas 使用屏幕空间覆盖模式，拖动地图时按命中点重新投影。
            var screen = _camera.WorldToScreenPoint(number.WorldPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null,
                out var point);
            label.rectTransform.anchoredPosition = point + Vector2.up * (48f * t);
            label.alpha = 1f - Mathf.InverseLerp(0.55f, 1f, t);
        }
    }
}
