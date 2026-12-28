using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Combat;

public class RelationsTableTests : IClassFixture<CatalogFixture>
{
    // The manual's RELATIONS chart (pp. 32-33) in its own symbols: one string per
    // Blue row, one symbol per Red column, in the order of RedColumns.
    // ◎ total victory, ○ at advantage, □ equal, △ at disadvantage, × complete defeat.
    [Theory]
    [InlineData("us-infantry",     "□△××××△△××××××××□□×")]
    [InlineData("us-commando",     "○□△×××△△△△××××△×□○×")]
    [InlineData("m151",            "◎○□△×□○△△△△×××××□◎×")]
    [InlineData("m60a3",           "◎◎○□△◎◎□□□□×××△×○◎△")]
    [InlineData("m1a1",            "◎◎○○□◎◎□□□□×××□×○◎△")]
    [InlineData("m247",            "◎○□××□○◎○○○□□□□□◎◎×")]
    [InlineData("m48",             "○○△××△□◎◎◎◎○□□○□◎□×")]
    [InlineData("f4e",             "◎○○□□××□△△△◎○○◎○◎□△")]
    [InlineData("f16c",            "◎○○□□△×○□□△◎◎◎◎◎◎○△")]
    [InlineData("f15e",            "◎○○□□△×○□□△◎◎◎◎◎◎○△")]
    [InlineData("f23",             "◎○○□□△×○○○□◎◎◎◎◎◎○△")]
    [InlineData("a7",              "◎◎◎◎○□△××××□△△○□□◎□")]
    [InlineData("a10",             "◎◎◎◎◎□□△×××○□□○□○◎○")]
    [InlineData("av8b",            "◎◎◎◎◎□□△×××○□□○□○◎○")]
    [InlineData("ah1s",            "◎○◎○□□△××××△△△□△□◎○")]
    [InlineData("ah64",            "◎◎◎◎○□□△×××□□□○□○◎□")]
    [InlineData("kc135",           "□□□△△××××××□△△□△□□△")]
    [InlineData("us-supply-truck", "□△××××□□△△△×××××□□×")]
    [InlineData("[H]",             "◎◎◎○○◎◎○○○○□△△○△○◎□")]
    public void Every_cell_matches_the_manual_from_both_sides(string blueRow, string symbols)
    {
        var cells = new List<char>(symbols);
        Assert.Equal(RedColumns.Length, cells.Count);
        var blue = ChartUnit(Side.Blue, blueRow);

        for (var i = 0; i < RedColumns.Length; i++)
        {
            var red = ChartUnit(Side.Red, RedColumns[i]);
            var (forBlue, forRed) = Tiers[cells[i]];

            Assert.True(forBlue == RelationsTable.Outlook(blue, red), $"{blueRow} attacking {RedColumns[i]} should be {forBlue}");
            Assert.True(forRed == RelationsTable.Outlook(red, blue), $"{RedColumns[i]} attacking {blueRow} should be {forRed}");
        }
    }



    [Fact]
    public void Every_unit_can_hurt_every_enemy_except_infantry_against_tanks_the_A10_and_the_Su25()
    {
        HashSet<string> immuneToInfantry = new(StringComparer.Ordinal) { "m60a3", "m1a1", "a10", "t62", "t80", "su25" };

        foreach (var blueType in TestCatalog.Catalog.ForSide(Side.Blue))
        {
            foreach (var redType in TestCatalog.Catalog.ForSide(Side.Red))
            {
                var blue = Unit.FullStrength(new UnitId(1), Side.Blue, blueType, HexCoord.Zero);
                var red = Unit.FullStrength(new UnitId(2), Side.Red, redType, HexCoord.Zero);

                AssertHurtsUnlessImmune(blue, red);
                AssertHurtsUnlessImmune(red, blue);
            }
        }

        void AssertHurtsUnlessImmune(Unit attacker, Unit defender)
        {
            var hurts = attacker.Type.Id is not ("us-infantry" or "red-infantry") || !immuneToInfantry.Contains(defender.Type.Id);

            Assert.True(hurts == RelationsTable.CanEngage(attacker, defender), $"{attacker.Type.Id} engaging {defender.Type.Id}");
            Assert.True(hurts == RelationsTable.BaseAttack(attacker, defender) > 0, $"{attacker.Type.Id} attacking {defender.Type.Id}");
        }
    }



    [Fact]
    public void CanEngage_rejects_a_missing_unit()
    {
        var unit = ChartUnit(Side.Blue, "m1a1");

        Assert.Throws<ArgumentNullException>("attacker", () => RelationsTable.CanEngage(null!, unit));
        Assert.Throws<ArgumentNullException>("defender", () => RelationsTable.CanEngage(unit, null!));
    }



    [Fact]
    public void A_commander_is_read_from_the_H_row_whatever_its_model()
    {
        var infantry = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, HexCoord.Zero);
        var commander = infantry with { IsCommander = true };
        var t62 = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t62"), HexCoord.Zero);

        Assert.Equal(MatchupTier.CompleteDefeat, RelationsTable.Outlook(infantry, t62));
        Assert.Equal(MatchupTier.AtAdvantage, RelationsTable.Outlook(commander, t62));
    }



    [Theory]
    [InlineData("red-infantry", 11)] // total victory
    [InlineData("brdm2", 8)]         // at advantage
    [InlineData("t62", 6)]           // equal
    [InlineData("mig29", 3)]         // at disadvantage
    [InlineData("sa8", 2)]           // complete defeat
    public void Base_attack_follows_the_tier(string redTypeId, int expected)
    {
        var f4 = ChartUnit(Side.Blue, "f4e");

        Assert.Equal(expected, RelationsTable.BaseAttack(f4, ChartUnit(Side.Red, redTypeId)));
    }



    [Theory]
    [InlineData(UnitCategory.Infantry, 6)]
    [InlineData(UnitCategory.Commando, 8)]
    [InlineData(UnitCategory.Jeep, 6)]
    [InlineData(UnitCategory.BattleTank, 11)]
    [InlineData(UnitCategory.BattleMissileLauncher, 11)]
    [InlineData(UnitCategory.FlakPanzer, 8)]
    [InlineData(UnitCategory.Attacker, 11)]
    [InlineData(UnitCategory.Helicopter, 8)]
    [InlineData(UnitCategory.Fighter, 2)]
    [InlineData(UnitCategory.SupplyVehicle, 2)]
    [InlineData(UnitCategory.SupplyPlane, 2)]
    public void Base_attack_on_a_building_depends_on_the_category(UnitCategory attacker, int expected)
    {
        Assert.Equal(expected, RelationsTable.BaseAttackOnBuilding(attacker));
    }



    [Fact]
    public void Outlook_rejects_units_the_chart_does_not_cover()
    {
        var blue = ChartUnit(Side.Blue, "m1a1");
        var red = ChartUnit(Side.Red, "t80");
        var offChart = red with { Type = red.Type with { Id = "t99" } };
        var blueOffChart = blue with { Type = blue.Type with { Id = "m99" } };

        Assert.Throws<ArgumentNullException>("attacker", () => RelationsTable.Outlook(null!, red));
        Assert.Throws<ArgumentNullException>("defender", () => RelationsTable.Outlook(blue, null!));
        Assert.Throws<ArgumentException>("defender", () => RelationsTable.Outlook(blue, blue));
        Assert.Throws<ArgumentException>("defender", () => RelationsTable.Outlook(blue, offChart));
        Assert.Throws<ArgumentException>("attacker", () => RelationsTable.Outlook(offChart, blue));
        Assert.Throws<ArgumentException>("attacker", () => RelationsTable.Outlook(blueOffChart, red));
        Assert.Throws<ArgumentException>("defender", () => RelationsTable.Outlook(red, blueOffChart));
    }



    private static readonly string[] RedColumns =
    [
        "red-infantry", "red-commando", "brdm2", "t62", "t80", "zsu23", "sa8", "mig23", "mig29", "su27", "mig33",
        "su17", "su25", "yak38", "mi24", "mi28", "il76", "red-supply-truck", CommanderLine,
    ];

    private const string CommanderLine = "[H]";

    private static readonly Dictionary<char, (MatchupTier ForBlue, MatchupTier ForRed)> Tiers = new()
    {
        ['◎'] = (MatchupTier.TotalVictory, MatchupTier.CompleteDefeat),
        ['○'] = (MatchupTier.AtAdvantage, MatchupTier.AtDisadvantage),
        ['□'] = (MatchupTier.Equal, MatchupTier.Equal),
        ['△'] = (MatchupTier.AtDisadvantage, MatchupTier.AtAdvantage),
        ['×'] = (MatchupTier.CompleteDefeat, MatchupTier.TotalVictory),
    };



    private static Unit ChartUnit(Side side, string line)
    {
        var isCommander = string.Equals(line, CommanderLine, StringComparison.Ordinal);
        var commanderModel = side == Side.Blue ? "m1a1" : "t80";
        return Unit.FullStrength(new UnitId(1), side, TestCatalog.Get(isCommander ? commanderModel : line), HexCoord.Zero, isCommander);
    }
}
