using System;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Units;

public class UnitTests : IClassFixture<CatalogFixture>
{
    [Fact]
    public void FullStrength_when_type_is_given_initializes_from_catalog_definition()
    {
        var type = TestCatalog.Tank;

        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, type, new HexCoord(2, 3));

        Assert.Equal(new UnitId(1), unit.Id);
        Assert.Equal(Side.Blue, unit.Side);
        Assert.Same(type, unit.Type);
        Assert.Equal(UnitCategory.BattleTank, unit.Category);
        Assert.Equal(new HexCoord(2, 3), unit.Coord);
        Assert.Equal(UnitStats.MaxHitPoints, unit.HitPoints);
        Assert.Equal(type.MaxFuel, unit.Fuel);
        Assert.Equal(type.MaxAmmo, unit.Ammo);
        Assert.Equal(type.MovementPoints, unit.MovesRemaining);
        Assert.False(unit.HasMoved);
        Assert.False(unit.HasAttacked);
        Assert.False(unit.HasSupplied);
    }

    [Theory]
    [InlineData("m1a1", true, 6)]
    [InlineData("t80", true, 6)]
    [InlineData("m1a1", false, 5)]
    [InlineData("ah64", true, 7)]
    public void A_commander_tank_moves_one_hex_more_than_its_model(string typeId, bool isCommander, int expected)
    {
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get(typeId), HexCoord.Zero, isCommander);

        Assert.Equal(expected, unit.MovementPoints);
        Assert.Equal(expected, unit.MovesRemaining);
    }



    [Fact]
    public void FullStrength_when_type_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => Unit.FullStrength(new UnitId(1), Side.Blue, type: null!, HexCoord.Zero));
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    public void IsDead_when_hit_points_vary_reports_hit_point_state(int hp, bool dead)
    {
        var unit = Unit.FullStrength(new UnitId(1), Side.Red, TestCatalog.Infantry, HexCoord.Zero) with { HitPoints = hp };

        Assert.Equal(dead, unit.IsDead);
    }
}
