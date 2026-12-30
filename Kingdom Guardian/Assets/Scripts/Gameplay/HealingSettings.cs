using KingdomGuardian.Core;
using UnityEngine;

namespace KingdomGuardian.Gameplay
{
    /// <summary>我方治疗兵和招募预览共用的基础数值与特效。</summary>
    [DisallowMultipleComponent]
    public sealed class HealingSettings : MonoBehaviour
    {
        public const float DefaultRange = 3f;
        public const float DefaultHealPerSecond = 5f;

        [Header("治疗兵")]
        [SerializeField, InspectorValue, Min(0.1f), Tooltip("以治疗兵为中心的治疗半径，单位为地图格。受伤友军离开范围后立即停止治疗。")]
        private float healRange = DefaultRange;
        [SerializeField, InspectorValue, Min(0.01f), Tooltip("每个游戏秒为一名友军恢复的基础生命值，战地医术的加成另计。")]
        private float healPerSecond = DefaultHealPerSecond;
        [SerializeField, Tooltip("在受治疗友军脚下循环播放的特效预制体。")]
        private GameObject healEffectPrefab;

        public static HealingSettings Instance { get; private set; }
        public float HealRange => healRange;
        public float HealPerSecond => healPerSecond;
        public GameObject HealEffectPrefab => healEffectPrefab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
