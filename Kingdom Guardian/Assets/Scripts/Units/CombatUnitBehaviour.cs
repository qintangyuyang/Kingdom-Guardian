namespace KingdomGuardian.Units
{
    /// <summary>弓手、枪兵和战士：当前只支持点击移动和待机。</summary>
    public sealed class CombatUnitBehaviour : UnitBehaviourBase
    {
        public override void Initialize(UnitActor actor)
        {
            base.Initialize(actor);
            Actor.Presenter.ShowIdle();
        }

        public override bool TryHandleTap(in WorldTap tap)
        {
            return false;
        }

        public override void HandleDefaultTap(in WorldTap tap)
        {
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
            if (State == UnitState.Moving && !Actor.Movement.IsMoving)
            {
                SetState(UnitState.Idle);
                Actor.Presenter.ShowIdle();
            }
        }
    }
}
