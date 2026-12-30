using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Tests.Strategy;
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



    private static List<GameState> AttackWithManySeeds(GameState state, UnitId attacker, UnitId defender, Weapon? weapon = null, int count = 200)
        => ManySeeds.Play(state, s => new GameEngine().AttackUnit(s, attacker, defender, weapon), count);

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
        Assert.InRange(next.Units[atk.Id].Ammo, atk.Ammo - 5, atk.Ammo - 1); // a unit attacks at most five times a battle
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
        // A T-80 crew is better than an M60A3 crew, so the kill pays 600; the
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

        var results = AttackWithManySeeds(state, atk.Id, def.Id);

        Assert.All(results, r => Assert.Equal(!r.Units.ContainsKey(def.Id), r.Phase == GamePhase.GameOver));
        Assert.Contains(results, r => r.Winner == Side.Blue);
        Assert.DoesNotContain(results, r => r.Winner == Side.Red);
    }



    [Fact]
    public void Losing_the_attacking_commander_to_the_counter_ends_the_game_for_the_defender()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0), isCommander: true) with { HitPoints = 1 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Tank, new HexCoord(1, 0));
        var state = BuildPlainsState(atk, def);

        var results = AttackWithManySeeds(state, atk.Id, def.Id);

        Assert.All(results, r => Assert.Equal(!r.Units.ContainsKey(atk.Id), r.Phase == GamePhase.GameOver));
        Assert.Contains(results, r => r.Winner == Side.Red);
        Assert.DoesNotContain(results, r => r.Winner == Side.Blue);
    }



    [Theory]
    [InlineData(null, true)]
    [InlineData(Weapon.Special, true)]
    [InlineData(Weapon.Gun, false)]
    public void Only_the_special_weapon_costs_shells(Weapon? weapon, bool costsShells)
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0));

        var results = AttackWithManySeeds(BuildPlainsState(atk, def), atk.Id, def.Id, weapon);

        Assert.Equal(costsShells, results.Exists(r => r.Units.TryGetValue(atk.Id, out var a) && a.Ammo < atk.Ammo));
        Assert.Contains(results, r => r.Units.TryGetValue(def.Id, out var d) && d.Ammo < def.Ammo); // it fights back with its special weapon
    }



    [Fact]
    public void A_unit_without_shells_attacks_with_its_gun_and_cannot_choose_its_special_weapon()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0)) with { Ammo = 0 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { Ammo = 0 };
        var state = BuildPlainsState(atk, def);

        var survivors = AttackWithManySeeds(state, atk.Id, def.Id).Where(r => r.Units.ContainsKey(atk.Id)).ToList();

        Assert.NotEmpty(survivors);
        Assert.All(survivors, r => Assert.True(r.Units[atk.Id].HasAttacked));
        Assert.All(survivors, r => Assert.Equal(0, r.Units[atk.Id].Ammo));
        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackUnit(state, atk.Id, def.Id, Weapon.Special));
    }



    [Fact]
    public void A_special_weapon_cannot_be_chosen_against_a_target_it_cannot_hit()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("mi24"), new HexCoord(1, 0));
        var state = BuildPlainsState(atk, def);

        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackUnit(state, atk.Id, def.Id, Weapon.Special));
        Assert.All(AttackWithManySeeds(state, atk.Id, def.Id), r => Assert.True(!r.Units.TryGetValue(atk.Id, out var a) || a.Ammo == atk.Ammo));
    }



    [Fact]
    public void A_defender_that_escapes_stays_where_it_is_and_costs_its_owner_1000_FP()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("a10"), new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t62"), new HexCoord(1, 0)) with { HitPoints = 11 };
        var state = BuildPlainsState(blueFunds: 5000, redFunds: 5000, atk, def);

        // About one battle in a hundred ends this way.
        var escapes = AttackWithManySeeds(state, atk.Id, def.Id, weapon: null, count: 4000)
            .Where(r => r.Units.ContainsKey(def.Id) && r.Funds[Side.Red] != 5000)
            .ToList();

        Assert.NotEmpty(escapes);
        Assert.All(escapes, r => Assert.Equal(4000, r.Funds[Side.Red]));
        Assert.All(escapes, r => Assert.Equal(5000, r.Funds[Side.Blue]));
        Assert.All(escapes, r => Assert.Equal(def.Coord, r.Units[def.Id].Coord));
    }



    [Fact]
    public async Task A_computer_player_lets_its_attackers_run_for_1000_FP()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("ah1s"), new HexCoord(0, 0)) with { HitPoints = 9 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("mig23"), new HexCoord(1, 0));
        var start = BuildPlainsState(blueFunds: 5000, redFunds: 5000, atk, def);
        var before = ManySeeds.States(start, count: 1000).First(s => Escaped(new GameEngine().AttackUnit(s, atk.Id, def.Id, attackerMayRetreat: true)));

        var after = await GameRunner.RunAsync(before, new OneAttack(atk.Id, def.Id), new RandomTestStrategy(1), maxFullTurns: 1);

        Assert.Equal(4000, new GameEngine().AttackUnit(before, atk.Id, def.Id, attackerMayRetreat: true).Funds[Side.Blue]);
        Assert.Equal(4000, after.Funds[Side.Blue]);
        Assert.DoesNotContain(ManySeeds.States(start, count: 1000), s => Escaped(new GameEngine().AttackUnit(s, atk.Id, def.Id)));

        bool Escaped(GameState result) => result.Units.ContainsKey(atk.Id) && result.Funds[Side.Blue] == 4000;
    }



    /// <summary>Attacks once, then ends every turn.</summary>
    private sealed class OneAttack(UnitId attacker, UnitId target) : IPlayerStrategy
    {
        private bool _attacked;

        public Task<StrategyAction> ChooseNextActionAsync(GameState state, Side side, CancellationToken cancellationToken = default)
        {
            var action = _attacked ? StrategyAction.EndTurn : StrategyAction.Attack(attacker, target);
            _attacked = true;
            return Task.FromResult(action);
        }
    }



    [Fact]
    public void When_both_units_are_destroyed_both_sides_pay_and_nobody_is_rewarded()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Tank, new HexCoord(0, 0)) with { HitPoints = 1 };
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0)) with { HitPoints = 1 };
        var state = BuildPlainsState(blueFunds: 5000, redFunds: 5000, atk, def);

        var draws = AttackWithManySeeds(state, atk.Id, def.Id)
            .Where(r => !r.Units.ContainsKey(atk.Id) && !r.Units.ContainsKey(def.Id))
            .ToList();

        Assert.NotEmpty(draws);
        Assert.All(draws, r => Assert.Equal(2900, r.Funds[Side.Blue]));
        Assert.All(draws, r => Assert.Equal(2000, r.Funds[Side.Red]));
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
