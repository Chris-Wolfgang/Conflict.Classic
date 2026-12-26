using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// Provides access to the built-in missions.
/// </summary>
public static class MissionLoader
{
    /// <summary>
    /// Loads Mission 01: First Strike, with the terrain, units and starting
    /// F.P. of the original game's first map. Map data and the unit catalog
    /// come from embedded JSON resources; unit placement and F.P. are
    /// hardcoded here for MVP and will move to data in a future milestone.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the underlying I/O.</param>
    /// <returns>The composed <see cref="MissionDefinition"/>.</returns>
    public static async Task<MissionDefinition> LoadMission01Async(CancellationToken cancellationToken = default)
    {
        var map = await MapLoader.LoadEmbeddedAsync(
            "Wolfgang.Conflict.Classic.Engine.Maps.mission01.json",
            cancellationToken).ConfigureAwait(false);

        var catalog = await UnitCatalog.LoadEmbeddedAsync(cancellationToken).ConfigureAwait(false);

        // The forces of the original's first map. Each side starts beside its
        // two factories, on its own end of the island.
        var placements = new List<UnitPlacement>
        {
            new(Side.Blue, "m1a1",            new HexCoord(6, 6), IsCommander: true),
            new(Side.Blue, "us-infantry",     new HexCoord(3, 6), IsCommander: false),
            new(Side.Blue, "us-commando",     new HexCoord(3, 7), IsCommander: false),
            new(Side.Blue, "m151",            new HexCoord(4, 6), IsCommander: false),
            new(Side.Blue, "ah1s",            new HexCoord(4, 7), IsCommander: false),
            new(Side.Blue, "us-supply-truck", new HexCoord(6, 5), IsCommander: false),

            new(Side.Red, "t80",              new HexCoord(20, -8), IsCommander: true),
            new(Side.Red, "red-infantry",     new HexCoord(21, -8), IsCommander: false),
            new(Side.Red, "red-commando",     new HexCoord(21, -7), IsCommander: false),
            new(Side.Red, "brdm2",            new HexCoord(18, -7), IsCommander: false),
            new(Side.Red, "mi24",             new HexCoord(20, -7), IsCommander: false),
            new(Side.Red, "red-supply-truck", new HexCoord(18, -6), IsCommander: false),
        };

        // The easiest of the original's three settings for one player.
        var startingFunds = new Dictionary<Side, int>
        {
            [Side.Blue] = 5000,
            [Side.Red] = 10000,
        };

        return new MissionDefinition(map, catalog, placements, startingFunds);
    }
}
