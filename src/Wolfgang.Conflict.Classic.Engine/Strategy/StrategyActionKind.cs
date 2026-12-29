namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>The kind of <see cref="StrategyAction"/>.</summary>
public enum StrategyActionKind
{
    /// <summary>End this side's turn.</summary>
    EndTurn = 0,

    /// <summary>Move a unit.</summary>
    Move = 1,

    /// <summary>Attack with a unit.</summary>
    Attack = 2,

    /// <summary>Invoke supply on a unit.</summary>
    Supply = 3,

    /// <summary>Build a new unit.</summary>
    Build = 4,

    /// <summary>Attack a building, in practice a factory, with a unit.</summary>
    AttackBuilding = 5,
}
