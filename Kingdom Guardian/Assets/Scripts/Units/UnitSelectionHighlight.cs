using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 选中反馈：只控制脚部选中 Cursor 的显示和循环动画，不修改士兵外观。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitSelectionHighlight : MonoBehaviour
    {
        [Header("选中光标")]
        [SerializeField] private GameObject selectionCursor;
        [SerializeField] private Animator selectionCursorAnimator;
        [SerializeField] private string selectionCursorStateName = "Cursor_04_ContractExpand";

        private bool _isSelected;

        private void Awake()
        {
            EnsureReferences();
            if (selectionCursor != null)
            {
                selectionCursor.SetActive(false);
            }
        }

        private void EnsureReferences()
        {
            if (selectionCursor == null)
            {
                var cursorTransform = transform.Find("SelectionCursorCanvas/SelectionCursor");
                if (cursorTransform != null)
                {
                    selectionCursor = cursorTransform.gameObject;
                }
            }
            if (selectionCursorAnimator == null && selectionCursor != null)
            {
                selectionCursorAnimator = selectionCursor.GetComponent<Animator>();
            }
        }

        public void SetSelected(bool selected)
        {
            EnsureReferences();
            if (_isSelected == selected)
            {
                return;
            }

            _isSelected = selected;
            if (selectionCursor != null)
            {
                selectionCursor.SetActive(selected);
                if (selected
                    && selectionCursorAnimator != null
                    && !string.IsNullOrEmpty(selectionCursorStateName))
                {
                    selectionCursorAnimator.Play(
                        Animator.StringToHash(selectionCursorStateName),
                        0,
                        0f);
                }
            }
        }

        private void OnDisable()
        {
            SetSelected(false);
        }
    }
}
