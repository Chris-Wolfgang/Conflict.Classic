using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Strategy;

public class GoodMatchupsTests : IClassFixture<CatalogFixture>
{
    // In alphabetical order, as the tests list what they find.
    private const string AntiAir = "mig23 mig29 mig33 sa8 su27 zsu23";
    private const string AntiAirOrCommando = "mig23 mig29 mig33 red-commando sa8 su27 zsu23";
    private const string GroundAttack = "mi24 mi28 su17 su25 t62 t80 yak38";
    private const string AllButSupplyAndSa8 = "brdm2 mi24 mi28 mig23 mig29 mig33 red-commando red-infantry su17 su25 su27 t62 t80 yak38 zsu23";



    [Theory]
    [InlineData("f4e", AntiAirOrCommando)]
    [InlineData("f23", AntiAirOrCommando)]
    [InlineData("kc135", AntiAirOrCommando)]
    [InlineData("a10", AntiAir)]
    [InlineData("ah64", AntiAir)]
    [InlineData("m1a1", GroundAttack)]
    [InlineData("m60a3", GroundAttack)]
    [InlineData("m151", "brdm2 t62 t80 zsu23")]
    [InlineData("m247", "t62 t80 zsu23")]
    [InlineData("m48", "brdm2 red-commando t62 t80 zsu23")]
    [InlineData("us-infantry", AllButSupplyAndSa8)]
    [InlineData("us-commando", AllButSupplyAndSa8)]
    [InlineData("us-supply-truck", AllButSupplyAndSa8)]
    public void Only_the_models_the_original_sends_are_good_against_a_target(string target, string attackers)
    {
        var good = TestCatalog.Catalog.All
            .Where(type => type.Side == Side.Red && GoodMatchups.IsGood(type, TestCatalog.Get(target)))
            .Select(type => type.Id);

        Assert.Equal(attackers, List(good));
    }



    [Fact]
    public void Everything_but_soldiers_and_supply_vehicles_is_good_against_a_factory()
    {
        var bad = TestCatalog.Catalog.All
            .Where(type => type.Side == Side.Red && !GoodMatchups.IsGoodAgainstFactory(type))
            .Select(type => type.Id);

        Assert.Equal("il76 red-commando red-infantry red-supply-truck", List(bad));
    }



    private static string List(IEnumerable<string> ids) => string.Join(" ", ids.OrderBy(id => id, StringComparer.Ordinal));
}
