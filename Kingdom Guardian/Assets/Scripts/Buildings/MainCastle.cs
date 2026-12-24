using System;
using UnityEngine;

namespace KingdomGuardian.Buildings
{
    /// <summary>
    /// 唯一主堡的场景标识与点击事件入口。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class MainCastle : MonoBehaviour
    {
        public static MainCastle Instance { get; private set; }

        // 在主堡正门外卸货，避免工兵待机时与主堡的点击区域重叠。
        public Vector2 DeliveryPoint
        {
            get
            {
                var bounds = GetComponent<BoxCollider2D>().bounds;
                return new Vector2(bounds.center.x, bounds.min.y - 0.5f);
            }
        }

        public event Action<MainCastle> Clicked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void NotifyClicked()
        {
            Clicked?.Invoke(this);
        }
    }
}
