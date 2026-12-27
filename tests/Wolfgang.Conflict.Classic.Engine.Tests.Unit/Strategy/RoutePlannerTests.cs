using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Strategy;

public class RoutePlannerTests : IClassFixture<CatalogFixture>
{
    private readonly AiBoard _board = new();



    private HexCoord? NextStop(UnitId unit, HexCoord goal)
    {
        var state = _board.ToState();
        return RoutePlanner.NextStop(state, state.Units[unit], goal);
    }



    [Fact]
    public void A_goal_in_reach_is_the_next_stop()
    {
        var tank = _board.Add("t62", 16, 2);

        Assert.Equal(AiBoard.At(18, 2), NextStop(tank, AiBoard.At(18, 2)));
    }



    [Fact]
    public void A_ground_unit_goes_around_water_even_if_that_leads_away_from_the_goal_at_first()
    {
        // Straight across the river the goal is 2 hexes away; the bridge is in row 2.
        var tank = _board.Add("t62", 13, 4);

        var stop = NextStop(tank, AiBoard.At(11, 4))!.Value;

        Assert.InRange(stop.DistanceTo(AiBoard.At(12, 2)), 0, 2);
        Assert.NotEqual(AiBoard.At(13, 4), stop);
    }



    [Fact]
    public void Beside_an_enemy_there_is_no_closer_stop()
    {
        var tank = _board.Add("t62", 1, 0);

        Assert.Null(NextStop(tank, AiBoard.At(0, 0)));
    }



    [Fact]
    public void A_unit_at_its_goal_stays()
    {
        var tank = _board.Add("t62", 16, 2);

        Assert.Null(NextStop(tank, AiBoard.At(16, 2)));
    }



    [Fact]
    public void A_ground_unit_has_no_route_to_an_island()
    {
        var island = new HexCoord(4, 0);
        var map = new MapDefinition("island", 5, 3, MapDefinition
            .EnumerateCoords(5, 3)
            .Select(hex => new Tile(hex, hex.Q == 3 ? Terrain.Sea : Terrain.Plains, Building: null, Owner: null)));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var state = new GameState(map, TestCatalog.Catalog, new Dictionary<UnitId, Unit> { [tank.Id] = tank }, new Dictionary<HexCoord, Side>(),
            Side.Blue, turnNumber: 1, GamePhase.PlayerTurn, new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 }, winner: null, randomSeed: 1);

        Assert.Null(RoutePlanner.NextStop(state, tank, island));
    }



    [Fact]
    public void A_unit_leaves_the_factory_it_was_built_on()
    {
        _board.Add(BuildingKind.LandFactory, 16, 2, Side.Red);
        var tank = _board.Add("t62", 16, 2);

        Assert.Equal(AiBoard.At(20, 2), NextStop(tank, AiBoard.At(20, 2)));
    }



    [Fact]
    public void A_bridge_joins_the_areas_on_both_of_its_ends_but_does_not_make_them_one()
    {
        var areas = new LandAreas(_board.ToState().Map);
        var bridge = AiBoard.At(12, 2);

        Assert.True(areas.AreConnected(AiBoard.At(0, 0), AiBoard.At(11, 4)));
        Assert.False(areas.AreConnected(AiBoard.At(11, 2), AiBoard.At(13, 2)));
        Assert.True(areas.AreConnected(bridge, AiBoard.At(0, 0)));
        Assert.True(areas.AreConnected(AiBoard.At(23, 4), bridge));
        Assert.False(areas.AreConnected(AiBoard.At(12, 0), AiBoard.At(11, 0)));
    }
}
