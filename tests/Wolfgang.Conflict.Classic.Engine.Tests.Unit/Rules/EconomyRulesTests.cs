using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Rules;

public class EconomyRulesTests
{
    [Theory]
    [InlineData(BuildingKind.City, 100)]
    [InlineData(BuildingKind.Airport, 100)]
    [InlineData(BuildingKind.AirFactory, 0)]
    [InlineData(BuildingKind.Hq, 0)]
    [InlineData(BuildingKind.LandFactory, 0)]
    [InlineData(BuildingKind.Port, 0)]
    public void Only_cities_and_airports_pay_income(BuildingKind building, int expected)
    {
        Assert.Equal(expected, EconomyRules.BuildingIncomePerTurn(building));
    }

    [Theory]
    [InlineData(600, 300)]
    [InlineData(6000, 3000)]
    [InlineData(2400, 1200)]
    [InlineData(6301, 3150)]
    public void LoserPenalty_when_unit_is_lost_is_half_production_cost(int productionCost, int expected)
    {
        Assert.Equal(expected, EconomyRules.LoserPenalty(productionCost));
    }
}
