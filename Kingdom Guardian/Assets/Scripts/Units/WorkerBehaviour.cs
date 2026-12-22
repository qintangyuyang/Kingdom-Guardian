using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>工兵：忽略地面点击，只会移动到被点击的可用资源（金矿、树、羊）并采集。</summary>
    public sealed class WorkerBehaviour : UnitBehaviourBase
    {
        private ResourceNode _gatherTarget;

        public ResourceNode GatherTarget => _gatherTarget;

        public override void Initialize(UnitActor actor)
        {
            base.Initialize(actor);
            Actor.Presenter.ShowIdle();
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            var resource = tap.NearestResource;
            if (resource == null || !resource.IsAvailable || !IsGatherable(resource.Type))
            {
                return false;
            }

            _gatherTarget = resource;
            if (Actor.Movement.IsMoving)
            {
                Actor.Movement.Stop();
            }
            MoveToResource();
            return true;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
            // 有意忽略：工兵永不接受普通的移动命令。
        }

        public override void Tick(float deltaTime)
        {
            if (State == UnitState.MovingToResource)
            {
                TickMovingToResource();
            }
            else if (State == UnitState.Gathering)
            {
                if (!IsTargetAvailable())
                {
                    CancelGather();
                }
            }
        }

        private void MoveToResource()
        {
            if (!IsTargetAvailable())
            {
                CancelGather();
                return;
            }

            var center = (Vector2)_gatherTarget.transform.position;
            var selfPosition = Actor.Movement.Position;
            var awayFromResource = selfPosition - center;
            var distance = awayFromResource.magnitude;
            var desiredDistance = Mathf.Max(0.1f, _gatherTarget.InteractionDistance);
            if (distance <= desiredDistance)
            {
                Actor.Movement.Stop();
                SetState(UnitState.Gathering);
                Actor.Presenter.ShowWorkerGather(_gatherTarget.Type);
                return;
            }

            // 寻路会在资源周围的圆环里选可达站位，避免径向站位恰好落在红色阻挡或资源碰撞体里。
            if (!Actor.Movement.MoveIntoRange(center, desiredDistance, desiredDistance + 0.05f))
            {
                CancelGather();
                return;
            }
            SetState(UnitState.MovingToResource);
            Actor.Presenter.ShowWorkerTravel(_gatherTarget.Type);
        }

        private void TickMovingToResource()
        {
            if (!IsTargetAvailable())
            {
                CancelGather();
                return;
            }

            if (Actor.Movement.IsMoving)
            {
                return;
            }

            var distance = Vector2.Distance(Actor.Movement.Position, _gatherTarget.transform.position);
            if (distance <= _gatherTarget.InteractionDistance + 0.15f)
            {
                Actor.Movement.Stop();
                SetState(UnitState.Gathering);
                Actor.Presenter.ShowWorkerGather(_gatherTarget.Type);
            }
            else
            {
                // 已停在交互距离之外（例如被碰撞体挡住了）。
                CancelGather();
            }
        }

        private bool IsTargetAvailable()
        {
            return _gatherTarget != null && _gatherTarget.IsAvailable && IsGatherable(_gatherTarget.Type);
        }

        private static bool IsGatherable(ResourceType type)
        {
            return type == ResourceType.Gold || type == ResourceType.Wood || type == ResourceType.Sheep;
        }

        private void CancelGather()
        {
            _gatherTarget = null;
            Actor.Movement.Stop();
            SetState(UnitState.Idle);
            Actor.Presenter.ShowIdle();
        }
    }
}
