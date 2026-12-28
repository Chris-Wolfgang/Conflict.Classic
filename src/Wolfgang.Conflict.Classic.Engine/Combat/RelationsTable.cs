using System;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// Reads the manual's section-4 RELATIONS chart (pp. 32&#x2013;33).
/// The chart has one row per Blue model and one column per Red model, plus an
/// [H] row and column for the commander. A Red attacker is read from the same
/// cell, seen from the other side.
/// </summary>
/// <remarks>
/// The chart's FACTORY row and column are not used: attacking a building
/// follows <see cref="BaseAttackOnBuilding"/>.
/// </remarks>
public static class RelationsTable
{
    /// <summary>
    /// True if <paramref name="attacker"/> can damage <paramref name="defender"/>
    /// at all. Infantry has no weapon that hurts a battle tank, an A-10 or an
    /// Su-25; every other pair can fight.
    /// </summary>
    /// <remarks>
    /// The chart gives those infantry matchups as complete defeat, which would
    /// still do a little damage.
    /// </remarks>
    /// <param name="attacker">The attacking unit.</param>
    /// <param name="defender">The defending unit.</param>
    /// <returns><see langword="true"/> if an attack can do damage.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    public static bool CanEngage(Unit attacker, Unit defender)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (defender is null)
        {
            throw new ArgumentNullException(nameof(defender));
        }

        return attacker.Category != UnitCategory.Infantry
            || (defender.Category != UnitCategory.BattleTank && defender.Type.Id is not ("a10" or "su25"));
    }

    /// <summary>
    /// Returns the pre-combat matchup outlook from the attacker's perspective,
    /// as the manual's RELATIONS chart gives it.
    /// </summary>
    /// <remarks>
    /// A commander is always read from the [H] row or column, whatever its
    /// model. A model fielded by the side that does not own it is read as its
    /// counterpart on the other roster; no mission does that.
    /// </remarks>
    /// <param name="attacker">The attacking unit.</param>
    /// <param name="defender">The defending unit.</param>
    /// <returns>The outlook for <paramref name="attacker"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Both units are on the same side, or a unit's model is not on the chart.
    /// </exception>
    public static MatchupTier Outlook(Unit attacker, Unit defender)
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
            throw new ArgumentException("The chart only covers units on opposite sides.", nameof(defender));
        }

        return attacker.Side == Side.Blue
            ? BlueOutlook(attacker, defender, nameof(attacker), nameof(defender))
            : SeenFromOtherSide(BlueOutlook(defender, attacker, nameof(defender), nameof(attacker)));
    }

    /// <summary>
    /// Base attack value (0&#x2013;15 scale) derived from the matchup tier, or 0
    /// if the attacker cannot hurt the defender (<see cref="CanEngage"/>).
    /// </summary>
    /// <param name="attacker">The attacking unit.</param>
    /// <param name="defender">The defending unit.</param>
    /// <returns>The base attack value of <paramref name="attacker"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Both units are on the same side, or a unit's model is not on the chart.
    /// </exception>
    public static int BaseAttack(Unit attacker, Unit defender) => Outlook(attacker, defender) switch
    {
        _ when !CanEngage(attacker, defender) => 0,
        MatchupTier.TotalVictory => 11,
        MatchupTier.AtAdvantage => 8,
        MatchupTier.Equal => 6,
        MatchupTier.AtDisadvantage => 3,
        _ => 2,
    };

    /// <summary>
    /// Base attack value (0&#x2013;15 scale) of a unit of the given category
    /// against a building. This is the game's own scale, not the chart's
    /// FACTORY column.
    /// </summary>
    internal static int BaseAttackOnBuilding(UnitCategory attacker) => attacker switch
    {
        UnitCategory.BattleMissileLauncher or UnitCategory.BattleTank or UnitCategory.Attacker => 11,
        UnitCategory.Commando or UnitCategory.FlakPanzer or UnitCategory.Helicopter => 8,
        UnitCategory.Fighter or UnitCategory.SupplyVehicle or UnitCategory.SupplyPlane => 2,
        _ => 6,
    };

    private static MatchupTier BlueOutlook(Unit blue, Unit red, string blueName, string redName)
    {
        var row = RelationsChart.RowOf(blue) ?? throw NotOnChart(blue, blueName);
        return row.Against(red) ?? throw NotOnChart(red, redName);
    }



    private static ArgumentException NotOnChart(Unit unit, string paramName)
        => new($"Unit type '{unit.Type.Id}' is not on the RELATIONS chart.", paramName);



    private static MatchupTier SeenFromOtherSide(MatchupTier tier) => tier switch
    {
        MatchupTier.TotalVictory => MatchupTier.CompleteDefeat,
        MatchupTier.AtAdvantage => MatchupTier.AtDisadvantage,
        MatchupTier.AtDisadvantage => MatchupTier.AtAdvantage,
        MatchupTier.CompleteDefeat => MatchupTier.TotalVictory,
        _ => MatchupTier.Equal,
    };
}
