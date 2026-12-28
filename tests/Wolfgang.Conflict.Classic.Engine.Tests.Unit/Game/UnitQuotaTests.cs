using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class UnitQuotaTests : IClassFixture<CatalogFixture>
{
    private static readonly GameEngine Engine = new();
    private static readonly HexCoord Factory = new(5, 0);
    private static readonly UnitId Tank = new(1);
    private static readonly UnitId Other = new(2);
    private static readonly UnitId Enemy = new(3);



    /// <summary>A tank and another unit beside an enemy tank and factory. The other unit stands in a town.</summary>
    private static GameState Board(int limit, int seed = 1, int tankLife = 15)
    {
        var town = new HexCoord(3, 0);
        var special = new[]
        {
            new Tile(town, Terrain.Plains, BuildingKind.City, Owner: null),
            new Tile(Factory, Terrain.Plains, BuildingKind.LandFactory, Side.Red),
        };
        var tiles = MapDefinition.EnumerateCoords(8, 4)
            .Where(c => c != town && c != Factory)
            .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null))
            .Concat(special);
        var units = new[]
        {
            Unit.FullStrength(Tank, Side.Blue, TestCatalog.Get("m60a3"), new HexCoord(4, 0)) with { HitPoints = tankLife },
            Unit.FullStrength(Other, Side.Blue, TestCatalog.Get("m1a1"), town, isCommander: true),
            Unit.FullStrength(Enemy, Side.Red, TestCatalog.Get("t80"), new HexCoord(4, 1), isCommander: true),
        };
        return new GameState
        (
            new MapDefinition("quota", 8, 4, tiles),
            TestCatalog.Catalog,
            units.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = 5000 },
            winner: null,
            randomSeed: seed,
            unitQuota: new UnitQuota(limit)
        );
    }



    private static void AssertNobodyElseCanAct(GameState state)
    {
        var other = state.Units[Other];
        Assert.True(state.UnitQuota!.IsUsedUp);
        Assert.Empty(MovementRules.GetReachable(state, other));
        Assert.Empty(AttackRules.GetLegalTargets(state, other));
        Assert.Null(SupplyRules.AvailableSource(state, other));
        Assert.Throws<InvalidOperationException>(() => Engine.MoveUnit(state, Other, new HexCoord(2, 0)));
        Assert.Throws<InvalidOperationException>(() => Engine.AttackUnit(state, Other, Enemy));
        Assert.Throws<InvalidOperationException>(() => Engine.AttackBuilding(state, Other, Factory));
        Assert.Throws<InvalidOperationException>(() => Engine.SupplyUnit(state, Other));
    }



    [Fact]
    public void A_unit_that_moved_can_still_attack_but_no_other_unit_can_act()
    {
        var state = Engine.MoveUnit(Board(limit: 1), Tank, new HexCoord(3, 1));

        AssertNobodyElseCanAct(state);
        state = Engine.AttackUnit(state, Tank, Enemy);
        Assert.Equal(1, state.UnitQuota!.Used);
    }



    [Fact]
    public void Attacking_a_factory_uses_the_unit()
        => AssertNobodyElseCanAct(Engine.AttackBuilding(Board(limit: 1), Tank, Factory));



    [Fact]
    public void Supplies_use_the_unit()
    {
        var state = Engine.SupplyUnit(Board(limit: 2), Other);

        Assert.Equal(1, state.UnitQuota!.Used);
        Assert.NotEmpty(MovementRules.GetReachable(state, state.Units[Tank]));
        Assert.Equal(2, Engine.MoveUnit(state, Tank, new HexCoord(3, 1)).UnitQuota!.Used);
    }



    [Fact]
    public void A_unit_that_is_lost_in_its_attack_counts()
    {
        var state = Enumerable.Range(1, 200)
            .Select(seed => Engine.AttackUnit(Board(limit: 1, seed, tankLife: 1), Tank, Enemy))
            .First(s => !s.Units.ContainsKey(Tank));

        AssertNobodyElseCanAct(state);
    }



    [Fact]
    public async Task Building_uses_no_unit()
    {
        var state = Engine.StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1, unitsPerTurn: 3);
        var factory = state.Map.Tiles.Values.First(t => t.Building == BuildingKind.LandFactory && t.Owner == Side.Blue).Coord;

        Assert.Equal(0, Engine.BuildUnit(state, factory, "us-infantry").UnitQuota!.Used);
    }



    [Fact]
    public void The_next_side_starts_with_the_whole_quota()
    {
        var state = Engine.EndTurn(Engine.MoveUnit(Board(limit: 1), Tank, new HexCoord(3, 1)));

        Assert.Equal(new UnitQuota(1), state.UnitQuota);
    }



    [Fact]
    public async Task Without_a_limit_there_is_no_quota()
        => Assert.Null(Engine.StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1).UnitQuota);



    [Fact]
    public void Bad_arguments_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UnitQuota(0));
        Assert.Throws<ArgumentNullException>(() => Board(limit: 1).IsWithinQuota(null!));
    }



    [Fact]
    public async Task The_computer_gives_orders_to_three_units_and_builds()
    {
        var state = Engine.EndTurn(Engine.StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1, unitsPerTurn: 3));
        var start = state.Units;

        state = await GameRunner.RunAsync(state, new OriginalAiStrategy(), new OriginalAiStrategy(), maxFullTurns: 1);

        var moved = state.Units.Values.Where(u => u.Side == Side.Red && start[u.Id].Coord != u.Coord).Select(u => u.Coord).ToList();
        Assert.Equal(3, moved.Count);
        Assert.All(state.Map.Openings[Side.Red].Take(3), move => Assert.Contains(move.To, moved));
        Assert.True(state.PendingProduction.ContainsKey(Side.Red));
    }



    [Fact]
    public async Task Computer_players_finish_every_game_with_three_units_per_turn()
    {
        var mission = await MissionLoader.LoadMission01Async();
        for (var seed = 1; seed <= 10; seed++)
        {
            var final = await GameRunner.RunAsync(Engine.StartGame(mission, seed, unitsPerTurn: 3), new OriginalAiStrategy(), new OriginalAiStrategy(), maxFullTurns: 200);

            Assert.Equal(GamePhase.GameOver, final.Phase);
        }
    }
}
