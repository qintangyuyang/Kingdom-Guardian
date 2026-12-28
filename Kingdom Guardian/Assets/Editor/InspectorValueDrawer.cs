using KingdomGuardian.Core;
using UnityEditor;
using UnityEngine;

namespace KingdomGuardian.Editor
{
    [CustomPropertyDrawer(typeof(InspectorValueAttribute))]
    public sealed class InspectorValueDrawer : PropertyDrawer
    {
        private GUIContent _hint;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.PropertyField(position, property, label, true);

            // 只在绘制时覆盖提示，不截获点击、拖动和键盘输入。
            if (Event.current.type != EventType.Repaint || !position.Contains(Event.current.mousePosition)) return;
            EditorGUI.DrawRect(position, new Color(0.32f, 0.65f, 1f, 0.12f));
            _hint ??= new GUIContent(string.Empty, property.tooltip);
            GUI.Label(position, _hint, GUIStyle.none);
        }
    }
}
