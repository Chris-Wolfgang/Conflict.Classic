using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>What one side of a battle does in one round.</summary>
/// <param name="Action">Whether it attacks, defends or retreats.</param>
/// <param name="Weapon">The weapon it attacks with; <see langword="null"/> if it does not attack.</param>
/// <param name="Maneuver">How it defends or retreats; <see langword="null"/> if it attacks.</param>
public sealed record BattleOrder(BattleAction Action, Weapon? Weapon, Maneuver? Maneuver)
{
    internal static BattleOrder Attack(Weapon weapon) => new(BattleAction.Attack, weapon, Maneuver: null);

    internal static BattleOrder Defend(Maneuver maneuver) => new(BattleAction.Defend, Weapon: null, maneuver);

    internal static BattleOrder Retreat(Maneuver maneuver) => new(BattleAction.Retreat, Weapon: null, maneuver);
}
