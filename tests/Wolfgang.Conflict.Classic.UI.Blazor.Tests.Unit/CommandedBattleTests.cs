using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Wolfgang.Conflict.Classic.UI.Blazor.Pages;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class CommandedBattleTests : BunitContext
{
    private static ConflictService Service(GameState state, params StrategyAction[] aiActions)
        => new(new FakeJsRuntime(), ScriptedStrategy.Playing([.. aiActions, StrategyAction.EndTurn]), new FakeClock())
        {
            CurrentState = state,
            CommandsBattles = true,
        };



    private static void AttackRedTank(ConflictService service)
    {
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(new HexCoord(4, 0));
        service.CommandAttack();
    }



    /// <summary>Gives the first order on offer until the battle is over.</summary>
    private static void FightOn(ConflictService service)
    {
        while (service.Battle is { Report.Choice: { } choice })
        {
            service.GiveOrder(choice.Orders[0]);
        }
    }



    [Fact]
    public async Task A_battle_changes_the_game_only_when_it_is_closed()
    {
        var before = await TestGame.CreateAsync();
        var service = Service(before);
        AttackRedTank(service);
        Assert.NotNull(service.Battle);
        Assert.Null(service.PendingAttack);
        Assert.False(service.IsHumanTurn);

        service.CloseBattle(); // too early
        FightOn(service);
        Assert.Same(before, service.CurrentState);
        service.GiveOrder(BattleOrderOf(before)); // too late
        var after = service.Battle!.Report.After;
        service.CloseBattle();

        Assert.Same(after, service.CurrentState);
        Assert.Null(service.Battle);
        Assert.True(service.IsHumanTurn);
        Assert.Contains("own orders", service.EventLog[^1], StringComparison.Ordinal);
    }



    private static BattleOrder BattleOrderOf(GameState state)
        => Enumerable.Range(1, 100)
            .Select(seed => new GameEngine().CommandAttack(state.With(randomSeed: seed), TestGame.BlueTank, TestGame.RedTank, [Side.Blue], []).Choice)
            .First(c => c is not null)!
            .Orders[0];



    [Fact]
    public async Task The_board_ignores_clicks_during_a_battle()
    {
        var service = Service(await TestGame.CreateAsync());
        AttackRedTank(service);

        service.ClearSelection();
        service.OnHexClicked(TestGame.BlueLandFactory);

        Assert.NotNull(service.Battle);
        Assert.Null(service.OpenedFactory);
    }



    [Fact]
    public async Task Without_a_pending_attack_there_is_no_battle()
    {
        var service = Service(await TestGame.CreateAsync());

        service.CommandAttack();

        Assert.Null(service.Battle);
    }



    [Fact]
    public async Task The_player_can_attack_a_factory()
    {
        var state = (await TestGame.CreateAsync()).WithUnit(TestGame.RedTank, u => u with { Coord = TestGame.EmptyFarAway });
        var service = Service(state);
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(TestGame.RedLandFactory);
        service.CommandAttack();

        FightOn(service);
        service.CloseBattle();

        Assert.Contains("LandFactory", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task The_AI_waits_while_the_player_defends()
    {
        var service = Service(await TestGame.CreateAsync(), StrategyAction.Attack(TestGame.RedTank, TestGame.BlueTank));

        var turn = service.EndTurnAsync();
        Assert.NotNull(service.Battle);
        Assert.False(turn.IsCompleted);
        FightOn(service);
        var fought = service.Battle!.Report.After!;
        service.CloseBattle();
        await turn;

        Assert.Null(service.Battle);
        Assert.True(service.IsHumanTurn);
        Assert.Equal(fought.Units.Count, service.CurrentState!.Units.Count);
    }



    [Fact]
    public async Task The_player_can_defend_a_factory()
    {
        var state = (await TestGame.CreateAsync()).WithUnit(TestGame.RedTank, u => u with { Coord = new HexCoord(1, -0) });
        state = state.WithUnit(TestGame.BlueCommander, u => u with { Coord = TestGame.EmptyFarAway });
        var service = Service(state, StrategyAction.AttackBuilding(TestGame.RedTank, TestGame.BlueLandFactory));

        var turn = service.EndTurnAsync();
        Assert.NotNull(service.Battle);
        FightOn(service);
        service.CloseBattle();
        await turn;

        Assert.True(service.IsHumanTurn);
    }



    [Fact]
    public async Task A_cancelled_AI_turn_ends_the_battle()
    {
        var service = Service(await TestGame.CreateAsync(), StrategyAction.Attack(TestGame.RedTank, TestGame.BlueTank));
        using var cancel = new CancellationTokenSource();

        var turn = Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.EndTurnAsync(cancel.Token));
        Assert.NotNull(service.Battle);
        await cancel.CancelAsync();

        await turn;
        Assert.Null(service.Battle);
        Assert.True(service.IsHumanTurn);
    }



    [Fact]
    public void Giving_the_orders_is_the_first_choice_and_the_default()
    {
        Services.AddSingleton(new ConflictService(new FakeJsRuntime()));

        var choices = Render<Game>().FindAll(".battle-mode label");

        Assert.Equal(["I give the orders", "automatic"], choices.Select(c => c.TextContent.Trim()));
        Assert.True(choices[0].QuerySelector("input")!.HasAttribute("checked"));
        Assert.False(choices[1].QuerySelector("input")!.HasAttribute("checked"));
    }



    [Fact]
    public async Task The_page_leads_through_a_whole_battle()
    {
        var service = Service(await TestGame.CreateAsync());
        service.CommandsBattles = false;
        Services.AddSingleton(service);
        JSInterop.SetupVoid("conflictBoardZoom.attach", _ => true).SetVoidResult();
        JSInterop.Setup<string?>("conflictLandPainter.paint", _ => true).SetResult(result: null);
        var page = Render<Game>();

        page.Choose(".battle-mode", "I give the orders");
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(new HexCoord(4, 0));
        page.FindAll("button").Single(b => string.Equals(b.TextContent.Trim(), "Start the battle", StringComparison.Ordinal)).Click();
        while (page.FindAll(".battle .orders button") is { Count: > 0 } orders)
        {
            orders[0].Click();
        }

        Assert.NotEmpty(page.FindAll(".battle .rounds li"));
        page.Find(".battle button").Click();
        Assert.Empty(page.FindAll(".battle"));
        Assert.NotEmpty(page.FindAll(".battle-mode"));
    }



    [Fact]
    public async Task The_panel_can_show_every_way_a_battle_goes()
    {
        var texts = new HashSet<string>(StringComparer.Ordinal);
        var state = await TestGame.CreateAsync();
        for (var seed = 1; seed <= 150; seed++)
        {
            foreach (var defending in new[] { false, true })
            {
                Collect(state.With(randomSeed: seed), defending, texts);
            }
        }

        Assert.Contains("You see each other.", texts);
        Assert.Contains("You have the enemy in your sights, and it does not see you.", texts);
        Assert.Contains("The enemy has you in its sights.", texts);
        Assert.Contains("You have lost sight of each other.", texts);
        Assert.Contains("M60A3 is destroyed.", texts);
        Assert.Contains("T-62 is destroyed.", texts);
        Assert.Contains("M60A3 got away. That costs 1000 F.P.", texts);
    }



    /// <summary>Fights one battle with varied orders and collects what the panel says.</summary>
    private void Collect(GameState state, bool defending, HashSet<string> texts)
    {
        var (attacker, defender) = defending ? (TestGame.RedTank, TestGame.BlueTank) : (TestGame.BlueTank, TestGame.RedTank);
        state = state.With(nextToAct: defending ? Side.Red : Side.Blue);
        var orders = new List<BattleOrder>();
        while (true)
        {
            var report = new GameEngine().CommandAttack(state, attacker, defender, [Side.Blue], orders);
            var battle = new CommandedBattle(state, PendingAttackInfo.Unit(attacker, defender), orders, report);
            var panel = Render<BattlePanel>(p => p.Add(x => x.Battle, battle));
            texts.UnionWith(panel.FindAll(".sights, .outcome").Select(e => e.TextContent));
            Assert.Equal(report.Choice is null, panel.FindAll(".outcome").Count == 1);
            if (report.Choice is not { } choice)
            {
                return;
            }

            orders.Add(choice.Orders[((state.RandomSeed * 7) + orders.Count) % choice.Orders.Count]);
        }
    }



    [Theory]
    [InlineData(0, 0, false, "Both are destroyed.")]
    [InlineData(5, 5, false, "Both break off the battle.")]
    [InlineData(5, 5, true, "Factory got away. That costs 1000 F.P.")]
    public async Task Rare_outcomes_have_their_own_words(int attackerLife, int defenderLife, bool defenderEscaped, string text)
    {
        var state = await TestGame.CreateAsync();
        var standing = new BattleResult(attackerLife, 0, defenderLife, 0, 0, AttackerEscaped: false, defenderEscaped);
        var battle = new CommandedBattle(state, PendingAttackInfo.Building(TestGame.BlueTank, TestGame.City), [], new BattleReport([], standing, Choice: null, state));

        var panel = Render<BattlePanel>(p => p.Add(x => x.Battle, battle));

        Assert.Equal(text, panel.Find(".outcome").TextContent);
    }
}
