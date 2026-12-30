using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Strategy;

public class GreedyAiStrategyTests : IClassFixture<CatalogFixture>
{
    private static GameState OpenState(params Unit[] units)
    {
        var map = new MapDefinition("plains", 10, 5,
            MapDefinition.EnumerateCoords(10, 5)
                .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)));
        var dict = TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 4), redHex: new HexCoord(9, -4));
        return new GameState(map, TestCatalog.Catalog, dict,
            new Dictionary<HexCoord, Side>(),
            Side.Blue, turnNumber: 1, phase: GamePhase.PlayerTurn,
            new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null, randomSeed: 1);
    }

    [Fact]
    public async Task ChooseNextActionAsync_when_enemy_is_adjacent_attacks_it()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));
        var state = OpenState(atk, def);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(atk.Id, action.UnitId);
        Assert.Equal(def.Id, action.TargetId);
    }

    [Fact]
    public async Task ChooseNextActionAsync_attacks_the_model_with_the_best_outlook()
    {
        // Both targets are battle tanks, but on the chart the M1A1 is equal to
        // a T-80 and at advantage against a T-62.
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("m1a1"), new HexCoord(1, 1));
        var t80 = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(2, 1));
        var t62 = Unit.FullStrength(new UnitId(3), Side.Red, TestCatalog.Get("t62"), new HexCoord(0, 1));
        var state = OpenState(atk, t80, t62);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(t62.Id, action.TargetId);
    }

    [Fact]
    public async Task ChooseNextActionAsync_when_no_adjacent_target_moves_toward_distant_enemy()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Tank, new HexCoord(8, 0));
        var state = OpenState(atk, def);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.Move, action.Kind);
        Assert.Equal(atk.Id, action.UnitId);
        // Should move east (closer to defender at (8,0)).
        Assert.True(action.Hex.Q > 0);
    }

    [Theory]
    [InlineData(1, 14, 15, false, StrategyActionKind.Supply)]
    [InlineData(8, 13, 15, false, StrategyActionKind.Supply)]
    [InlineData(1, 1, 15, true, StrategyActionKind.Attack)]
    [InlineData(8, 14, 15, false, StrategyActionKind.Attack)]
    [InlineData(8, 14, 4, false, StrategyActionKind.Attack)]
    public async Task A_unit_beside_a_truck_takes_what_it_lacks_once_before_it_attacks(
        int fuel, int ammo, int life, bool hasSupplied, StrategyActionKind expected)
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 1)) with
        {
            Fuel = fuel,
            Ammo = ammo,
            HitPoints = life,
            HasSupplied = hasSupplied,
        };
        var truck = Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Get("us-supply-truck"), new HexCoord(0, 1));
        var enemy = Unit.FullStrength(new UnitId(3), Side.Red, TestCatalog.Tank, new HexCoord(2, 1));

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(OpenState(tank, truck, enemy), Side.Blue);

        Assert.Equal(expected, action.Kind);
        Assert.Equal(tank.Id, action.UnitId);
    }



    [Fact]
    public async Task ChooseNextActionAsync_when_enemy_is_adjacent_to_commander_attacks_it()
    {
        // The commander is the "H" — losing it ends the game. It won't
        // march out looking for trouble, but if an enemy walks up to it,
        // it absolutely fights back.
        var hq = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0), isCommander: true);
        var enemy = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Infantry, new HexCoord(1, 0));
        var state = OpenState(hq, enemy);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(hq.Id, action.UnitId);
    }

    [Fact]
    public async Task ChooseNextActionAsync_when_commander_has_no_adjacent_enemy_ends_turn_without_moving()
    {
        // With only the commander available, the AI should EndTurn rather
        // than march it into harm's way.
        var hq = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0), isCommander: true);
        var enemy = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Tank, new HexCoord(8, 0));
        var state = OpenState(hq, enemy);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.EndTurn, action.Kind);
    }

    [Fact]
    public async Task ChooseNextActionAsync_when_first_turn_builds_most_expensive_affordable_unit_at_airbase()
    {
        // Difficulty 1 doctrine: turn 1 = air, turn 2 = land, alternating.
        // The greedy AI also takes the highest-valued unit its F.P. unlocks.
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var start = engine.StartGame(mission, randomSeed: 1);
        // Skip Blue's turn to land on Red's turn 1, then give Red enough
        // F.P. to unlock its whole air roster (the top slot needs 6200).
        var afterBlueEnd = engine.EndTurn(start);
        var richRed = WithFundsAndTurn(afterBlueEnd, redFunds: 10_000, turnNumber: 1);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(richRed, Side.Red);

        Assert.Equal(StrategyActionKind.Build, action.Kind);
        Assert.Equal(new HexCoord(19, -7), action.Hex); // Red Airbase
        // Most expensive Red air roster: MiG-29 Fulcrum at 6200 F.P.
        // (MiG-33 / Su-27 are catalog units but not on this map's list.)
        Assert.Equal("mig29", action.ProduceTypeId);
    }

    [Fact]
    public async Task ChooseNextActionAsync_when_second_turn_builds_at_land_factory()
    {
        var mission = await MissionLoader.LoadMission01Async();
        var engine = new GameEngine();
        var start = engine.StartGame(mission, randomSeed: 1);
        var afterBlueEnd = engine.EndTurn(start);
        // Nothing stands on the Red factory hex (19,-8), so it can produce.
        var turn2 = WithFundsAndTurn(afterBlueEnd, redFunds: 10_000, turnNumber: 2);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(turn2, Side.Red);

        Assert.Equal(StrategyActionKind.Build, action.Kind);
        Assert.Equal(new HexCoord(19, -8), action.Hex); // Red Factory
        // Most expensive Red land roster: T-80 at 6000 F.P.
        Assert.Equal("t80", action.ProduceTypeId);
    }

    private static GameState WithFundsAndTurn(GameState s, int redFunds, int turnNumber) =>
        new(s.Map, s.Catalog, s.Units, s.BuildingOwners,
            s.NextToAct, turnNumber, s.Phase,
            new Dictionary<Side, int> { [Side.Blue] = s.Funds[Side.Blue], [Side.Red] = redFunds },
            s.Winner, s.RandomSeed, s.BuildingHitPoints, s.BuildThisTurn);

    [Fact]
    public async Task ChooseNextActionAsync_when_no_unit_has_any_action_returns_EndTurn()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0))
            with { HasMoved = true, HasAttacked = true };
        var state = OpenState(atk);

        var action = await new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue);

        Assert.Equal(StrategyActionKind.EndTurn, action.Kind);
    }



    [Fact]
    public async Task ChooseNextActionAsync_throws_when_its_token_is_cancelled()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var state = OpenState(tank);

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => new GreedyAiStrategy().ChooseNextActionAsync(state, Side.Blue, new CancellationToken(canceled: true))
        );
    }
}
