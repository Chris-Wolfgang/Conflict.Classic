using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Units;

public class UnitStatsTests
{
    [Fact]
    public void MaxHitPoints_when_read_matches_manual_LIFE_15()
    {
        Assert.Equal(15, UnitStats.MaxHitPoints);
    }

    [Theory]
    [InlineData(MovementDomain.Foot,  Terrain.Plains,   1)]
    [InlineData(MovementDomain.Foot,  Terrain.Shoal,    2)]
    [InlineData(MovementDomain.Foot,  Terrain.Barren,   2)]
    [InlineData(MovementDomain.Tread, Terrain.Barren,   2)]
    [InlineData(MovementDomain.Foot,  Terrain.Forest,   2)]
    [InlineData(MovementDomain.Foot,  Terrain.Mountain, 3)]
    [InlineData(MovementDomain.Foot,  Terrain.Bridge,   2)]
    [InlineData(MovementDomain.Tread, Terrain.Plains,   1)]
    [InlineData(MovementDomain.Tread, Terrain.Mountain, 3)]
    public void TerrainCost_when_ground_unit_crosses_passable_terrain_matches_manual(MovementDomain domain, Terrain terrain, int expected)
    {
        Assert.Equal(expected, UnitStats.TerrainCost(domain, terrain, building: null));
    }

    [Theory]
    [InlineData(MovementDomain.Foot,  Terrain.River)]
    [InlineData(MovementDomain.Foot,  Terrain.Sea)]
    [InlineData(MovementDomain.Tread, Terrain.River)]
    [InlineData(MovementDomain.Tread, Terrain.Sea)]
    [InlineData(MovementDomain.Tread, Terrain.Reef)]
    public void TerrainCost_when_ground_unit_meets_water_is_impassable(MovementDomain domain, Terrain terrain)
    {
        Assert.Null(UnitStats.TerrainCost(domain, terrain, building: null));
    }

    [Theory]
    [InlineData(MovementDomain.Helicopter, Terrain.Mountain)]
    [InlineData(MovementDomain.Helicopter, Terrain.Sea)]
    [InlineData(MovementDomain.Fighter,    Terrain.Mountain)]
    [InlineData(MovementDomain.Fighter,    Terrain.River)]
    public void TerrainCost_when_unit_is_air_returns_one_for_every_terrain(MovementDomain domain, Terrain terrain)
    {
        Assert.Equal(1, UnitStats.TerrainCost(domain, terrain, building: null));
    }

    [Theory]
    [InlineData(MovementDomain.Foot)]
    [InlineData(MovementDomain.Tread)]
    [InlineData(MovementDomain.Helicopter)]
    [InlineData(MovementDomain.Fighter)]
    public void TerrainCost_when_hex_has_factory_is_impassable_to_all(MovementDomain domain)
    {
        Assert.Null(UnitStats.TerrainCost(domain, Terrain.Plains, BuildingKind.AirFactory));
        Assert.Null(UnitStats.TerrainCost(domain, Terrain.Plains, BuildingKind.LandFactory));
    }

    [Theory]
    [InlineData(MovementDomain.Foot,    BuildingKind.City)]
    [InlineData(MovementDomain.Tread,   BuildingKind.Hq)]
    [InlineData(MovementDomain.Fighter, BuildingKind.City)]
    [InlineData(MovementDomain.Fighter, BuildingKind.Airport)]
    [InlineData(MovementDomain.Tread, BuildingKind.Airport)]
    public void TerrainCost_when_hex_has_passable_building_returns_one(MovementDomain domain, BuildingKind building)
    {
        Assert.Equal(1, UnitStats.TerrainCost(domain, Terrain.Plains, building));
    }

    [Theory]
    [InlineData(Terrain.Plains,   0)]
    [InlineData(Terrain.Shoal,    0)]
    [InlineData(Terrain.Barren,   0)]
    [InlineData(Terrain.Forest,   3)]
    [InlineData(Terrain.Mountain, 3)]
    [InlineData(Terrain.Bridge,   1)]
    public void DefenseBonus_when_terrain_is_open_matches_manual(Terrain terrain, int expected)
    {
        Assert.Equal(expected, UnitStats.DefenseBonus(terrain, building: null));
    }

    [Theory]
    [InlineData(BuildingKind.City,    2)]
    [InlineData(BuildingKind.Hq,      3)]
    [InlineData(BuildingKind.LandFactory, 2)]
    [InlineData(BuildingKind.AirFactory, 2)]
    [InlineData(BuildingKind.Port,    0)]
    [InlineData(BuildingKind.Airport, 0)]
    public void DefenseBonus_when_building_is_given_matches_the_original_game(BuildingKind building, int expected)
    {
        Assert.Equal(expected, UnitStats.DefenseBonus(Terrain.Plains, building));
    }

    [Fact]
    public void DefenseBonus_when_hex_has_building_overrides_terrain()
    {
        Assert.Equal(2, UnitStats.DefenseBonus(Terrain.Forest, BuildingKind.City));
    }

    [Theory]
    [InlineData(MovementDomain.Helicopter, 1)]
    [InlineData(MovementDomain.Fighter, 1)]
    [InlineData(MovementDomain.Foot, null)]
    [InlineData(MovementDomain.Tread, null)]
    public void TerrainCost_when_hex_has_port_is_passable_only_to_air_units(MovementDomain domain, int? expected)
    {
        Assert.Equal(expected, UnitStats.TerrainCost(domain, Terrain.Sea, BuildingKind.Port));
    }

    [Fact]
    public void TerrainCost_when_domain_is_undefined_is_impassable()
    {
        Assert.Null(UnitStats.TerrainCost((MovementDomain)99, Terrain.Plains, building: null));
    }

    [Fact]
    public void TerrainCost_when_terrain_is_undefined_is_impassable_to_ground_units()
    {
        Assert.Null(UnitStats.TerrainCost(MovementDomain.Tread, (Terrain)99, building: null));
    }

    [Fact]
    public void TerrainCost_when_building_is_undefined_is_impassable()
    {
        Assert.Null(UnitStats.TerrainCost(MovementDomain.Tread, Terrain.Plains, (BuildingKind)99));
    }

    [Fact]
    public void DefenseBonus_when_building_is_undefined_returns_zero()
    {
        Assert.Equal(0, UnitStats.DefenseBonus(Terrain.Forest, (BuildingKind)99));
    }
}
