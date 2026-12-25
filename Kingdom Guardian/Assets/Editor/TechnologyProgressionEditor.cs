using KingdomGuardian.Gameplay;
using UnityEditor;
using UnityEngine;

namespace KingdomGuardian.Editor
{
    [CustomEditor(typeof(TechnologyProgression))]
    public sealed class TechnologyProgressionEditor : UnityEditor.Editor
    {
        private static readonly string[] Branches = { "发展", "远程", "军备" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var nodes = serializedObject.FindProperty("nodes");
            // 位置对应固定的效果与场景槽位，禁止增删或拖动数组导致错位。
            for (var i = 0; i < TechnologyProgression.Count; i++)
            {
                if (i % 3 == 0)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField(Branches[i / 3], EditorStyles.boldLabel);
                }
                var node = nodes.GetArrayElementAtIndex(i);
                var title = node.FindPropertyRelative("title").stringValue;
                var label = $"{i / 3 + 1}-{i % 3 + 1}   {title}";
                EditorGUILayout.PropertyField(node, new GUIContent(label), true);

                var parent = node.FindPropertyRelative("prerequisite").intValue;
                if (parent != (int)TechnologyId.Castle && (parent < 0 || parent >= i))
                {
                    EditorGUILayout.HelpBox("前置请选择主堡满级或编号更早的科技，避免循环依赖。", MessageType.Warning);
                }
                if (node.FindPropertyRelative("icon").objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("请为该科技指定图标。", MessageType.Warning);
                }
            }
            DrawPropertiesExcluding(serializedObject, "m_Script", "nodes");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
