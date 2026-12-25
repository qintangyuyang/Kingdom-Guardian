using System;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    // 只提供已接入进军和攻击行为的兵种。
    internal enum WaveEnemyType
    {
        [InspectorName("战士")] Warrior = 0,
        [InspectorName("枪兵")] Lancer = 1,
        [InspectorName("弓箭手")] Archer = 2,
    }

    [Serializable]
    internal sealed class EnemyGroup
    {
        public WaveEnemyType type;
        [Min(1)] public int count = 1;
        [Min(1)] public int health = 100;
    }

    [Serializable]
    internal sealed class EnemyWave
    {
        public EnemyGroup[] groups = { new EnemyGroup() };
    }
}
