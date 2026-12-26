using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Tests;

/// <summary>
/// Completes a hand-built unit list with a commander for each side. Without
/// one <see cref="VictoryRules"/> sees a finished game, so every engine
/// command that checks for victory would return a game-over state.
/// </summary>
internal static class TestCommanders
{
    /// <summary>
    /// Indexes <paramref name="units"/> by id and adds a commander at the given
    /// hex for each side that has none.
    /// </summary>
    public static Dictionary<UnitId, Unit> AddMissing(IReadOnlyList<Unit> units, HexCoord blueHex, HexCoord redHex)
    {
        var result = units.ToDictionary(u => u.Id);
        AddIfMissing(result, new UnitId(101), Side.Blue, blueHex);
        AddIfMissing(result, new UnitId(102), Side.Red, redHex);
        return result;
    }



    private static void AddIfMissing(Dictionary<UnitId, Unit> units, UnitId id, Side side, HexCoord coord)
    {
        if (!units.Values.Any(u => u.Side == side && u.IsCommander))
        {
            units.Add(id, Unit.FullStrength(id, side, TestCatalog.Tank, coord, isCommander: true));
        }
    }
}
