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

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class GameEngineGuardTests : IClassFixture<CatalogFixture>
{
    private static readonly HexCoord AttackerHex = new(2, 1);
    private static readonly HexCoord FactoryHex = new(3, 1);
    private static readonly HexCoord BlueFactoryHex = new(5, 0);
    private static readonly HexCoord BesideBlueFactoryHex = new(6, 0);
    private static readonly HexCoord NeutralFactoryHex = new(4, 2);
    private static readonly HexCoord CityHex = new(0, 2);
    private static readonly UnitId Missing = new(99);

    private static GameState State(
        GamePhase phase = GamePhase.PlayerTurn,
        IReadOnlyDictionary<HexCoord, int>? buildingHitPoints = null,
        params Unit[] units)
        => State(phase, buildingHitPoints, fundsEach: 0, units);



    private static GameState State(
        GamePhase phase,
        IReadOnlyDictionary<HexCoord, int>? buildingHitPoints,
        int fundsEach,
        params Unit[] units)
    {
        var tiles = MapDefinition.EnumerateCoords(10, 5)
            .Select(c => new Tile(c, Terrain.Plains, BuildingAt(c), OwnerAt(c)));
        return new GameState(
            new MapDefinition("engine-guards", 10, 5, tiles, new Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> { [(BuildingKind.LandFactory, Side.Blue)] = ["us-infantry"] }),
            TestCatalog.Catalog,
            TestCommanders.AddMissing(units, blueHex: new HexCoord(0, 4), redHex: new HexCoord(9, -4)),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: phase,
            funds: new Dictionary<Side, int> { [Side.Blue] = fundsEach, [Side.Red] = fundsEach },
            winner: null,
            randomSeed: 7,
            buildingHitPoints: buildingHitPoints);
    }

    private static BuildingKind? BuildingAt(HexCoord coord)
    {
        if (coord == FactoryHex || coord == BlueFactoryHex || coord == NeutralFactoryHex)
        {
            return BuildingKind.LandFactory;
        }
        return coord == CityHex ? BuildingKind.City : null;
    }



    private static Side? OwnerAt(HexCoord coord)
    {
        if (coord == FactoryHex)
        {
            return Side.Red;
        }
        return coord == BlueFactoryHex ? Side.Blue : null;
    }



    /// <summary>
    /// Runs the same command before and after the game ends, so the phase
    /// check is the only guard that can reject it.
    /// </summary>
    private static void AssertRejectedOnlyBecauseTheGameIsOver(Func<GameState, GameState> command, params Unit[] units)
    {
        Assert.Null(Record.Exception(() => command(State(GamePhase.PlayerTurn, buildingHitPoints: null, units))));

        var ex = Assert.Throws<InvalidOperationException>(() => command(State(GamePhase.GameOver, buildingHitPoints: null, units)));
        Assert.StartsWith("Game is over", ex.Message, StringComparison.Ordinal);
    }



    private static Unit Tank(int id, Side side, HexCoord coord)
        => Unit.FullStrength(new UnitId(id), side, TestCatalog.Tank, coord);

    [Fact]
    public void GetLegalMoves_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().GetLegalMoves(null!, Missing));
    }

    [Fact]
    public void GetLegalMoves_when_unit_does_not_exist_throws_InvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => new GameEngine().GetLegalMoves(State(), Missing));
    }

    [Fact]
    public void MoveUnit_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().MoveUnit(null!, Missing, AttackerHex));
    }

    [Fact]
    public void MoveUnit_when_game_is_over_throws_InvalidOperationException()
    {
        var tank = Tank(1, Side.Blue, AttackerHex);

        AssertRejectedOnlyBecauseTheGameIsOver(s => new GameEngine().MoveUnit(s, tank.Id, new HexCoord(2, 2)), tank);
    }

    [Fact]
    public void GetLegalTargets_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().GetLegalTargets(null!, Missing));
    }

    [Fact]
    public void GetLegalTargets_when_attacker_does_not_exist_throws_InvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => new GameEngine().GetLegalTargets(State(), Missing));
    }

    [Fact]
    public void GetLegalTargets_when_enemy_is_adjacent_returns_its_id()
    {
        var atk = Tank(1, Side.Blue, new HexCoord(0, 0));
        var def = Unit.FullStrength(new UnitId(2), Side.Red, TestCatalog.Infantry, new HexCoord(1, 0));
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, atk, def);

        var targets = new GameEngine().GetLegalTargets(state, atk.Id);

        Assert.Equal(new[] { def.Id }, targets);
    }

    [Fact]
    public void AttackUnit_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().AttackUnit(null!, Missing, Missing));
    }

    [Fact]
    public void AttackUnit_when_game_is_over_throws_InvalidOperationException()
    {
        var atk = Tank(1, Side.Blue, new HexCoord(0, 0));
        var def = Tank(2, Side.Red, new HexCoord(1, 0));

        AssertRejectedOnlyBecauseTheGameIsOver(s => new GameEngine().AttackUnit(s, atk.Id, def.Id), atk, def);
    }

    [Fact]
    public void AttackUnit_when_attacker_does_not_exist_throws_InvalidOperationException()
    {
        var def = Tank(2, Side.Red, new HexCoord(1, 0));
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, def);

        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackUnit(state, Missing, def.Id));
    }

    [Fact]
    public void AttackUnit_when_defender_does_not_exist_throws_InvalidOperationException()
    {
        var atk = Tank(1, Side.Blue, new HexCoord(0, 0));
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, atk);

        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackUnit(state, atk.Id, Missing));
    }

    [Fact]
    public void AttackBuilding_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().AttackBuilding(null!, Missing, FactoryHex));
    }

    [Fact]
    public void AttackBuilding_when_game_is_over_throws_InvalidOperationException()
    {
        var atk = Tank(1, Side.Blue, AttackerHex);

        AssertRejectedOnlyBecauseTheGameIsOver(s => new GameEngine().AttackBuilding(s, atk.Id, FactoryHex), atk);
    }

    [Fact]
    public void AttackBuilding_when_attacker_does_not_exist_throws_InvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackBuilding(State(), Missing, FactoryHex));
    }

    [Fact]
    public void AttackBuilding_when_it_is_not_the_attackers_turn_throws_InvalidOperationException()
    {
        // Red may attack Blue's factory, just not during Blue's turn.
        var atk = Tank(1, Side.Red, BesideBlueFactoryHex);
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, atk);
        Assert.True(AttackRules.CanAttackBuilding(state, atk, BlueFactoryHex));

        var ex = Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackBuilding(state, atk.Id, BlueFactoryHex));

        Assert.Equal("It is not Red's turn.", ex.Message);
    }

    [Fact]
    public void AttackBuilding_when_building_is_not_adjacent_throws_InvalidOperationException()
    {
        var atk = Tank(1, Side.Blue, new HexCoord(0, 0));
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, atk);

        Assert.Throws<InvalidOperationException>(() => new GameEngine().AttackBuilding(state, atk.Id, FactoryHex));
    }

    [Fact]
    public void Destroying_a_factory_pays_the_attacker_and_costs_its_owner_1000_FP()
    {
        var atk = Tank(1, Side.Blue, AttackerHex);
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, fundsEach: 5000, atk);

        var destroyed = AttackFactoryWithManySeeds(state, atk, FactoryHex)
            .Where(r => r.GetBuildingHitPoints(FactoryHex) == 0 && r.Units.ContainsKey(atk.Id))
            .ToList();

        Assert.NotEmpty(destroyed);
        Assert.All(destroyed, r => Assert.True(r.Units[atk.Id].HasAttacked));
        Assert.All(destroyed, r => Assert.InRange(r.Units[atk.Id].Ammo, atk.Ammo - 5, atk.Ammo - 1));
        // The factory's team is better than an M60A3 crew, so it pays 600.
        Assert.All(destroyed, r => Assert.Equal(5600, r.Funds[Side.Blue]));
        Assert.All(destroyed, r => Assert.Equal(4000, r.Funds[Side.Red]));
    }



    [Fact]
    public void Attacking_a_factory_with_the_gun_costs_no_shell()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("a10"), AttackerHex);
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, atk);

        var survived = AttackFactoryWithManySeeds(state, atk, FactoryHex, Weapon.Gun)
            .Where(r => r.Units.ContainsKey(atk.Id))
            .ToList();

        Assert.NotEmpty(survived);
        Assert.All(survived, r => Assert.Equal(atk.Ammo, r.Units[atk.Id].Ammo));
    }



    [Fact]
    public void A_factory_that_destroys_its_attacker_pays_its_owner_and_is_at_full_strength_again()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, AttackerHex);
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, fundsEach: 5000, atk);

        var lost = AttackFactoryWithManySeeds(state, atk, FactoryHex)
            .Where(r => !r.Units.ContainsKey(atk.Id) && r.Funds[Side.Red] > 5000)
            .ToList();

        Assert.NotEmpty(lost);
        Assert.All(lost, r => Assert.Equal(GamePhase.PlayerTurn, r.Phase));
        Assert.All(lost, r => Assert.Equal(GameState.MaxBuildingHitPoints, r.GetBuildingHitPoints(FactoryHex)));
        Assert.All(lost, r => Assert.Equal(5300, r.Funds[Side.Red]));
        Assert.All(lost, r => Assert.Equal(4900, r.Funds[Side.Blue]));
    }



    [Fact]
    public void A_neutral_factory_that_destroys_its_attacker_pays_nobody()
    {
        var atk = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Infantry, new HexCoord(3, 2));
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, fundsEach: 5000, atk);

        var lost = AttackFactoryWithManySeeds(state, atk, NeutralFactoryHex)
            .Where(r => !r.Units.ContainsKey(atk.Id))
            .ToList();

        Assert.NotEmpty(lost);
        Assert.All(lost, r => Assert.Equal(5000, r.Funds[Side.Red]));
        Assert.All(lost, r => Assert.Equal(4900, r.Funds[Side.Blue]));
    }



    [Fact]
    public void Losing_the_commander_to_a_factory_loses_the_game()
    {
        var commander = Unit.FullStrength(new UnitId(1), Side.Blue, TestCatalog.Get("m1a1"), AttackerHex, isCommander: true) with { HitPoints = 1 };
        var state = State(GamePhase.PlayerTurn, buildingHitPoints: null, commander);

        var results = AttackFactoryWithManySeeds(state, commander, FactoryHex);

        Assert.All(results, r => Assert.Equal(!r.Units.ContainsKey(commander.Id), r.Phase == GamePhase.GameOver));
        Assert.Contains(results, r => r.Winner == Side.Red);
        Assert.DoesNotContain(results, r => r.Winner == Side.Blue);
    }



    private static List<GameState> AttackFactoryWithManySeeds(GameState state, Unit attacker, HexCoord factory, Weapon? weapon = null)
        => ManySeeds.Play(state, s => new GameEngine().AttackBuilding(s, attacker.Id, factory, weapon));



    [Fact]
    public void BuildUnit_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().BuildUnit(null!, FactoryHex, "m1a1"));
    }

    [Fact]
    public void BuildUnit_when_game_is_over_throws_InvalidOperationException()
    {
        AssertRejectedOnlyBecauseTheGameIsOver
        (
            s => new GameEngine().BuildUnit(s, BlueFactoryHex, "us-infantry"),
            Tank(1, Side.Blue, AttackerHex)
        );
    }

    [Fact]
    public void EndTurn_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().EndTurn(null!));
    }

    [Fact]
    public void SupplyUnit_when_state_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("state", () => new GameEngine().SupplyUnit(null!, Missing));
    }

    [Fact]
    public void SupplyUnit_when_game_is_over_throws_InvalidOperationException()
    {
        var tank = Tank(1, Side.Blue, CityHex);

        AssertRejectedOnlyBecauseTheGameIsOver(s => new GameEngine().SupplyUnit(s, tank.Id), tank);
    }

    [Fact]
    public void SupplyUnit_when_unit_does_not_exist_throws_InvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => new GameEngine().SupplyUnit(State(), Missing));
    }



    [Theory]
    [InlineData(GamePhase.GameOver, Side.Blue)]
    [InlineData(GamePhase.PlayerTurn, Side.Red)]
    public void GetLegalMoves_offers_nothing_when_MoveUnit_would_reject_the_unit(GamePhase phase, Side side)
    {
        var tank = Tank(1, side, AttackerHex);
        var state = State(phase, buildingHitPoints: null, tank);

        Assert.Empty(new GameEngine().GetLegalMoves(state, tank.Id));
    }



    [Theory]
    [InlineData(GamePhase.GameOver, Side.Blue, Side.Red)]
    [InlineData(GamePhase.PlayerTurn, Side.Red, Side.Blue)]
    public void GetLegalTargets_offers_nothing_when_AttackUnit_would_reject_the_attacker(GamePhase phase, Side attackerSide, Side defenderSide)
    {
        var atk = Tank(1, attackerSide, new HexCoord(0, 0));
        var def = Tank(2, defenderSide, new HexCoord(1, 0));
        var state = State(phase, buildingHitPoints: null, atk, def);

        Assert.Empty(new GameEngine().GetLegalTargets(state, atk.Id));
    }
}
