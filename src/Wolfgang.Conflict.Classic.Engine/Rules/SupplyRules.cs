using System;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Rules;

/// <summary>
/// Pure functions for the manual's supply rules. A unit may supply once per
/// turn while it stands on a matching intact building, whoever owns it: a city
/// for ground units, an airport for aircraft. Buildings refuel, rearm and
/// repair. An air factory supplies aircraft too, but no unit can move onto one,
/// so only an aircraft that has not left it since it was built. Supply from an adjacent
/// vehicle is not implemented yet.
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

        /// <summary>Supply truck (ground) / supply plane (air): refuel and rearm, no repair. Never returned yet.</summary>
        Vehicle,
    }

    /// <summary>
    /// Returns the kind of supply source available to <paramref name="unit"/>
    /// in the current <paramref name="state"/>, or <see langword="null"/> if
    /// no supply is currently available.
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

        if (unit.HasSupplied)
        {
            return null;
        }

        if (StandingOnSuppliableBuilding(state, unit))
        {
            return SupplySource.Building;
        }

        // Supply trucks and planes are not implemented: nothing checks for an
        // adjacent one, so SupplySource.Vehicle is never returned.
        return null;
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
        return unit.Type.MovementDomain switch
        {
            MovementDomain.Foot or MovementDomain.Tread => building == BuildingKind.City,
            MovementDomain.Helicopter or MovementDomain.Fighter => building is BuildingKind.Airport or BuildingKind.AirFactory,
            _ => false,
        };
    }
}
