using System;
using KingdomGuardian.Core;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    // 只提供已接入进军和攻击行为的兵种。
    internal enum WaveEnemyType
    {
        Warrior = 0,
        Lancer = 1,
        Archer = 2,
    }

    [Serializable]
    internal sealed class EnemyGroup
    {
        [InspectorValue, Tooltip("本组生成的红方兵种。同一波可以添加多组兵种。")]
        public WaveEnemyType type;
        [InspectorValue, Min(1), Tooltip("本组要生成的敌兵总数。出生格不足时，剩余敌兵会排队补出。")]
        public int count = 1;
        [InspectorValue, Min(1), Tooltip("本组每名敌兵的初始和最大生命值。此数值独立于预制体的默认血量。")]
        public int health = 100;
    }

    [Serializable]
    internal sealed class EnemyWave
    {
        public EnemyGroup[] groups = { new EnemyGroup() };
    }
}
