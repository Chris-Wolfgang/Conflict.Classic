using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>
/// Finds where a unit should stop this turn on its way to a goal that may be
/// several turns away. The original game walks step by step in the direction of
/// the goal and can get stuck behind water; this follows a real route.
/// </summary>
internal static class RoutePlanner
{
    /// <summary>
    /// Returns the hex within reach this turn that leaves the shortest route to
    /// <paramref name="goal"/>, or <see langword="null"/> if there is no route or
    /// moving brings the unit no closer. The goal itself may be a hex the unit
    /// can't enter, such as an enemy's; the unit then ends up beside it.
    /// Units on the way are not seen as obstacles beyond this turn.
    /// </summary>
    public static HexCoord? NextStop(GameState state, Unit unit, HexCoord goal)
    {
        var costToGoal = CostsTo(state, unit, goal);
        var current = costToGoal.TryGetValue(unit.Coord, out var cost) ? cost : int.MaxValue;

        // A unit on a factory can't enter that hex again, so it has no cost of
        // its own; every hex on a route is then an improvement.
        return MovementRules
            .GetReachable(state, unit)
            .Where(hex => costToGoal.TryGetValue(hex, out var left) && left < current)
            .OrderBy(hex => costToGoal[hex])
            .ThenBy(hex => hex.DistanceTo(goal))
            .ThenBy(hex => hex.DistanceTo(unit.Coord))
            .ThenBy(hex => hex.Q)
            .ThenBy(hex => hex.R)
            .Select(hex => (HexCoord?)hex)
            .FirstOrDefault();
    }



    private static Dictionary<HexCoord, int> CostsTo(GameState state, Unit unit, HexCoord goal)
    {
        // Works back from the goal, so a step costs what it takes to enter the
        // hex it came from. A goal the unit can't enter costs nothing to reach
        // from beside it.
        var costs = new Dictionary<HexCoord, int> { [goal] = 0 };
        var open = new SortedSet<(int Cost, int Q, int R)> { (0, goal.Q, goal.R) };
        while (open.Count > 0)
        {
            var current = open.Min;
            open.Remove(current);
            var hex = new HexCoord(current.Q, current.R);
            var entering = EntryCost(state, unit, hex) ?? 0;
            foreach (var next in hex.Neighbors())
            {
                var cost = current.Cost + entering;
                if (EntryCost(state, unit, next) is null || (costs.TryGetValue(next, out var known) && known <= cost))
                {
                    continue;
                }

                if (costs.ContainsKey(next))
                {
                    open.Remove((known, next.Q, next.R));
                }

                costs[next] = cost;
                open.Add((cost, next.Q, next.R));
            }
        }

        return costs;
    }



    private static int? EntryCost(GameState state, Unit unit, HexCoord hex)
        => state.Map.Tiles.TryGetValue(hex, out var tile)
            ? UnitStats.TerrainCost(unit.Type.MovementDomain, tile.Terrain, tile.Building)
            : null;
}
