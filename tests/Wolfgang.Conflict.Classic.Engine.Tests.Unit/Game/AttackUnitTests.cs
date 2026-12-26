using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class AttackUnitTests : IClassFixture<CatalogFixture>
{
    private static GameState BuildPlainsState(params Unit[] units) => BuildPlainsState(blueFunds: 0, redFunds: 0, units);



    private static GameState BuildPlainsState(int blueFunds, int redFunds, params Unit[] units)
    {
        var map = new MapDefinition("plains", 10, 5,
            MapDefinition.EnumerateCoords(10, 5)
                .Select(c => new Tile(c, Terrain.Plains, Building: null, Owner: null)));
        var dict = TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 4), redHex: new HexCoord(9, -4));
        return new GameState(
            map,
            TestCatalog.Catalog,
            dict,
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = blueFunds, [Side.Red] = redFunds },
            winner: null,
            randomSeed: 7);
    }

    [Fact]
    public void AttackUnit_when_attack_is_legal_marks_attacker_as_having_attacked()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));
        var state = BuildPlainsState(atk, def);

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.Equal(GamePhase.PlayerTurn, next.Phase);
        Assert.Null(next.Winner);
        Assert.True(next.Units[atk.Id].HasAttacked);
        Assert.Equal(atk.Ammo - 1, next.Units[atk.Id].Ammo);
    }

    [Fact]
    public void Destroying_a_unit_pays_the_attacker_and_costs_its_owner_half_the_units_value()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { HitPoints = 1 };
        var state = BuildPlainsState(blueFunds: 5000, redFunds: 5000, atk, def);

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.False(next.Units.ContainsKey(def.Id));
        Assert.Equal(GamePhase.PlayerTurn, next.Phase);
        // An M60A3 is at disadvantage against a T-80, so the kill pays 600; the
        // T-80 is worth 6000, so Red loses 3000.
        Assert.Equal(5600, next.Funds[Side.Blue]);
        Assert.Equal(2000, next.Funds[Side.Red]);
    }



    [Fact]
    public void Losing_the_attacker_to_the_counter_pays_the_defender_and_costs_the_attacker()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0)) with { HitPoints = 1 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0));
        var state = BuildPlainsState(blueFunds: 5000, redFunds: 5000, atk, def);

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.False(next.Units.ContainsKey(atk.Id));
        Assert.Equal(GamePhase.PlayerTurn, next.Phase);
        // The M60A3 is worth 4200, so Blue loses 2100; Red earns 300.
        Assert.Equal(2900, next.Funds[Side.Blue]);
        Assert.Equal(5300, next.Funds[Side.Red]);
    }



    [Fact]
    public void Losing_infantry_costs_its_owner_100_FP()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("red-infantry"), new HexCoord(1, 0)) with { HitPoints = 1 };
        var state = BuildPlainsState(blueFunds: 0, redFunds: 1000, atk, def);

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.Equal(900, next.Funds[Side.Red]);
    }



    [Fact]
    public void AttackUnit_when_loser_cannot_pay_penalty_funds_stop_at_zero()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { HitPoints = 1 };
        var state = BuildPlainsState(blueFunds: 0, redFunds: 1000, atk, def); // the penalty is 3000

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.Equal(0, next.Funds[Side.Red]);
    }

    [Fact]
    public void AttackUnit_when_target_is_friendly_throws()
    {
        // Friendly fire is rejected by AttackRules regardless of pairing.
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var ally = Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Infantry, new HexCoord(1, 0));
        var state = BuildPlainsState(atk, ally);

        Assert.Throws<InvalidOperationException>(() => engine.AttackUnit(state, atk.Id, ally.Id));
    }

    [Fact]
    public void AttackUnit_when_not_attackers_turn_throws()
    {
        var engine = new GameEngine();
        var redAtk = Unit.FullStrength(new UnitId(1), Side.Red,  TestCatalog.Tank,     new HexCoord(0, 0));
        var def    = Unit.FullStrength(new UnitId(2), Side.Blue, TestCatalog.Infantry, new HexCoord(1, 0));
        var state  = BuildPlainsState(redAtk, def); // NextToAct = Blue

        Assert.Throws<InvalidOperationException>(() => engine.AttackUnit(state, redAtk.Id, def.Id));
    }

    [Fact]
    public void AttackUnit_when_attack_resolves_advances_RandomSeed()
    {
        var engine = new GameEngine();
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank,     new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red,  TestCatalog.Infantry, new HexCoord(1, 0));
        var state = BuildPlainsState(atk, def);

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.NotEqual(state.RandomSeed, next.RandomSeed);
    }



    [Fact]
    public void Killing_the_enemy_commander_ends_the_game_for_the_attacker()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Tank, new HexCoord(1, 0), isCommander: true) with { HitPoints = 1 };
        var state = BuildPlainsState(atk, def);

        var next = new GameEngine().AttackUnit(state, atk.Id, def.Id);

        Assert.Equal(GamePhase.GameOver, next.Phase);
        Assert.Equal(Side.Blue, next.Winner);
    }



    [Fact]
    public void Losing_the_attacking_commander_to_the_counter_ends_the_game_for_the_defender()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0), isCommander: true) with { HitPoints = 1 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildPlainsState(atk, def);

        var next = new GameEngine().AttackUnit(state, atk.Id, def.Id);

        Assert.Equal(GamePhase.GameOver, next.Phase);
        Assert.Equal(Side.Red, next.Winner);
    }



    [Theory]
    [InlineData(null, 13)]
    [InlineData(Weapon.Special, 13)]
    [InlineData(Weapon.Gun, 14)]
    public void Only_the_special_weapon_costs_a_shell(Weapon? weapon, int expectedAmmo)
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0));

        var next = new GameEngine().AttackUnit(BuildPlainsState(atk, def), atk.Id, def.Id, weapon);

        Assert.Equal(expectedAmmo, next.Units[atk.Id].Ammo);
        Assert.Equal(13, next.Units[def.Id].Ammo); // it returned fire with its special weapon
    }



    [Fact]
    public void A_unit_without_shells_attacks_with_its_gun_and_cannot_choose_its_special_weapon()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0)) with { Ammo = 0 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { Ammo = 0 };
        var state = BuildPlainsState(atk, def);
        var engine = new GameEngine();

        var next = engine.AttackUnit(state, atk.Id, def.Id);

        Assert.True(next.Units[atk.Id].HasAttacked);
        Assert.Equal(0, next.Units[atk.Id].Ammo);
        Assert.Equal(0, next.Units[def.Id].Ammo);
        Assert.Throws<InvalidOperationException>(() => engine.AttackUnit(state, atk.Id, def.Id, Weapon.Special));
    }



    [Fact]
    public void A_unit_offers_its_special_weapon_first_while_it_has_shells_and_always_its_gun()
    {
        var tank = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, HexCoord.Zero);
        var infantry = tank with { Type = TestCatalog.Infantry };

        Assert.Equal([Weapon.Special, Weapon.Gun], tank.AvailableWeapons);
        Assert.Equal([Weapon.Gun], (tank with { Ammo = 0 }).AvailableWeapons);
        Assert.Equal([Weapon.Gun], infantry.AvailableWeapons);
        Assert.Equal("105mm Tank Gun", tank.Type.WeaponName(Weapon.Special));
        Assert.Equal("12.7mm Machine Gun", tank.Type.WeaponName(Weapon.Gun));
        Assert.Equal("Carbine Gun", infantry.Type.WeaponName(Weapon.Special));
    }



    [Fact]
    public void Every_unit_type_has_shells_exactly_if_it_has_a_special_weapon()
    {
        Assert.All(TestCatalog.Catalog.All, t => Assert.Equal(t.SpecialWeapon is not null, t.MaxAmmo > 0));
    }
}
