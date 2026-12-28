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
            EditorGUILayout.PropertyField(serializedObject.FindProperty("spawnArea"), new GUIContent("Spawn Area", "在该图层的可用格子内随机生成敌兵。"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("enemyParent"), new GUIContent("Enemy Parent", "生成的敌兵归入该物体。"));

            var warrior = serializedObject.FindProperty("warriorPrefab");
            var lancer = serializedObject.FindProperty("lancerPrefab");
            var archer = serializedObject.FindProperty("archerPrefab");
            _showPrefabs = EditorGUILayout.Foldout(_showPrefabs, new GUIContent("Unit Prefabs", "配置敌方各兵种的预制体。"), true);
            if (_showPrefabs)
            {
                EditorGUILayout.PropertyField(warrior, new GUIContent("Warrior", "敌方战士预制体。"));
                EditorGUILayout.PropertyField(lancer, new GUIContent("Lancer", "敌方枪兵预制体。"));
                EditorGUILayout.PropertyField(archer, new GUIContent("Archer", "敌方弓箭手预制体。"));
            }
            if (!warrior.objectReferenceValue || !lancer.objectReferenceValue || !archer.objectReferenceValue)
            {
                EditorGUILayout.HelpBox("Assign the missing enemy prefabs under Unit Prefabs.", MessageType.Warning);
            }

            var waves = serializedObject.FindProperty("waves");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(new GUIContent($"波次编排  ·  共 {waves.arraySize} 波",
                "从上到下出兵，每波可以添加多组。出生格不足时自动排队，配置用完后重复最后一波的阵容和生命值。"), EditorStyles.boldLabel);
            for (int i = 0; i < waves.arraySize; i++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    DrawWave(waves, i);
                }
            }

            if (GUILayout.Button(new GUIContent("+ Add Wave", "在末尾添加一波敌兵。"), GUILayout.Height(25f)))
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
                wave.isExpanded = EditorGUILayout.Foldout(wave.isExpanded,
                    new GUIContent($"Wave {index + 1} ({total})", $"第 {index + 1} 波，共 {total} 名敌兵。"), true);
                using (new EditorGUI.DisabledScope(index == 0))
                {
                    if (GUILayout.Button(new GUIContent("↑", "将本波提前一波。"), GUILayout.Width(24))) Move(waves, index, index - 1);
                }
                using (new EditorGUI.DisabledScope(index + 1 == waves.arraySize))
                {
                    if (GUILayout.Button(new GUIContent("↓", "将本波推后一波。"), GUILayout.Width(24))) Move(waves, index, index + 1);
                }
                if (GUILayout.Button(new GUIContent("Delete", "删除本波及其所有兵种配置。"), GUILayout.Width(52)))
                {
                    waves.DeleteArrayElementAtIndex(index);
                    ApplyAndExit();
                }
            }

            if (!wave.isExpanded) return;
            if (groups.arraySize == 0)
            {
                EditorGUILayout.HelpBox("This wave has no units. Its timer will still run.", MessageType.Warning);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(new GUIContent("Unit Type", "本组生成的敌方兵种。"), GUILayout.ExpandWidth(true));
                    GUILayout.Label(new GUIContent("Count", "本组出兵数量。"), GUILayout.Width(48));
                    GUILayout.Label(new GUIContent("HP per Unit", "每名敌兵的初始和最大生命值。"), GUILayout.Width(74));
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
                    if (GUILayout.Button(new GUIContent("−", "删除本组敌兵。"), GUILayout.Width(24)))
                    {
                        groups.DeleteArrayElementAtIndex(i);
                        ApplyAndExit();
                    }
                }
            }
            if (GUILayout.Button(new GUIContent("+ Add Group", "在本波中添加一组敌兵。"))) AddGroup(groups);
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
