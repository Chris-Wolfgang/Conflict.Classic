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

/// <summary>
/// Tests of the orders as Red gives them. Where a test has several orders to
/// choose from, it shows which one comes first.
/// </summary>
public class OriginalAiStrategyTests : IClassFixture<CatalogFixture>
{
    private readonly AiBoard _board = new();



    private async Task<StrategyAction> NextAsync(IReadOnlyDictionary<HexCoord, int>? buildingHitPoints = null)
        => await new OriginalAiStrategy().ChooseNextActionAsync(_board.ToState(buildingHitPoints), Side.Red);



    private static void AssertMovesNextTo(HexCoord goal, UnitId unit, StrategyAction action)
    {
        AssertMovesTo(action.Hex, unit, action);
        Assert.Equal(1, action.Hex.DistanceTo(goal));
    }



    private static void AssertMovesTo(HexCoord goal, UnitId unit, StrategyAction action)
    {
        Assert.Equal(StrategyActionKind.Move, action.Kind);
        Assert.Equal(unit, action.UnitId);
        Assert.Equal(goal, action.Hex);
    }



    private static void AssertBuilds(string type, HexCoord factory, StrategyAction action)
    {
        Assert.Equal(StrategyActionKind.Build, action.Kind);
        Assert.Equal(type, action.ProduceTypeId);
        Assert.Equal(factory, action.Hex);
    }



    [Fact]
    public async Task With_nothing_to_do_the_turn_ends()
    {
        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
    }



    [Fact]
    public async Task A_unit_takes_supplies_at_hand_before_anything_else()
    {
        var infantry = _board.Add("red-infantry", 16, 2, fuel: 1);
        _board.Add("red-supply-truck", 16, 3, done: true);
        _board.Add("us-infantry", 17, 2);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Supply, action.Kind);
        Assert.Equal(infantry, action.UnitId);
    }



    [Fact]
    public async Task A_unit_that_has_moved_attacks_the_enemy_with_the_best_outlook()
    {
        var tank = _board.Add("t80", 16, 2, moved: true);
        _board.Add("m1a1", 16, 1);
        var weak = _board.Add("us-infantry", 16, 3);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(weak, action.TargetId);
    }



    [Fact]
    public async Task A_unit_that_has_moved_prefers_the_enemy_commander_to_an_easier_target()
    {
        var tank = _board.Add("t80", 1, 0, moved: true);
        _board.Add("us-infantry", 2, 1);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(_board.BlueCommander, action.TargetId);
    }



    [Fact]
    public async Task A_unit_that_has_moved_prefers_a_factory_to_a_unit()
    {
        var factory = _board.Add(BuildingKind.LandFactory, 5, 2, Side.Blue);
        var tank = _board.Add("t80", 5, 3, moved: true);
        _board.Add("us-infantry", 5, 4);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.AttackBuilding, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(factory, action.Hex);
    }



    [Fact]
    public async Task A_unit_that_has_moved_leaves_an_enemy_alone_that_it_does_not_suit()
    {
        _board.Add("mig29", 16, 2, moved: true);
        _board.Add("m1a1", 16, 1);

        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
    }



    [Fact]
    public async Task Enemy_aircraft_are_answered_with_the_dearest_anti_air_unit()
    {
        var factory = _board.Add(BuildingKind.LandFactory, 20, 1, Side.Red);
        var air = _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.Add("f4e", 0, 4, done: true);
        _board.RedFunds = 10000;

        AssertBuilds("mig29", air, await NextAsync());

        _board.Add("mi24", 20, 3, done: true);
        _board.Add("ah1s", 1, 4, done: true);
        AssertBuilds("sa8", factory, await NextAsync());
    }



    [Fact]
    public async Task Without_enemy_aircraft_it_builds_the_dearest_ground_attacker()
    {
        var air = _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 10000;

        AssertBuilds("su17", air, await NextAsync());
    }



    [Fact]
    public async Task Behind_on_the_ground_only_it_builds_a_ground_attacker_despite_enemy_aircraft()
    {
        // One aircraft against two, but no fewer enemies on the ground.
        var factory = _board.Add(BuildingKind.LandFactory, 20, 1, Side.Red);
        _board.Add("f4e", 0, 4);
        _board.Add("mig29", 20, 4, done: true);
        _board.Add("mig29", 21, 4, done: true);
        _board.Add("us-infantry", 2, 4);
        _board.Add("us-infantry", 3, 4);
        _board.RedFunds = 10000;

        AssertBuilds("t80", factory, await NextAsync());
    }



    [Fact]
    public async Task Ahead_in_both_it_answers_the_side_where_the_lead_is_smaller()
    {
        // Two aircraft against one, and four ground forces against one.
        var factory = _board.Add(BuildingKind.LandFactory, 20, 1, Side.Red);
        _board.Add("f4e", 0, 4);
        _board.Add("mig29", 20, 4, done: true);
        _board.Add("mig29", 21, 4, done: true);
        _board.Add("red-infantry", 22, 0, done: true);
        _board.Add("red-infantry", 23, 0, done: true);
        _board.RedFunds = 10000;

        AssertBuilds("sa8", factory, await NextAsync());
    }



    [Fact]
    public async Task With_no_suitable_type_unlocked_it_builds_a_commando()
    {
        var air = _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 800;

        AssertBuilds("red-commando", air, await NextAsync());
    }



    [Fact]
    public async Task It_saves_below_800_FP()
    {
        _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 799;

        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
    }



    [Fact]
    public async Task It_builds_nothing_on_a_map_without_a_suitable_list()
    {
        _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 10000;
        var state = _board.ToState();
        var bare = new GameState(new MapDefinition("no lists", state.Map.Width, state.Map.Height, state.Map.Tiles.Values), state.Catalog,
            state.Units, state.BuildingOwners, state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed);

        var action = await new OriginalAiStrategy().ChooseNextActionAsync(bare, Side.Red);

        Assert.Equal(StrategyActionKind.EndTurn, action.Kind);
    }



    [Fact]
    public async Task It_builds_once_per_turn_and_waits_for_a_unit_in_production()
    {
        var air = _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 10000;
        _board.BuiltThisTurn[Side.Red] = air;
        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);

        _board.BuiltThisTurn.Clear();
        _board.Pending[Side.Red] = new PendingProductionOrder(air, "mig29");
        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
    }



    [Theory]
    [InlineData(13, StrategyActionKind.Build)]
    [InlineData(14, StrategyActionKind.EndTurn)]
    public async Task It_stops_building_at_16_units_and_factories(int others, StrategyActionKind expected)
    {
        _board.Add(BuildingKind.AirFactory, 20, 3, Side.Red);
        _board.RedFunds = 10000;
        for (var i = 0; i < others; i++)
        {
            _board.Add("red-infantry", 13 + (i % 7), i / 7, done: true);
        }

        Assert.Equal(expected, (await NextAsync()).Kind);
    }



    [Fact]
    public async Task An_enemy_that_can_get_next_to_the_commander_is_attacked_first()
    {
        // The M151 moves 6 hexes, so from 7 away it can get beside the commander.
        // The other M151 is nearer to the attacker but no threat.
        _board.Add(BuildingKind.City, 14, 1);
        _board.Add("m151", 13, 0);
        var threat = _board.Add("f4e", 14, 4);
        var fighter = _board.Add("mig29", 18, 1);

        AssertMovesNextTo(_board.ToState().Units[threat].Coord, fighter, await NextAsync());
    }



    [Fact]
    public async Task A_threat_the_commander_can_handle_itself_is_left_to_it()
    {
        // The commander's tank suits an M151. Nobody hunts it down.
        _board.Add("m151", 18, 4);
        _board.Add("t62", 16, 4);
        var city = _board.Add(BuildingKind.City, 16, 0);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Move, action.Kind);
        Assert.Equal(city, action.Hex);
    }



    [Fact]
    public async Task A_ground_unit_on_the_other_side_of_the_river_is_no_threat()
    {
        // Within reach of the factory by distance, but in the other area.
        _board.Add(BuildingKind.LandFactory, 14, 0, Side.Red);
        _board.Add("m60a3", 11, 0);
        _board.Add("t62", 13, 1);
        var city = _board.Add(BuildingKind.City, 14, 4);

        AssertMovesTo(city, new UnitId(4), await NextAsync());
    }



    [Fact]
    public async Task A_threat_to_a_factory_is_attacked_where_it_stands()
    {
        _board.Add(BuildingKind.LandFactory, 14, 1, Side.Red);
        var threat = _board.Add("m60a3", 14, 3);
        var tank = _board.Add("t62", 15, 3);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(threat, action.TargetId);
    }



    [Theory]
    [InlineData("t62", BuildingKind.City, 9, 8)]
    [InlineData("t62", BuildingKind.City, 15, 3)]
    [InlineData("mi24", BuildingKind.Airport, 9, 5)]
    public async Task A_damaged_or_almost_empty_unit_goes_to_the_nearest_place_that_repairs_it(string type, BuildingKind kind, int life, int fuel)
    {
        _board.Add(kind == BuildingKind.City ? BuildingKind.Airport : BuildingKind.City, 16, 2, Side.Red);
        _board.Add(kind, 20, 0, Side.Red);
        var near = _board.Add(kind, 18, 1, Side.Red);
        var unit = _board.Add(type, 16, 1, life, fuel);

        AssertMovesTo(near, unit, await NextAsync());
    }



    [Fact]
    public async Task A_healthy_unit_makes_way_for_a_damaged_one()
    {
        var town = _board.Add(BuildingKind.City, 18, 1, Side.Red);
        var next = _board.Add(BuildingKind.City, 20, 1);
        _board.Add("t62", 16, 1, life: 5);
        var guest = _board.Add("red-infantry", 18, 1);

        AssertMovesTo(next, guest, await NextAsync());
        Assert.NotEqual(town, next);
    }



    [Fact]
    public async Task A_healthy_unit_with_nothing_to_capture_makes_way_toward_the_enemy_commander()
    {
        _board.Add(BuildingKind.City, 18, 1, Side.Red);
        _board.Add("t62", 19, 1, life: 5);
        var guest = _board.Add("red-infantry", 18, 1);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Move, action.Kind);
        Assert.Equal(guest, action.UnitId);
        Assert.True(action.Hex.Q < 18);
    }



    [Fact]
    public async Task A_damaged_unit_keeps_out_of_a_town_with_an_enemy_or_a_finished_friend()
    {
        _board.Add(BuildingKind.City, 18, 1, Side.Red);
        _board.Add(BuildingKind.City, 17, 3, Side.Red);
        var free = _board.Add(BuildingKind.City, 14, 1, Side.Red);
        var tank = _board.Add("t62", 17, 1, life: 5);
        _board.Add("red-infantry", 18, 1, done: true);
        _board.Add("us-infantry", 17, 3);

        AssertMovesTo(free, tank, await NextAsync());
    }



    [Fact]
    public async Task A_unit_under_repair_stays_while_another_captures()
    {
        _board.Add(BuildingKind.City, 18, 1, Side.Red);
        var target = _board.Add(BuildingKind.City, 18, 3);
        _board.Add("t62", 18, 1, life: 9, fuel: 8);
        var state = _board.ToState();
        var resting = state.Units.Values.Single(unit => unit.HitPoints == 9);
        var units = state.Units.ToDictionary(pair => pair.Key, pair => pair.Value);
        units[resting.Id] = resting with { HasSupplied = true };

        var alone = await ChooseAsync(units);
        var helper = Unit.FullStrength(new UnitId(50), Side.Red, TestCatalog.Get("red-infantry"), AiBoard.At(20, 1));
        units[helper.Id] = helper;
        var together = await ChooseAsync(units);

        Assert.Equal(StrategyActionKind.EndTurn, alone.Kind);
        AssertMovesTo(target, helper.Id, together);

        Task<StrategyAction> ChooseAsync(IReadOnlyDictionary<UnitId, Unit> with) => new OriginalAiStrategy().ChooseNextActionAsync
        (
            new GameState(state.Map, state.Catalog, with, state.BuildingOwners, state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed),
            Side.Red
        );
    }



    [Fact]
    public async Task A_damaged_unit_with_nowhere_to_go_fights_on()
    {
        var town = _board.Add(BuildingKind.Airport, 18, 1);
        var tank = _board.Add("t62", 17, 1, life: 5);

        AssertMovesTo(town, tank, await NextAsync());
    }



    [Fact]
    public async Task The_enemy_commander_in_range_is_hunted_before_a_factory()
    {
        _board.Add(BuildingKind.LandFactory, 5, 3, Side.Blue);
        var helicopter = _board.Add("mi24", 6, 2);

        AssertMovesNextTo(AiBoard.At(0, 0), helicopter, await NextAsync());
    }



    [Fact]
    public async Task A_factory_in_range_is_raided_before_a_unit()
    {
        var factory = _board.Add(BuildingKind.LandFactory, 9, 2, Side.Blue);
        _board.Add("m60a3", 13, 0);
        var helicopter = _board.Add("mi24", 14, 2);

        AssertMovesNextTo(factory, helicopter, await NextAsync());
    }



    [Fact]
    public async Task A_factory_beside_a_unit_that_has_not_moved_is_attacked_at_once()
    {
        var factory = _board.Add(BuildingKind.AirFactory, 9, 2, Side.Blue);
        var tank = _board.Add("t62", 9, 3);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.AttackBuilding, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(factory, action.Hex);
    }



    [Fact]
    public async Task A_destroyed_or_occupied_factory_is_not_raided()
    {
        var destroyed = _board.Add(BuildingKind.LandFactory, 9, 1, Side.Blue);
        _board.Add(BuildingKind.AirFactory, 9, 3, Side.Blue);
        _board.Add("m60a3", 9, 3);
        var town = _board.Add(BuildingKind.City, 14, 1);
        _board.Add("mig29", 14, 2);

        AssertMovesTo(town, new UnitId(4), await NextAsync(new Dictionary<HexCoord, int> { [destroyed] = 0 }));
    }



    [Fact]
    public async Task Aircraft_strike_a_unit_in_range_before_capturing()
    {
        _board.Add(BuildingKind.City, 14, 1);
        _board.Add("t62", 14, 0, done: true);
        var target = _board.Add("m60a3", 9, 2);
        var helicopter = _board.Add("mi24", 14, 3);

        AssertMovesNextTo(_board.ToState().Units[target].Coord, helicopter, await NextAsync());
    }



    [Fact]
    public async Task The_nearest_unit_captures_the_building_nearest_to_the_commander()
    {
        var near = _board.Add(BuildingKind.City, 20, 2);
        _board.Add(BuildingKind.City, 15, 2);
        _board.Add("red-infantry", 16, 2);
        var nearest = _board.Add("red-commando", 19, 1);

        AssertMovesTo(near, nearest, await NextAsync());
    }



    [Fact]
    public async Task A_building_with_a_friend_on_it_is_left_to_the_friend()
    {
        _board.Add(BuildingKind.City, 20, 2);
        var other = _board.Add(BuildingKind.City, 16, 2);
        _board.Add("red-commando", 20, 2, done: true);
        var infantry = _board.Add("red-infantry", 18, 2);

        AssertMovesTo(other, infantry, await NextAsync());
    }



    [Fact]
    public async Task With_its_area_taken_a_ground_unit_crosses_the_bridge_over_several_turns()
    {
        var town = _board.Add(BuildingKind.City, 6, 2);
        _board.Add("t62", 15, 0);
        var engine = new GameEngine();
        var state = _board.ToState();
        var strategy = new OriginalAiStrategy();

        for (var turn = 0; turn < 2; turn++)
        {
            state = await GameRunner.RunAsync(state, new RandomTestStrategy(seed: 1), strategy, maxFullTurns: 1);
            state = engine.EndTurn(state);
        }

        Assert.Equal(Side.Red, state.GetBuildingOwner(town));
    }



    [Fact]
    public async Task With_every_building_taken_it_goes_for_the_enemy_commander()
    {
        var tank = _board.Add("t62", 6, 0);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Move, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(1, action.Hex.DistanceTo(AiBoard.At(0, 0)));
    }



    [Fact]
    public async Task A_supply_truck_does_not_drive_at_the_enemy_commander()
    {
        _board.Add("red-supply-truck", 6, 0);

        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
    }



    [Fact]
    public async Task An_enemy_on_the_building_to_take_is_attacked()
    {
        // The enemy stands on the only building left.
        _board.Add(BuildingKind.City, 8, 2);
        var enemy = _board.Add("us-infantry", 8, 2);
        var tank = _board.Add("t62", 8, 3);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(tank, action.UnitId);
        Assert.Equal(enemy, action.TargetId);
    }



    [Fact]
    public async Task A_unit_that_can_go_nowhere_attacks_what_stands_beside_it()
    {
        // Infantry doesn't suit the commander's tank it has reached.
        var infantry = _board.Add("red-infantry", 1, 0);
        var enemy = _board.Add("us-infantry", 2, 1);

        var action = await NextAsync();

        Assert.Equal(StrategyActionKind.Attack, action.Kind);
        Assert.Equal(infantry, action.UnitId);
        Assert.Equal(enemy, action.TargetId);
    }



    [Fact]
    public async Task A_side_without_a_commander_or_factories_still_plays()
    {
        _board.Add(BuildingKind.City, 16, 2);
        var infantry = _board.Add("red-infantry", 18, 2);
        var state = _board.ToState();
        var units = state.Units
            .Where(pair => !pair.Value.IsCommander)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        var action = await new OriginalAiStrategy().ChooseNextActionAsync
        (
            new GameState(state.Map, state.Catalog, units, state.BuildingOwners, state.NextToAct, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed),
            Side.Red
        );

        AssertMovesTo(AiBoard.At(16, 2), infantry, action);
    }



    [Fact]
    public async Task It_plays_Blue_as_well()
    {
        var town = _board.Add(BuildingKind.City, 2, 2);
        var infantry = _board.Add("us-infantry", 4, 2);

        AssertMovesTo(town, infantry, await new OriginalAiStrategy().ChooseNextActionAsync(BlueToMove(_board.ToState()), Side.Blue));
    }



    private static GameState BlueToMove(GameState state)
        => new(state.Map, state.Catalog, state.Units, state.BuildingOwners, Side.Blue, state.TurnNumber, state.Phase, state.Funds, state.Winner, state.RandomSeed);



    [Fact]
    public async Task On_the_first_turn_the_opening_comes_before_any_other_move()
    {
        _board.Turn = 1;
        _board.Add(BuildingKind.City, 20, 0);
        var second = _board.Add("red-infantry", 20, 2);
        _board.Openings[Side.Red] =
        [
            new OpeningMove(AiBoard.At(16, 2), AiBoard.At(17, 2)),
            new OpeningMove(AiBoard.At(20, 2), AiBoard.At(13, 2)),
            new OpeningMove(AiBoard.At(20, 2), AiBoard.At(19, 2)),
        ];

        var opening = await NextAsync();
        _board.Turn = 2;
        var later = await NextAsync();

        // Nobody stands on the first hex, and the second goal is too far away.
        AssertMovesTo(AiBoard.At(19, 2), second, opening);
        AssertMovesTo(AiBoard.At(20, 0), second, later);
    }



    [Theory]
    [InlineData(2, 19)]
    [InlineData(3, 20)]
    public async Task With_few_units_per_turn_a_long_opening_goes_on_in_the_next_turns(int turn, int expectedColumn)
    {
        _board.UnitsPerTurn = 1;
        _board.Turn = turn;
        _board.Add(BuildingKind.City, 20, 0);
        var infantry = _board.Add("red-infantry", 20, 2);
        _board.Openings[Side.Red] =
        [
            new OpeningMove(AiBoard.At(16, 2), AiBoard.At(17, 2)),
            new OpeningMove(AiBoard.At(20, 2), AiBoard.At(19, 2)),
        ];

        AssertMovesTo(AiBoard.At(expectedColumn, turn == 2 ? 2 : 0), infantry, await NextAsync());
    }



    private static void AssertSupplies(UnitId unit, StrategyAction action)
        => Assert.Equal((StrategyActionKind.Supply, unit), (action.Kind, action.UnitId));



    [Fact]
    public async Task With_few_units_per_turn_a_damaged_unit_uses_its_order_for_supplies()
    {
        _board.UnitsPerTurn = 3;
        _board.Add(BuildingKind.City, 20, 0);
        _board.Add(BuildingKind.City, 20, 4, Side.Red);
        _board.Add("red-infantry", 20, 2);
        var damaged = _board.Add("t62", 20, 4, life: 5);

        AssertSupplies(damaged, await NextAsync());
    }



    [Fact]
    public async Task With_few_units_per_turn_a_unit_takes_supplies_as_part_of_its_own_order_only()
    {
        _board.UnitsPerTurn = 3;
        _board.Add(BuildingKind.City, 18, 0);
        _board.Add(BuildingKind.City, 20, 4, Side.Red);
        var near = _board.Add("red-infantry", 18, 1);
        var scratched = _board.Add("t62", 20, 4, life: 12);

        AssertMovesTo(AiBoard.At(18, 0), near, await NextAsync());

        _board.UnitsPerTurn = null;
        AssertSupplies(scratched, await NextAsync());
    }



    [Fact]
    public async Task With_few_units_per_turn_a_unit_takes_supplies_before_it_goes()
    {
        _board.UnitsPerTurn = 3;
        _board.Add(BuildingKind.City, 18, 0);
        _board.Add(BuildingKind.City, 20, 4, Side.Red);
        var scratched = _board.Add("t62", 20, 4, life: 12);

        AssertSupplies(scratched, await NextAsync());
    }



    [Fact]
    public async Task With_few_units_per_turn_another_unit_advances_first_each_turn()
    {
        _board.UnitsPerTurn = 1;
        _board.Add("red-infantry", 20, 1);
        _board.Add("red-infantry", 20, 3);

        _board.Turn = 2;
        var even = await NextAsync();
        _board.Turn = 3;
        var odd = await NextAsync();

        Assert.Equal((StrategyActionKind.Move, StrategyActionKind.Move), (even.Kind, odd.Kind));
        Assert.NotEqual(even.UnitId, odd.UnitId);
    }



    [Fact]
    public async Task A_unit_steps_back_from_the_enemy_commander_for_one_that_can_fight_it()
    {
        // The commander stands in a corner with two neighbours, both taken by infantry.
        var first = _board.Add("red-infantry", 0, 1);
        _board.Add("red-infantry", 1, 0);
        Assert.Equal(StrategyActionKind.EndTurn, (await NextAsync()).Kind);
        _board.Add("su17", 2, 1);

        var action = await NextAsync();

        Assert.Equal((StrategyActionKind.Move, first), (action.Kind, action.UnitId));
        Assert.True(action.Hex.DistanceTo(AiBoard.At(0, 0)) > 1);
    }



    [Fact]
    public async Task With_the_opening_played_the_other_units_get_their_usual_orders()
    {
        _board.Turn = 1;
        _board.Add(BuildingKind.City, 20, 0);
        var infantry = _board.Add("red-infantry", 20, 2);
        _board.Openings[Side.Red] = [];

        AssertMovesTo(AiBoard.At(20, 0), infantry, await NextAsync());
    }



    [Fact]
    public async Task Red_opens_mission_01_like_the_original()
    {
        var engine = new GameEngine();
        var state = engine.EndTurn(engine.StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1));
        var commander = state.Units.Values.Single(unit => unit is { Side: Side.Red, IsCommander: true });

        state = await GameRunner.RunAsync(state, new RandomTestStrategy(seed: 1), new OriginalAiStrategy(), maxFullTurns: 1);

        var red = state.Units.Values
            .Where(unit => unit.Side == Side.Red)
            .ToDictionary(unit => unit.Type.Id, unit => unit.Coord, StringComparer.Ordinal);
        Assert.Equal(new HexCoord(19, -6), red["red-infantry"]);
        Assert.Equal(new HexCoord(17, -5), red["red-commando"]);
        Assert.Equal(new HexCoord(17, 0), red["mi24"]);

        // After the opening these two make for the next town, by a route of their own.
        var town = new HexCoord(15, 2);
        Assert.InRange(red["brdm2"].DistanceTo(town), 0, 4);
        Assert.InRange(red["red-supply-truck"].DistanceTo(town), 0, 4);

        Assert.Equal(commander.Coord, red["t80"]);
        Assert.Equal("mig29", state.PendingProduction[Side.Red].TypeId);
        Assert.All(state.Map.Openings[Side.Red], move => Assert.Equal(Side.Red, state.GetBuildingOwner(move.To)));
    }



    [Fact]
    public async Task Two_of_them_finish_every_game_of_mission_01_without_an_illegal_order()
    {
        var mission = await MissionLoader.LoadMission01Async();
        for (var seed = 1; seed <= 10; seed++)
        {
            var final = await GameRunner.RunAsync(new GameEngine().StartGame(mission, seed), new OriginalAiStrategy(), new OriginalAiStrategy(), maxFullTurns: 100);

            Assert.Equal(GamePhase.GameOver, final.Phase);
        }
    }



    [Fact]
    public async Task As_Red_it_beats_the_greedy_player_in_most_games()
    {
        var mission = await MissionLoader.LoadMission01Async();
        var wins = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            var final = await GameRunner.RunAsync(new GameEngine().StartGame(mission, seed), new GreedyAiStrategy(), new OriginalAiStrategy(), maxFullTurns: 100);
            wins += final.Winner == Side.Red ? 1 : 0;
        }

        Assert.InRange(wins, 8, 10);
    }



    [Fact]
    public async Task A_null_state_is_rejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("state", () => new OriginalAiStrategy().ChooseNextActionAsync(null!, Side.Red));
    }



    [Fact]
    public async Task A_cancelled_token_is_observed()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => new OriginalAiStrategy().ChooseNextActionAsync(_board.ToState(), Side.Red, new CancellationToken(canceled: true))
        );
    }
}
