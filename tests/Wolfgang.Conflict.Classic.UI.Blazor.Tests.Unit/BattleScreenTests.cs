using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Wolfgang.Conflict.Classic.UI.Blazor.Pages;
using Wolfgang.Conflict.Classic.UI.Blazor.Rendering;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class BattleScreenTests : BunitContext
{
    private static ConflictService Service(GameState state, params StrategyAction[] aiActions)
        => new(new FakeJsRuntime(), ScriptedStrategy.Playing([.. aiActions, StrategyAction.EndTurn]), new FakeClock()) { CommandsBattles = false, CurrentState = state };



    private static ShownBattle TankBattle(GameState state)
        => new(state, PendingAttackInfo.Unit(TestGame.BlueTank, TestGame.RedTank), [], new GameEngine().ReportAttack(state, TestGame.BlueTank, TestGame.RedTank));



    /// <summary>A battle of one round, for what real battles seldom show.</summary>
    private static ShownBattle OneRound(GameState state, BattleOrder blue, BattleOrder red, int blueLife = 15, int redLife = 15, bool redEscapes = false)
        => new
        (
            state,
            PendingAttackInfo.Unit(TestGame.BlueTank, TestGame.RedTank),
            [],
            new BattleReport([new BattleRound(blue, red, blueLife, redLife)], new BattleResult(blueLife, 0, redLife, 0, 0, AttackerEscaped: false, redEscapes), Choice: null, state)
        );



    private IRenderedComponent<BattleScreen> RenderFrozen(ShownBattle battle)
        => Render<BattleScreen>(p => p.Add(x => x.Battle, battle).Add(x => x.Clock, new FakeClock(frozen: true)));



    /// <summary>Shows a battle without waiting between the rounds, and collects every picture of it.</summary>
    private async Task<HashSet<string>> PlayAsync(ShownBattle battle)
    {
        var classes = new HashSet<string>(StringComparer.Ordinal);
        var clock = new StepClock();
        var screen = Render<BattleScreen>(p => p.Add(x => x.Battle, battle).Add(x => x.Clock, clock));
        while (screen.FindAll(".outcome").Count == 0)
        {
            Collect();
            await screen.InvokeAsync(clock.Step);
        }

        Collect();
        return classes;

        void Collect() => classes.UnionWith(screen.FindAll(".battle-scene [class]").SelectMany(e => e.ClassList));
    }



    private static BattleOrder Fire(Weapon weapon) => new(BattleAction.Attack, weapon, Maneuver: null);

    private static BattleOrder Do(BattleAction action, string maneuver) => new(action, Weapon: null, new Maneuver(maneuver, 0, 0, 0, 0));



    [Fact]
    public async Task An_automatic_attack_is_shown_and_changes_the_game_when_it_is_closed()
    {
        var before = await TestGame.CreateAsync();
        var service = Service(before);
        Services.AddSingleton(service);
        JSInterop.SetupVoid("conflictBoardZoom.attach", _ => true).SetVoidResult();
        var page = Render<Game>();
        await page.InvokeAsync(() =>
        {
            service.OnHexClicked(new HexCoord(3, 0));
            service.OnHexClicked(new HexCoord(4, 0));
            service.ConfirmAttack(Weapon.Special);
        });

        Assert.Empty(page.FindAll(".hex-board"));
        page.WaitForElement(".battle-screen .outcome");
        Assert.Same(before, service.CurrentState);
        await page.Find(".battle button").ClickAsync(new());

        Assert.NotEmpty(page.FindAll(".hex-board"));
        Assert.Equal(new GameEngine().AttackUnit(before, TestGame.BlueTank, TestGame.RedTank, Weapon.Special).Units, service.CurrentState!.Units);
        Assert.Contains(service.EventLog, l => l.Contains(before.Units[TestGame.BlueTank].Type.WeaponName(Weapon.Special), StringComparison.Ordinal));
    }



    [Fact]
    public async Task The_AIs_turn_waits_until_its_battle_is_closed()
    {
        var service = Service(await TestGame.CreateAsync(), StrategyAction.Attack(TestGame.RedTank, TestGame.BlueTank));

        var turn = service.EndTurnAsync();
        Assert.False(turn.IsCompleted);
        Assert.Equal(TestGame.RedTank, service.Battle!.Attack.AttackerId);
        Assert.Equal(Side.Blue, service.Battle.Left.Side);
        Assert.NotNull(service.Battle.Report.After);
        service.CloseBattle();
        await turn;

        Assert.Null(service.Battle);
        Assert.True(service.IsHumanTurn);
    }



    [Fact]
    public async Task The_page_offers_battles_with_or_without_the_screen_or_with_own_orders()
    {
        var service = Service(await TestGame.CreateAsync());
        Services.AddSingleton(service);
        JSInterop.SetupVoid("conflictBoardZoom.attach", _ => true).SetVoidResult();
        var page = Render<Game>();
        var seen = new List<(string? Shown, bool Shows, bool Commands)>();

        foreach (var mode in new[] { "result only", "I give the orders", "automatic" })
        {
            page.Choose(".battle-mode", mode);
            seen.Add((page.Find(".battle-mode label:has(input[checked])").TextContent.Trim(), service.ShowsBattles, service.CommandsBattles));
        }

        Assert.Equal([("result only", false, false), ("I give the orders", true, true), ("automatic", true, false)], seen);
    }



    [Fact]
    public async Task The_result_stays_hidden_until_the_rounds_are_played_or_skipped()
    {
        var battle = TankBattle(await TestGame.CreateAsync());
        var screen = RenderFrozen(battle);

        Assert.Equal("Round 1", screen.Find(".round").TextContent);
        Assert.Empty(screen.FindAll(".outcome"));
        Assert.All(screen.FindAll(".life"), life => Assert.Equal("LIFE 15", life.TextContent));
        await screen.Find(".skip").ClickAsync(new());

        screen.WaitForElement(".outcome");
        Assert.Equal
        (
            [$"LIFE {battle.Report.Standing.AttackerHitPoints}", $"LIFE {battle.Report.Standing.DefenderHitPoints}"],
            screen.FindAll(".life").Select(e => e.TextContent)
        );
    }



    [Fact]
    public async Task Leaving_the_page_stops_the_playback()
    {
        var clock = new StepClock();
        var battle = TankBattle(await TestGame.CreateAsync());
        var screen = Render<BattleScreen>(p => p.Add(x => x.Battle, battle).Add(x => x.Clock, clock));
        var pictures = screen.RenderCount;

        await DisposeComponentsAsync();
        clock.Step();

        Assert.Equal(pictures, screen.RenderCount);
    }



    [Fact]
    public async Task Shots_hit_or_miss_and_what_is_hit_shakes_or_burns()
    {
        var state = await TestGame.CreateAsync();

        var hit = await PlayAsync(OneRound(state, Fire(Weapon.Special), Fire(Weapon.Gun), blueLife: 4, redLife: 0));
        var miss = await PlayAsync(OneRound(state, Fire(Weapon.Special), Do(BattleAction.Defend, "Move")));

        Assert.Superset(new HashSet<string>(["shell", "tracer", "explosion", "loss", "shaken", "smoke", "wreck", "fire"], StringComparer.Ordinal), hit);
        Assert.Contains("dust", miss);
        Assert.Contains("dodging", miss);
        Assert.DoesNotContain("explosion", miss);
    }



    [Theory]
    [InlineData("Smoke", "smoke-screen")]
    [InlineData("Chaff", "chaff")]
    [InlineData("Loop", "looping")]
    public async Task Maneuvers_can_be_seen(string maneuver, string seen)
        => Assert.Contains(seen, await PlayAsync(OneRound(await TestGame.CreateAsync(), Do(BattleAction.Defend, maneuver), Do(BattleAction.Defend, "Look"))));



    [Fact]
    public async Task One_that_escapes_leaves_the_screen()
    {
        var seen = await PlayAsync(OneRound(await TestGame.CreateAsync(), Fire(Weapon.Gun), Do(BattleAction.Retreat, "Move"), redEscapes: true));

        Assert.Superset(new HashSet<string>(["retreating", "escaping", "gone"], StringComparer.Ordinal), seen);
    }



    [Fact]
    public async Task SHELL_goes_down_with_each_special_weapon_fired()
    {
        var state = await TestGame.CreateAsync();
        var shells = state.Units[TestGame.BlueTank].Ammo;
        var battle = OneRound(state, Fire(Weapon.Special), Fire(Weapon.Gun));

        Assert.Equal(shells, battle.ShellsOf(battle.Attacker, 0));
        Assert.Equal(shells - 1, battle.ShellsOf(battle.Attacker, 1));
        Assert.Equal(state.Units[TestGame.RedTank].Ammo, battle.ShellsOf(battle.Defender, 1));
    }



    [Fact]
    public async Task A_factory_fights_from_its_own_side_of_the_screen()
    {
        var state = await TestGame.CreateAsync();
        var attack = PendingAttackInfo.Building(TestGame.BlueTank, TestGame.RedLandFactory);
        var battle = new ShownBattle(state, attack, [], new GameEngine().ReportAttack(state, TestGame.BlueTank, TestGame.RedLandFactory));

        await PlayAsync(battle);

        Assert.Equal((Side.Red, "Factory"), (battle.Right.Side, battle.Right.Name));
        Assert.Null(battle.ShellsOf(battle.Right, 0));
        Assert.Equal(GameState.MaxBuildingHitPoints, battle.LifeOf(battle.Right, 0));
    }



    [Fact]
    public void Every_drawing_can_be_shown_for_every_side()
    {
        foreach (var sprite in Enum.GetValues<BattleSprite>())
        {
            foreach (var side in new Side?[] { Side.Blue, Side.Red, null })
            {
                var art = Render<BattleSpriteArt>(p => p.Add(x => x.Sprite, sprite).Add(x => x.Side, side).Add(x => x.Life, 15));

                Assert.True(art.FindAll(".sprite path").Count >= 3, $"{sprite} is empty");
                Assert.Contains(side?.ToString().ToLowerInvariant() ?? "neutral", art.Find(".sprite").ClassList);
            }
        }
    }



    [Theory]
    [InlineData(15, 5)]
    [InlineData(7, 3)]
    [InlineData(1, 1)]
    public void A_squad_gets_smaller_as_it_loses_LIFE(int life, int soldiers)
    {
        var art = Render<BattleSpriteArt>(p => p.Add(x => x.Sprite, BattleSprite.Infantry).Add(x => x.Side, Side.Blue).Add(x => x.Life, life));

        Assert.Equal(soldiers, art.FindAll("circle").Count);
    }



    [Fact]
    public void Every_terrain_and_town_has_a_landscape()
    {
        var pictures = new HashSet<string>(StringComparer.Ordinal);
        var tiles = Enum.GetValues<Terrain>().Select(t => new Tile(HexCoord.Zero, t, Building: null, Owner: null))
            .Append(new Tile(HexCoord.Zero, Terrain.Plains, BuildingKind.City, Owner: null))
            .Append(new Tile(HexCoord.Zero, Terrain.Plains, BuildingKind.Airport, Owner: null))
            .ToList();
        foreach (var tile in tiles)
        {
            pictures.Add(Render<BattleBackdrop>(p => p.Add(x => x.Left, tile).Add(x => x.Right, tile)).Find(".land").OuterHtml);
        }

        Assert.Equal(tiles.Count, pictures.Count);
    }



    /// <summary>A clock that ends the current delay when it is told to.</summary>
    private sealed class StepClock : TimeProvider
    {
        private Action? _ring;



        public void Step()
        {
            var ring = _ring;
            _ring = null;
            ring?.Invoke();
        }



        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _ring = () => callback(state);
            return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, period);
        }
    }
}
