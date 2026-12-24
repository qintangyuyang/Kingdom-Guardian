using System;
using UnityEngine;

namespace KingdomGuardian.Navigation
{
    /// <summary>
    /// 单位根节点周围需要保持无阻挡的矩形范围。
    /// 偏移量和尺寸均为世界单位；当前所有兵种的根节点不会旋转。
    /// </summary>
    public readonly struct AgentFootprint : IEquatable<AgentFootprint>
    {
        public float OffsetX { get; }
        public float OffsetY { get; }
        public float Width { get; }
        public float Height { get; }
        public float SceneryClearance { get; }

        public AgentFootprint(float offsetX, float offsetY, float width, float height, float sceneryClearance = 0f)
        {
            OffsetX = offsetX;
            OffsetY = offsetY;
            Width = Mathf.Max(0.01f, width);
            Height = Mathf.Max(0.01f, height);
            SceneryClearance = Mathf.Max(0f, sceneryClearance);
        }

        /// <summary>根据单位根节点上的矩形碰撞体生成寻路所需的占位范围。</summary>
        public static AgentFootprint FromCollider(BoxCollider2D collider, Transform owner, float sceneryClearance = 0f)
        {
            if (collider == null || owner == null)
            {
                throw new ArgumentNullException(collider == null ? nameof(collider) : nameof(owner));
            }

            var scale = owner.lossyScale;
            var scaleX = Mathf.Abs(scale.x);
            var scaleY = Mathf.Abs(scale.y);
            return new AgentFootprint(
                collider.offset.x * scaleX,
                collider.offset.y * scaleY,
                collider.size.x * scaleX,
                collider.size.y * scaleY,
                sceneryClearance);
        }

        public bool Equals(AgentFootprint other)
        {
            return OffsetX.Equals(other.OffsetX)
                && OffsetY.Equals(other.OffsetY)
                && Width.Equals(other.Width)
                && Height.Equals(other.Height)
                && SceneryClearance.Equals(other.SceneryClearance);
        }

        public override bool Equals(object obj)
        {
            return obj is AgentFootprint other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = OffsetX.GetHashCode();
                hash = (hash * 397) ^ OffsetY.GetHashCode();
                hash = (hash * 397) ^ Width.GetHashCode();
                hash = (hash * 397) ^ Height.GetHashCode();
                hash = (hash * 397) ^ SceneryClearance.GetHashCode();
                return hash;
            }
        }
    }
}
