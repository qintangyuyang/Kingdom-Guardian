using System.Collections.Generic;
using UnityEngine;

namespace KingdomGuardian.UI
{
    /// <summary>手动暂停和各面板可同时生效，最后一个解除暂停时才恢复原倍速。</summary>
    internal static class GamePause
    {
        private static readonly HashSet<MonoBehaviour> Owners = new HashSet<MonoBehaviour>();
        private static float _resumeSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Owners.Clear();

        public static bool IsOnlyOwner(MonoBehaviour owner) => Owners.Count == 1 && Owners.Contains(owner);

        public static void Pause(MonoBehaviour owner)
        {
            if (!Owners.Add(owner) || Owners.Count != 1) return;
            _resumeSpeed = Time.timeScale;
            Time.timeScale = 0f;
        }

        public static void Resume(MonoBehaviour owner)
        {
            if (Owners.Remove(owner) && Owners.Count == 0)
                Time.timeScale = _resumeSpeed;
        }
    }
}
