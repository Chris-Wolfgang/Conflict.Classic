using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Services;

/// <summary>A battle in which the player gives the orders.</summary>
/// <param name="Before">The game before the battle.</param>
/// <param name="Attack">Who attacks what.</param>
/// <param name="Orders">The orders the player has given so far.</param>
/// <param name="Report">How the battle stands after those orders.</param>
public sealed record CommandedBattle(
    GameState Before,
    PendingAttackInfo Attack,
    IReadOnlyList<BattleOrder> Orders,
    BattleReport Report);
