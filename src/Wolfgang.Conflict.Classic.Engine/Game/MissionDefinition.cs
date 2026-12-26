using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// A complete mission specification: the <see cref="MapDefinition"/>, the
/// <see cref="UnitCatalog"/> in effect, and the initial unit roster and F.P.
/// of each side.
/// </summary>
/// <param name="Map">The hex map for the mission.</param>
/// <param name="Catalog">The unit catalog used to resolve placements and production.</param>
/// <param name="StartingUnits">The starting placements for both sides.</param>
/// <param name="StartingFunds">The F.P. each side starts with. Both sides must have an entry, and none may be negative.</param>
public sealed record MissionDefinition(
    MapDefinition Map,
    UnitCatalog Catalog,
    IReadOnlyList<UnitPlacement> StartingUnits,
    IReadOnlyDictionary<Side, int> StartingFunds);
