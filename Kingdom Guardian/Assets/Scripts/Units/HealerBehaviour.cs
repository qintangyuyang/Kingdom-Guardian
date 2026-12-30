using System.Collections.Generic;
using KingdomGuardian.Gameplay;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>原地自动治疗一名受伤友军。只有玩家指定目标时才会主动走近。</summary>
    public sealed class HealerBehaviour : UnitBehaviourBase
    {
        [SerializeField, Min(0f)] private float targetMoveRepathThreshold = 0.05f;

        private readonly List<Collider2D> _hits = new List<Collider2D>();
        private Vector2 _approachTargetPosition;
        private float _nextScan;

        public UnitActor HealTarget { get; private set; }

        // 招募界面在预制体上读取数值，与场上的治疗兵共用同一套配置。
        public float HealRange => HealingSettings.Instance != null
            ? HealingSettings.Instance.HealRange : HealingSettings.DefaultRange;
        public float HealPerSecond
        {
            get
            {
                var settings = HealingSettings.Instance;
                var amount = settings != null ? settings.HealPerSecond : HealingSettings.DefaultHealPerSecond;
                var technology = TechnologyProgression.Instance;
                var owner = Actor != null ? Actor : GetComponent<UnitActor>();
                return owner.Faction == UnitFaction.Player && technology != null
                    ? amount + technology.HealBonus : amount;
            }
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            if (Actor.Faction != UnitFaction.Player) return false;
            UnitActor bestTarget = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var candidate in tap.Units)
            {
                if (!CanHeal(candidate)) continue;
                var distance = (candidate.Movement.Position - tap.WorldPoint).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestTarget = candidate;
                bestDistance = distance;
            }

            if (bestTarget == null) return false;
            if (bestTarget == HealTarget) return true;

            ReleaseTarget();
            HealTarget = bestTarget;
            if (InRange(HealTarget)) EnterHealing();
            else ApproachTarget();
            return true;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
            ReleaseTarget();
            if (Actor.Movement.MoveTo(tap.WorldPoint) && Actor.Movement.IsMoving)
            {
                SetState(UnitState.Moving);
                Actor.Presenter.ShowRun();
            }
            else
            {
                EnterIdle();
            }
        }

        public override void Tick(float deltaTime)
        {
            if (Actor.Faction != UnitFaction.Player) return;

            if (State == UnitState.Moving)
            {
                if (Actor.Movement.IsMoving) return;
                EnterIdle();
            }

            if (State == UnitState.ApproachingHealTarget) TickApproach();
            if (State == UnitState.Healing && (!CanHeal(HealTarget) || !InRange(HealTarget)))
            {
                // 开始治疗后即使是手动指定的目标，离开范围也不追赶。
                EnterIdle();
            }

            if (State == UnitState.Idle) TryAutoHeal();
            if (State != UnitState.Healing) return;

            Actor.Movement.FaceTowards(HealTarget.Movement.Position);
            HealTarget.Health.Heal(HealPerSecond * deltaTime);
            if (HealTarget.Health.IsFull) EnterIdle();
        }

        private bool CanHeal(UnitActor candidate)
        {
            return candidate != null && candidate != Actor && candidate.isActiveAndEnabled
                && candidate.Faction == Actor.Faction && candidate.IsAlive && !candidate.IsSpawning
                && !candidate.Health.IsFull
                && (candidate.ActiveHealer == null || candidate.ActiveHealer == this);
        }

        private bool InRange(UnitActor target)
        {
            var range = HealRange;
            return (target.Movement.Position - Actor.Movement.Position).sqrMagnitude <= range * range;
        }

        private void TryAutoHeal()
        {
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + 0.1f;

            // 碰撞体位于脚部，先扩大半格搜索，再按单位中心精确判断治疗半径。
            var center = Actor.Movement.Position;
            var range = HealRange;
            Physics2D.OverlapCircle(center, range + 0.5f, new ContactFilter2D(), _hits);
            UnitActor best = null;
            var lowestRatio = float.PositiveInfinity;
            var nearest = float.PositiveInfinity;
            foreach (var hit in _hits)
            {
                if (!hit.TryGetComponent<UnitActor>(out var candidate) || !CanHeal(candidate)) continue;
                var distance = (candidate.Movement.Position - center).sqrMagnitude;
                if (distance > range * range) continue;
                var ratio = candidate.Health.CurrentHealth / candidate.Health.MaxHealth;
                if (ratio > lowestRatio || (ratio == lowestRatio && distance >= nearest)) continue;
                best = candidate;
                lowestRatio = ratio;
                nearest = distance;
            }

            if (best == null) return;
            HealTarget = best;
            EnterHealing();
        }

        private void ApproachTarget()
        {
            _approachTargetPosition = HealTarget.Movement.Position;
            // 给寻路终点的到达误差预留空间，入圈就停。
            var stopRange = Mathf.Max(0.05f, HealRange - Actor.Movement.ArriveDistance);
            if (!Actor.Movement.MoveIntoRange(_approachTargetPosition, stopRange, stopRange))
            {
                EnterIdle();
                return;
            }
            SetState(UnitState.ApproachingHealTarget);
            Actor.Presenter.ShowRun();
        }

        private void TickApproach()
        {
            if (!CanHeal(HealTarget))
            {
                EnterIdle();
                return;
            }
            if (InRange(HealTarget))
            {
                EnterHealing();
                return;
            }

            var offset = HealTarget.Movement.Position - _approachTargetPosition;
            if (offset.sqrMagnitude > targetMoveRepathThreshold * targetMoveRepathThreshold)
                ApproachTarget();
            else if (!Actor.Movement.IsMoving)
                EnterIdle();
        }

        private void EnterHealing()
        {
            Actor.Movement.Stop();
            HealTarget.ActiveHealer = this;
            SetState(UnitState.Healing);
            Actor.Movement.FaceTowards(HealTarget.Movement.Position);
            Actor.Presenter.ShowHeal();
            var settings = HealingSettings.Instance;
            if (settings != null) HealTarget.Presenter.ShowHealEffect(settings.HealEffectPrefab);
        }

        private void ReleaseTarget()
        {
            if (HealTarget != null && HealTarget.ActiveHealer == this)
            {
                HealTarget.ActiveHealer = null;
                HealTarget.Presenter.HideHealEffect();
            }
            HealTarget = null;
        }

        private void EnterIdle()
        {
            ReleaseTarget();
            Actor.Movement.Stop();
            SetState(UnitState.Idle);
            Actor.Presenter.ShowIdle();
            _nextScan = 0f;
        }

        private void OnDisable()
        {
            ReleaseTarget();
            SetState(UnitState.Idle);
        }
    }
}
