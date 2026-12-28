using KingdomGuardian.Gameplay;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>治疗兵：移动到被点击区域内最近的可治疗友军身边并治疗。</summary>
    public sealed class HealerBehaviour : UnitBehaviourBase
    {
        [SerializeField, Min(0.1f)] private float healRange = 1.1f;
        [SerializeField, Min(0.1f)] private float healStopDistance = 0.9f;
        [SerializeField, Min(0.01f)] private float healPerSecond = 10f;
        [SerializeField, Min(0f)] private float targetMoveRepathThreshold = 0.05f;

        private UnitActor _healTarget;
        private Vector2 _approachTargetPosition;

        public UnitActor HealTarget => _healTarget;
        public float HealRange => healRange;
        public float HealStopDistance => healStopDistance;
        public float HealPerSecond
        {
            get
            {
                var technology = TechnologyProgression.Instance;
                var owner = Actor != null ? Actor : GetComponent<UnitActor>();
                return owner.Faction == UnitFaction.Player && technology != null
                    ? healPerSecond + technology.HealBonus : healPerSecond;
            }
        }

        private void OnValidate()
        {
            healStopDistance = Mathf.Max(0.1f, healStopDistance);
            healRange = Mathf.Max(healStopDistance, healRange);
            healPerSecond = Mathf.Max(0.01f, healPerSecond);
            targetMoveRepathThreshold = Mathf.Max(0f, targetMoveRepathThreshold);
        }

        public override void Initialize(UnitActor actor)
        {
            base.Initialize(actor);
            Actor.Presenter.ShowIdle();
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            UnitActor bestTarget = null;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < tap.Units.Count; i++)
            {
                var candidate = tap.Units[i];
                if (!IsPotentialTarget(candidate))
                {
                    continue;
                }

                var delta = (Vector2)candidate.transform.position - tap.WorldPoint;
                var distance = delta.sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestTarget = candidate;
                }
            }

            if (bestTarget == null)
            {
                return false;
            }

            BeginHealOrder(bestTarget);
            return true;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
            _healTarget = null;
            if (Actor.Movement.MoveTo(tap.WorldPoint) && Actor.Movement.IsMoving)
            {
                SetState(UnitState.Moving);
                Actor.Presenter.ShowRun();
            }
            else
            {
                SetState(UnitState.Idle);
                Actor.Presenter.ShowIdle();
            }
        }

        public override void Tick(float deltaTime)
        {
            switch (State)
            {
                case UnitState.Moving:
                    if (!Actor.Movement.IsMoving)
                    {
                        SetState(UnitState.Idle);
                        Actor.Presenter.ShowIdle();
                    }
                    break;

                case UnitState.ApproachingHealTarget:
                    TickApproach();
                    break;

                case UnitState.Healing:
                    TickHealing(deltaTime);
                    break;
            }
        }

        private bool IsPotentialTarget(UnitActor candidate)
        {
            return candidate != null
                && candidate != Actor
                && candidate.Faction == Actor.Faction
                && candidate.IsAlive
                && !candidate.IsSpawning
                && candidate.Health != null
                && !candidate.Health.IsFull;
        }

        private void BeginHealOrder(UnitActor target)
        {
            _healTarget = target;
            if (DistanceToTarget() <= healRange)
            {
                EnterHealing();
            }
            else
            {
                ApproachTarget();
            }
        }

        private void ApproachTarget()
        {
            if (!IsPotentialTarget(_healTarget))
            {
                CancelHeal();
                return;
            }

            var targetPosition = (Vector2)_healTarget.transform.position;
            var selfPosition = Actor.Movement.Position;
            var distance = Vector2.Distance(selfPosition, targetPosition);
            if (distance <= healRange)
            {
                EnterHealing();
                return;
            }

            _approachTargetPosition = targetPosition;
            // 在治疗范围内选择最近的可站立站位，避免目标贴墙时径向量出的治疗点不可走。
            var maxStandDistance = Mathf.Max(0.1f, healRange - 0.05f);
            if (!Actor.Movement.MoveIntoRange(targetPosition, healStopDistance, maxStandDistance))
            {
                CancelHeal();
                return;
            }
            SetState(UnitState.ApproachingHealTarget);
            Actor.Presenter.ShowRun();
        }

        private void EnterHealing()
        {
            if (!IsPotentialTarget(_healTarget))
            {
                CancelHeal();
                return;
            }

            Actor.Movement.Stop();
            SetState(UnitState.Healing);
            Actor.Presenter.ShowHeal();
        }

        private void TickApproach()
        {
            if (!IsPotentialTarget(_healTarget))
            {
                CancelHeal();
                return;
            }

            var targetPosition = (Vector2)_healTarget.transform.position;
            if (DistanceToTarget() <= healRange)
            {
                EnterHealing();
                return;
            }

            if ((targetPosition - _approachTargetPosition).sqrMagnitude > targetMoveRepathThreshold * targetMoveRepathThreshold)
            {
                ApproachTarget();
                return;
            }

            if (!Actor.Movement.IsMoving)
            {
                // 已停在治疗距离之外（例如被碰撞体挡住了）。
                CancelHeal();
            }
        }

        private void TickHealing(float deltaTime)
        {
            if (!IsPotentialTarget(_healTarget))
            {
                CancelHeal();
                return;
            }

            if (DistanceToTarget() > healRange)
            {
                ApproachTarget();
                return;
            }

            _healTarget.Health.Heal(HealPerSecond * deltaTime);
            if (_healTarget == null || !_healTarget.IsAlive || _healTarget.Health.IsFull)
            {
                CancelHeal();
            }
        }

        private float DistanceToTarget()
        {
            return _healTarget == null
                ? float.PositiveInfinity
                : Vector2.Distance(Actor.Movement.Position, _healTarget.transform.position);
        }

        private void CancelHeal()
        {
            _healTarget = null;
            Actor.Movement.Stop();
            SetState(UnitState.Idle);
            Actor.Presenter.ShowIdle();
        }
    }
}
