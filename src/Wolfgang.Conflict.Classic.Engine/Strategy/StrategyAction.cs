using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>
/// One discrete command an <see cref="IPlayerStrategy"/> can request the
/// engine to apply. Use the static factory methods to construct each kind.
/// </summary>
public sealed class StrategyAction
{
    /// <summary>The kind of action.</summary>
    public StrategyActionKind Kind { get; }

    /// <summary>The unit involved (for Move/Attack/Supply/AttackBuilding).</summary>
    public UnitId UnitId { get; }

    /// <summary>The defender (for Attack only).</summary>
    public UnitId TargetId { get; }

    /// <summary>The destination hex (for Move), build hex (for Build) or target hex (for AttackBuilding).</summary>
    public HexCoord Hex { get; }

    /// <summary>The catalog unit-type id to produce (for Build only).</summary>
    public string ProduceTypeId { get; }

    private StrategyAction(StrategyActionKind kind, UnitId unitId, UnitId targetId, HexCoord hex, string produceTypeId)
    {
        Kind = kind;
        UnitId = unitId;
        TargetId = targetId;
        Hex = hex;
        ProduceTypeId = produceTypeId;
    }

    /// <summary>The "no more commands; switch sides" sentinel.</summary>
    public static StrategyAction EndTurn { get; } = new(StrategyActionKind.EndTurn, default, default, default, string.Empty);

    /// <summary>Move <paramref name="unitId"/> to <paramref name="destination"/>.</summary>
    public static StrategyAction Move(UnitId unitId, HexCoord destination)
        => new(StrategyActionKind.Move, unitId, default, destination, string.Empty);

    /// <summary>Attack <paramref name="targetId"/> with <paramref name="attackerId"/>.</summary>
    public static StrategyAction Attack(UnitId attackerId, UnitId targetId)
        => new(StrategyActionKind.Attack, attackerId, targetId, default, string.Empty);

    /// <summary>Attack the building at <paramref name="buildingHex"/> with <paramref name="attackerId"/>.</summary>
    public static StrategyAction AttackBuilding(UnitId attackerId, HexCoord buildingHex)
        => new(StrategyActionKind.AttackBuilding, attackerId, default, buildingHex, string.Empty);

    /// <summary>Invoke the once-per-turn supply on <paramref name="unitId"/>.</summary>
    public static StrategyAction Supply(UnitId unitId)
        => new(StrategyActionKind.Supply, unitId, default, default, string.Empty);

    /// <summary>Build the catalog type <paramref name="typeId"/> at <paramref name="buildingHex"/>.</summary>
    public static StrategyAction Build(HexCoord buildingHex, string typeId)
        => new(StrategyActionKind.Build, default, default, buildingHex, typeId);
}

