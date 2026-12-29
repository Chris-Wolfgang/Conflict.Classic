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

public class StartGameTests : IClassFixture<CatalogFixture>
{
    private static async Task<MissionDefinition> Mission01() =>
        await MissionLoader.LoadMission01Async();

    [Fact]
    public async Task StartGame_when_mission_is_mission01_blue_moves_first_at_turn_one()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), randomSeed: 1234);

        Assert.Equal(Side.Blue, state.NextToAct);
        Assert.Equal(1, state.TurnNumber);
        Assert.Equal(GamePhase.PlayerTurn, state.Phase);
        Assert.Null(state.Winner);
    }

    [Fact]
    public async Task StartGame_when_mission_is_mission01_places_equal_mixed_arms_force_per_side()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), 1);

        var blue = state.Units.Values.Count(u => u.Side == Side.Blue);
        var red = state.Units.Values.Count(u => u.Side == Side.Red);

        Assert.Equal(6, blue);
        Assert.Equal(6, red);
    }



    [Theory]
    [InlineData(Side.Blue, "ah1s, m151, m1a1, us-commando, us-infantry, us-supply-truck")]
    [InlineData(Side.Red, "brdm2, mi24, red-commando, red-infantry, red-supply-truck, t80")]
    public async Task Mission_01_starts_each_side_with_the_units_of_the_originals_first_map_on_open_ground(Side side, string typeIds)
    {
        var state = new GameEngine().StartGame(await Mission01(), 1);
        var units = state.Units.Values.Where(u => u.Side == side).ToList();

        Assert.Equal(typeIds, string.Join(", ", units.Select(u => u.Type.Id).OrderBy(id => id, StringComparer.Ordinal)));
        Assert.All(units, u => Assert.Equal(Terrain.Plains, state.Map.Tiles[u.Coord].Terrain));
        Assert.All(units, u => Assert.Null(state.Map.Tiles[u.Coord].Building));
    }




    [Fact]
    public async Task StartGame_when_mission_is_mission01_each_side_has_exactly_one_commander()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), 1);

        Assert.Single(state.Units.Values.Where(u => u.Side == Side.Blue && u.IsCommander));
        Assert.Single(state.Units.Values.Where(u => u.Side == Side.Red && u.IsCommander));
    }

    [Fact]
    public async Task StartGame_when_mission_is_mission01_commander_is_a_tank_for_both_sides()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), 1);

        var blueCmd = state.Units.Values.Single(u => u.Side == Side.Blue && u.IsCommander);
        var redCmd = state.Units.Values.Single(u => u.Side == Side.Red && u.IsCommander);

        Assert.Equal(UnitCategory.BattleTank, blueCmd.Category);
        Assert.Equal(UnitCategory.BattleTank, redCmd.Category);
        Assert.Equal("m1a1", blueCmd.Type.Id);
        Assert.Equal("t80", redCmd.Type.Id);
    }

    [Fact]
    public async Task StartGame_when_mission_is_mission01_all_units_start_at_full_LIFE()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), 1);

        Assert.All(state.Units.Values, u => Assert.Equal(UnitStats.MaxHitPoints, u.HitPoints));
    }

    [Fact]
    public async Task StartGame_when_mission_is_mission01_each_unit_id_is_unique()
    {
        var sut = new GameEngine();

        var state = sut.StartGame(await Mission01(), 1);

        var ids = state.Units.Values.Select(u => u.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public async Task Mission_01_gives_Blue_5000_and_Red_10000_FP_as_in_the_original()
    {
        var state = new GameEngine().StartGame(await Mission01(), 1);

        Assert.Equal(5000, state.Funds[Side.Blue]);
        Assert.Equal(10000, state.Funds[Side.Red]);
    }



    [Fact]
    public async Task A_mission_starts_only_if_each_side_has_starting_FP_of_zero_or_more()
    {
        var mission = await Mission01();
        var sut = new GameEngine();

        Assert.Equal(0, sut.StartGame(mission with { StartingFunds = Funds(0, 1) }, 1).Funds[Side.Blue]);
        Assert.Throws<ArgumentException>("mission", () => sut.StartGame(mission with { StartingFunds = Funds(1, -1) }, 1));
        Assert.Throws<ArgumentException>("mission", () => sut.StartGame(mission with { StartingFunds = new Dictionary<Side, int> { [Side.Blue] = 1 } }, 1));
    }



    private static Dictionary<Side, int> Funds(int blue, int red) => new() { [Side.Blue] = blue, [Side.Red] = red };



    [Fact]
    public async Task Mission_01_has_the_terrain_and_buildings_of_the_originals_first_map()
    {
        var tiles = (await Mission01()).Map.Tiles.Values.ToList();

        Assert.Equal(156, tiles.Count(t => t.Terrain == Terrain.Sea));
        Assert.Equal(108, tiles.Count(t => t.Terrain == Terrain.Plains));
        Assert.Equal(14, tiles.Count(t => t.Terrain == Terrain.Forest));
        Assert.Equal(8, tiles.Count(t => t.Terrain == Terrain.Mountain));
        Assert.Equal(2, tiles.Count(t => t.Terrain == Terrain.Bridge));
        Assert.Equal(10, tiles.Count(t => t.Building == BuildingKind.City && t.Owner is null));
        Assert.Equal(2, tiles.Count(t => t.Building == BuildingKind.Airport && t.Owner is null));
        Assert.Equal(4, tiles.Count(t => t.Building is BuildingKind.AirFactory or BuildingKind.LandFactory && t.Owner is not null));
    }



    [Fact]
    public async Task GetBuildingOwner_when_building_is_unmodified_falls_back_to_map_owner()
    {
        var mission = await Mission01();
        var sut = new GameEngine();

        var state = sut.StartGame(mission, 1);

        var blueFactory = mission.Map.Tiles.Values.Single(t => t.Building == BuildingKind.LandFactory && t.Owner == Side.Blue);
        Assert.Equal(Side.Blue, state.GetBuildingOwner(blueFactory.Coord));

        var redFactory = mission.Map.Tiles.Values.Single(t => t.Building == BuildingKind.LandFactory && t.Owner == Side.Red);
        Assert.Equal(Side.Red, state.GetBuildingOwner(redFactory.Coord));
    }

    [Fact]
    public async Task GetUnitAt_when_hex_is_occupied_or_empty_returns_unit_or_null()
    {
        var mission = await Mission01();
        var sut = new GameEngine();

        var state = sut.StartGame(mission, 1);

        var blueCommander = state.Units.Values.Single(u => u.Side == Side.Blue && u.IsCommander);
        Assert.Same(blueCommander, state.GetUnitAt(blueCommander.Coord));
        Assert.Null(state.GetUnitAt(new HexCoord(5, 0)));
    }

    [Fact]
    public void StartGame_when_mission_is_null_throws()
    {
        var sut = new GameEngine();
        Assert.Throws<ArgumentNullException>(() => sut.StartGame(mission: null!, 1));
    }

    [Fact]
    public void StartGame_when_starting_hexes_are_duplicated_throws()
    {
        var sut = new GameEngine();
        var map = new MapDefinition("two", 2, 1,
            MapDefinition.EnumerateCoords(2, 1)
                .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)));
        var placements = new List<UnitPlacement>
        {
            new(Side.Blue, TestCatalog.Tank.Id, new HexCoord(0, 0), IsCommander: true),
            new(Side.Red,  TestCatalog.Tank.Id, new HexCoord(0, 0), IsCommander: true),
        };
        var mission = new MissionDefinition(map, TestCatalog.Catalog, placements, Funds(5000, 5000));

        Assert.Throws<ArgumentException>(() => sut.StartGame(mission, 1));
    }

    [Fact]
    public void StartGame_when_a_side_has_no_commander_throws()
    {
        var sut = new GameEngine();
        var map = new MapDefinition("two", 2, 1,
            MapDefinition.EnumerateCoords(2, 1)
                .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)));
        var placements = new List<UnitPlacement>
        {
            new(Side.Blue, TestCatalog.Tank.Id, new HexCoord(0, 0), IsCommander: true),
            new(Side.Red,  TestCatalog.Tank.Id, new HexCoord(1, 0), IsCommander: false),
        };
        var mission = new MissionDefinition(map, TestCatalog.Catalog, placements, Funds(5000, 5000));

        Assert.Throws<ArgumentException>(() => sut.StartGame(mission, 1));
    }



    [Theory]
    [InlineData("m1a1", true)]
    [InlineData("t80", false)]
    [InlineData("does-not-exist", false)]
    public async Task A_mission_starts_only_if_each_side_can_build_what_is_on_its_lists(string typeId, bool valid)
    {
        var mission = await Mission01();
        var lists = new Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> { [(BuildingKind.LandFactory, Side.Blue)] = [typeId] };
        var changed = mission with { Map = new MapDefinition("changed", mission.Map.Width, mission.Map.Height, mission.Map.Tiles.Values, lists) };

        var ex = Record.Exception(() => new GameEngine().StartGame(changed, 1));

        Assert.Equal(valid, ex is null);
        Assert.True(valid || ex is ArgumentException { ParamName: "mission" });
    }



    [Fact]
    public async Task The_next_unit_id_follows_the_last_starting_unit()
    {
        var state = new GameEngine().StartGame(await Mission01(), 1);

        Assert.Equal(new UnitId(state.Units.Count + 1), state.NextUnitId);
    }



    [Fact]
    public async Task A_state_whose_next_unit_id_is_already_taken_is_rejected()
    {
        var s = new GameEngine().StartGame(await Mission01(), 1);

        Assert.Throws<ArgumentException>
        (
            "nextUnitId",
            () => new GameState
            (
                s.Map,
                s.Catalog,
                s.Units,
                s.BuildingOwners,
                s.NextToAct,
                s.TurnNumber,
                s.Phase,
                s.Funds,
                s.Winner,
                s.RandomSeed,
                nextUnitId: new UnitId(s.Units.Count)
            )
        );
    }



    [Fact]
    public async Task Every_command_carries_the_next_unit_id_forward()
    {
        var engine = new GameEngine();
        var s = engine.StartGame(await Mission01(), 1);
        var counter = new UnitId(500);
        var state = new GameState
        (
            s.Map,
            s.Catalog,
            s.Units,
            s.BuildingOwners,
            s.NextToAct,
            s.TurnNumber,
            s.Phase,
            s.Funds,
            s.Winner,
            s.RandomSeed,
            nextUnitId: counter
        );
        var infantry = state.Units.Values.Single(u => u.Side == Side.Blue && u.Category == UnitCategory.Infantry);

        var moved = engine.MoveUnit(state, infantry.Id, new HexCoord(4, 5));
        var ordered = engine.BuildUnit(moved, new HexCoord(5, 7), "us-infantry");
        var redTurn = engine.EndTurn(ordered);
        var blueTurn = engine.EndTurn(redTurn);

        Assert.Equal(counter, moved.NextUnitId);
        Assert.Equal(counter, ordered.NextUnitId);
        Assert.Equal(counter, redTurn.NextUnitId);
        Assert.True(blueTurn.Units.ContainsKey(counter));
        Assert.Equal(new UnitId(501), blueTurn.NextUnitId);
    }
}
