using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Rules;

public class SupplyRulesTests : IClassFixture<CatalogFixture>
{
    private static GameState BuildState(IEnumerable<Tile> tiles, int width, int height, params Unit[] units)
    {
        var map = new MapDefinition("test", width, height, tiles);
        var dict = new Dictionary<UnitId, Unit>();
        foreach (var u in units)
        {
            dict[u.Id] = u;
        }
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
    public void AvailableSource_when_ground_unit_is_on_friendly_city_returns_building()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.City, Owner: Side.Blue)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildState(tiles, 3, 1, tank);

        Assert.Equal(SupplyRules.SupplySource.Building, SupplyRules.AvailableSource(state, tank));
    }

    [Fact]
    public void AvailableSource_when_air_unit_is_on_friendly_airbase_returns_building()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.AirFactory, Owner: Side.Blue)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var fighter = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Fighter, new HexCoord(1, 0));
        var state = BuildState(tiles, 3, 1, fighter);

        Assert.Equal(SupplyRules.SupplySource.Building, SupplyRules.AvailableSource(state, fighter));
    }

    [Theory]
    [InlineData("f4e", null, true)]
    [InlineData("ah1s", Side.Red, true)]
    [InlineData("m60a3", Side.Blue, false)]
    public void An_airport_supplies_aircraft_whoever_owns_it_but_no_ground_units(string typeId, Side? owner, bool supplied)
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, BuildingKind.Airport, owner)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get(typeId), new HexCoord(1, 0));

        Assert.Equal(supplied, SupplyRules.AvailableSource(BuildState(tiles, 3, 1, unit), unit) == SupplyRules.SupplySource.Building);
    }



    [Fact]
    public void AvailableSource_when_ground_unit_is_on_airbase_returns_null()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.AirFactory, Owner: Side.Blue)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildState(tiles, 3, 1, tank);

        Assert.Null(SupplyRules.AvailableSource(state, tank));
    }

    [Fact]
    public void AvailableSource_when_ground_unit_is_on_neutral_city_returns_building()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.City, Owner: null)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildState(tiles, 3, 1, tank);

        Assert.Equal(SupplyRules.SupplySource.Building, SupplyRules.AvailableSource(state, tank));
    }

    [Fact]
    public void AvailableSource_when_ground_unit_is_on_enemy_city_returns_building()
    {
        // Per the original game, a unit refuels/repairs at any city
        // regardless of ownership (and captures it by holding it).
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.City, Owner: Side.Red)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildState(tiles, 3, 1, tank);

        Assert.Equal(SupplyRules.SupplySource.Building, SupplyRules.AvailableSource(state, tank));
    }

    [Fact]
    public void AvailableSource_when_unit_already_supplied_this_turn_returns_null()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => c == new HexCoord(1, 0)
                ? new Tile(c, Terrain.Plains, Building: BuildingKind.City, Owner: Side.Blue)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(1, 0)) with { HasSupplied = true };
        var state = BuildState(tiles, 3, 1, tank);

        Assert.Null(SupplyRules.AvailableSource(state, tank));
    }

    [Fact]
    public void ApplySupply_when_source_is_building_refuels_rearms_and_repairs()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero) with
        {
            Fuel = 1,
            Ammo = 1,
            HitPoints = 4,
        };

        var supplied = SupplyRules.ApplySupply(tank, SupplyRules.SupplySource.Building);

        var stats = TestCatalog.Tank;
        Assert.Equal(stats.MaxFuel, supplied.Fuel);
        Assert.Equal(stats.MaxAmmo, supplied.Ammo);
        Assert.Equal(4 + SupplyRules.RepairAmount, supplied.HitPoints);
        Assert.True(supplied.HasSupplied);
    }

    [Theory]
    [InlineData("us-supply-truck", "m60a3", Side.Blue, 1, true)]
    [InlineData("us-supply-truck", "us-infantry", Side.Blue, 1, true)]
    [InlineData("us-supply-truck", "us-supply-truck", Side.Blue, 1, true)]
    [InlineData("kc135", "f4e", Side.Blue, 1, true)]
    [InlineData("kc135", "ah1s", Side.Blue, 1, true)]
    [InlineData("us-supply-truck", "ah1s", Side.Blue, 1, false)]
    [InlineData("kc135", "m60a3", Side.Blue, 1, false)]
    [InlineData("m151", "m60a3", Side.Blue, 1, false)]
    [InlineData("us-supply-truck", "m60a3", Side.Blue, 2, false)]
    [InlineData("red-supply-truck", "m60a3", Side.Red, 1, false)]
    public void A_friendly_truck_supplies_ground_units_beside_it_and_a_supply_plane_supplies_aircraft(
        string supplierId, string unitId, Side supplierSide, int distance, bool supplied)
    {
        var tiles = MapDefinition.EnumerateCoords(4, 1).Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get(unitId), HexCoord.Zero);
        var supplier = Unit.FullStrength(new UnitId(2), supplierSide, TestCatalog.Get(supplierId), new HexCoord(distance, 0));

        var source = SupplyRules.AvailableSource(BuildState(tiles, 4, 1, unit, supplier), unit);

        Assert.Equal(supplied ? SupplyRules.SupplySource.Vehicle : null, source);
    }



    [Fact]
    public void A_supply_truck_does_not_supply_itself()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1).Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null));
        var truck = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("us-supply-truck"), HexCoord.Zero);

        Assert.Null(SupplyRules.AvailableSource(BuildState(tiles, 3, 1, truck), truck));
    }



    [Fact]
    public void A_unit_on_a_city_beside_a_truck_is_supplied_by_the_city_which_also_repairs()
    {
        var tiles = MapDefinition.EnumerateCoords(3, 1)
            .Select(c => new Tile(c, Terrain.Plains, c == HexCoord.Zero ? BuildingKind.City : null, Owner: null));
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero);
        var truck = Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Get("us-supply-truck"), new HexCoord(1, 0));

        Assert.Equal(SupplyRules.SupplySource.Building, SupplyRules.AvailableSource(BuildState(tiles, 3, 1, tank, truck), tank));
    }



    [Fact]
    public void ApplySupply_when_source_is_vehicle_does_not_repair()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero) with
        {
            Fuel = 1,
            Ammo = 1,
            HitPoints = 4,
        };

        var supplied = SupplyRules.ApplySupply(tank, SupplyRules.SupplySource.Vehicle);

        Assert.Equal(TestCatalog.Tank.MaxFuel, supplied.Fuel);
        Assert.Equal(4, supplied.HitPoints);
        Assert.True(supplied.HasSupplied);
    }

    [Fact]
    public void ApplySupply_when_repair_would_exceed_max_caps_at_max_hit_points()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero) with
        {
            HitPoints = UnitStats.MaxHitPoints - 1,
        };

        var supplied = SupplyRules.ApplySupply(tank, SupplyRules.SupplySource.Building);

        Assert.Equal(UnitStats.MaxHitPoints, supplied.HitPoints);
    }

    [Fact]
    public void AvailableSource_when_state_is_null_throws_ArgumentNullException()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));

        var ex = Assert.Throws<ArgumentNullException>(() => SupplyRules.AvailableSource(null!, tank));

        Assert.Equal("state", ex.ParamName);
    }

    [Fact]
    public void AvailableSource_when_unit_is_null_throws_ArgumentNullException()
    {
        var state = BuildState(
            MapDefinition.EnumerateCoords(1, 1).Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)),
            1,
            1);

        var ex = Assert.Throws<ArgumentNullException>(() => SupplyRules.AvailableSource(state, null!));

        Assert.Equal("unit", ex.ParamName);
    }

    [Fact]
    public void ApplySupply_when_unit_is_null_throws_ArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => SupplyRules.ApplySupply(null!, SupplyRules.SupplySource.Building));

        Assert.Equal("unit", ex.ParamName);
    }
}
