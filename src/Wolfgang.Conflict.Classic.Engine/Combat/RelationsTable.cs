using System;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// Reads the manual's section-4 RELATIONS chart (pp. 32&#x2013;33).
/// The chart has one row per Blue model and one column per Red model, plus an
/// [H] row and column for the commander. A Red attacker is read from the same
/// cell, seen from the other side.
/// The chart is advice about who should win. Battles follow the original game's
/// own values (<see cref="BattleProfile"/>), which it does not always match.
/// </summary>
public static class RelationsTable
{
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
    /// Returns the pre-combat outlook of a unit that attacks a factory, as the
    /// manual's RELATIONS chart gives it. A commander is read from the [H] line.
    /// </summary>
    /// <param name="attacker">The attacking unit.</param>
    /// <returns>The outlook for <paramref name="attacker"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    /// <exception cref="ArgumentException">The unit's model is not on the chart.</exception>
    public static MatchupTier OutlookAgainstFactory(Unit attacker)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        return RowOf(attacker, nameof(attacker)).Factory;
    }

    private static MatchupTier BlueOutlook(Unit blue, Unit red, string blueName, string redName)
    {
        return RowOf(blue, blueName).Against(red) ?? throw NotOnChart(red, redName);
    }



    private static RelationsRow RowOf(Unit unit, string paramName)
        => RelationsChart.RowOf(unit) ?? throw NotOnChart(unit, paramName);



    private static ArgumentException NotOnChart(Unit unit, string paramName)
        => new($"Unit type '{unit.Type.Id}' is not on the RELATIONS chart.", paramName);



    /// <summary>The outlook the opponent has when one side has <paramref name="tier"/>.</summary>
    private static MatchupTier SeenFromOtherSide(MatchupTier tier) => tier switch
    {
        MatchupTier.TotalVictory => MatchupTier.CompleteDefeat,
        MatchupTier.AtAdvantage => MatchupTier.AtDisadvantage,
        MatchupTier.AtDisadvantage => MatchupTier.AtAdvantage,
        MatchupTier.CompleteDefeat => MatchupTier.TotalVictory,
        _ => MatchupTier.Equal,
    };
}
