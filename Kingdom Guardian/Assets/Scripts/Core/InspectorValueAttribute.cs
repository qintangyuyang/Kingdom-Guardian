using UnityEngine;

namespace KingdomGuardian.Core
{
    /// <summary>保留原字段名，让标签和输入框共用中文悬停提示。</summary>
    public sealed class InspectorValueAttribute : PropertyAttribute
    {
        public InspectorValueAttribute()
        {
            order = -1; // 包裹 Min 和 Range，保留原有输入限制和滑块。
        }
    }
}
