using System.Collections;
using System.Collections.Generic;
using KingdomGuardian.Buildings;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>战士、枪兵和弓箭手共用的手动指令、警戒和战斗逻辑。</summary>
    public sealed class CombatUnitBehaviour : UnitBehaviourBase
    {
        [SerializeField, Min(0f)] private float guardRadius = 5f;
        [SerializeField, Min(0.1f)] private float attackRange = 0.8f;
        [SerializeField, Min(0f), Tooltip("敌兵攻堡时距主堡外沿的最大距离（格）。0 表示沿用对士兵的射程。")]
        private float castleAttackRange;
        [SerializeField, Min(0f)] private float attackDamage = 15f;
        [SerializeField, Min(0.1f)] private float attackInterval = 1f;
        [SerializeField] private Sprite arrowSprite;
        [SerializeField, Min(0.1f)] private float arrowSpeed = 10f;

        private readonly List<Collider2D> _hits = new List<Collider2D>();
        private readonly List<UnitActor> _candidates = new List<UnitActor>();
        private Vector2? _interruptedDestination;
        private Vector2 _guardPoint;
        private Vector2 _returnPoint;
        private Vector2 _lastTargetPosition;
        private bool _manual;
        private bool _secondSwing;
        private float _nextScan;
        private float _nextRepath;
        private float _nextCastleRetry;
        private float _nextAttack;
        private float _hitTime = -1f;

        public UnitActor AttackTarget { get; private set; }
        public float AttackRange => attackRange;

        // 预制体还没有执行 Initialize。招募预览与实际出手共用一套伤害计算。
        public float AttackDamage
        {
            get
            {
                var owner = Actor != null ? Actor : GetComponent<UnitActor>();
                if (owner.Faction != UnitFaction.Player) return attackDamage;
                var tech = TechnologyProgression.Instance;
                var bonus = owner.Type == UnitType.Archer && tech != null ? tech.ArrowBonus : 0f;
                var castle = CastleProgression.Instance;
                return (attackDamage + bonus) * (castle != null ? castle.AttackMultiplier : 1f);
            }
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            if (Actor.Faction != UnitFaction.Player || !CanAttack(tap.NearestUnit)) return false;

            _interruptedDestination = null;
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
            _interruptedDestination = null;
            MoveTo(tap.WorldPoint, UnitState.Moving);
        }

        public override void Tick(float deltaTime)
        {
            if (Actor.Faction == UnitFaction.Enemy)
            {
                TickEnemy();
                return;
            }

            if (State == UnitState.Moving || State == UnitState.ReturningToGuard)
            {
                if (!Actor.Movement.IsMoving) EnterIdle();
                else if (State == UnitState.Moving) ScanWhileMoving();
                return;
            }

            if (State == UnitState.Idle)
            {
                // 只在从待机开始接战时记住原位，后续转火只更新警戒圈。
                if (TryAcquireTarget()) _returnPoint = _guardPoint;
                return;
            }

            if (!CanAttack(AttackTarget) || (!_manual && !InsideGuardArea(AttackTarget)))
            {
                EndAttack();
                return;
            }

            if (!FollowOrAttack()) EndAttack();
        }

        private void ScanWhileMoving()
        {
            // 追击寻路会覆盖当前路径，先记住玩家指令对应的可走终点。
            var destination = Actor.Movement.Destination;
            if (TryAcquireTarget())
            {
                _interruptedDestination = destination;
            }
            else if (!Actor.Movement.IsMoving)
            {
                // 尝试接近不可达的敌人会停止移动，恢复原路线。
                MoveTo(destination, UnitState.Moving);
            }
        }

        private void TickEnemy()
        {
            // 敌兵的警戒圈跟随自身移动。目标仍在范围内时只为更高优先级的士兵转火。
            if (State == UnitState.Pursuing || State == UnitState.Attacking)
            {
                if (CanAttack(AttackTarget) &&
                    (AttackTarget.Movement.Position - Actor.Movement.Position).sqrMagnitude <= guardRadius * guardRadius)
                {
                    if (TargetPriority(AttackTarget) > 0 && TryAcquireTarget()) return;
                    if (FollowOrAttack()) return;
                }

                EnterIdle();
                _nextScan = 0f;
            }

            if (!TryAcquireTarget()) TickCastle();
        }

        private static int TargetPriority(UnitActor unit)
        {
            return unit.Type == UnitType.Monk ? 1 : 0;
        }

        private void TickCastle()
        {
            var castle = MainCastle.Instance;
            if (castle == null || !castle.isActiveAndEnabled)
            {
                if (State != UnitState.Idle) EnterIdle();
                return;
            }

            var position = Actor.Movement.Position;
            var edge = castle.ClosestPoint(position);
            // 寻路和出手共用攻堡射程，避免远程兵在平台下提前停步。
            var castleRange = castleAttackRange > 0f ? Mathf.Min(attackRange, castleAttackRange) : attackRange;
            if ((position - edge).sqrMagnitude <= castleRange * castleRange)
            {
                // 攻堡阶段只播攻击动作，主堡暂不结算伤害。
                if (State != UnitState.AttackingCastle)
                {
                    Actor.Movement.Stop();
                    SetState(UnitState.AttackingCastle);
                    Actor.Presenter.ShowIdle();
                }
                var center = (Vector2)castle.transform.position;
                Actor.Movement.FaceTowards(center);
                if (Time.time >= _nextAttack) PlayAttack(center - position);
                return;
            }

            if (Actor.Movement.IsMoving || Time.time < _nextCastleRetry) return;
            var range = Mathf.Max(0.05f, castleRange - Actor.Movement.ArriveDistance);
            // 主堡侧面可能被地形挡住，最近的外沿不可达时改从正门接近。
            if (Actor.Movement.MoveIntoRange(edge, range - 0.1f, range) ||
                Actor.Movement.MoveIntoRange(castle.ClosestPoint(castle.DeliveryPoint), range - 0.1f, range))
            {
                SetState(UnitState.AdvancingToCastle);
                Actor.Presenter.ShowRun();
            }
            else
            {
                EnterIdle();
                _nextCastleRetry = Time.time + 1f;
            }
        }

        private bool CanAttack(UnitActor unit)
        {
            return unit != null && unit.isActiveAndEnabled && unit.Faction != Actor.Faction
                && !(Actor.Faction == UnitFaction.Enemy && unit.Type == UnitType.Pawn)
                && unit.IsAlive && !unit.IsSpawning;
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (State != UnitState.Pursuing && State != UnitState.ReturningToGuard &&
                State != UnitState.AdvancingToCastle) return;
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

        private bool TryAcquireTarget()
        {
            if (Time.time < _nextScan) return false;
            _nextScan = Time.time + 0.2f;
            _guardPoint = Actor.Movement.Position;
            // 碰撞体在脚下，先扩大查询半格，再按士兵中心精确判断距离。
            Physics2D.OverlapCircle(_guardPoint, guardRadius + 0.5f, new ContactFilter2D(), _hits);
            _candidates.Clear();
            foreach (var hit in _hits)
            {
                if (!hit.TryGetComponent<UnitActor>(out var unit) || !CanAttack(unit) || !InsideGuardArea(unit)) continue;
                if (AttackTarget != null && TargetPriority(unit) >= TargetPriority(AttackTarget)) continue;
                _candidates.Add(unit);
            }

            if (_candidates.Count == 0) return false;
            _candidates.Sort(CompareTargets);
            foreach (var unit in _candidates)
            {
                if (BeginAttack(unit, false)) return true;
            }
            return false;
        }

        private int CompareTargets(UnitActor a, UnitActor b)
        {
            if (Actor.Faction == UnitFaction.Enemy)
            {
                var priority = TargetPriority(a).CompareTo(TargetPriority(b));
                if (priority != 0) return priority;
            }
            return (a.Movement.Position - _guardPoint).sqrMagnitude
                .CompareTo((b.Movement.Position - _guardPoint).sqrMagnitude);
        }

        private bool BeginAttack(UnitActor target, bool manual)
        {
            var position = target.Movement.Position;
            var delta = position - Actor.Movement.Position;
            var needsPath = delta.sqrMagnitude > attackRange * attackRange;
            // 确认能够追到新目标再取消正在进行的攻击。
            if (needsPath && !TryPursue(position)) return false;
            _manual = manual;
            AttackTarget = target;
            _hitTime = -1f;
            if (!needsPath) AttackInRange(position, delta);
            return true;
        }

        private bool TryPursue(Vector2 position)
        {
            var stopRange = Mathf.Max(0.05f, attackRange - Actor.Movement.ArriveDistance);
            if (!Actor.Movement.MoveIntoRange(position, stopRange - 0.1f, stopRange)) return false;
            _lastTargetPosition = position;
            _nextRepath = Time.time + 0.2f;
            SetState(UnitState.Pursuing);
            Actor.Presenter.ShowRun();
            return true;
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

                return TryPursue(position);
            }

            AttackInRange(position, delta);
            return AttackTarget.IsAlive;
        }

        private void AttackInRange(Vector2 position, Vector2 delta)
        {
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
                if (!AttackTarget.IsAlive) return;
            }

            if (Time.time >= _nextAttack)
            {
                PlayAttack(delta);
                // 挥砍、刺击和松弦分别位于各自动画周期的不同位置。
                float hitFraction = Actor.Type == UnitType.Archer ? 0.65f :
                    Actor.Type == UnitType.Lancer ? 1f / 3f : 0.5f;
                _hitTime = Time.time + attackInterval * hitFraction;
            }
        }

        private void PlayAttack(Vector2 delta)
        {
            Actor.Presenter.ShowAttack(delta, _secondSwing, attackInterval);
            _secondSwing = !_secondSwing;
            _nextAttack = Time.time + attackInterval;
        }

        private void Strike()
        {
            var damage = AttackDamage;
            if (Actor.Type == UnitType.Archer)
            {
                var archery = Actor.Faction == UnitFaction.Player ? TechnologyProgression.Instance : null;
                ArrowProjectile.Launch(arrowSprite, transform.position, AttackTarget, Actor.Faction, damage, arrowSpeed,
                    archery != null ? archery.SplashRadius : 0f, archery != null ? archery.SplashRatio : 0f);
            }
            else
            {
                AttackTarget.ReceiveAttack(damage, Actor.Faction);
            }
        }

        private void EndAttack()
        {
            // 击杀后从当前位置立即选敌。目标只是跑出警戒圈时，驻守士兵仍按原规则回位。
            if (!_manual && (_interruptedDestination.HasValue || AttackTarget == null || !AttackTarget.IsAlive))
            {
                AttackTarget = null;
                _nextScan = 0f;
                if (TryAcquireTarget()) return;
            }

            if (_interruptedDestination is Vector2 destination)
            {
                _interruptedDestination = null;
                MoveTo(destination, UnitState.Moving);
            }
            else if (!_manual && Vector2.Distance(Actor.Movement.Position, _returnPoint) > Actor.Movement.ArriveDistance)
            {
                MoveTo(_returnPoint, UnitState.ReturningToGuard);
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
