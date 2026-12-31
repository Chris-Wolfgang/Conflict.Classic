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

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class CommandAttackTests : IClassFixture<CatalogFixture>
{
    private static readonly GameEngine Engine = new();
    private static readonly HexCoord AttackerHex = new(0, 0);
    private static readonly HexCoord DefenderHex = new(1, 0);
    private static readonly UnitId Attacker = new(1);
    private static readonly UnitId Defender = new(2);
    private static readonly IReadOnlyList<BattleOrder> NoOrders = [];



    private static GameState Battlefield(int seed, string attacker, string? defender, int shells = 4, int defenderLife = 15)
    {
        var factory = defender is null ? BuildingKind.LandFactory : (BuildingKind?)null;
        var tiles = MapDefinition.EnumerateCoords(4, 4)
            .Select(c => new Tile(c, Terrain.Plains, c == DefenderHex ? factory : null, c == DefenderHex && factory is not null ? Side.Red : null));
        var units = new List<Unit>
        {
            Unit.FullStrength(Attacker, Side.Blue, TestCatalog.Get(attacker), AttackerHex) with { Ammo = shells },
            Unit.FullStrength(new UnitId(3), Side.Blue, TestCatalog.Get("m1a1"), new HexCoord(0, 3), isCommander: true),
            Unit.FullStrength(new UnitId(4), Side.Red, TestCatalog.Get("t80"), new HexCoord(3, 1), isCommander: true),
        };
        if (defender is not null)
        {
            units.Add(Unit.FullStrength(Defender, Side.Red, TestCatalog.Get(defender), DefenderHex) with { HitPoints = defenderLife });
        }

        return new GameState
        (
            new MapDefinition("battlefield", 4, 4, tiles),
            TestCatalog.Catalog,
            units.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = 5000 },
            winner: null,
            randomSeed: seed
        );
    }



    private static BattleReport Command(GameState state, Side side, IReadOnlyList<BattleOrder> orders)
        => state.Units.ContainsKey(Defender)
            ? Engine.CommandAttack(state, Attacker, Defender, [side], orders)
            : Engine.CommandAttack(state, Attacker, DefenderHex, [side], orders);



    /// <summary>Gives orders with <paramref name="pick"/> until the battle is over.</summary>
    private static BattleReport Finish(GameState state, Side side, Func<BattleChoice, BattleOrder> pick)
    {
        var orders = new List<BattleOrder>();
        var report = Command(state, side, orders);
        while (report.Choice is { } choice)
        {
            Assert.Null(report.After);
            orders.Add(pick(choice));
            report = Command(state, side, orders);
        }

        return report;
    }



    /// <summary>The first battle that opens the way the test needs it.</summary>
    private static GameState WithOpening(string attacker, string defender, Side side, Func<BattleChoice, bool> opening)
        => Enumerable.Range(1, 500)
            .Select(seed => Battlefield(seed, attacker, defender))
            .First(s => Command(s, side, NoOrders).Choice is { } choice && opening(choice));



    private static BattleOrder FirstOf(BattleChoice choice, BattleAction action) => choice.Orders.First(o => o.Action == action);

    private static BattleOrder FightOrDefend(BattleChoice choice) => choice.Orders[0];



    [Theory]
    [InlineData("m60a3", "t62")]
    [InlineData("a10", "t80")]
    [InlineData("us-commando", "mi24")]
    public void Orders_the_computer_would_give_lead_to_the_same_battle(string attacker, string defender)
    {
        for (var seed = 1; seed <= 200; seed++)
        {
            var state = Battlefield(seed, attacker, defender);
            var auto = new Battle
            (
                Combatant.FromUnit(state, state.Units[Attacker]),
                Combatant.FromUnit(state, state.Units[Defender], mayRetreat: true),
                new SeededRandomSource(seed)
            );
            auto.Fight();

            var report = Command(state, Side.Blue, auto.Rounds.Select(r => r.AttackerOrder).ToList());

            Assert.Equal(auto.Rounds, report.Rounds);
            var expected = Engine.AttackUnit(state, Attacker, Defender);
            Assert.Equal(expected.Units, report.After!.Units);
            Assert.Equal(expected.Funds, report.After.Funds);
            Assert.Equal(expected.RandomSeed, report.After.RandomSeed);
        }
    }



    [Fact]
    public void A_unit_that_alone_sees_the_enemy_has_to_attack()
    {
        var state = WithOpening("m1a1", "t62", Side.Blue, c => c is { SeesEnemy: true, IsSeen: false });

        var choice = Command(state, Side.Blue, NoOrders).Choice!;

        Assert.Equal([Weapon.Special, Weapon.Gun], choice.Orders.Select(o => o.Weapon!.Value));
        Assert.Null(choice.EnemyOrder);
    }



    [Fact]
    public void Units_that_see_each_other_can_also_defend_or_retreat()
    {
        var state = WithOpening("m60a3", "t62", Side.Blue, c => c is { SeesEnemy: true, IsSeen: true });

        var orders = Command(state, Side.Blue, NoOrders).Choice!.Orders;

        Assert.Equal(2, orders.Count(o => o.Action == BattleAction.Attack));
        Assert.Equal(["Turn", "Hide", "Move", "Adjust", "Look"], orders.Where(o => o.Action == BattleAction.Defend).Select(o => o.Maneuver!.Name));
        Assert.Equal(5, orders.Count(o => o.Action == BattleAction.Retreat));
    }



    [Fact]
    public void A_unit_that_does_not_see_the_enemy_cannot_attack()
    {
        var state = WithOpening("m60a3", "t62", Side.Blue, c => !c.SeesEnemy);

        Assert.DoesNotContain(Command(state, Side.Blue, NoOrders).Choice!.Orders, o => o.Action == BattleAction.Attack);
    }



    [Theory]
    [InlineData("m1a1", "Move", "Smoke")]
    [InlineData("f16c", "Roll", "Chaff")]
    [InlineData("f23", "Roll", "Jam")]
    public void Units_with_a_countermeasure_have_six_maneuvers(string typeId, string extra, string countermeasure)
    {
        var state = WithOpening(typeId, "sa8", Side.Blue, c => c.Orders.Any(o => o.Maneuver is not null));

        var names = Command(state, Side.Blue, NoOrders).Choice!.Orders
            .Where(o => o.Action == BattleAction.Defend)
            .Select(o => o.Maneuver!.Name)
            .ToList();

        Assert.Equal(6, names.Count);
        Assert.Equal([extra, countermeasure], names.GetRange(2, 2));
    }



    [Fact]
    public void An_old_fighter_has_no_countermeasure()
    {
        var state = WithOpening("f4e", "sa8", Side.Blue, c => c.Orders.Any(o => o.Maneuver is not null));

        var names = Command(state, Side.Blue, NoOrders).Choice!.Orders
            .Where(o => o.Action == BattleAction.Defend)
            .Select(o => o.Maneuver!.Name);

        Assert.Equal(["Loop", "Descend", "Roll", "Accelerate", "Look"], names);
    }



    [Fact]
    public void Without_SHELL_only_the_gun_is_offered()
    {
        var state = Enumerable.Range(1, 500)
            .Select(seed => Battlefield(seed, "m60a3", "t62", shells: 0))
            .First(s => Command(s, Side.Blue, NoOrders).Choice is { SeesEnemy: true });

        Assert.Equal(Weapon.Gun, Command(state, Side.Blue, NoOrders).Choice!.Orders[0].Weapon);
    }



    [Fact]
    public void The_side_that_chooses_second_knows_what_the_enemy_does()
    {
        var state = WithOpening("m60a3", "t62", Side.Red, c => !c.SeesEnemy);

        Assert.Equal(BattleAction.Attack, Command(state, Side.Red, NoOrders).Choice!.EnemyOrder!.Action);
    }



    [Fact]
    public void A_special_weapon_uses_a_SHELL_a_shot()
    {
        var state = WithOpening("m1a1", "t62", Side.Blue, c => c is { SeesEnemy: true, IsSeen: false });

        var report = Command(state, Side.Blue, [BattleOrder.Attack(Weapon.Special)]);

        Assert.Equal(3, report.Standing.AttackerAmmo);
        Assert.Single(report.Rounds);
    }



    [Fact]
    public void Running_costs_1000_FP_and_ends_the_battle_or_leaves_the_runner_in_the_enemys_sights()
    {
        var escapes = 0;
        var caught = 0;
        for (var seed = 1; seed <= 300; seed++)
        {
            var state = Battlefield(seed, "m60a3", "t62");
            if (Command(state, Side.Blue, NoOrders).Choice is not { } first || !first.Orders.Any(o => o.Action == BattleAction.Retreat))
            {
                continue;
            }

            var report = Command(state, Side.Blue, [FirstOf(first, BattleAction.Retreat)]);
            if (report.Standing.AttackerEscaped)
            {
                escapes++;
                Assert.Equal(4000, report.After!.Funds[Side.Blue]);
                Assert.True(report.After.Units[Attacker].HasAttacked);
            }
            else if (report.Choice is { } next)
            {
                caught++;
                Assert.True(next is { SeesEnemy: false, IsSeen: true });
            }
        }

        Assert.True(escapes > 0);
        Assert.True(caught > 0);
    }



    [Fact]
    public void If_both_run_the_battle_ends_and_nobody_pays()
    {
        // A damaged SA-8 runs from a tank now and then.
        var (state, report) = Enumerable.Range(1, 2000)
            .Select(seed => Battlefield(seed, "m60a3", "sa8", defenderLife: 5))
            .Where(s => Command(s, Side.Blue, NoOrders).Choice is { SeesEnemy: false })
            .Select(s => (s, Command(s, Side.Blue, [FirstOf(Command(s, Side.Blue, NoOrders).Choice!, BattleAction.Retreat)])))
            .First(x => x.Item2.Rounds.Count > 0 && x.Item2.Rounds[0].DefenderOrder.Action == BattleAction.Retreat);

        Assert.False(report.Standing.AttackerEscaped);
        Assert.False(report.Standing.DefenderEscaped);
        Assert.Equal(state.Funds, report.After!.Funds);
    }



    [Fact]
    public void The_player_can_defend_a_factory_but_it_cannot_retreat()
    {
        var seen = new HashSet<BattleAction>();
        for (var seed = 1; seed <= 100; seed++)
        {
            var report = Finish(Battlefield(seed, "m1a1", defender: null), Side.Red, c =>
            {
                seen.UnionWith(c.Orders.Select(o => o.Action));
                return FightOrDefend(c);
            });
            Assert.Equal(report.Standing.DefenderDestroyed, !report.After!.HasIntactBuilding(DefenderHex));
        }

        Assert.Equal([BattleAction.Attack, BattleAction.Defend], seen.OrderBy(a => a));
    }



    [Theory]
    [InlineData("m1a1", "t62")]
    [InlineData("a10", "sa8")]
    [InlineData("f16c", "mig29")]
    [InlineData("us-infantry", null)]
    public void Every_battle_ends_whatever_the_player_orders(string attacker, string? defender)
    {
        for (var seed = 1; seed <= 300; seed++)
        {
            var rng = new SeededRandomSource(seed);
            var report = Finish(Battlefield(seed, attacker, defender), seed % 2 == 0 ? Side.Blue : Side.Red, c => c.Orders[rng.NextInt(0, c.Orders.Count - 1)]);

            Assert.NotNull(report.After);
        }
    }



    [Fact]
    public void Two_players_are_asked_in_turn_and_the_second_sees_the_firsts_order()
    {
        var state = Battlefield(1, "m60a3", "t62");
        var orders = new List<BattleOrder>();
        var first = Engine.CommandAttack(state, Attacker, Defender, [Side.Blue, Side.Red], orders).Choice!;
        orders.Add(first.Orders[0]);

        var second = Engine.CommandAttack(state, Attacker, Defender, [Side.Blue, Side.Red], orders).Choice!;

        Assert.True(first.ByAttacker);
        Assert.Null(first.EnemyOrder);
        Assert.False(second.ByAttacker);
        Assert.Equal(first.Orders[0], second.EnemyOrder);
    }



    [Fact]
    public void An_order_that_was_not_offered_is_refused()
    {
        var state = WithOpening("m60a3", "t62", Side.Blue, c => !c.SeesEnemy);

        Assert.Throws<InvalidOperationException>(() => Command(state, Side.Blue, [BattleOrder.Attack(Weapon.Gun)]));
    }



    [Fact]
    public void More_orders_than_rounds_are_refused()
    {
        var state = Battlefield(1, "m60a3", "t62");
        var orders = new List<BattleOrder>();
        while (Command(state, Side.Blue, orders).Choice is { } choice)
        {
            orders.Add(FightOrDefend(choice));
        }

        orders.Add(BattleOrder.Attack(Weapon.Gun));

        Assert.Throws<InvalidOperationException>(() => Command(state, Side.Blue, orders));
    }



    [Fact]
    public void Missing_arguments_are_refused()
    {
        var state = Battlefield(1, "m60a3", "t62");

        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(null!, Attacker, Defender, [Side.Blue], NoOrders));
        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(null!, Attacker, DefenderHex, [Side.Blue], NoOrders));
        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(state, Attacker, Defender, [Side.Blue], null!));
        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(state, Attacker, Defender, null!, NoOrders));
        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(Battlefield(1, "m60a3", defender: null), Attacker, DefenderHex, null!, NoOrders));
        Assert.Throws<ArgumentNullException>(() => Engine.CommandAttack(Battlefield(1, "m60a3", defender: null), Attacker, DefenderHex, [Side.Blue], null!));
    }
}
