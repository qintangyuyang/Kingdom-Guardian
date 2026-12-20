using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 轻量的选中反馈：让 Visual 子节点轻微提亮并放大。
    /// 不修改玩法碰撞和根节点 Transform。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitSelectionHighlight : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Color selectedTint = new Color(0.68f, 1f, 0.76f, 1f);
        [SerializeField, Min(1f)] private float selectedScaleMultiplier = 1.08f;

        private Color _baseColor = Color.white;
        private Vector3 _baseScale = Vector3.one;
        private bool _hasCached;
        private bool _isSelected;

        private void Awake()
        {
            EnsureReferences();
            CacheBaseValues();
        }

        private void EnsureReferences()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<SpriteRenderer>(true);
            }
            if (visualRoot == null && targetRenderer != null)
            {
                visualRoot = targetRenderer.transform;
            }
        }

        private void CacheBaseValues()
        {
            if (_hasCached || targetRenderer == null || visualRoot == null)
            {
                return;
            }

            _baseColor = targetRenderer.color;
            _baseScale = visualRoot.localScale;
            _hasCached = true;
        }

        public void SetSelected(bool selected)
        {
            EnsureReferences();
            CacheBaseValues();
            if (_isSelected == selected || targetRenderer == null || visualRoot == null)
            {
                return;
            }

            _isSelected = selected;
            if (selected)
            {
                targetRenderer.color = new Color(
                    _baseColor.r * selectedTint.r,
                    _baseColor.g * selectedTint.g,
                    _baseColor.b * selectedTint.b,
                    _baseColor.a
                );
                visualRoot.localScale = _baseScale * selectedScaleMultiplier;
            }
            else
            {
                targetRenderer.color = _baseColor;
                visualRoot.localScale = _baseScale;
            }
        }

        private void OnDisable()
        {
            SetSelected(false);
        }
    }
}
