using System;
using KingdomGuardian.Buildings;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>工兵自动采集并送回主堡。玩家指定本趟的资源点，后续按同类就近采集。</summary>
    public sealed class WorkerBehaviour : UnitBehaviourBase
    {
        [SerializeField, Min(0.1f)] private float gatherDuration = 3f;
        [SerializeField, Min(0f)] private float castleIdleDuration = 1f;
        [SerializeField, Min(0.1f), Tooltip("挖矿时希望与金矿中心保持的距离，大矿会就近选择可站的位置。")]
        private float miningDistance = 0.72f;

        private const float RetryDelay = 1f;
        private const float DeliveryRadius = 0.5f;
        private static readonly ResourceType[] Priority = { ResourceType.Gold, ResourceType.Wood, ResourceType.Sheep };

        // 指令和货物分开保存，返程改派只影响下一趟。
        private ResourceType _preferredType = ResourceType.Gold;
        private ResourceNode _orderedTarget;
        private SheepBehaviour _gatheringSheep;
        private float _timeRemaining;

        public ResourceNode GatherTarget { get; private set; }
        public ResourceType CargoType { get; private set; }
        public int CargoAmount { get; private set; }
        public float GatherDuration => gatherDuration;

        public int GetHarvestAmount(ResourceType type)
        {
            var owner = Actor != null ? Actor : GetComponent<UnitActor>();
            if (owner.Faction != UnitFaction.Player) return PlayerResourceInventory.DefaultHarvestAmount;
            var inventory = PlayerResourceInventory.Instance;
            var amount = inventory != null ? inventory.GetBaseHarvestAmount(type) : PlayerResourceInventory.DefaultHarvestAmount;
            var technology = TechnologyProgression.Instance;
            var bonus = technology != null ? technology.HarvestBonus : 0;
            return (int)Math.Min(int.MaxValue, (long)amount + bonus);
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            // 点中资源旁的其他友军时交给选择逻辑，保留本趟采集和下趟指令。
            if (tap.NearestUnit != null && tap.NearestUnit != Actor && tap.NearestUnit.Faction == UnitFaction.Player)
            {
                return false;
            }

            var resource = tap.NearestResource;
            if (resource == null || !resource.IsAvailable || Array.IndexOf(Priority, resource.Type) < 0)
            {
                return false;
            }

            if (resource == GatherTarget)
            {
                return true;
            }

            _preferredType = resource.Type;
            _orderedTarget = resource;
            if (CargoAmount == 0)
            {
                StartTrip();
            }
            return true;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
            // 地面和装饰物不打断工兵的任务。
        }

        public override void Tick(float deltaTime)
        {
            switch (State)
            {
                case UnitState.Idle:
                    // 首帧计时为零，等场景中所有对象完成 Awake 后再寻路。
                    _timeRemaining -= deltaTime;
                    if (_timeRemaining <= 0f)
                    {
                        StartTrip();
                    }
                    break;
                case UnitState.MovingToResource:
                case UnitState.Gathering:
                    TickResource(deltaTime);
                    break;
                case UnitState.ReturningToCastle:
                    TickReturn(deltaTime);
                    break;
            }
        }

        private void StartTrip()
        {
            ReleaseTarget();
            Actor.Movement.Stop();

            var ordered = _orderedTarget;
            _orderedTarget = null;
            if (ordered != null && ordered.IsAvailable && TryApproach(ordered))
            {
                return;
            }

            // 只在选新目标时搜索。按直线距离尝试，寻路失败就跳过该资源点。
            var origin = Actor.Movement.Position;
            var nodes = FindObjectsByType<ResourceNode>(FindObjectsSortMode.None);
            Array.Sort(nodes, (a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude
                .CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));

            if (TryNearest(nodes, _preferredType, ordered))
            {
                return;
            }
            foreach (var type in Priority)
            {
                if (type != _preferredType && TryNearest(nodes, type, ordered))
                {
                    return;
                }
            }
            EnterIdle(RetryDelay);
        }

        private bool TryNearest(ResourceNode[] nodes, ResourceType type, ResourceNode skip)
        {
            foreach (var node in nodes)
            {
                if (node != skip && node.Type == type && node.IsAvailable && TryApproach(node))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryApproach(ResourceNode target)
        {
            var center = (Vector2)target.transform.position;
            var range = target.InteractionDistance;
            var desired = target.Type == ResourceType.Gold ? Mathf.Min(miningDistance, range) : range;
            var inRange = Vector2.Distance(Actor.Movement.Position, center) <= desired;
            if (!inRange && !Actor.Movement.MoveIntoRange(center, desired, range + 0.05f))
            {
                return false;
            }

            _preferredType = target.Type;
            GatherTarget = target;
            if (inRange)
            {
                BeginGathering();
            }
            else
            {
                SetState(UnitState.MovingToResource);
                Actor.Presenter.ShowWorkerTravel(target.Type);
            }
            return true;
        }

        private void BeginGathering()
        {
            Actor.Movement.Stop();
            _gatheringSheep = GatherTarget.GetComponent<SheepBehaviour>();
            if (_gatheringSheep != null)
            {
                _gatheringSheep.BeginGathering();
            }
            _timeRemaining = gatherDuration;
            SetState(UnitState.Gathering);
            Actor.Presenter.ShowWorkerGather(GatherTarget.Type);
        }

        private void TickResource(float deltaTime)
        {
            if (GatherTarget == null || !GatherTarget.IsAvailable)
            {
                StartTrip();
                return;
            }

            var distance = Vector2.Distance(Actor.Movement.Position, GatherTarget.transform.position);
            var range = GatherTarget.InteractionDistance;
            if (State == UnitState.MovingToResource && Actor.Movement.IsMoving)
            {
                // 途中羊可能迎面走来，进入采集范围就停下。
                if (GatherTarget.Type == ResourceType.Sheep && distance <= range)
                {
                    BeginGathering();
                }
                return;
            }

            if (distance > range + 0.15f)
            {
                // 羊已离开原来的站位，或工兵被推离。追上目标后重新计时。
                var target = GatherTarget;
                ReleaseTarget();
                if (!TryApproach(target))
                {
                    StartTrip();
                }
                return;
            }
            if (State == UnitState.MovingToResource)
            {
                BeginGathering();
                return;
            }

            _timeRemaining -= deltaTime;
            if (_timeRemaining > 0f)
            {
                return;
            }

            CargoType = GatherTarget.Type;
            CargoAmount = GatherTarget.Harvest(GetHarvestAmount(CargoType));
            ReleaseTarget();
            if (CargoAmount == 0)
            {
                StartTrip();
                return;
            }

            SetState(UnitState.ReturningToCastle);
            _timeRemaining = 0f;
            TickReturn(0f);
        }

        private void TickReturn(float deltaTime)
        {
            if (Actor.Movement.IsMoving)
            {
                return;
            }
            _timeRemaining -= deltaTime;
            if (_timeRemaining > 0f)
            {
                return;
            }

            var castle = MainCastle.Instance;
            var inventory = PlayerResourceInventory.Instance;
            if (castle != null && castle.isActiveAndEnabled)
            {
                var door = castle.DeliveryPoint;
                if (Vector2.Distance(Actor.Movement.Position, door) <= DeliveryRadius + Actor.Movement.ArriveDistance)
                {
                    if (inventory != null)
                    {
                        var amount = CargoAmount;
                        CargoAmount = 0;
                        EnterIdle(castleIdleDuration);
                        inventory.Add(CargoType, amount);
                        return;
                    }
                }
                else if (Actor.Movement.MoveIntoRange(door, 0f, DeliveryRadius))
                {
                    Actor.Presenter.ShowWorkerCarry(CargoType);
                    return;
                }
            }

            // 返程暂时无路或系统尚未就绪，保留货物，稍后重试。
            _timeRemaining = RetryDelay;
            Actor.Presenter.ShowIdle();
        }

        private void ReleaseTarget()
        {
            if (_gatheringSheep != null)
            {
                _gatheringSheep.EndGathering();
                _gatheringSheep = null;
            }
            GatherTarget = null;
        }

        private void EnterIdle(float duration)
        {
            _timeRemaining = duration;
            SetState(UnitState.Idle);
            Actor.Presenter.ShowIdle();
        }

        private void OnEnable()
        {
            GetComponent<UnitHealth>().Died += OnDied;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // 寻路不烘焙游荡的羊。仅让这对碰撞体互相通过，保留羊的点击和交互范围。
            if (collision.collider.TryGetComponent<SheepBehaviour>(out _))
            {
                Physics2D.IgnoreCollision(collision.otherCollider, collision.collider);
            }
        }

        private void OnDisable()
        {
            GetComponent<UnitHealth>().Died -= OnDied;
            ReleaseTarget();
        }

        private void OnDied(UnitHealth health)
        {
            Actor.Movement.Stop();
            ReleaseTarget();
        }
    }
}
