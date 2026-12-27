using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Rules;

/// <summary>
/// Pure functions describing when an attack is legal in AUTO battle mode.
/// </summary>
public static class AttackRules
{
    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="attacker"/> may
    /// legally engage <paramref name="defender"/> this turn. Does not look at
    /// the game phase or at whose turn it is.
    /// </summary>
    /// <param name="attacker">The unit attempting the attack.</param>
    /// <param name="defender">The intended target.</param>
    /// <returns><see langword="true"/> if the attack is legal.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    public static bool CanAttack(Unit attacker, Unit defender)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (defender is null)
        {
            throw new ArgumentNullException(nameof(defender));
        }

        if (attacker.Side == defender.Side)
        {
            return false;
        }

        if (attacker.HasAttacked)
        {
            return false;
        }

        if (attacker.Coord.DistanceTo(defender.Coord) != 1)
        {
            return false;
        }

        if (RelationsTable.BaseAttack(attacker.Category, defender.Category) <= 0)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="attacker"/> may
    /// legally engage the building at <paramref name="buildingCoord"/>.
    /// Buildings are stationary targets; the rules are simpler than
    /// unit-vs-unit (no domain check, no matchup minimum), but the
    /// building must be intact and not owned by the attacker's side. Does not
    /// look at the game phase or at whose turn it is.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The candidate attacker.</param>
    /// <param name="buildingCoord">The hex containing the building.</param>
    /// <returns><see langword="true"/> if the attack is legal.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="state"/> or <paramref name="attacker"/> is null.
    /// </exception>
    public static bool CanAttackBuilding(GameState state, Unit attacker, HexCoord buildingCoord)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        if (attacker.HasAttacked)
        {
            return false;
        }
        if (attacker.Coord.DistanceTo(buildingCoord) != 1)
        {
            return false;
        }
        if (!state.HasIntactBuilding(buildingCoord))
        {
            return false;
        }
        // A unit may not attack its own buildings.
        if (state.GetBuildingOwner(buildingCoord) == attacker.Side)
        {
            return false;
        }
        // Capturable buildings (city, air factory, port) flip ownership by
        // occupation — they are never attacked. Only the other
        // kinds (in practice the land factory) can be attacked.
        if (!state.Map.Tiles.TryGetValue(buildingCoord, out var tile) || tile.Building is not { } building)
        {
            return false;
        }
        if (CaptureRules.IsCapturable(building))
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// Enumerates every adjacent building <paramref name="attacker"/> can
    /// legally engage this turn (enemy or neutral, intact). Empty when the
    /// game is over or it is not the turn of the attacker's side.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    public static IReadOnlyList<HexCoord> GetAttackableBuildings(GameState state, Unit attacker)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        if (!TurnRules.CanCommand(state, attacker))
        {
            return [];
        }

        var hits = new List<HexCoord>();
        foreach (var neighbour in attacker.Coord.Neighbors())
        {
            if (CanAttackBuilding(state, attacker, neighbour))
            {
                hits.Add(neighbour);
            }
        }
        return hits;
    }

    /// <summary>
    /// Enumerates every enemy unit <paramref name="attacker"/> can legally
    /// engage this turn. Empty when the game is over or it is not the turn of
    /// the attacker's side.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The candidate attacker.</param>
    /// <returns>Every enemy unit id the attacker may target.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="state"/> or <paramref name="attacker"/> is null.
    /// </exception>
    public static IReadOnlyList<UnitId> GetLegalTargets(GameState state, Unit attacker)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        if (!TurnRules.CanCommand(state, attacker))
        {
            return [];
        }

        var targets = new List<UnitId>();
        foreach (var other in state.Units.Values)
        {
            if (CanAttack(attacker, other))
            {
                targets.Add(other.Id);
            }
        }
        return targets;
    }
}
