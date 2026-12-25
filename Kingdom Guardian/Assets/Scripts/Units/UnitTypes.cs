namespace KingdomGuardian.Units
{
    public enum UnitFaction
    {
        Player = 0,
        Enemy = 1,
    }

    public enum UnitType
    {
        Archer,
        Lancer,
        Monk,
        Pawn,
        Warrior,
    }

    /// <summary>
    /// 由玩法代码维护的逻辑状态。Animator 状态只是这些状态的表现。
    /// </summary>
    public enum UnitState
    {
        Idle,
        Moving,
        ApproachingHealTarget,
        Healing,
        MovingToResource,
        Gathering,
        ReturningToCastle,
        Pursuing,
        Attacking,
        ReturningToGuard,
        AdvancingToCastle,
        AttackingCastle,
    }
}
