using KingdomGuardian.Gameplay;
using UnityEditor;
using UnityEngine;

namespace KingdomGuardian.Editor
{
    [CustomEditor(typeof(EnemyWaveSpawner))]
    public sealed class EnemyWaveSpawnerEditor : UnityEditor.Editor
    {
        private bool _showPrefabs;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("spawnArea"), new GUIContent("出生区域"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("enemyParent"), new GUIContent("敌兵父节点"));

            var warrior = serializedObject.FindProperty("warriorPrefab");
            var lancer = serializedObject.FindProperty("lancerPrefab");
            var archer = serializedObject.FindProperty("archerPrefab");
            _showPrefabs = EditorGUILayout.Foldout(_showPrefabs, "兵种预制体", true);
            if (_showPrefabs)
            {
                EditorGUILayout.PropertyField(warrior, new GUIContent("战士"));
                EditorGUILayout.PropertyField(lancer, new GUIContent("枪兵"));
                EditorGUILayout.PropertyField(archer, new GUIContent("弓箭手"));
            }
            if (!warrior.objectReferenceValue || !lancer.objectReferenceValue || !archer.objectReferenceValue)
            {
                EditorGUILayout.HelpBox("请展开兵种预制体，补齐红方兵种引用。", MessageType.Warning);
            }

            var waves = serializedObject.FindProperty("waves");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"波次编排  ·  共 {waves.arraySize} 波", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("按从上到下的顺序出兵。同一波可以添加多组，生命值按每名敌兵计算。出生格不足时自动排队。配置用完后，每次增援都重复最后一波的阵容和生命值。", MessageType.Info);
            for (int i = 0; i < waves.arraySize; i++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    DrawWave(waves, i);
                }
            }

            if (GUILayout.Button("＋ 添加一波", GUILayout.Height(25f)))
            {
                int index = waves.arraySize++;
                var wave = waves.GetArrayElementAtIndex(index);
                wave.isExpanded = true;
                var groups = wave.FindPropertyRelative("groups");
                groups.ClearArray();
                AddGroup(groups);
            }
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawWave(SerializedProperty waves, int index)
        {
            var wave = waves.GetArrayElementAtIndex(index);
            var groups = wave.FindPropertyRelative("groups");
            long total = 0;
            for (int i = 0; i < groups.arraySize; i++)
            {
                total += groups.GetArrayElementAtIndex(i).FindPropertyRelative("count").intValue;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                wave.isExpanded = EditorGUILayout.Foldout(wave.isExpanded, $"第 {index + 1} 波  ·  {total} 名", true);
                using (new EditorGUI.DisabledScope(index == 0))
                {
                    if (GUILayout.Button("↑", GUILayout.Width(24))) Move(waves, index, index - 1);
                }
                using (new EditorGUI.DisabledScope(index + 1 == waves.arraySize))
                {
                    if (GUILayout.Button("↓", GUILayout.Width(24))) Move(waves, index, index + 1);
                }
                if (GUILayout.Button("删除", GUILayout.Width(42)))
                {
                    waves.DeleteArrayElementAtIndex(index);
                    ApplyAndExit();
                }
            }

            if (!wave.isExpanded) return;
            if (groups.arraySize == 0)
            {
                EditorGUILayout.HelpBox("本波没有敌兵，仍会进行倒计时。", MessageType.Warning);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("兵种", GUILayout.ExpandWidth(true));
                    GUILayout.Label("数量", GUILayout.Width(48));
                    GUILayout.Label("每名生命值", GUILayout.Width(74));
                    GUILayout.Space(26);
                }
            }

            for (int i = 0; i < groups.arraySize; i++)
            {
                var group = groups.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(group.FindPropertyRelative("type"), GUIContent.none);
                    EditorGUILayout.PropertyField(group.FindPropertyRelative("count"), GUIContent.none, GUILayout.Width(48));
                    EditorGUILayout.PropertyField(group.FindPropertyRelative("health"), GUIContent.none, GUILayout.Width(74));
                    if (GUILayout.Button("−", GUILayout.Width(24)))
                    {
                        groups.DeleteArrayElementAtIndex(i);
                        ApplyAndExit();
                    }
                }
            }
            if (GUILayout.Button("＋ 添加兵种")) AddGroup(groups);
        }

        private void AddGroup(SerializedProperty groups)
        {
            int index = groups.arraySize++;
            var group = groups.GetArrayElementAtIndex(index);
            group.FindPropertyRelative("type").enumValueIndex = 0;
            group.FindPropertyRelative("count").intValue = 1;
            group.FindPropertyRelative("health").intValue = 100;
            ApplyAndExit();
        }

        private void Move(SerializedProperty waves, int from, int to)
        {
            waves.MoveArrayElement(from, to);
            ApplyAndExit();
        }

        private void ApplyAndExit()
        {
            serializedObject.ApplyModifiedProperties();
            GUIUtility.ExitGUI();
        }
    }
}
