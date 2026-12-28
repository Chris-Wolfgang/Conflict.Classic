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

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class BuildUnitTests : IClassFixture<CatalogFixture>
{
    private static async Task<(GameEngine engine, GameState state)> StartMission01WithFunds(int blueFunds = 10000)
    {
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var state = engine.StartGame(mission, randomSeed: 1);
        state = new GameState(state.Map, state.Catalog, state.Units, state.BuildingOwners,
            state.NextToAct, state.TurnNumber, state.Phase,
            new Dictionary<Side, int> { [Side.Blue] = blueFunds, [Side.Red] = state.Funds[Side.Red] },
            state.Winner, state.RandomSeed);
        return (engine, state);
    }

    private static HexCoord BlueFactory { get; } = new(5, 7);
    private static HexCoord BlueAirbase { get; } = new(5, 6);

    /// <summary>A unit the land factory of Mission 01 can build.</summary>
    private static UnitTypeDefinition Sam => TestCatalog.Get("m48");

    [Fact]
    public async Task BuildUnit_when_order_is_legal_queues_pending_order_without_deducting_funds()
    {
        // Building is free per the original game. F.P. ProductionCost is
        // the loser-penalty value, not a price tag.
        var (engine, state) = await StartMission01WithFunds();

        var next = engine.BuildUnit(state, BlueFactory, Sam.Id);

        Assert.Equal(10000, next.Funds[Side.Blue]);
        // The unit is NOT yet on the map — it lives in PendingProduction.
        Assert.DoesNotContain(next.Units.Values, u => u.Coord == BlueFactory);
        Assert.True(next.PendingProduction.TryGetValue(Side.Blue, out var pending));
        Assert.Equal(BlueFactory, pending.FactoryCoord);
        Assert.Equal(Sam.Id, pending.TypeId);
    }

    [Fact]
    public async Task BuildUnit_when_next_blue_turn_starts_materialises_pending_order()
    {
        var (engine, state) = await StartMission01WithFunds();

        var afterBuild = engine.BuildUnit(state, BlueFactory, Sam.Id);
        // Blue ends turn -> Red plays -> Red ends turn -> back to Blue.
        var afterBlueEnd = engine.EndTurn(afterBuild);
        var backToBlue = engine.EndTurn(afterBlueEnd);

        var fresh = backToBlue.Units.Values.Single(u => u.Coord == BlueFactory);
        Assert.Equal(Sam, fresh.Type);
        Assert.Equal(Side.Blue, fresh.Side);
        // The pending order is cleared once materialised.
        Assert.False(backToBlue.PendingProduction.ContainsKey(Side.Blue));
        // And the freshly-produced unit starts the turn with full movement.
        Assert.False(fresh.HasMoved);
        Assert.False(fresh.HasAttacked);
        Assert.Equal(fresh.Type.MovementPoints, fresh.MovesRemaining);
    }

    [Fact]
    public async Task BuildUnit_when_unit_stands_on_airbase_is_blocked()
    {
        var (engine, state) = await StartMission01WithFunds();
        // The starting placements no longer park a unit on the Blue Airbase
        // (so production isn't permanently blocked turn one). Manually park
        // the AH-1S there to verify the occupancy rule still bites.
        var ah1s = state.Units.Values.First(u => string.Equals(u.Type.Id, "ah1s", StringComparison.Ordinal) && u.Side == Side.Blue);
        var newUnits = new Dictionary<UnitId, Unit>();
        foreach (var kv in state.Units)
        {
            newUnits[kv.Key] = kv.Value;
        }
        newUnits[ah1s.Id] = ah1s with { Coord = BlueAirbase };
        var blocked = new GameState(state.Map, state.Catalog, newUnits, state.BuildingOwners,
            state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed);

        Assert.Throws<InvalidOperationException>(() => engine.BuildUnit(blocked, BlueAirbase, TestCatalog.Get("f16c").Id));
    }

    [Fact]
    public async Task BuildUnit_when_kind_not_producible_at_building_throws()
    {
        var (engine, state) = await StartMission01WithFunds();
        // Factories don't produce air units.
        Assert.Throws<InvalidOperationException>(() => engine.BuildUnit(state, BlueFactory, TestCatalog.Get("f16c").Id));
    }

    [Fact]
    public async Task A_build_is_rejected_when_the_side_has_one_FP_less_than_the_unlock_threshold()
    {
        // Building is free, but F.P. is the threshold that unlocks a slot.
        var (engine, state) = await StartMission01WithFunds(blueFunds: Sam.ProductionCost - 1);

        var ex = Assert.Throws<InvalidOperationException>(() => engine.BuildUnit(state, BlueFactory, Sam.Id));

        Assert.Contains("F.P.", ex.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task A_build_at_exactly_the_unlock_threshold_is_queued_and_costs_nothing()
    {
        var threshold = Sam.ProductionCost;
        var (engine, state) = await StartMission01WithFunds(blueFunds: threshold);

        var next = engine.BuildUnit(state, BlueFactory, Sam.Id);

        Assert.Equal(threshold, next.Funds[Side.Blue]);
        Assert.True(next.PendingProduction.ContainsKey(Side.Blue));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    [InlineData(4600)]
    [InlineData(5000)]
    [InlineData(10000)]
    public async Task BuildUnit_accepts_exactly_the_types_AffordableAt_offers(int blueFunds)
    {
        var (engine, state) = await StartMission01WithFunds(blueFunds);

        foreach (var (kind, hex) in new[] { (BuildingKind.LandFactory, BlueFactory), (BuildingKind.AirFactory, BlueAirbase) })
        {
            var offered = ProductionRules
                .AffordableAt(state, kind, Side.Blue)
                .Select(d => d.Id);
            var accepted = ProductionRules
                .ProducibleAt(state, kind, Side.Blue)
                .Where(d => Record.Exception(() => engine.BuildUnit(state, hex, d.Id)) is null)
                .Select(d => d.Id);

            Assert.Equal(offered, accepted);
        }
    }

    [Fact]
    public async Task BuildUnit_when_all_units_have_moved_throws()
    {
        var (engine, state) = await StartMission01WithFunds();
        var movedUnits = new Dictionary<UnitId, Unit>();
        foreach (var kv in state.Units)
        {
            movedUnits[kv.Key] = kv.Value.Side == Side.Blue
                ? kv.Value with { HasMoved = true }
                : kv.Value;
        }
        var allMoved = new GameState(state.Map, state.Catalog, movedUnits, state.BuildingOwners,
            state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed);

        Assert.Throws<InvalidOperationException>(() => engine.BuildUnit(allMoved, BlueFactory, Sam.Id));
    }

    [Fact]
    public async Task BuildUnit_when_order_is_queued_unit_is_not_on_map_until_next_turn()
    {
        // Deferred materialisation makes the original "fresh unit can't
        // act on the build turn" rule implicit — the unit simply doesn't
        // exist on the board until the side's next turn starts.
        var (engine, state) = await StartMission01WithFunds();

        var next = engine.BuildUnit(state, BlueFactory, Sam.Id);

        Assert.DoesNotContain(next.Units.Values, u => u.Coord == BlueFactory);
    }

    [Fact]
    public async Task BuildUnit_when_side_already_built_this_turn_throws()
    {
        // The manual restricts production to a single unit per turn across
        // all of a side's factories.
        var (engine, state) = await StartMission01WithFunds();

        var afterFirst = engine.BuildUnit(state, BlueFactory, Sam.Id);

        Assert.True(afterFirst.HasBuiltThisTurn(Side.Blue));
        Assert.Equal(BlueFactory, afterFirst.GetBuildHexThisTurn(Side.Blue));
        // A second build attempt (even of free infantry) must be rejected.
        Assert.Throws<InvalidOperationException>(
            () => engine.BuildUnit(afterFirst, BlueFactory, TestCatalog.Infantry.Id));
        Assert.Throws<InvalidOperationException>(
            () => engine.BuildUnit(afterFirst, BlueAirbase, TestCatalog.Infantry.Id));
    }

    [Fact]
    public async Task A_commander_tank_gets_its_six_moves_back_each_turn()
    {
        var (engine, state) = await StartMission01WithFunds(blueFunds: 0);

        var backToBlue = engine.EndTurn(engine.EndTurn(state));

        var commander = Assert.Single(backToBlue.Units.Values, u => u.Side == Side.Blue && u.IsCommander);
        Assert.Equal(6, commander.MovesRemaining);
    }



    [Fact]
    public async Task EndTurn_when_side_built_this_turn_clears_one_build_per_turn_flag()
    {
        var (engine, state) = await StartMission01WithFunds();

        var afterBuild = engine.BuildUnit(state, BlueFactory, Sam.Id);
        var afterEndTurn = engine.EndTurn(afterBuild);

        // After Blue ends its turn the flag is cleared so Red can build,
        // and Blue gets a fresh build next turn as well.
        Assert.False(afterEndTurn.HasBuiltThisTurn(Side.Blue));
        Assert.False(afterEndTurn.HasBuiltThisTurn(Side.Red));
    }
}
