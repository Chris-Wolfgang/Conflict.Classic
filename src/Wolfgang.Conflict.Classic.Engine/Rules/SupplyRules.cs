using System;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Rules;

/// <summary>
/// Pure functions for the original game's supply rules. A unit may supply once
/// per turn, before or after it moves and attacks, from one of two sources.
/// The first is the matching intact building it stands on, whoever owns it: a
/// city for ground units, an airport for aircraft. Buildings refuel, rearm and
/// repair. An air factory supplies aircraft too, but no unit can move onto one,
/// so only an aircraft that has not left it since it was built. The second is a
/// friendly supply vehicle on an adjacent hex: a truck for ground units, a
/// supply plane for aircraft. It refuels and rearms but does not repair, never
/// runs out, and can serve any number of units in a turn.
/// </summary>
public static class SupplyRules
{
    /// <summary>LIFE restored per supply action when supplied by a building.</summary>
    public const int RepairAmount = 5;

    /// <summary>Where the supply came from; affects whether repairs are included.</summary>
    public enum SupplySource
    {
        /// <summary>City (ground units), airport or air factory (air units): refuel, rearm and repair.</summary>
        Building,

        /// <summary>Supply truck (ground) / supply plane (air): refuel and rearm, no repair.</summary>
        Vehicle,
    }

    /// <summary>
    /// Returns the kind of supply source available to <paramref name="unit"/>
    /// in the current <paramref name="state"/>, or <see langword="null"/> if
    /// no supply is currently available, or the side has already given orders
    /// to as many units as it may this turn.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="unit">The unit asking for supply.</param>
    /// <returns>The available source, or <see langword="null"/> if none.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static SupplySource? AvailableSource(GameState state, Unit unit)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (unit is null)
        {
            throw new ArgumentNullException(nameof(unit));
        }

        if (unit.HasSupplied || !state.IsWithinQuota(unit))
        {
            return null;
        }

        if (StandingOnSuppliableBuilding(state, unit))
        {
            return SupplySource.Building;
        }

        return HasSupplyVehicleBeside(state, unit) ? SupplySource.Vehicle : null;
    }

    /// <summary>
    /// Returns a new <see cref="Unit"/> with fuel and ammo (and, for building
    /// sources, HP) replenished. Does not check eligibility; the engine layer must
    /// gate the call with <see cref="AvailableSource"/>.
    /// </summary>
    /// <param name="unit">The unit receiving supply.</param>
    /// <param name="source">Where the supply came from.</param>
    /// <returns>A new unit with refilled stats and <c>HasSupplied = true</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="unit"/> is null.</exception>
    public static Unit ApplySupply(Unit unit, SupplySource source)
    {
        if (unit is null)
        {
            throw new ArgumentNullException(nameof(unit));
        }

        var newHp = source == SupplySource.Building
            ? Math.Min(UnitStats.MaxHitPoints, unit.HitPoints + RepairAmount)
            : unit.HitPoints;

        return unit with
        {
            Fuel = unit.Type.MaxFuel,
            Ammo = unit.Type.MaxAmmo,
            HitPoints = newHp,
            HasSupplied = true,
        };
    }

    /// <summary>True if supplies are at hand and give <paramref name="unit"/> something it lacks.</summary>
    internal static bool HelpsNow(GameState state, Unit unit)
        => AvailableSource(state, unit) is { } source && ApplySupply(unit, source) != unit with { HasSupplied = true };



    private static bool HasSupplyVehicleBeside(GameState state, Unit unit)
    {
        var supplier = IsAircraft(unit) ? UnitCategory.SupplyPlane : UnitCategory.SupplyVehicle;
        foreach (var other in state.Units.Values)
        {
            if (other.Side == unit.Side && other.Type.Category == supplier && other.Coord.DistanceTo(unit.Coord) == 1)
            {
                return true;
            }
        }

        return false;
    }



    private static bool IsAircraft(Unit unit)
        => unit.Type.MovementDomain is MovementDomain.Helicopter or MovementDomain.Fighter;



    private static bool StandingOnSuppliableBuilding(GameState state, Unit unit)
    {
        if (!state.Map.Tiles.TryGetValue(unit.Coord, out var tile))
        {
            return false;
        }
        if (tile.Building is not { } building)
        {
            return false;
        }
        if (!state.HasIntactBuilding(unit.Coord))
        {
            return false;
        }

        // Per the original game, a unit refuels and repairs at any city
        // regardless of ownership — if it is an enemy city the unit also
        // captures it by holding it through end of turn.
        return IsAircraft(unit)
            ? building is BuildingKind.Airport or BuildingKind.AirFactory
            : building == BuildingKind.City;
    }
}
