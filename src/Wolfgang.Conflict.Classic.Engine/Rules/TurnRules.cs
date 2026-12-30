using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Rules;

/// <summary>
/// Pure rule for whether a unit may be given commands at all right now.
/// </summary>
internal static class TurnRules
{
    /// <summary>
    /// Returns <see langword="true"/> if the game is still running, it is the
    /// turn of the side that owns <paramref name="unit"/>, and that side may
    /// still give orders to this unit.
    /// </summary>
    public static bool CanCommand(GameState state, Unit unit)
        => state.Phase == GamePhase.PlayerTurn && unit.Side == state.NextToAct && state.IsWithinQuota(unit);
}
