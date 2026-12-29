using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Combat;

public class CombatResolverTests : IClassFixture<CatalogFixture>
{
    /// <summary>Returns the given values, then the last one for ever, each held within the asked range.</summary>
    private sealed class ScriptedRng(params int[] values) : IRandomSource
    {
        private int _next;

        public int NextInt(int minInclusive, int maxInclusive)
        {
            var value = values[Math.Min(_next, values.Length - 1)];
            _next++;
            return Math.Min(maxInclusive, Math.Max(minInclusive, value));
        }
    }



    private static readonly HexCoord AttackerHex = new(0, 0);
    private static readonly HexCoord DefenderHex = new(1, 0);



    private static GameState StateOn(Tile attackerTile, Tile defenderTile, params Unit[] units)
    {
        var tiles = MapDefinition.EnumerateCoords(4, 4)
            .Where(c => c != AttackerHex && c != DefenderHex)
            .Select(Plains)
            .Concat([attackerTile, defenderTile]);
        return new GameState(
            new MapDefinition("battlefield", 4, 4, tiles),
            TestCatalog.Catalog,
            units.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: 1);
    }



    private static GameState OnPlains(params Unit[] units) => StateOn(Plains(AttackerHex), Plains(DefenderHex), units);

    private static GameState WithFactory(params Unit[] units)
        => StateOn(Plains(AttackerHex), new Tile(DefenderHex, Terrain.Plains, BuildingKind.LandFactory, Side.Red), units);

    private static Tile Plains(HexCoord coord) => new(coord, Terrain.Plains, Building: null, Owner: null);

    private static Unit Blue(string typeId, bool isCommander = false)
        => Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get(typeId), AttackerHex, isCommander);

    private static Unit Red(string typeId, bool isCommander = false)
        => Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get(typeId), DefenderHex, isCommander);



    // The expected values were measured by running 1,000 battles of each kind with
    // the original game's own code: how often each side was destroyed, and the
    // average LIFE and SHELL both had left.
    [Theory]
    [InlineData("m1a1", false, 15, 14, Terrain.Plains, null, "t62", false, 15, 14, Terrain.Plains, null, 0.88, 0.14, 10.2, 0.9, 11.9, 12.6)]
    [InlineData("m60a3", false, 15, 14, Terrain.Plains, null, "t80", false, 15, 14, Terrain.Forest, null, 0.23, 0.76, 2.1, 7.0, 11.7, 11.9)]
    [InlineData("a10", false, 15, 12, Terrain.Plains, null, "sa8", false, 15, 4, Terrain.Mountain, null, 0.66, 0.33, 6.8, 3.1, 9.7, 2.2)]
    [InlineData("us-infantry", false, 15, 0, Terrain.Plains, null, "t62", false, 15, 14, Terrain.Plains, null, 0.00, 0.98, 0.2, 14.0, 0.0, 12.7)]
    [InlineData("a7", false, 15, 10, Terrain.Plains, null, "t80", true, 15, 14, Terrain.Plains, BuildingKind.City, 0.46, 0.11, 9.2, 5.4, 6.6, 14.0)]
    [InlineData("us-commando", false, 15, 4, Terrain.Plains, null, "mi28", false, 15, 12, Terrain.Plains, null, 0.00, 1.00, 0.0, 13.7, 2.8, 10.8)]
    [InlineData("m151", false, 15, 8, Terrain.Plains, null, "brdm2", false, 15, 8, Terrain.Bridge, null, 0.59, 0.56, 6.1, 3.3, 6.4, 6.8)]
    [InlineData("m1a1", false, 15, 14, Terrain.Plains, null, "t62", false, 9, 14, Terrain.Plains, null, 0.97, 0.03, 11.0, 0.3, 12.9, 13.3)]
    [InlineData("m1a1", true, 15, 14, Terrain.Plains, BuildingKind.City, "mig23", false, 11, 8, Terrain.Plains, null, 0.26, 0.00, 14.4, 3.9, 14.0, 8.0)]
    [InlineData("f4e", false, 15, 8, Terrain.Plains, null, "su25", false, 6, 12, Terrain.Plains, null, 0.98, 0.02, 12.2, 0.1, 6.5, 12.0)]
    [InlineData("av8b", false, 13, 8, Terrain.Plains, null, "t80", false, 8, 14, Terrain.Mountain, null, 0.97, 0.00, 11.8, 0.2, 6.1, 14.0)]
    [InlineData("m48", false, 3, 4, Terrain.Plains, null, "red-supply-truck", false, 15, 0, Terrain.Plains, BuildingKind.City, 0.03, 0.40, 1.0, 13.5, 4.0, 0.0)]
    [InlineData("f15e", false, 8, 1, Terrain.Plains, null, "il76", false, 15, 0, Terrain.Plains, null, 0.55, 0.19, 4.7, 4.3, 0.0, 0.0)]
    [InlineData("kc135", false, 15, 0, Terrain.Plains, null, "red-infantry", false, 4, 0, Terrain.Bridge, null, 0.97, 0.00, 14.8, 0.1, 0.0, 0.0)]
    [InlineData("f23", false, 4, 8, Terrain.Plains, null, "su27", false, 2, 8, Terrain.Plains, null, 0.85, 0.26, 2.9, 0.3, 6.9, 7.4)]
    [InlineData("m247", false, 10, 0, Terrain.Plains, null, "mig33", false, 11, 8, Terrain.Plains, null, 0.49, 0.15, 5.0, 4.0, 0.0, 8.0)]
    [InlineData("ah1s", false, 9, 8, Terrain.Plains, null, "red-commando", false, 9, 4, Terrain.Forest, null, 0.93, 0.07, 7.2, 0.6, 6.4, 2.9)]
    [InlineData("m60a3", false, 1, 14, Terrain.Plains, null, "brdm2", false, 1, 8, Terrain.Plains, null, 0.84, 0.40, 0.6, 0.2, 13.0, 7.4)]
    [InlineData("us-infantry", false, 5, 0, Terrain.Plains, null, "red-commando", false, 6, 4, Terrain.Mountain, null, 0.09, 0.90, 0.5, 3.9, 0.0, 2.9)]
    public void Battles_end_as_they_do_in_the_original_game(
        string blueType, bool blueCommands, int blueLife, int blueShells, Terrain blueTerrain, BuildingKind? blueBuilding,
        string redType, bool redCommands, int redLife, int redShells, Terrain redTerrain, BuildingKind? redBuilding,
        double redDestroyed, double blueDestroyed, double blueLifeLeft, double redLifeLeft, double blueShellsLeft, double redShellsLeft)
    {
        var blue = Blue(blueType, blueCommands) with { HitPoints = blueLife, Ammo = blueShells };
        var red = Red(redType, redCommands) with { HitPoints = redLife, Ammo = redShells };
        var state = StateOn
        (
            new Tile(AttackerHex, blueTerrain, blueBuilding, Owner: null),
            new Tile(DefenderHex, redTerrain, redBuilding, Owner: null),
            blue,
            red
        );

        var results = Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Special, rng));

        AssertClose(results, redDestroyed, blueDestroyed, blueLifeLeft, redLifeLeft, blueShellsLeft, redShellsLeft);
    }



    // Measured in the same way as the battles between units.
    [Theory]
    [InlineData("m1a1", 0.97, 0.02, 12.7, 0.5, 12.6, 13.0)]
    [InlineData("us-infantry", 0.00, 0.99, 0.2, 12.4, 0.0, 12.8)]
    [InlineData("a10", 0.98, 0.02, 12.1, 0.3, 10.4, 13.0)]
    public void Battles_with_a_factory_end_as_they_do_in_the_original_game(
        string blueType, double factoryDestroyed, double blueDestroyed, double blueLifeLeft, double factoryLifeLeft, double blueShellsLeft, double factoryShellsLeft)
    {
        var blue = Blue(blueType);
        var state = WithFactory(blue);

        var results = Repeat(rng => CombatResolver.ResolveAgainstFactory(state, blue, DefenderHex, Weapon.Special, rng));

        AssertClose(results, factoryDestroyed, blueDestroyed, blueLifeLeft, factoryLifeLeft, blueShellsLeft, factoryShellsLeft);
    }



    private static List<BattleResult> Repeat(Func<IRandomSource, BattleResult> fight)
    {
        var rng = new SeededRandomSource(20261226);
        return Enumerable.Range(0, 4000).Select(_ => fight(rng)).ToList();
    }



    // The margins are about four standard errors of the two samples together.
    private static void AssertClose(
        List<BattleResult> results, double defenderDestroyed, double attackerDestroyed,
        double attackerLife, double defenderLife, double attackerShells, double defenderShells)
    {
        Assert.InRange(results.Average(r => r.DefenderDestroyed ? 1.0 : 0.0), defenderDestroyed - 0.07, defenderDestroyed + 0.07);
        Assert.InRange(results.Average(r => r.AttackerDestroyed ? 1.0 : 0.0), attackerDestroyed - 0.07, attackerDestroyed + 0.07);
        Assert.InRange(results.Average(r => r.AttackerHitPoints), attackerLife - 1, attackerLife + 1);
        Assert.InRange(results.Average(r => r.DefenderHitPoints), defenderLife - 1, defenderLife + 1);
        Assert.InRange(results.Average(r => r.AttackerAmmo), attackerShells - 0.3, attackerShells + 0.3);
        Assert.InRange(results.Average(r => r.DefenderAmmo), defenderShells - 0.3, defenderShells + 0.3);
    }



    [Theory]
    [InlineData("m1a1", "t62", Weapon.Special, 9, 15)]
    [InlineData("m1a1", "t62", Weapon.Gun, 1, 1)]
    [InlineData("m60a3", "t62", Weapon.Special, 7, 12)]
    [InlineData("a10", "t80", Weapon.Special, 8, 13)]
    [InlineData("a10", "t80", Weapon.Gun, 2, 2)]
    [InlineData("f4e", "t62", Weapon.Special, 4, 7)]
    [InlineData("us-infantry", "t62", Weapon.Gun, 1, 1)]
    [InlineData("us-infantry", "su25", Weapon.Gun, 2, 2)]
    [InlineData("us-infantry", "red-infantry", Weapon.Gun, 9, 16)]
    public void A_hit_does_the_damage_it_does_in_the_original_game(string blueType, string redType, Weapon weapon, int minimum, int maximum)
    {
        var blue = Blue(blueType);
        var red = Red(redType);

        Assert.Equal(new DamageRange(minimum, maximum), CombatResolver.DamagePerHit(OnPlains(blue, red), blue, red, weapon));
    }



    [Fact]
    public void Only_soldiers_shoot_worse_as_they_lose_LIFE()
    {
        var target = Red("t62");
        var infantry = Blue("us-infantry") with { HitPoints = 7 };
        var tank = Blue("m1a1") with { HitPoints = 1 };
        var state = OnPlains(infantry, target);

        Assert.Equal(new DamageRange(0, 0), CombatResolver.DamagePerHit(state, infantry with { HitPoints = 3 }, target, Weapon.Gun));
        Assert.Equal(new DamageRange(0, 0), CombatResolver.DamagePerHit(state, infantry, target, Weapon.Gun));
        Assert.Equal(new DamageRange(9, 15), CombatResolver.DamagePerHit(state, tank, target, Weapon.Special));
    }



    [Fact]
    public void Terrain_protects_ground_units_but_not_aircraft()
    {
        var blue = Blue("m247");
        var woods = new Tile(DefenderHex, Terrain.Forest, Building: null, Owner: null);

        Assert.Equal(MaximumOn(Plains(DefenderHex), Red("mi24")), MaximumOn(woods, Red("mi24")));
        Assert.True(MaximumOn(Plains(DefenderHex), Red("brdm2")) > MaximumOn(woods, Red("brdm2")));

        int MaximumOn(Tile tile, Unit red)
            => CombatResolver.DamagePerHit(StateOn(Plains(AttackerHex), tile, blue, red), blue, red, Weapon.Gun).Maximum;
    }



    [Fact]
    public void A_factory_is_easy_to_damage()
    {
        var tank = Blue("m1a1");

        var damage = CombatResolver.DamagePerHit(WithFactory(tank), tank, DefenderHex, Weapon.Special);

        Assert.True(damage.Minimum >= GameState.MaxBuildingHitPoints);
    }



    [Theory]
    [InlineData("f4e", "mig23", true)]
    [InlineData("f4e", "t62", false)]
    [InlineData("a10", "t62", true)]
    [InlineData("a10", "su25", false)]
    [InlineData("m1a1", "mi24", false)]
    [InlineData("m48", "mi24", true)]
    [InlineData("m48", "t62", false)]
    [InlineData("us-commando", "mi24", true)]
    [InlineData("us-commando", "t62", true)]
    [InlineData("m247", "mi24", false)] // it only has a gun
    [InlineData("kc135", "t62", false)]
    [InlineData("us-supply-truck", "t62", false)]
    public void A_special_weapon_is_offered_only_against_targets_it_can_hit(string blueType, string redType, bool special)
    {
        Weapon[] expected = special ? [Weapon.Special, Weapon.Gun] : [Weapon.Gun];

        Assert.Equal(expected, CombatResolver.WeaponsAgainst(Blue(blueType), Red(redType)));
        Assert.Equal([Weapon.Gun], CombatResolver.WeaponsAgainst(Blue(blueType) with { Ammo = 0 }, Red(redType)));
    }



    [Fact]
    public void Only_ground_attack_weapons_work_against_a_factory()
    {
        Assert.Equal([Weapon.Special, Weapon.Gun], CombatResolver.WeaponsAgainstFactory(Blue("a10")));
        Assert.Equal([Weapon.Gun], CombatResolver.WeaponsAgainstFactory(Blue("f4e")));
    }



    [Fact]
    public void A_unit_told_to_use_its_gun_fires_no_shell()
    {
        var blue = Blue("m1a1");
        var red = Red("t62");
        var state = OnPlains(blue, red);

        var results = Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Gun, rng));

        Assert.All(results, r => Assert.Equal(blue.Ammo, r.AttackerAmmo));
        Assert.Contains(results, r => r.DefenderAmmo < red.Ammo);
    }



    [Fact]
    public void A_damaged_defender_may_escape_from_a_threat()
    {
        var blue = Blue("a10");
        var red = Red("t62") with { HitPoints = 11 };
        var state = OnPlains(blue, red);

        var results = Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Special, rng));

        Assert.Contains(results, r => r.DefenderEscaped);
        Assert.All(results.Where(r => r.DefenderEscaped), r => Assert.False(r.DefenderDestroyed));
        Assert.All(results.Where(r => r.DefenderEscaped), r => Assert.Equal(0, r.WinnerReward));
    }



    // In the original game these attackers ran in 9 and 13 of 1,000 battles when
    // the computer attacked, and never when a player did.
    [Theory]
    [InlineData("ah1s", 9, 8, "mig23", 8)]
    [InlineData("kc135", 11, 0, "mig33", 8)]
    public void An_attacker_runs_as_often_as_in_the_original_game_and_only_when_it_may(
        string runner, int life, int shells, string threat, int threatShells)
    {
        var blue = Blue(runner) with { HitPoints = life, Ammo = shells };
        var red = Red(threat) with { Ammo = threatShells };
        var state = OnPlains(blue, red);

        var results = Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Special, rng, attackerMayRetreat: true));
        var escapes = results.Where(r => r.AttackerEscaped).ToList();

        Assert.InRange(escapes.Count / (double)results.Count, 0.003, 0.021);
        Assert.All(escapes, r => Assert.False(r.AttackerDestroyed || r.DefenderEscaped));
        Assert.All(escapes, r => Assert.Equal(0, r.WinnerReward));
        Assert.DoesNotContain(Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Special, rng)), r => r.AttackerEscaped);
    }



    [Theory]
    [InlineData("f4e", "sa8")]
    [InlineData("a7", "mig23")]
    [InlineData("kc135", "zsu23")]
    [InlineData("m60a3", "su25")]
    [InlineData("m247", "t80")]
    public void Every_kind_of_unit_retreats_only_from_what_it_fears(string runner, string threat)
    {
        Assert.True(MayEscape(runner, threat));
        Assert.False(MayEscape(runner, "red-infantry"));

        static bool MayEscape(string defenderType, string attackerType)
        {
            var attacker = Unit.FullStrength(new UnitId(1), Side.Red, TestCatalog.Get(attackerType), AttackerHex) with { Ammo = 10 };
            var defender = Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Get(defenderType), DefenderHex) with { HitPoints = 11 };
            var state = OnPlains(attacker, defender);
            return Repeat(rng => CombatResolver.Resolve(state, attacker, defender, Weapon.Gun, rng)).Exists(r => r.DefenderEscaped);
        }
    }



    // 0 makes every chance succeed, so both fire at once with full effect.
    [Fact]
    public void Two_units_that_fire_at_once_can_destroy_each_other()
    {
        var blue = Blue("m1a1") with { HitPoints = 1 };
        var red = Red("t80") with { HitPoints = 1 };

        var result = CombatResolver.Resolve(OnPlains(blue, red), blue, red, Weapon.Special, new ScriptedRng(0));

        Assert.True(result.AttackerDestroyed);
        Assert.True(result.DefenderDestroyed);
        Assert.Equal(0, result.WinnerReward);
    }



    [Fact]
    public void A_battle_in_which_nobody_ever_finds_the_other_is_broken_off()
    {
        var blue = Blue("m1a1");
        var red = Red("t80");

        var result = CombatResolver.Resolve(OnPlains(blue, red), blue, red, Weapon.Special, new ScriptedRng(255));

        Assert.Equal(new BattleResult(15, 14, 15, 14, WinnerReward: 0, AttackerEscaped: false, DefenderEscaped: false), result);
    }



    // Measured in the original game: the reward grows with the winner's handicap.
    [Theory]
    [InlineData("m60a3", false, "red-infantry", false, 300)]
    [InlineData("m1a1", false, "t62", false, 300)]
    [InlineData("m60a3", false, "t80", false, 600)]
    [InlineData("a7", false, "t80", true, 900)]
    [InlineData("us-commando", false, "mi28", false, 900)]
    [InlineData("us-commando", false, "mi24", false, 600)]
    [InlineData("a7", false, "mig23", false, 600)]
    [InlineData("us-supply-truck", false, "mig29", false, 900)]
    public void Destroying_a_stronger_enemy_pays_more(string blueType, bool blueCommands, string redType, bool redCommands, int expected)
    {
        var blue = Blue(blueType, blueCommands);
        var red = Red(redType, redCommands) with { HitPoints = 1 };
        var state = OnPlains(blue, red);

        var wins = Repeat(rng => CombatResolver.Resolve(state, blue, red, Weapon.Special, rng))
            .Where(r => r.DefenderDestroyed && !r.AttackerDestroyed)
            .ToList();

        Assert.NotEmpty(wins);
        Assert.All(wins, r => Assert.Equal(expected, r.WinnerReward));
    }



    [Fact]
    public void Every_unit_type_can_fight_every_other()
    {
        var rng = new SeededRandomSource(1);
        foreach (var blueType in TestCatalog.Catalog.ForSide(Side.Blue))
        {
            foreach (var redType in TestCatalog.Catalog.ForSide(Side.Red))
            {
                var blue = Blue(blueType.Id);
                var red = Red(redType.Id);

                var result = CombatResolver.Resolve(OnPlains(blue, red), blue, red, Weapon.Special, rng);

                Assert.InRange(result.AttackerHitPoints, 0, UnitStats.MaxHitPoints);
                Assert.InRange(result.DefenderHitPoints, 0, UnitStats.MaxHitPoints);
                Assert.InRange(result.AttackerAmmo, 0, blue.Ammo);
                Assert.InRange(result.DefenderAmmo, 0, red.Ammo);
            }
        }
    }



    [Fact]
    public void Missing_arguments_are_rejected()
    {
        var blue = Blue("m1a1");
        var red = Red("t80");
        var state = OnPlains(blue, red);
        var rng = new ScriptedRng(0);

        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.Resolve(null!, blue, red, Weapon.Gun, rng));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.Resolve(state, null!, red, Weapon.Gun, rng));
        Assert.Throws<ArgumentNullException>("defender", () => CombatResolver.Resolve(state, blue, null!, Weapon.Gun, rng));
        Assert.Throws<ArgumentNullException>("rng", () => CombatResolver.Resolve(state, blue, red, Weapon.Gun, null!));
        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.ResolveAgainstFactory(null!, blue, DefenderHex, Weapon.Gun, rng));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.ResolveAgainstFactory(state, null!, DefenderHex, Weapon.Gun, rng));
        Assert.Throws<ArgumentNullException>("rng", () => CombatResolver.ResolveAgainstFactory(state, blue, DefenderHex, Weapon.Gun, null!));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.WeaponsAgainst(null!, red));
        Assert.Throws<ArgumentNullException>("defender", () => CombatResolver.WeaponsAgainst(blue, null!));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.WeaponsAgainstFactory(null!));
        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.DamagePerHit(null!, blue, red, Weapon.Gun));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.DamagePerHit(state, null!, red, Weapon.Gun));
        Assert.Throws<ArgumentNullException>("defender", () => CombatResolver.DamagePerHit(state, blue, null!, Weapon.Gun));
        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.DamagePerHit(null!, blue, DefenderHex, Weapon.Gun));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.DamagePerHit(state, null!, DefenderHex, Weapon.Gun));
    }



    [Fact]
    public void A_model_the_original_game_does_not_have_cannot_fight()
    {
        var unknown = Blue("m1a1") with { Type = TestCatalog.Get("m1a1") with { Id = "m99" } };

        Assert.Throws<ArgumentException>("unit", () => CombatResolver.WeaponsAgainst(unknown, Red("t80")));
    }
}
