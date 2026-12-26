using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// The manual's section-4 RELATIONS chart (pp. 32&#x2013;33), copied cell by
/// cell. The chart has one row per Blue model and one column per Red model,
/// plus an [H] row and column for the commander. A Red attacker is read from
/// the same cell, seen from the other side.
/// </summary>
public static class RelationsTable
{
    /// <summary>Position of the commander, the chart's [H] row and column.</summary>
    private const int CommanderIndex = 18;

    /// <summary>
    /// Blue rows against Red columns. V = total victory, A = at advantage,
    /// E = equal strength, D = at disadvantage, X = complete defeat.
    /// </summary>
    private static readonly string[] Chart =
    [
        // Red columns:  F.S., C.S., BRDM-2, T-62, T-80, ZSU-23, SA-8 | MiG-23, MiG-29, Su-27, MiG-33 |
        //               Su-17, Su-25, Yak-38 | Mi-24, Mi-28 | IL-76, Supplier | T-80 [H]
        "EDXXXXDDXXXXXXXXEEX", // F.S. (infantry)
        "AEDXXXDDDDXXXXDXEAX", // C.S. (commando)
        "VAEDXEADDDDXXXXXEVX", // M151
        "VVAEDVVEEEEXXXDXAVD", // M60A3
        "VVAAEVVEEEEXXXEXAVD", // M1A1
        "VAEXXEAVAAAEEEEEVVX", // M247
        "AADXXDEVVVVAEEAEVEX", // M48
        "VAAEEXXEDDDVAAVAVED", // F-4E
        "VAAEEDXAEEDVVVVVVAD", // F-16C
        "VAAEEDXAEEDVVVVVVAD", // F-15E
        "VAAEEDXAAAEVVVVVVAD", // F-23
        "VVVVAEDXXXXEDDAEEVE", // A-7
        "VVVVVEEDXXXAEEAEAVA", // A-10
        "VVVVVEEDXXXAEEAEAVA", // AV-8B
        "VAVAEEDXXXXDDDEDEVA", // AH-1S
        "VVVVAEEDXXXEEEAEAVE", // AH-64
        "EEEDDXXXXXXEDDEDEED", // KC-135
        "EDXXXXEEDDDXXXXXEEX", // Supplier
        "VVVAAVVAAAAEDDADAVE", // M1A1 [H] (commander)
    ];

    /// <summary>
    /// The chart's FACTORY column, one letter per Blue row. The FACTORY row
    /// says the same for the Red models, so a model and its counterpart fare
    /// equally well against a factory.
    /// </summary>
    private const string AgainstFactory = "XXDAADXAAAAAVVAVXXV";

    /// <summary>
    /// The row of each Blue model and the column of each Red model. The two
    /// rosters mirror each other, so a model and its counterpart share a number.
    /// </summary>
    private static readonly Dictionary<string, int> ChartIndex = new(StringComparer.Ordinal)
    {
        ["us-infantry"] = 0, ["red-infantry"] = 0,
        ["us-commando"] = 1, ["red-commando"] = 1,
        ["m151"] = 2, ["brdm2"] = 2,
        ["m60a3"] = 3, ["t62"] = 3,
        ["m1a1"] = 4, ["t80"] = 4,
        ["m247"] = 5, ["zsu23"] = 5,
        ["m48"] = 6, ["sa8"] = 6,
        ["f4e"] = 7, ["mig23"] = 7,
        ["f16c"] = 8, ["mig29"] = 8,
        ["f15e"] = 9, ["su27"] = 9,
        ["f23"] = 10, ["mig33"] = 10,
        ["a7"] = 11, ["su17"] = 11,
        ["a10"] = 12, ["su25"] = 12,
        ["av8b"] = 13, ["yak38"] = 13,
        ["ah1s"] = 14, ["mi24"] = 14,
        ["ah64"] = 15, ["mi28"] = 15,
        ["kc135"] = 16, ["il76"] = 16,
        ["us-supply-truck"] = 17, ["red-supply-truck"] = 17,
    };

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

        var attackerIndex = IndexOf(attacker, nameof(attacker));
        var defenderIndex = IndexOf(defender, nameof(defender));

        return attacker.Side == Side.Blue
            ? BlueOutlook(attackerIndex, defenderIndex)
            : SeenFromOtherSide(BlueOutlook(defenderIndex, attackerIndex));
    }

    /// <summary>
    /// Base attack value (0&#x2013;15 scale) derived from the matchup tier, or 0
    /// if the attacker cannot hurt the defender (<see cref="CanEngage"/>).
    /// </summary>
    /// <param name="attacker">The attacking unit.</param>
    /// <param name="defender">The defending unit.</param>
    /// <param name="weapon">The weapon <paramref name="attacker"/> uses.</param>
    /// <returns>The base attack value of <paramref name="attacker"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Both units are on the same side, or a unit's model is not on the chart.
    /// </exception>
    public static int BaseAttack(Unit attacker, Unit defender, Weapon weapon)
    {
        var outlook = WithWeapon(Outlook(attacker, defender), attacker, weapon);
        return CanEngage(attacker, defender) ? BaseAttack(outlook) : 0;
    }

    /// <summary>
    /// Adjusts what the chart says about <paramref name="attacker"/> for the
    /// weapon it uses. The chart rates a unit with its special weapon, so the
    /// gun of such a unit is one tier worse. A unit that only has a gun is rated
    /// with that.
    /// </summary>
    /// <param name="outlook">The chart's outlook for <paramref name="attacker"/>.</param>
    /// <param name="attacker">The unit that fires.</param>
    /// <param name="weapon">The weapon it uses.</param>
    /// <returns>The outlook with <paramref name="weapon"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    public static MatchupTier WithWeapon(MatchupTier outlook, Unit attacker, Weapon weapon)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        return weapon == Weapon.Gun && attacker.Type.SpecialWeapon is not null && outlook > MatchupTier.CompleteDefeat
            ? outlook - 1
            : outlook;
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

        return TierOf(AgainstFactory[IndexOf(attacker, nameof(attacker))]);
    }

    /// <summary>Base attack value of a side that has the given outlook.</summary>
    internal static int BaseAttack(MatchupTier outlook) => outlook switch
    {
        MatchupTier.TotalVictory => 11,
        MatchupTier.AtAdvantage => 8,
        MatchupTier.Equal => 6,
        MatchupTier.AtDisadvantage => 3,
        _ => 2,
    };

    private static int IndexOf(Unit unit, string paramName)
    {
        if (unit.IsCommander)
        {
            return CommanderIndex;
        }

        return ChartIndex.TryGetValue(unit.Type.Id, out var index)
            ? index
            : throw new ArgumentException($"Unit type '{unit.Type.Id}' is not on the RELATIONS chart.", paramName);
    }

    private static MatchupTier BlueOutlook(int blueRow, int redColumn) => TierOf(Chart[blueRow][redColumn]);

    private static MatchupTier TierOf(char letter) => letter switch
    {
        'V' => MatchupTier.TotalVictory,
        'A' => MatchupTier.AtAdvantage,
        'E' => MatchupTier.Equal,
        'D' => MatchupTier.AtDisadvantage,
        _ => MatchupTier.CompleteDefeat,
    };

    /// <summary>The outlook the opponent has when one side has <paramref name="tier"/>.</summary>
    internal static MatchupTier SeenFromOtherSide(MatchupTier tier) => tier switch
    {
        MatchupTier.TotalVictory => MatchupTier.CompleteDefeat,
        MatchupTier.AtAdvantage => MatchupTier.AtDisadvantage,
        MatchupTier.AtDisadvantage => MatchupTier.AtAdvantage,
        MatchupTier.CompleteDefeat => MatchupTier.TotalVictory,
        _ => MatchupTier.Equal,
    };
}
