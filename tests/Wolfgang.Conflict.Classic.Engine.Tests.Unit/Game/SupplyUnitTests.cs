using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class SupplyUnitTests : IClassFixture<CatalogFixture>
{
    private static GameState BuildStateWithFriendlyCity(Unit unit)
    {
        var tiles = MapDefinition.EnumerateCoords(5, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.City, Owner: Side.Blue)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var map = new MapDefinition("city", 5, 1, tiles);
        var dict = TestCommanders.AddMissing([unit], blueHex: new HexCoord(3, -1), redHex: new HexCoord(4, -2));
        return new GameState(
            map,
            TestCatalog.Catalog,
            dict,
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: 1);
    }

    [Fact]
    public void SupplyUnit_when_unit_is_on_friendly_city_refuels_rearms_and_repairs()
    {
        var engine = new GameEngine();
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0)) with
        {
            Fuel = 2,
            Ammo = 2,
            HitPoints = 5,
        };
        var state = BuildStateWithFriendlyCity(tank);

        var next = engine.SupplyUnit(state, tank.Id);
        var refreshed = next.Units[tank.Id];

        var stats = TestCatalog.Tank;
        Assert.Equal(stats.MaxFuel, refreshed.Fuel);
        Assert.Equal(stats.MaxAmmo, refreshed.Ammo);
        Assert.Equal(10, refreshed.HitPoints);
        Assert.True(refreshed.HasSupplied);
    }

    [Fact]
    public void SupplyUnit_when_unit_already_supplied_this_turn_throws()
    {
        var engine = new GameEngine();
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildStateWithFriendlyCity(tank);
        var next = engine.SupplyUnit(state, tank.Id);

        Assert.Throws<InvalidOperationException>(() => engine.SupplyUnit(next, tank.Id));
    }

    // A tank low on fuel and ammunition beside a truck, with a city one hex
    // away. The Red infantry is next to both hexes, so the tank can attack from either.
    private static GameState BuildStateBetweenTruckAndCity(int seed)
    {
        var tiles = MapDefinition.EnumerateCoords(6, 3)
            .Select(c => new Tile(c, Terrain.Plains, c == new HexCoord(2, 0) ? BuildingKind.City : null, Owner: null));
        Unit[] units =
        [
            Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 1)) with { Fuel = 2, Ammo = 2 },
            Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Get("us-supply-truck"), new HexCoord(0, 1)),
            Unit.FullStrength(new UnitId(3), Side.Red, TestCatalog.Infantry, new HexCoord(2, 1)),
        ];
        return new GameState(
            new MapDefinition("supply", 6, 3, tiles),
            TestCatalog.Catalog,
            TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 2), redHex: new HexCoord(5, -2)),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: seed);
    }



    [Theory]
    [InlineData(false, false, 2)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 7)]
    [InlineData(true, true, 7)]
    public void Attacking_or_being_supplied_costs_one_fuel_a_turn_without_moving(bool attacks, bool isSupplied, int expectedFuel)
    {
        var engine = new GameEngine();
        var id = new UnitId(1);
        var state = BuildStateBetweenTruckAndCity(seed: 1);

        if (attacks)
        {
            state = engine.AttackUnit(state, id, new UnitId(3));
        }
        if (isSupplied)
        {
            state = engine.SupplyUnit(state, id);
        }
        state = engine.EndTurn(state);

        Assert.Equal(expectedFuel, state.Units[id].Fuel);
    }



    [Fact]
    public void Attacking_on_an_empty_tank_leaves_the_fuel_at_zero()
    {
        var engine = new GameEngine();
        var id = new UnitId(1);
        var state = BuildStateBetweenTruckAndCity(seed: 1);
        var units = state.Units.ToDictionary(kv => kv.Key, kv => kv.Value);
        units[id] = units[id] with { Fuel = 0 };
        state = new GameState(
            state.Map,
            state.Catalog,
            units,
            state.BuildingOwners,
            state.NextToAct,
            state.TurnNumber,
            state.Phase,
            state.Funds,
            state.Winner,
            state.RandomSeed);

        state = engine.EndTurn(engine.AttackUnit(state, id, new UnitId(3)));

        Assert.Equal(0, state.Units[id].Fuel);
    }



    [Theory]
    [InlineData(StrategyActionKind.Supply, StrategyActionKind.Attack, null)]
    [InlineData(StrategyActionKind.Attack, StrategyActionKind.Supply, null)]
    [InlineData(StrategyActionKind.Supply, StrategyActionKind.Move, null)]
    [InlineData(StrategyActionKind.Move, StrategyActionKind.Supply, null)]
    [InlineData(StrategyActionKind.Supply, StrategyActionKind.Move, StrategyActionKind.Attack)]
    [InlineData(StrategyActionKind.Move, StrategyActionKind.Supply, StrategyActionKind.Attack)]
    [InlineData(StrategyActionKind.Move, StrategyActionKind.Attack, StrategyActionKind.Supply)]
    public void A_unit_can_be_supplied_once_a_turn_before_or_after_it_moves_and_attacks(
        StrategyActionKind first, StrategyActionKind second, StrategyActionKind? third)
    {
        var engine = new GameEngine();
        var id = new UnitId(1);
        StrategyActionKind?[] orders = [first, second, third];
        var state = BuildStateBetweenTruckAndCity(seed: 1);

        foreach (var order in orders.Where(o => o is not null))
        {
            state = order switch
            {
                StrategyActionKind.Supply => engine.SupplyUnit(state, id),
                StrategyActionKind.Attack => engine.AttackUnit(state, id, new UnitId(3)),
                _ => engine.MoveUnit(state, id, new HexCoord(2, 0)),
            };
            if (order == StrategyActionKind.Supply)
            {
                Assert.Equal(TestCatalog.Tank.MaxFuel, state.Units[id].Fuel);
                Assert.Equal(TestCatalog.Tank.MaxAmmo, state.Units[id].Ammo);
            }
        }

        var tank = state.Units[id];
        Assert.True(tank.HasSupplied);
        Assert.Equal(orders.Contains(StrategyActionKind.Move), tank.HasMoved);
        Assert.Equal(orders.Contains(StrategyActionKind.Attack), tank.HasAttacked);
        Assert.Throws<InvalidOperationException>(() => engine.SupplyUnit(state, id));
    }



    [Fact]
    public void SupplyUnit_when_unit_is_not_on_a_building_throws()
    {
        var engine = new GameEngine();
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var state = BuildStateWithFriendlyCity(tank);

        Assert.Throws<InvalidOperationException>(() => engine.SupplyUnit(state, tank.Id));
    }

    [Fact]
    public void SupplyUnit_when_not_units_turn_throws()
    {
        var engine = new GameEngine();
        var redTank = Unit.FullStrength(new UnitId(1), Side.Red, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildStateWithFriendlyCity(redTank);

        Assert.Throws<InvalidOperationException>(() => engine.SupplyUnit(state, redTank.Id));
    }
}
