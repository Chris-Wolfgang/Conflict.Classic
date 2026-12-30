using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class EndTurnTests : IClassFixture<CatalogFixture>
{
    [Fact]
    public async Task EndTurn_when_called_swaps_active_side()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        var next = engine.EndTurn(state);

        Assert.Equal(Side.Red, next.NextToAct);
        Assert.Equal(1, next.TurnNumber);
    }

    [Fact]
    public async Task EndTurn_when_called_twice_increments_turn_number_for_blue()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        var afterRed = engine.EndTurn(engine.EndTurn(state));

        Assert.Equal(Side.Blue, afterRed.NextToAct);
        Assert.Equal(2, afterRed.TurnNumber);
    }

    [Fact]
    public async Task EndTurn_when_called_refreshes_per_turn_fields_for_incoming_side()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        // Mark a Red unit as having moved/attacked/supplied. When Blue ends
        // its turn Red is the incoming side, so the flags are cleared.
        var redUnit = state.Units.Values.First(u => u.Side == Side.Red);
        var modified = state.Units[redUnit.Id] with { HasMoved = true, HasAttacked = true, HasSupplied = true };
        var modifiedUnits = new Dictionary<UnitId, Unit>();
        foreach (var kv in state.Units)
        {
            modifiedUnits[kv.Key] = kv.Key == redUnit.Id ? modified : kv.Value;
        }
        var withRedFlagged = new GameState(
            state.Map, state.Catalog, modifiedUnits, state.BuildingOwners,
            state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed);

        var afterBlueEnded = engine.EndTurn(withRedFlagged);

        var redAfter = afterBlueEnded.Units[redUnit.Id];
        Assert.False(redAfter.HasMoved);
        Assert.False(redAfter.HasAttacked);
        Assert.False(redAfter.HasSupplied);
    }

    [Fact]
    public async Task Factories_pay_no_income()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        // Blue ends its turn, so Red would be paid. At the start of mission 01
        // it owns both kinds of factory; the cities and airports are neutral.
        var after = engine.EndTurn(state);

        // Both still have exactly their starting F.P.
        Assert.Equal(10000, after.Funds[Side.Red]);
        Assert.Equal(5000, after.Funds[Side.Blue]);
    }

    [Fact]
    public async Task EndTurn_when_unit_moved_this_turn_drains_one_fuel()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        // Move Blue's infantry one hex.
        var infantry = state.Units.Values.Single(u => u.Side == Side.Blue && u.Type == TestCatalog.Infantry);
        var fuelBefore = infantry.Fuel;
        state = engine.MoveUnit(state, infantry.Id, new HexCoord(4, 5));
        Assert.Equal(fuelBefore, state.Units[infantry.Id].Fuel); // not yet drained

        state = engine.EndTurn(state); // Blue ends -> drain happens for Blue units that acted

        Assert.Equal(fuelBefore - 1, state.Units[infantry.Id].Fuel);
    }

    [Fact]
    public async Task EndTurn_when_unit_did_not_act_does_not_drain_fuel()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);

        var blueIdle = state.Units.Values.Single(u => u.Side == Side.Blue && u.Type == TestCatalog.Get("ah1s"));
        var fuelBefore = blueIdle.Fuel;

        state = engine.EndTurn(state);

        Assert.Equal(fuelBefore, state.Units[blueIdle.Id].Fuel);
    }

    [Fact]
    public async Task EndTurn_when_game_over_throws()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 1);
        var over = new GameState(state.Map, state.Catalog, state.Units, state.BuildingOwners,
            state.NextToAct, state.TurnNumber, GamePhase.GameOver,
            state.Funds, Side.Blue, state.RandomSeed);

        Assert.Throws<InvalidOperationException>(() => engine.EndTurn(over));
    }



    [Fact]
    public void A_produced_unit_never_gets_the_id_of_a_destroyed_unit()
    {
        var engine = new GameEngine();
        var factory = new HexCoord(5, 0);
        var map = new MapDefinition
        (
            "ids",
            10,
            5,
            MapDefinition
                .EnumerateCoords(10, 5)
                .Select(c => c == factory
                    ? new Tile(c, Terrain.Plains, BuildingKind.AirFactory, Side.Red)
                    : new Tile(c, Terrain.Plains, Building: null, Owner: null))
        );
        var blue = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0), isCommander: true);
        var redCommander = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Tank, new HexCoord(9, 0), isCommander: true);
        var victim = Unit.FullStrength(new UnitId(3), Side.Red, TestCatalog.Infantry, new HexCoord(1, 0)) with { HitPoints = 1 };
        var state = new GameState
        (
            map,
            TestCatalog.Catalog,
            new[] { blue, redCommander, victim }.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: 7,
            pendingProduction: new Dictionary<Side, PendingProductionOrder> { [Side.Red] = new(factory, "mig23") }
        );

        var afterKill = engine.AttackUnit(state, blue.Id, victim.Id);
        var redTurn = engine.EndTurn(afterKill);

        Assert.False(afterKill.Units.ContainsKey(victim.Id));
        var produced = Assert.Single(redTurn.Units.Values, u => u.Coord == factory);
        Assert.Equal(new UnitId(4), produced.Id);
    }



    private static readonly HexCoord CityHex = new(2, 0);
    private static readonly HexCoord RedAirFactoryHex = new(5, 0);
    private static readonly HexCoord RedAirportHex = new(7, 0);



    /// <summary>A plains map with a neutral city, a Red air factory and a Red airport; Blue to act, 0 F.P. each.</summary>
    private static GameState BoardWithBuildings(
        IReadOnlyDictionary<HexCoord, Side>? owners = null,
        IReadOnlyDictionary<HexCoord, int>? hitPoints = null,
        IReadOnlyDictionary<Side, PendingProductionOrder>? pending = null,
        params Unit[] units)
    {
        var buildings = new Dictionary<HexCoord, (BuildingKind Kind, Side? Owner)>
        {
            [CityHex] = (BuildingKind.City, null),
            [RedAirFactoryHex] = (BuildingKind.AirFactory, Side.Red),
            [RedAirportHex] = (BuildingKind.Airport, Side.Red),
        };
        var tiles = MapDefinition
            .EnumerateCoords(10, 5)
            .Select(c => buildings.TryGetValue(c, out var b)
                ? new Tile(c, Terrain.Plains, b.Kind, b.Owner)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        return new GameState
        (
            new MapDefinition("buildings", 10, 5, tiles),
            TestCatalog.Catalog,
            TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 4), redHex: new HexCoord(9, -4)),
            owners ?? new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: 7,
            buildingHitPoints: hitPoints,
            pendingProduction: pending
        );
    }



    private static Dictionary<Side, PendingProductionOrder> RedOrder()
        => new() { [Side.Red] = new PendingProductionOrder(RedAirFactoryHex, "mig23") };



    [Fact]
    public void Ending_the_turn_on_a_neutral_city_captures_it_and_pays_from_the_next_own_turn()
    {
        var engine = new GameEngine();
        var infantry = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, CityHex);

        var redTurn = engine.EndTurn(BoardWithBuildings(units: infantry));
        var blueTurn = engine.EndTurn(redTurn);

        Assert.Equal(Side.Blue, redTurn.GetBuildingOwner(CityHex));
        Assert.Equal(0, redTurn.Funds[Side.Blue]);
        Assert.Equal(100, blueTurn.Funds[Side.Blue]);
    }



    [Fact]
    public void A_building_captured_this_turn_no_longer_pays_its_old_owner()
    {
        var infantry = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, CityHex);
        var owners = new Dictionary<HexCoord, Side> { [CityHex] = Side.Red };

        var redTurn = new GameEngine().EndTurn(BoardWithBuildings(owners, units: infantry));

        // Red is paid for its airport only.
        Assert.Equal(Side.Blue, redTurn.GetBuildingOwner(CityHex));
        Assert.Equal(100, redTurn.Funds[Side.Red]);
    }



    [Theory]
    [InlineData(15, 100)]
    [InlineData(0, 0)]
    public void A_destroyed_building_pays_no_income(int hitPoints, int expectedIncome)
    {
        var state = BoardWithBuildings(hitPoints: new Dictionary<HexCoord, int> { [RedAirportHex] = hitPoints });

        var redTurn = new GameEngine().EndTurn(state);

        Assert.Equal(expectedIncome, redTurn.Funds[Side.Red]);
    }



    [Fact]
    public void A_pending_order_is_dropped_when_a_unit_stands_on_the_factory()
    {
        var blocker = Unit.FullStrength(new UnitId(1), Side.Red, TestCatalog.Fighter, RedAirFactoryHex);

        AssertRedOrderIsDropped(BoardWithBuildings(pending: RedOrder(), units: blocker));
    }



    [Fact]
    public void A_pending_order_is_dropped_when_the_factory_is_destroyed()
    {
        AssertRedOrderIsDropped(BoardWithBuildings(hitPoints: new Dictionary<HexCoord, int> { [RedAirFactoryHex] = 0 }, pending: RedOrder()));
    }



    [Fact]
    public void A_pending_order_is_dropped_when_the_factory_has_changed_hands()
    {
        AssertRedOrderIsDropped(BoardWithBuildings(owners: new Dictionary<HexCoord, Side> { [RedAirFactoryHex] = Side.Blue }, pending: RedOrder()));
    }



    [Fact]
    public void A_pending_order_for_a_type_missing_from_the_catalog_is_dropped()
    {
        var order = new Dictionary<Side, PendingProductionOrder> { [Side.Red] = new(RedAirFactoryHex, "does-not-exist") };

        AssertRedOrderIsDropped(BoardWithBuildings(pending: order));
    }



    private static void AssertRedOrderIsDropped(GameState state)
    {
        var redTurn = new GameEngine().EndTurn(state);

        Assert.Equal(state.Units.Keys.OrderBy(id => id.Value), redTurn.Units.Keys.OrderBy(id => id.Value));
        Assert.False(redTurn.PendingProduction.ContainsKey(Side.Red));
    }
}
