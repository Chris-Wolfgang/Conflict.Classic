using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// Immutable snapshot of the game at a single moment. Engine commands
/// (<c>MoveUnit</c>, <c>AttackUnit</c>, <c>EndTurn</c>, &#x2026;) consume one
/// <see cref="GameState"/> and produce another.
/// </summary>
public sealed class GameState
{
    /// <summary>Maximum hit points for a building (land factory, air factory, city, ...).</summary>
    public const int MaxBuildingHitPoints = 15;

    private readonly IReadOnlyDictionary<UnitId, Unit> _units;
    private readonly IReadOnlyDictionary<HexCoord, Side> _buildingOwners;
    private readonly IReadOnlyDictionary<Side, int> _funds;
    private readonly IReadOnlyDictionary<HexCoord, int> _buildingHitPoints;
    private readonly IReadOnlyDictionary<Side, HexCoord> _buildThisTurn;
    private readonly IReadOnlyDictionary<Side, PendingProductionOrder> _pendingProduction;

    /// <summary>The map for the current mission.</summary>
    public MapDefinition Map { get; }

    /// <summary>The data-driven unit catalog in effect for this game.</summary>
    public UnitCatalog Catalog { get; }

    /// <summary>All living units, indexed by id.</summary>
    public IReadOnlyDictionary<UnitId, Unit> Units => _units;

    /// <summary>
    /// Building ownership overrides relative to the starting map. Only
    /// captured buildings appear here; absent buildings retain their
    /// <see cref="MapDefinition"/> initial owner.
    /// </summary>
    public IReadOnlyDictionary<HexCoord, Side> BuildingOwners => _buildingOwners;

    /// <summary>The side whose turn it currently is.</summary>
    public Side NextToAct { get; }

    /// <summary>The current turn number (starts at 1).</summary>
    public int TurnNumber { get; }

    /// <summary>The phase of the game state machine.</summary>
    public GamePhase Phase { get; }

    /// <summary>F.P. (Fame Points) held by each side.</summary>
    public IReadOnlyDictionary<Side, int> Funds => _funds;

    /// <summary>Winning side once <see cref="Phase"/> is <see cref="GamePhase.GameOver"/>; otherwise <see langword="null"/>.</summary>
    public Side? Winner { get; }

    /// <summary>Seed for the next combat roll. Each attack advances it, so the same commands from the same seed give the same game.</summary>
    public int RandomSeed { get; }

    /// <summary>
    /// Sparse map of building HP overrides. Hexes not in this map use
    /// <see cref="MaxBuildingHitPoints"/>. HP &lt;= 0 means the building has
    /// been destroyed.
    /// </summary>
    public IReadOnlyDictionary<HexCoord, int> BuildingHitPoints => _buildingHitPoints;

    /// <summary>
    /// Per-side hex at which the side has already produced a unit this turn.
    /// A side may build at most one unit per turn across all of its
    /// factories; absence from this map means the side has not built yet.
    /// </summary>
    public IReadOnlyDictionary<Side, HexCoord> BuildThisTurn => _buildThisTurn;

    /// <summary>
    /// Per-side production orders that have been queued but not yet
    /// materialised on the map. A unit ordered this turn appears on the
    /// factory hex at the start of the ordering side's NEXT turn.
    /// </summary>
    public IReadOnlyDictionary<Side, PendingProductionOrder> PendingProduction => _pendingProduction;

    /// <summary>
    /// The id the next produced unit gets. It only ever grows, so the id of a
    /// destroyed unit is never given to another unit.
    /// </summary>
    public UnitId NextUnitId { get; }

    /// <summary>
    /// How many units the side whose turn it is can give orders to;
    /// <see langword="null"/> if all its units can act.
    /// </summary>
    public UnitQuota? UnitQuota { get; }

    /// <summary>Constructs a state snapshot. Most callers should go through <c>GameEngine.StartGame</c> instead.</summary>
    /// <param name="map">The map for the current mission.</param>
    /// <param name="catalog">The unit catalog in effect.</param>
    /// <param name="units">All living units, indexed by id.</param>
    /// <param name="buildingOwners">Building ownership overrides relative to the starting map.</param>
    /// <param name="nextToAct">The side whose turn it is.</param>
    /// <param name="turnNumber">The current turn number.</param>
    /// <param name="phase">The phase of the game.</param>
    /// <param name="funds">F.P. held by each side.</param>
    /// <param name="winner">The winning side, or <see langword="null"/> while the game runs.</param>
    /// <param name="randomSeed">Seed for the next combat roll.</param>
    /// <param name="buildingHitPoints">Building HP overrides; none when <see langword="null"/>.</param>
    /// <param name="buildThisTurn">Where each side built this turn; nowhere when <see langword="null"/>.</param>
    /// <param name="pendingProduction">Queued production orders; none when <see langword="null"/>.</param>
    /// <param name="nextUnitId">
    /// The id for the next produced unit. When <see langword="null"/> it is one
    /// above the highest id in <paramref name="units"/>; pass it when rebuilding
    /// a saved state, because destroyed units are no longer in that list.
    /// </param>
    /// <param name="unitQuota">The limit on units that act in a turn; no limit when <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="nextUnitId"/> is not above every id in <paramref name="units"/>.</exception>
    public GameState(
        MapDefinition map,
        UnitCatalog catalog,
        IReadOnlyDictionary<UnitId, Unit> units,
        IReadOnlyDictionary<HexCoord, Side> buildingOwners,
        Side nextToAct,
        int turnNumber,
        GamePhase phase,
        IReadOnlyDictionary<Side, int> funds,
        Side? winner,
        int randomSeed,
        IReadOnlyDictionary<HexCoord, int>? buildingHitPoints = null,
        IReadOnlyDictionary<Side, HexCoord>? buildThisTurn = null,
        IReadOnlyDictionary<Side, PendingProductionOrder>? pendingProduction = null,
        UnitId? nextUnitId = null,
        UnitQuota? unitQuota = null)
    {
        Map = map ?? throw new ArgumentNullException(nameof(map));
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _units = units ?? throw new ArgumentNullException(nameof(units));
        _buildingOwners = buildingOwners ?? throw new ArgumentNullException(nameof(buildingOwners));
        _funds = funds ?? throw new ArgumentNullException(nameof(funds));
        _buildingHitPoints = buildingHitPoints ?? new Dictionary<HexCoord, int>();
        _buildThisTurn = buildThisTurn ?? new Dictionary<Side, HexCoord>();
        _pendingProduction = pendingProduction ?? new Dictionary<Side, PendingProductionOrder>();
        NextToAct = nextToAct;
        TurnNumber = turnNumber;
        Phase = phase;
        Winner = winner;
        RandomSeed = randomSeed;
        UnitQuota = unitQuota;

        var firstFreeId = FirstFreeUnitId(units);
        if (nextUnitId is { } id && id.Value < firstFreeId.Value)
        {
            throw new ArgumentException($"Next unit id {id} is already in use or below a living unit's id.", nameof(nextUnitId));
        }
        NextUnitId = nextUnitId ?? firstFreeId;
    }



    private static UnitId FirstFreeUnitId(IReadOnlyDictionary<UnitId, Unit> units)
    {
        var max = units.Keys
            .Select(id => id.Value)
            .DefaultIfEmpty(0)
            .Max();
        return new UnitId(Math.Max(0, max) + 1);
    }



    /// <summary>
    /// True if the limit on units per turn lets <paramref name="unit"/> act: there
    /// is no limit, it has begun its orders, or fewer units than allowed have.
    /// </summary>
    /// <param name="unit">A unit of the side whose turn it is.</param>
    /// <returns><see langword="true"/> if the limit does not stop the unit.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="unit"/> is null.</exception>
    public bool IsWithinQuota(Unit unit)
        => unit is null
            ? throw new ArgumentNullException(nameof(unit))
            : UnitQuota is not { IsUsedUp: true } || unit.HasActed;

    /// <summary>True if <paramref name="side"/> has already produced a unit this turn.</summary>
    public bool HasBuiltThisTurn(Side side) => _buildThisTurn.ContainsKey(side);

    /// <summary>The hex at which <paramref name="side"/> built this turn, or <see langword="null"/> if it hasn't.</summary>
    public HexCoord? GetBuildHexThisTurn(Side side)
        => _buildThisTurn.TryGetValue(side, out var hex) ? hex : null;

    /// <summary>
    /// Returns the side that currently owns the building at <paramref name="coord"/>,
    /// or <see langword="null"/> if the hex has no building or the building is neutral.
    /// </summary>
    public Side? GetBuildingOwner(HexCoord coord)
    {
        if (_buildingOwners.TryGetValue(coord, out var owner))
        {
            return owner;
        }

        return Map.Tiles.TryGetValue(coord, out var tile) ? tile.Owner : null;
    }

    /// <summary>Current HP of the building at <paramref name="coord"/> (or max if untouched).</summary>
    public int GetBuildingHitPoints(HexCoord coord)
        => _buildingHitPoints.TryGetValue(coord, out var hp) ? hp : MaxBuildingHitPoints;

    /// <summary>True if the hex has a building that hasn't been destroyed.</summary>
    public bool HasIntactBuilding(HexCoord coord)
    {
        if (!Map.Tiles.TryGetValue(coord, out var tile) || tile.Building is null)
        {
            return false;
        }
        return GetBuildingHitPoints(coord) > 0;
    }

    /// <summary>
    /// Returns the unit standing on <paramref name="coord"/>, or
    /// <see langword="null"/> if none.
    /// </summary>
    public Unit? GetUnitAt(HexCoord coord)
    {
        foreach (var unit in _units.Values)
        {
            if (unit.Coord == coord)
            {
                return unit;
            }
        }

        return null;
    }
}
