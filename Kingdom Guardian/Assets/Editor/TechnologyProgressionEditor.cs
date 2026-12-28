using KingdomGuardian.Gameplay;
using UnityEditor;
using UnityEngine;

namespace KingdomGuardian.Editor
{
    [CustomEditor(typeof(TechnologyProgression))]
    public sealed class TechnologyProgressionEditor : UnityEditor.Editor
    {
        private static readonly GUIContent[] Branches =
        {
            new GUIContent("发展", "发展路线"),
            new GUIContent("远程", "远程路线"),
            new GUIContent("军备", "军备路线")
        };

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
                var label = $"{i / 3 + 1}-{i % 3 + 1}   {ObjectNames.NicifyVariableName(((TechnologyId)i).ToString())}";
                EditorGUILayout.PropertyField(node, new GUIContent(label, $"游戏内科技名称为「{title}」。"), true);

                var parent = node.FindPropertyRelative("prerequisite").intValue;
                if (parent != (int)TechnologyId.Castle && (parent < 0 || parent >= i))
                {
                    EditorGUILayout.HelpBox("Choose Max Castle Level or an earlier technology as the prerequisite.", MessageType.Warning);
                }
                if (node.FindPropertyRelative("icon").objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("Assign an icon to this technology.", MessageType.Warning);
                }
            }
            DrawPropertiesExcluding(serializedObject, "m_Script", "nodes");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
