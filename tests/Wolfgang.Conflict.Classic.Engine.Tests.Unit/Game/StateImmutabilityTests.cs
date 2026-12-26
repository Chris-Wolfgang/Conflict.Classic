using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

/// <summary>
/// Every engine command must return a new state and leave the one it was given
/// untouched, because callers keep and compare old states.
/// </summary>
public class StateImmutabilityTests : IClassFixture<CatalogFixture>
{
    private static readonly HexCoord CityHex = new(2, 0);
    private static readonly HexCoord BlueFactoryHex = new(5, 0);
    private static readonly HexCoord RedFactoryHex = new(0, 1);
    private static readonly UnitId Attacker = new(1);
    private static readonly UnitId Defender = new(2);
    private static readonly UnitId OnCity = new(3);



    [Fact]
    public void MoveUnit_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.MoveUnit(s, OnCity, new HexCoord(3, 0)));



    [Fact]
    public void AttackUnit_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.AttackUnit(s, Attacker, Defender));



    [Fact]
    public void AttackBuilding_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.AttackBuilding(s, Attacker, RedFactoryHex));



    [Fact]
    public void BuildUnit_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.BuildUnit(s, BlueFactoryHex, "us-infantry"));



    [Fact]
    public void SupplyUnit_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.SupplyUnit(s, OnCity));



    [Fact]
    public void EndTurn_leaves_the_input_state_untouched()
        => AssertInputUntouched((engine, s) => engine.EndTurn(s));



    private static void AssertInputUntouched(Func<GameEngine, GameState, GameState> command)
    {
        var state = State();
        var units = state.Units.ToArray();
        var owners = state.BuildingOwners.ToArray();
        var funds = state.Funds.ToArray();
        var hitPoints = state.BuildingHitPoints.ToArray();
        var builds = state.BuildThisTurn.ToArray();
        var orders = state.PendingProduction.ToArray();

        var next = command(new GameEngine(), state);

        Assert.NotSame(state, next);
        Assert.Equal(units, state.Units);
        Assert.Equal(owners, state.BuildingOwners);
        Assert.Equal(funds, state.Funds);
        Assert.Equal(hitPoints, state.BuildingHitPoints);
        Assert.Equal(builds, state.BuildThisTurn);
        Assert.Equal(orders, state.PendingProduction);
    }



    /// <summary>
    /// A state in which each command has something to change: the attack kills,
    /// the shot destroys the factory, and ending the turn captures a city, pays
    /// income and delivers Red's order.
    /// </summary>
    private static GameState State()
    {
        var redAirFactory = new HexCoord(8, -2);
        var buildings = new Dictionary<HexCoord, (BuildingKind Kind, Side? Owner)>
        {
            [CityHex] = (BuildingKind.City, null),
            [BlueFactoryHex] = (BuildingKind.LandFactory, Side.Blue),
            [RedFactoryHex] = (BuildingKind.LandFactory, Side.Red),
            [redAirFactory] = (BuildingKind.AirFactory, Side.Red),
        };
        var tiles = MapDefinition
            .EnumerateCoords(10, 5)
            .Select(c => buildings.TryGetValue(c, out var b)
                ? new Tile(c, Terrain.Plains, b.Kind, b.Owner)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        Unit[] units =
        [
            Unit.FullStrength(Attacker, Side.Blue, TestCatalog.Tank, new HexCoord(0, 0)),
            Unit.FullStrength(Defender, Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { HitPoints = 1 },
            Unit.FullStrength(OnCity, Side.Blue, TestCatalog.Tank, CityHex) with { Fuel = 2, HitPoints = 5 },
        ];

        return new GameState
        (
            new MapDefinition("immutability", 10, 5, tiles, new Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> { [(BuildingKind.LandFactory, Side.Blue)] = ["us-infantry"] }),
            TestCatalog.Catalog,
            TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 4), redHex: new HexCoord(9, -4)),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = 5000 },
            winner: null,
            randomSeed: 7,
            buildingHitPoints: new Dictionary<HexCoord, int> { [RedFactoryHex] = 1 },
            pendingProduction: new Dictionary<Side, PendingProductionOrder> { [Side.Red] = new(redAirFactory, "mig23") }
        );
    }
}
