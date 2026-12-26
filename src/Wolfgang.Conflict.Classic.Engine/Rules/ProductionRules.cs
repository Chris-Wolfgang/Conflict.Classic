using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Rules;

/// <summary>
/// Pure rules for the manual's Production Screen. The map says what a factory
/// can build. A side may not produce after all of its existing units have moved
/// this turn.
/// </summary>
public static class ProductionRules
{
    /// <summary>
    /// Returns <see langword="true"/> if a building of the given kind can
    /// produce units at all.
    /// </summary>
    public static bool IsProductionBuilding(BuildingKind building)
        => building is BuildingKind.LandFactory or BuildingKind.AirFactory or BuildingKind.Port;

    /// <summary>
    /// Returns what <paramref name="side"/> can build at the given kind of
    /// factory on this map, cheapest first. Every map has its own lists
    /// (<see cref="MapDefinition.BuildLists"/>), as in the original game.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="building">The kind of factory.</param>
    /// <param name="side">The side that builds.</param>
    /// <returns>The unit types; none if the map has no list for this factory.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public static IReadOnlyList<UnitTypeDefinition> ProducibleAt(GameState state, BuildingKind building, Side side)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        return state.Map.BuildLists.TryGetValue((building, side), out var ids)
            ? ids.Select(state.Catalog.Get).OrderBy(type => type.ProductionCost).ToList()
            : [];
    }

    /// <summary>
    /// Returns the production roster slots the side currently has enough
    /// F.P. to unlock. Building is free, but F.P. acts as an "available
    /// catalogue" threshold — you can't see a unit you haven't earned
    /// the wealth for yet. Infantry (cost 0) is always included.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public static IReadOnlyList<UnitTypeDefinition> AffordableAt(GameState state, BuildingKind building, Side side)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        var all = ProducibleAt(state, building, side);
        var result = new List<UnitTypeDefinition>(all.Count);
        foreach (var def in all)
        {
            if (IsUnlocked(state, side, def))
            {
                result.Add(def);
            }
        }
        return result;
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="side"/> may produce
    /// any unit this turn at all (per the manual rule "you cannot produce a
    /// unit after all your units have moved").
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="side">The side asking to produce.</param>
    /// <returns><see langword="true"/> if at least one unit of the side has not yet moved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public static bool CanSideProduce(GameState state, Side side)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        foreach (var unit in state.Units.Values)
        {
            if (unit.Side == side && !unit.HasMoved)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Validates that a build at <paramref name="buildingCoord"/> producing
    /// the catalog type <paramref name="typeId"/> is currently legal.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="side">The side requesting the build.</param>
    /// <param name="buildingCoord">The land or air factory hex.</param>
    /// <param name="typeId">The catalog id of the unit type to produce.</param>
    /// <returns>The resolved unit type definition.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The build is illegal.</exception>
    public static UnitTypeDefinition ValidateBuild(GameState state, Side side, HexCoord buildingCoord, string typeId)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (!state.Map.Tiles.TryGetValue(buildingCoord, out var tile))
        {
            throw new InvalidOperationException($"No tile at {buildingCoord}.");
        }

        if (tile.Building is not { } building)
        {
            throw new InvalidOperationException($"Tile {buildingCoord} has no building.");
        }

        if (!state.HasIntactBuilding(buildingCoord))
        {
            throw new InvalidOperationException($"Building at {buildingCoord} has been destroyed.");
        }

        if (state.GetBuildingOwner(buildingCoord) != side)
        {
            throw new InvalidOperationException($"{side} does not own the building at {buildingCoord}.");
        }

        var type = ProducibleAt(state, building, side).FirstOrDefault(t => string.Equals(t.Id, typeId, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{side} cannot build '{typeId}' at its {building} on this map.");

        // Production is free per the original game, so nothing is deducted,
        // but F.P. is the threshold that unlocks a roster slot: accept only
        // what AffordableAt offers.
        if (!IsUnlocked(state, side, type))
        {
            throw new InvalidOperationException($"{side} has not unlocked {type.Name}; it needs {type.ProductionCost} F.P.");
        }

        if (!CanSideProduce(state, side))
        {
            throw new InvalidOperationException($"{side} has already moved every unit this turn.");
        }

        foreach (var existing in state.Units.Values)
        {
            if (existing.Coord == buildingCoord)
            {
                throw new InvalidOperationException($"Building hex {buildingCoord} is occupied by unit {existing.Id}.");
            }
        }

        return type;
    }

    private static bool IsUnlocked(GameState state, Side side, UnitTypeDefinition type)
    {
        var funds = state.Funds.TryGetValue(side, out var fp) ? fp : 0;
        return type.ProductionCost <= funds;
    }

}
