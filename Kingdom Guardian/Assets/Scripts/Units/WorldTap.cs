using System.Collections.Generic;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>一次世界点击的解析结果。仅在本次点击处理期间有效。</summary>
    public readonly struct WorldTap
    {
        public Vector2 WorldPoint { get; }
        public UnitActor NearestUnit { get; }
        public ResourceNode NearestResource { get; }
        public IReadOnlyList<UnitActor> Units { get; }

        public WorldTap(Vector2 worldPoint, UnitActor nearestUnit, ResourceNode nearestResource, IReadOnlyList<UnitActor> units)
        {
            WorldPoint = worldPoint;
            NearestUnit = nearestUnit;
            NearestResource = nearestResource;
            Units = units;
        }
    }
}
