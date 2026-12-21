using System.Collections.Generic;
using UnityEngine;

namespace KingdomGuardian.Navigation
{
    /// <summary>
    /// 场景共享的寻路入口：首次请求时从当前 Grid 的 Ground、DontMove 图层烘焙一次。
    /// 地图在运行时发生变化后，可调用 Invalidate 让下一次请求重新烘焙。
    /// </summary>
    public static class NavigationService
    {
        private static NavigationMap _map;

        public static NavigationMap Map => _map ?? (_map = NavigationMap.BuildFromScene());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _map = null;
        }

        public static void Invalidate()
        {
            _map = null;
        }

        public static AgentFootprint FootprintFromCollider(BoxCollider2D collider, Transform owner)
        {
            return AgentFootprint.FromCollider(collider, owner);
        }

        public static bool TryFindPath(AgentFootprint footprint, Vector2 start, Vector2 requestedDestination,
            List<Vector2> waypoints, out Vector2 actualDestination,
            float maxGoalSnapDistance = NavigationMap.DefaultGoalSnapDistance,
            float maxStartSnapDistance = NavigationMap.DefaultStartSnapDistance)
        {
            return Map.TryFindPath(footprint, start, requestedDestination, waypoints, out actualDestination,
                maxGoalSnapDistance, maxStartSnapDistance);
        }

        public static bool TryFindPathNearTarget(AgentFootprint footprint, Vector2 start, Vector2 targetCenter,
            float maxTargetDistance, Vector2 preferredPoint, List<Vector2> waypoints, out Vector2 actualDestination,
            float maxStartSnapDistance = NavigationMap.DefaultStartSnapDistance)
        {
            return Map.TryFindPathNearTarget(footprint, start, targetCenter, maxTargetDistance, preferredPoint,
                waypoints, out actualDestination, maxStartSnapDistance);
        }
    }
}
