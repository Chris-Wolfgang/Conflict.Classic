using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Rules;

public class ProductionRulesTests : IClassFixture<CatalogFixture>
{
    private static GameState SingleUnitState(
        Unit unit,
        IReadOnlyDictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>>? buildLists = null)
    {
        var tile = new Tile(HexCoord.Zero, Terrain.Plains, Building: null, Owner: null);
        var map = new MapDefinition("one", 1, 1, [tile], buildLists);
        return new GameState(map, TestCatalog.Catalog,
            new Dictionary<UnitId, Unit> { [unit.Id] = unit },
            new Dictionary<HexCoord, Side>(),
            Side.Blue, turnNumber: 1, phase: GamePhase.PlayerTurn,
            new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null, randomSeed: 1);
    }

    // The lists of the original game's first map.
    [Theory]
    [InlineData(BuildingKind.LandFactory, Side.Blue, "us-infantry us-commando m151 us-supply-truck m48 m1a1")]
    [InlineData(BuildingKind.AirFactory, Side.Blue, "us-infantry us-commando us-supply-truck ah1s a7 f16c")]
    [InlineData(BuildingKind.LandFactory, Side.Red, "red-infantry red-commando brdm2 red-supply-truck sa8 t80")]
    [InlineData(BuildingKind.AirFactory, Side.Red, "red-infantry red-commando red-supply-truck mi24 su17 mig29")]
    public async Task Mission_01_offers_the_units_of_the_original_games_first_map(BuildingKind building, Side side, string expected)
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);

        Assert.Equal(expected, string.Join(" ", ProductionRules.ProducibleAt(state, building, side).Select(t => t.Id)));
    }



    [Fact]
    public async Task Both_sides_can_build_units_of_the_same_kinds_and_prices()
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);

        foreach (var building in new[] { BuildingKind.LandFactory, BuildingKind.AirFactory })
        {
            Assert.Equal(Slots(building, Side.Blue), Slots(building, Side.Red));
        }

        IEnumerable<(UnitCategory Category, int Cost)> Slots(BuildingKind building, Side side)
            => ProductionRules.ProducibleAt(state, building, side).Select(t => (t.Category, t.ProductionCost));
    }



    [Fact]
    public void What_a_factory_offers_comes_from_the_map_cheapest_first()
    {
        var lists = new Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>>
        {
            [(BuildingKind.LandFactory, Side.Blue)] = ["f23", "us-infantry", "kc135"],
        };
        var state = SingleUnitState(Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, HexCoord.Zero), lists);

        Assert.Equal(["us-infantry", "kc135", "f23"], ProductionRules.ProducibleAt(state, BuildingKind.LandFactory, Side.Blue).Select(t => t.Id));
        Assert.Empty(ProductionRules.ProducibleAt(state, BuildingKind.LandFactory, Side.Red));
        Assert.Empty(ProductionRules.ProducibleAt(state, BuildingKind.City, Side.Blue));
    }



    [Fact]
    public async Task AffordableAt_when_funds_are_limited_filters_unlocked_slots_by_FP()
    {
        // F.P. doesn't get spent on a build, but it gates which roster
        // slots are visible — units above the player's current F.P. are
        // hidden until they save up enough.
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var start = engine.StartGame(mission, randomSeed: 1);

        var cheapest = ProductionRules.ProducibleAt(start, BuildingKind.LandFactory, Side.Blue)[0];
        var funds = cheapest.ProductionCost; // exact threshold for the cheapest slot
        var state = new GameState(start.Map, start.Catalog, start.Units, start.BuildingOwners,
            start.NextToAct, start.TurnNumber, start.Phase,
            new Dictionary<Side, int> { [Side.Blue] = funds, [Side.Red] = 0 },
            start.Winner, start.RandomSeed);

        var affordable = ProductionRules.AffordableAt(state, BuildingKind.LandFactory, Side.Blue);

        Assert.NotEmpty(affordable);
        Assert.All(affordable, d => Assert.True(d.ProductionCost <= funds));
        Assert.Contains(affordable, d => string.Equals(d.Id, cheapest.Id, StringComparison.Ordinal));
    }

    [Fact]
    public void ProductionCost_when_unit_is_infantry_is_zero_FP_per_manual()
    {
        // Per the NES manual (page 25), infantry F.P. = 0. This makes
        // infantry naturally always-available without any engine special case.
        Assert.Equal(0, TestCatalog.Get("us-infantry").ProductionCost);
        Assert.Equal(0, TestCatalog.Get("red-infantry").ProductionCost);
    }

    [Fact]
    public async Task BuildUnit_when_side_is_broke_succeeds_for_infantry()
    {
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var start = engine.StartGame(mission, randomSeed: 1);
        var broke = new GameState(start.Map, start.Catalog, start.Units, start.BuildingOwners,
            start.NextToAct, start.TurnNumber, start.Phase,
            new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            start.Winner, start.RandomSeed);

        var after = engine.BuildUnit(broke, new HexCoord(5, 7), "us-infantry");

        Assert.Equal(0, after.Funds[Side.Blue]);
        // Infantry is queued like everything else — it materialises on
        // the factory hex at the start of Blue's next turn.
        Assert.True(after.PendingProduction.TryGetValue(Side.Blue, out var pending));
        Assert.Equal("us-infantry", pending!.TypeId);
        Assert.Equal(new HexCoord(5, 7), pending.FactoryCoord);
    }

    [Fact]
    public async Task AffordableAt_when_side_is_broke_still_includes_infantry()
    {
        // Infantry has cost 0 so it is always visible regardless of F.P.
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var start = engine.StartGame(mission, randomSeed: 1);
        var broke = new GameState(start.Map, start.Catalog, start.Units, start.BuildingOwners,
            start.NextToAct, start.TurnNumber, start.Phase,
            new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            start.Winner, start.RandomSeed);

        var land = ProductionRules.AffordableAt(broke, BuildingKind.LandFactory, Side.Blue);
        var air  = ProductionRules.AffordableAt(broke, BuildingKind.AirFactory, Side.Blue);

        Assert.Contains(land, d => d.Category == UnitCategory.Infantry);
        Assert.Contains(air,  d => d.Category == UnitCategory.Infantry);
        // And only infantry — everything else is locked at 0 F.P.
        Assert.All(land, d => Assert.Equal(UnitCategory.Infantry, d.Category));
        Assert.All(air,  d => Assert.Equal(UnitCategory.Infantry, d.Category));
    }

    [Fact]
    public void CanSideProduce_when_a_unit_has_not_moved_returns_true()
    {
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, HexCoord.Zero);

        Assert.True(ProductionRules.CanSideProduce(SingleUnitState(unit), Side.Blue));
    }

    [Fact]
    public void CanSideProduce_when_all_units_have_moved_returns_false()
    {
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, HexCoord.Zero) with { HasMoved = true };

        Assert.False(ProductionRules.CanSideProduce(SingleUnitState(unit), Side.Blue));
    }

    [Theory]
    [InlineData(BuildingKind.LandFactory, true)]
    [InlineData(BuildingKind.AirFactory, true)]
    [InlineData(BuildingKind.Port, true)]
    [InlineData(BuildingKind.City, false)]
    [InlineData(BuildingKind.Hq, false)]
    public void IsProductionBuilding_when_building_is_given_returns_expected(BuildingKind building, bool expected)
    {
        Assert.Equal(expected, ProductionRules.IsProductionBuilding(building));
    }

    [Fact]
    public void ProducibleAt_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => ProductionRules.ProducibleAt(null!, BuildingKind.LandFactory, Side.Blue));
    }

    [Fact]
    public void AffordableAt_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => ProductionRules.AffordableAt(null!, BuildingKind.LandFactory, Side.Blue));
    }

    [Fact]
    public void CanSideProduce_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => ProductionRules.CanSideProduce(null!, Side.Blue));
    }

    [Fact]
    public void ValidateBuild_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => ProductionRules.ValidateBuild(null!, Side.Blue, HexCoord.Zero, "m1a1"));
    }
}
