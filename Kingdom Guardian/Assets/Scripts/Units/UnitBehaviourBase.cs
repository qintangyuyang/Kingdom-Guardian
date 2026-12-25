using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 单位指令处理的基类。每个单位只挂载一个具体行为组件。
    /// </summary>
    public abstract class UnitBehaviourBase : MonoBehaviour
    {
        public UnitActor Actor { get; private set; }
        public UnitState State { get; protected set; } = UnitState.Idle;
        public bool IsInitialized { get; private set; }

        public virtual void Initialize(UnitActor actor)
        {
            Actor = actor;
            State = UnitState.Idle;
            IsInitialized = true;
        }

        /// <summary>
        /// 尝试接管一次特殊点击（治疗兵点中受伤友军、工兵点中资源）。
        /// 只有该行为把点击当作命令处理时才返回 true。
        /// </summary>
        public abstract bool TryHandleTap(in WorldTap tap);

        /// <summary>当没有行为接管点击且没有选中其他友军时调用。</summary>
        public abstract void HandleDefaultTap(in WorldTap tap);

        public abstract void Tick(float deltaTime);

        protected virtual void Update()
        {
            if (Time.timeScale == 0f || !IsInitialized || Actor == null || !Actor.IsAlive)
            {
                return;
            }

            Tick(Time.deltaTime);
        }

        protected void SetState(UnitState newState)
        {
            State = newState;
        }
    }
}
