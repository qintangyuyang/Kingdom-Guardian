using System.Collections;
using System.Collections.Generic;
using KingdomGuardian.Buildings;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>战士、枪兵和弓箭手共用的手动指令、警戒和战斗逻辑。</summary>
    public sealed class CombatUnitBehaviour : UnitBehaviourBase
    {
        [SerializeField, Min(0f)] private float guardRadius = 5f;
        [SerializeField, Min(0.1f)] private float attackRange = 0.8f;
        [SerializeField, Min(0f)] private float attackDamage = 15f;
        [SerializeField, Min(0.1f)] private float attackInterval = 1f;
        [SerializeField] private Sprite arrowSprite;
        [SerializeField, Min(0.1f)] private float arrowSpeed = 10f;

        private readonly List<Collider2D> _hits = new List<Collider2D>();
        private readonly List<UnitActor> _candidates = new List<UnitActor>();
        private Vector2 _guardPoint;
        private Vector2 _lastTargetPosition;
        private bool _manual;
        private bool _secondSwing;
        private float _nextScan;
        private float _nextRepath;
        private float _nextAttack;
        private float _hitTime = -1f;

        public UnitActor AttackTarget { get; private set; }

        public override bool TryHandleTap(in WorldTap tap)
        {
            if (Actor.Faction != UnitFaction.Player || !CanAttack(tap.NearestUnit)) return false;

            // 点选正在自动攻击的目标，只改变追击范围，不打断当前这次出手。
            if (AttackTarget == tap.NearestUnit)
            {
                _manual = true;
                return true;
            }

            if (!BeginAttack(tap.NearestUnit, true)) EnterIdle();
            return true;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
            MoveTo(tap.WorldPoint, UnitState.Moving);
        }

        public override void Tick(float deltaTime)
        {
            if (State == UnitState.Moving || State == UnitState.ReturningToGuard)
            {
                if (!Actor.Movement.IsMoving) EnterIdle();
                return;
            }

            if (Actor.Faction != UnitFaction.Player) return;
            if (State == UnitState.Idle)
            {
                if (Time.time >= _nextScan)
                {
                    _nextScan = Time.time + 0.2f;
                    ScanForEnemies();
                }
                return;
            }

            if (!CanAttack(AttackTarget) || (!_manual && !InsideGuardArea(AttackTarget)))
            {
                EndAttack();
                return;
            }

            if (!FollowOrAttack()) EndAttack();
        }

        private static bool CanAttack(UnitActor unit)
        {
            return unit != null && unit.isActiveAndEnabled && unit.Faction == UnitFaction.Enemy
                && unit.IsAlive && !unit.IsSpawning;
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (State != UnitState.Pursuing && State != UnitState.ReturningToGuard) return;
            var other = collision.collider;
            var ally = other.TryGetComponent<UnitActor>(out var unit) && unit.Faction == Actor.Faction;
            if (!ally && !other.TryGetComponent<SheepBehaviour>(out _)) return;

            // 狭窄路口可能有多名友军同时前往同一个路径点，只让接触中的这一对临时通过。
            var self = collision.otherCollider;
            if (!Physics2D.GetIgnoreCollision(self, other))
            {
                StartCoroutine(PassMovingObstacle(self, other));
            }
        }

        private IEnumerator PassMovingObstacle(Collider2D self, Collider2D other)
        {
            Physics2D.IgnoreCollision(self, other);
            var step = new WaitForFixedUpdate();
            do
            {
                yield return step;
            }
            while (other != null && other.isActiveAndEnabled && Actor.Movement.IsMoving &&
                   self.Distance(other).distance < 0.05f);

            if (other != null) Physics2D.IgnoreCollision(self, other, false);
        }

        private bool InsideGuardArea(UnitActor unit)
        {
            return (unit.Movement.Position - _guardPoint).sqrMagnitude <= guardRadius * guardRadius;
        }

        private void ScanForEnemies()
        {
            _guardPoint = Actor.Movement.Position;
            // 碰撞体在脚下，先扩大查询半格，再按士兵中心精确判断距离。
            Physics2D.OverlapCircle(_guardPoint, guardRadius + 0.5f, new ContactFilter2D(), _hits);
            _candidates.Clear();
            foreach (var hit in _hits)
            {
                if (hit.TryGetComponent<UnitActor>(out var unit) && CanAttack(unit) && InsideGuardArea(unit))
                {
                    _candidates.Add(unit);
                }
            }

            if (_candidates.Count == 0) return;
            _candidates.Sort(CompareDistance);
            foreach (var unit in _candidates)
            {
                if (BeginAttack(unit, false)) return;
            }
            EnterIdle();
        }

        private int CompareDistance(UnitActor a, UnitActor b)
        {
            return (a.Movement.Position - _guardPoint).sqrMagnitude
                .CompareTo((b.Movement.Position - _guardPoint).sqrMagnitude);
        }

        private bool BeginAttack(UnitActor target, bool manual)
        {
            _manual = manual;
            AttackTarget = target;
            _hitTime = -1f;
            Actor.Movement.Stop();
            Actor.Presenter.ShowIdle();
            return FollowOrAttack();
        }

        private bool FollowOrAttack()
        {
            var position = AttackTarget.Movement.Position;
            var delta = position - Actor.Movement.Position;
            if (delta.sqrMagnitude > attackRange * attackRange)
            {
                // 目标离开射程时取消尚未命中的这次攻击，移动目标按需重新寻路。
                _hitTime = -1f;
                if (Actor.Movement.IsMoving &&
                    (Time.time < _nextRepath || (position - _lastTargetPosition).sqrMagnitude < 0.01f))
                {
                    return true;
                }

                _lastTargetPosition = position;
                _nextRepath = Time.time + 0.2f;
                var stopRange = Mathf.Max(0.05f, attackRange - Actor.Movement.ArriveDistance);
                if (!Actor.Movement.MoveIntoRange(position, stopRange - 0.1f, stopRange)) return false;
                SetState(UnitState.Pursuing);
                Actor.Presenter.ShowRun();
                return true;
            }

            if (Actor.Movement.IsMoving) Actor.Movement.Stop();
            Actor.Movement.FaceTowards(position);
            if (State != UnitState.Attacking)
            {
                SetState(UnitState.Attacking);
                Actor.Presenter.ShowIdle();
            }

            if (_hitTime >= 0f && Time.time >= _hitTime)
            {
                _hitTime = -1f;
                Strike();
                if (!AttackTarget.IsAlive) return false;
            }

            if (Time.time >= _nextAttack)
            {
                Actor.Presenter.ShowAttack(delta, _secondSwing, attackInterval);
                _secondSwing = !_secondSwing;
                _nextAttack = Time.time + attackInterval;
                // 挥砍、刺击和松弦分别位于各自动画周期的不同位置。
                float hitFraction = Actor.Type == UnitType.Archer ? 0.65f :
                    Actor.Type == UnitType.Lancer ? 1f / 3f : 0.5f;
                _hitTime = Time.time + attackInterval * hitFraction;
            }
            return true;
        }

        private void Strike()
        {
            var castle = CastleProgression.Instance;
            var damage = attackDamage * (castle != null ? castle.AttackMultiplier : 1f);
            if (Actor.Type == UnitType.Archer)
            {
                ArrowProjectile.Launch(arrowSprite, transform.position, AttackTarget, damage, arrowSpeed);
            }
            else
            {
                AttackTarget.Health.TakeDamage(damage);
            }
        }

        private void EndAttack()
        {
            if (!_manual && Vector2.Distance(Actor.Movement.Position, _guardPoint) > Actor.Movement.ArriveDistance)
            {
                MoveTo(_guardPoint, UnitState.ReturningToGuard);
            }
            else
            {
                EnterIdle();
            }
        }

        private void MoveTo(Vector2 destination, UnitState state)
        {
            AttackTarget = null;
            _hitTime = -1f;
            if (Actor.Movement.MoveTo(destination) && Actor.Movement.IsMoving)
            {
                SetState(state);
                Actor.Presenter.ShowRun();
            }
            else
            {
                EnterIdle();
            }
        }

        private void EnterIdle()
        {
            AttackTarget = null;
            _hitTime = -1f;
            Actor.Movement.Stop();
            SetState(UnitState.Idle);
            Actor.Presenter.ShowIdle();
        }
    }
}
