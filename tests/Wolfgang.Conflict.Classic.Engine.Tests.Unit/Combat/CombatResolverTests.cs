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
    private sealed class FixedRng(int value) : IRandomSource
    {
        public int NextInt(int min, int max) => value;
    }

    private static GameState OpenMapState(params Unit[] units)
    {
        var map = new MapDefinition("plains", 10, 5,
            MapDefinition.EnumerateCoords(10, 5)
                .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)));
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
    public void Resolve_when_tank_attacks_infantry_inflicts_damage_and_the_infantry_cannot_counter()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));
        var state = OpenMapState(atk, def);

        var result = CombatResolver.Resolve(state, atk, def, Weapon.Special, new FixedRng(0));

        // BattleTank vs Infantry is a TotalVictory matchup => base attack 11;
        // defense 0 (plains), shooter at full HP, roll 0.
        Assert.Equal(11, result.DamageToDefender);
        Assert.False(result.DefenderDestroyed); // 15 HP - 11 = 4
        Assert.False(result.DefenderCountered); // Infantry cannot hurt a tank.
        Assert.Equal(0, result.DamageToAttacker);
    }

    [Fact]
    public void Resolve_when_defender_is_killed_defender_does_not_counter()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        // Wounded infantry: 5 HP, dies to Tank hit.
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0)) with { HitPoints = 5 };
        var state = OpenMapState(atk, def);

        var result = CombatResolver.Resolve(state, atk, def, Weapon.Special, new FixedRng(0));

        Assert.True(result.DefenderDestroyed);
        Assert.False(result.DefenderCountered);
        Assert.Equal(0, result.DamageToAttacker);
    }

    [Fact]
    public void Resolve_when_fighter_strafes_tank_both_fight_as_equals()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Fighter, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Tank,    new HexCoord(1, 0));
        var state = OpenMapState(atk, def);

        var result = CombatResolver.Resolve(state, atk, def, Weapon.Special, new FixedRng(0));

        // F-4E against a tank is Equal on the chart => base 6, plains defense 0.
        Assert.Equal(6, result.DamageToDefender);
        Assert.False(result.DefenderDestroyed);
        // The tank counters at base 6, scaled by its remaining 9 of 15 HP => 3.
        Assert.True(result.DefenderCountered);
        Assert.Equal(3, result.DamageToAttacker);
    }

    [Fact]
    public void Resolve_when_defender_is_in_forest_terrain_reduces_damage()
    {
        // Same fighters but defender is in a forest hex (defense +3).
        var tiles = MapDefinition.EnumerateCoords(10, 5)
            .Select(c => new Tile(c, c == new HexCoord(1, 0) ? Terrain.Forest : Terrain.Plains, Building: null, Owner: null));
        var map = new MapDefinition("mixed", 10, 5, tiles);
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Fighter, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Fighter, new HexCoord(1, 0));
        var dict = new Dictionary<UnitId, Unit> { [atk.Id] = atk, [def.Id] = def };
        var state = new GameState(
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

        var result = CombatResolver.Resolve(state, atk, def, Weapon.Special, new FixedRng(0));

        // Fighter base vs Fighter = 6, defense = 3, roll = 0 => 3 damage.
        Assert.Equal(3, result.DamageToDefender);
    }

    [Fact]
    public void Resolve_when_state_is_null_throws_ArgumentNullException()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));

        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.Resolve(null!, atk, def, Weapon.Special, new FixedRng(0)));
    }

    [Fact]
    public void Resolve_when_attacker_is_null_throws_ArgumentNullException()
    {
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Infantry, new HexCoord(1, 0));

        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.Resolve(OpenMapState(def), null!, def, Weapon.Special, new FixedRng(0)));
    }

    [Fact]
    public void Resolve_when_defender_is_null_throws_ArgumentNullException()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));

        Assert.Throws<ArgumentNullException>("defender", () => CombatResolver.Resolve(OpenMapState(atk), atk, null!, Weapon.Special, new FixedRng(0)));
    }

    [Fact]
    public void Resolve_when_rng_is_null_throws_ArgumentNullException()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));

        Assert.Throws<ArgumentNullException>("rng", () => CombatResolver.Resolve(OpenMapState(atk, def), atk, def, Weapon.Special, null!));
    }

    [Fact]
    public void Resolve_when_attack_is_resolved_result_names_both_units()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));

        var result = CombatResolver.Resolve(OpenMapState(atk, def), atk, def, Weapon.Special, new FixedRng(0));

        Assert.Equal(atk.Id, result.AttackerId);
        Assert.Equal(def.Id, result.DefenderId);
    }



    private static readonly HexCoord FactoryHex = new(1, 0);



    /// <summary>A Red land factory next to the attacker's hex, which has the given terrain.</summary>
    private static GameState FactoryState(Unit attacker, Terrain attackerTerrain = Terrain.Plains)
    {
        Tile[] tiles =
        [
            new(attacker.Coord, attackerTerrain, Building: null, Owner: null),
            new(FactoryHex, Terrain.Plains, BuildingKind.LandFactory, Side.Red),
        ];
        return new GameState
        (
            new MapDefinition("factory", 2, 1, tiles),
            TestCatalog.Catalog,
            new Dictionary<UnitId, Unit> { [attacker.Id] = attacker },
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 },
            winner: null,
            randomSeed: 1
        );
    }



    [Fact]
    public void A_battle_with_a_factory_is_fought_until_the_factory_is_destroyed()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero);

        var result = CombatResolver.ResolveAgainstFactory(FactoryState(tank), tank, FactoryHex, Weapon.Special, new FixedRng(0));

        // The tank has base 8 against a factory (defense 2), the factory 3 in return.
        // Factory: 15 -> 9 -> 4 -> 0. Tank: 15 -> 14, then the factory is too weak.
        Assert.Equal(new FactoryBattleResult(14, 0, MatchupTier.AtAdvantage, MatchupTier.AtDisadvantage), result);
        Assert.True(result.FactoryDestroyed);
        Assert.False(result.AttackerDestroyed);
    }



    [Fact]
    public void A_factory_destroys_a_unit_that_is_no_match_for_it()
    {
        var infantry = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, HexCoord.Zero);

        var result = CombatResolver.ResolveAgainstFactory(FactoryState(infantry), infantry, FactoryHex, Weapon.Gun, new FixedRng(0));

        Assert.Equal(new FactoryBattleResult(0, 15, MatchupTier.CompleteDefeat, MatchupTier.TotalVictory), result);
        Assert.True(result.AttackerDestroyed);
        Assert.False(result.FactoryDestroyed);
    }



    [Fact]
    public void A_battle_with_a_factory_is_broken_off_when_neither_side_can_hurt_the_other()
    {
        var a10 = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("a10"), HexCoord.Zero) with { HitPoints = 1 };

        var result = CombatResolver.ResolveAgainstFactory(FactoryState(a10, Terrain.Forest), a10, FactoryHex, Weapon.Special, new FixedRng(0));

        Assert.Equal(1, result.AttackerHitPoints);
        Assert.Equal(15, result.FactoryHitPoints);
    }



    [Fact]
    public void ResolveAgainstFactory_rejects_missing_arguments()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero);
        var state = FactoryState(tank);

        Assert.Throws<ArgumentNullException>("state", () => CombatResolver.ResolveAgainstFactory(null!, tank, FactoryHex, Weapon.Special, new FixedRng(0)));
        Assert.Throws<ArgumentNullException>("attacker", () => CombatResolver.ResolveAgainstFactory(state, null!, FactoryHex, Weapon.Special, new FixedRng(0)));
        Assert.Throws<ArgumentNullException>("rng", () => CombatResolver.ResolveAgainstFactory(state, tank, FactoryHex, Weapon.Special, null!));
    }



    [Theory]
    [InlineData(Weapon.Special, 6)]
    [InlineData(Weapon.Gun, 3)]
    public void The_gun_does_less_damage_than_the_special_weapon(Weapon weapon, int expected)
    {
        var f4 = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Fighter, new HexCoord(0, 0));
        var t62 = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t62"), new HexCoord(1, 0));

        var result = CombatResolver.Resolve(OpenMapState(f4, t62), f4, t62, weapon, new FixedRng(0));

        Assert.Equal(expected, result.DamageToDefender);
        Assert.Equal(MatchupTier.Equal, result.AttackerOutlook);
    }



    [Theory]
    [InlineData(14, Weapon.Special, 4)]
    [InlineData(0, Weapon.Gun, 2)]
    public void The_defender_returns_fire_with_its_gun_once_it_is_out_of_shells(int ammo, Weapon expectedWeapon, int expectedDamage)
    {
        var f4 = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Fighter, new HexCoord(0, 0));
        var t62 = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t62"), new HexCoord(1, 0)) with { Ammo = ammo };

        var result = CombatResolver.Resolve(OpenMapState(f4, t62), f4, t62, Weapon.Gun, new FixedRng(0));

        // The F-4 gun does 3, so the T-62 returns fire with 12 of 15 LIFE at base 6, or 3 with its gun.
        Assert.Equal(expectedWeapon, result.DefenderWeapon);
        Assert.Equal(expectedDamage, result.DamageToAttacker);
    }



    [Fact]
    public void A_factory_withstands_a_gun_better_than_a_special_weapon()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero);
        var state = FactoryState(tank);

        var special = CombatResolver.ResolveAgainstFactory(state, tank, FactoryHex, Weapon.Special, new FixedRng(0));
        var gun = CombatResolver.ResolveAgainstFactory(state, tank, FactoryHex, Weapon.Gun, new FixedRng(0));

        Assert.True(gun.AttackerHitPoints < special.AttackerHitPoints);
        Assert.Equal(special.AttackerOutlook, gun.AttackerOutlook);
    }
}
