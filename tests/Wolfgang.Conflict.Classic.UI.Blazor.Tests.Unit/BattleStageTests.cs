using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Rendering;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class BattleStageTests
{
    private static async Task<BattleSprite> SpriteForAsync(string type)
    {
        var catalog = (await TestGame.CreateAsync()).Catalog;
        var unit = Unit.FullStrength(new UnitId(1), Side.Blue, catalog.Get(type), HexCoord.Zero);
        return BattleStage.SpriteFor(new BattleFighter(unit, Side.Blue, new Tile(HexCoord.Zero, Terrain.Plains, Building: null, Owner: null), IsAttacker: true));
    }



    [Theory]
    [InlineData("us-infantry", BattleSprite.Infantry)]
    [InlineData("red-commando", BattleSprite.Commandos)]
    [InlineData("m151", BattleSprite.Jeep)]
    [InlineData("t80", BattleSprite.Tank)]
    [InlineData("zsu23", BattleSprite.FlakGun)]
    [InlineData("sa8", BattleSprite.FlakMissile)]
    [InlineData("us-supply-truck", BattleSprite.Truck)]
    [InlineData("mig29", BattleSprite.Fighter)]
    [InlineData("a10", BattleSprite.Attacker)]
    [InlineData("mi24", BattleSprite.Helicopter)]
    [InlineData("kc135", BattleSprite.SupplyPlane)]
    public async Task Each_kind_of_unit_has_its_own_drawing(string type, BattleSprite sprite)
        => Assert.Equal(sprite, await SpriteForAsync(type));



    [Theory]
    [InlineData(BuildingKind.LandFactory, BattleSprite.LandFactory)]
    [InlineData(BuildingKind.AirFactory, BattleSprite.AirFactory)]
    public void Both_factories_have_their_own_drawing(BuildingKind building, BattleSprite sprite)
        => Assert.Equal(sprite, BattleStage.SpriteFor(new BattleFighter(Unit: null, Side.Red, new Tile(HexCoord.Zero, Terrain.Plains, building, Side.Red), IsAttacker: false)));



    [Fact]
    public void Aircraft_are_in_the_sky_and_everything_else_is_on_the_ground()
    {
        foreach (var sprite in Enum.GetValues<BattleSprite>())
        {
            var left = BattleStage.PlaceOf(sprite, isLeft: true);
            var right = BattleStage.PlaceOf(sprite, isLeft: false);

            Assert.Equal(BattleStage.Flies(sprite), left.Y < BattleStage.Horizon);
            Assert.Equal((BattleStage.Width - left.X, left.Y), right);
        }
    }



    [Fact]
    public void A_shot_that_hits_ends_at_its_target_and_one_that_misses_does_not()
    {
        foreach (var shooter in Enum.GetValues<BattleSprite>())
        {
            foreach (var target in Enum.GetValues<BattleSprite>())
            {
                foreach (var weapon in new[] { Weapon.Gun, Weapon.Special })
                {
                    var hit = BattleStage.Aim(shooter, weapon, target, isFromLeft: true, hits: true);
                    var miss = BattleStage.Aim(shooter, weapon, target, isFromLeft: true, hits: false);

                    Assert.Equal(BattleStage.PlaceOf(target, isLeft: false), (hit.EndX, hit.EndY));
                    Assert.InRange(Math.Abs(miss.EndX - hit.EndX), 100, 200);
                    Assert.True(hit.Dx > 0);
                }
            }
        }
    }



    [Fact]
    public void The_right_side_shoots_the_mirror_image()
    {
        var left = BattleStage.Aim(BattleSprite.Tank, Weapon.Special, BattleSprite.Jeep, isFromLeft: true, hits: true);
        var right = BattleStage.Aim(BattleSprite.Tank, Weapon.Special, BattleSprite.Jeep, isFromLeft: false, hits: true);

        Assert.Equal((BattleStage.Width - left.X, left.Y, -left.Dx, left.Dy), (right.X, right.Y, right.Dx, right.Dy));
        Assert.InRange(Math.Abs(left.Angle), 0, 20);
        Assert.InRange(Math.Abs(right.Angle), 160, 180);
    }



    [Theory]
    [InlineData(BattleSprite.Tank, Weapon.Gun, ShotKind.Tracer)]
    [InlineData(BattleSprite.Tank, Weapon.Special, ShotKind.Shell)]
    [InlineData(BattleSprite.Attacker, Weapon.Special, ShotKind.Bomb)]
    [InlineData(BattleSprite.Helicopter, Weapon.Special, ShotKind.Missile)]
    public void A_shot_looks_like_its_weapon(BattleSprite shooter, Weapon weapon, ShotKind kind)
        => Assert.Equal(kind, BattleStage.Aim(shooter, weapon, BattleSprite.Truck, isFromLeft: true, hits: true).Kind);
}
