using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class AiPhaseTests
{
    private static async Task<ConflictService> CreateAsync(IPlayerStrategy ai, Func<GameState, GameState>? change = null, TimeProvider? clock = null)
    {
        var state = await TestGame.CreateAsync();
        return new ConflictService(new FakeJsRuntime(), ai, clock ?? new FakeClock())
        {
            CommandsBattles = false,
            CurrentState = change is null ? state : change(state),
            ShowsBattles = false,
        };
    }



    [Fact]
    public async Task Ending_the_turn_clears_the_selection_before_the_AI_acts()
    {
        UnitId? selectedDuringAi = TestGame.BlueTank;
        var ai = new ScriptedStrategy(_ => StrategyAction.EndTurn);
        var service = await CreateAsync(ai);
        ai.BeforeChoosing = () => selectedDuringAi = service.SelectedUnitId;
        service.OnHexClicked(new HexCoord(3, 0));
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);

        await service.EndTurnAsync();

        Assert.Null(selectedDuringAi);
        Assert.True(service.IsHumanTurn);
        Assert.Equal(2, service.CurrentState!.TurnNumber);
    }



    [Fact]
    public async Task Clicks_are_ignored_while_the_AI_phase_runs()
    {
        var ai = new ScriptedStrategy(_ => StrategyAction.EndTurn);
        var service = await CreateAsync(ai);
        ai.BeforeChoosing = () =>
        {
            service.OnHexClicked(new HexCoord(3, 0));
            service.OnHexClicked(TestGame.BlueLandFactory);
        };

        await service.EndTurnAsync();

        Assert.Null(service.SelectedUnitId);
        Assert.Null(service.OpenedFactory);
    }



    [Fact]
    public async Task Each_AI_action_is_applied_and_logged()
    {
        var ai = ScriptedStrategy.Playing
        (
            StrategyAction.Attack(TestGame.RedTank, TestGame.BlueTank),
            StrategyAction.Move(TestGame.RedCommander, TestGame.EmptyFarAway),
            StrategyAction.Supply(new UnitId(6)),
            StrategyAction.EndTurn
        );
        var service = await CreateAsync(ai, s => s.With(units: s.Units.Values
            .Select(u => u.Id == TestGame.BlueInfantry ? u with { Coord = new HexCoord(2, 0) } : u)
            .Select(u => u.Id == TestGame.BlueTank ? u with { HitPoints = 1 } : u)
            .Append(Unit.FullStrength(new UnitId(6), Side.Red, s.Catalog.Get("red-infantry"), TestGame.City))));

        await service.EndTurnAsync();

        Assert.False(service.CurrentState!.Units.ContainsKey(TestGame.BlueTank));
        Assert.Equal(TestGame.EmptyFarAway, service.CurrentState.Units[TestGame.RedCommander].Coord);
        Assert.Contains(service.EventLog, l => l.EndsWith("AI T-62 #5 attacks M60A3 #2", StringComparison.Ordinal));
        Assert.Contains(service.EventLog, l => l.Contains("F.P. swing: Blue -", StringComparison.Ordinal));
        Assert.Contains(service.EventLog, l => l.EndsWith("AI T-80 #4 moves (7,-2) -> (7,-1)", StringComparison.Ordinal));
        Assert.Contains(service.EventLog, l => l.EndsWith("AI Inf #6 supplied", StringComparison.Ordinal));
        Assert.Contains(service.EventLog, l => l.EndsWith("AI Red ends turn.", StringComparison.Ordinal));
    }



    [Fact]
    public async Task An_AI_attack_on_a_factory_is_applied_and_logged()
    {
        var engine = new GameEngine();
        var ai = ScriptedStrategy.Playing(StrategyAction.AttackBuilding(TestGame.RedTank, TestGame.BlueAirFactory), StrategyAction.EndTurn);
        var service = await CreateAsync(ai, s =>
        {
            var beside = s.WithUnit(TestGame.RedTank, u => u with { Coord = new HexCoord(0, 2) });
            return Enumerable
                .Range(1, 1000)
                .Select(seed => beside.With(randomSeed: seed))
                .First(x => !engine.AttackBuilding(engine.EndTurn(x), TestGame.RedTank, TestGame.BlueAirFactory).HasIntactBuilding(TestGame.BlueAirFactory));
        });

        await service.EndTurnAsync();

        Assert.False(service.CurrentState!.HasIntactBuilding(TestGame.BlueAirFactory));
        Assert.Contains(service.EventLog, l => l.EndsWith("AI T-62 #5 attacks the AirFactory at (0,1)", StringComparison.Ordinal));
        Assert.Contains(service.EventLog, l => l.Contains("F.P. swing: Blue -", StringComparison.Ordinal));
    }



    [Fact]
    public async Task An_attacking_unit_of_the_AI_may_run_and_costs_it_1000_FP()
    {
        var engine = new GameEngine();
        var ai = ScriptedStrategy.Playing(StrategyAction.Attack(TestGame.RedTank, TestGame.BlueTank), StrategyAction.EndTurn);
        var service = await CreateAsync(ai, s =>
        {
            var helicopter = s
                .WithUnit(TestGame.RedTank, u => u with { Type = s.Catalog.Get("mi24"), HitPoints = 9, Ammo = 8 })
                .WithUnit(TestGame.BlueTank, u => u with { Type = s.Catalog.Get("f4e"), Ammo = 8 });
            return Enumerable
                .Range(1, 1000)
                .Select(seed => helicopter.With(randomSeed: seed))
                .First(x => Escaped(engine.AttackUnit(engine.EndTurn(x), TestGame.RedTank, TestGame.BlueTank, attackerMayRetreat: true)));
        });

        await service.EndTurnAsync();

        Assert.True(Escaped(service.CurrentState!));
        Assert.Contains(service.EventLog, l => l.EndsWith("F.P. swing: Blue +0, Red -1000", StringComparison.Ordinal));

        static bool Escaped(GameState state) => state.Units.ContainsKey(TestGame.RedTank) && state.Funds[Side.Red] == 4000;
    }



    [Fact]
    public async Task An_AI_build_is_previewed_in_the_menu_which_then_closes()
    {
        var service = await CreateAsync(ScriptedStrategy.Playing(StrategyAction.Build(TestGame.RedLandFactory, "red-infantry"), StrategyAction.EndTurn));
        var previews = new List<(HexCoord? Factory, string? TypeId)>();
        service.StateChanged += (_, _) => previews.Add((service.OpenedFactory, service.AiBuildPreviewTypeId));

        await service.EndTurnAsync();

        Assert.Contains((TestGame.RedLandFactory, "red-infantry"), previews);
        Assert.Null(service.OpenedFactory);
        Assert.Null(service.AiBuildPreviewTypeId);
        Assert.Contains(service.EventLog, l => l.Contains("AI build queued: red-infantry", StringComparison.Ordinal));
    }



    [Fact]
    public async Task A_hidden_AI_build_is_not_previewed_or_named()
    {
        var service = await CreateAsync(ScriptedStrategy.Playing(StrategyAction.Build(TestGame.RedLandFactory, "red-infantry"), StrategyAction.EndTurn));
        service.ShowsEnemyBuilds = false;
        var previews = new List<HexCoord?>();
        service.StateChanged += (_, _) => previews.Add(service.OpenedFactory);

        await service.EndTurnAsync();

        Assert.All(previews, factory => Assert.Null(factory));
        Assert.True(service.CurrentState!.PendingProduction.ContainsKey(Side.Red));
        Assert.Null(service.EnemyOrder);
        Assert.Contains(service.EventLog, l => l.EndsWith("AI Red has ordered a unit.", StringComparison.Ordinal));
        Assert.DoesNotContain(service.EventLog, l => l.Contains("infantry", StringComparison.OrdinalIgnoreCase));
    }



    [Fact]
    public async Task An_action_the_engine_rejects_ends_the_AI_turn()
    {
        var service = await CreateAsync(new ScriptedStrategy(_ => StrategyAction.Build(TestGame.RedLandFactory, "nope")));

        await service.EndTurnAsync();

        Assert.True(service.IsHumanTurn);
        Assert.Null(service.OpenedFactory);
        Assert.Null(service.AiBuildPreviewTypeId);
        Assert.Contains(service.EventLog, l => l.Contains("AI action rejected:", StringComparison.Ordinal));
        Assert.EndsWith("AI Red turn force-ended.", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task An_action_for_a_unit_that_does_not_exist_ends_the_AI_turn()
    {
        var missing = new UnitId(99);
        foreach (var action in new[] { StrategyAction.Move(missing, HexCoord.Zero), StrategyAction.Attack(missing, missing), StrategyAction.AttackBuilding(missing, HexCoord.Zero), StrategyAction.Supply(missing) })
        {
            var service = await CreateAsync(new ScriptedStrategy(_ => action));

            await service.EndTurnAsync();

            Assert.True(service.IsHumanTurn);
            Assert.Contains(service.EventLog, l => l.Contains("AI action rejected:", StringComparison.Ordinal));
        }
    }



    [Fact]
    public async Task Cancelling_during_the_AI_turn_still_gives_the_turn_back()
    {
        using var cancellation = new CancellationTokenSource();
        var service = await CreateAsync
        (
            new ScriptedStrategy(_ => StrategyAction.Build(TestGame.RedLandFactory, "red-infantry")),
            clock: new FakeClock(frozen: true)
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            var turn = service.EndTurnAsync(cancellation.Token);
            Assert.Equal("red-infantry", service.AiBuildPreviewTypeId);
            await cancellation.CancelAsync();
            await turn;
        });
        Assert.True(service.IsHumanTurn);
        Assert.Null(service.OpenedFactory);
    }



    [Fact]
    public async Task An_AI_that_does_not_end_its_turn_is_stopped_after_200_actions()
    {
        // The board does not check for stacked units, so every one of them can supply on the city.
        const int firstId = 100;
        var asked = 0;
        var service = await CreateAsync
        (
            new ScriptedStrategy(_ => StrategyAction.Supply(new UnitId(firstId + asked++))),
            s => s.With(units: s.Units.Values
                .Where(u => u.Id != TestGame.BlueInfantry)
                .Concat(Enumerable.Range(firstId, 250).Select(id => Unit.FullStrength(new UnitId(id), Side.Red, s.Catalog.Get("red-infantry"), TestGame.City))))
        );

        await service.EndTurnAsync();

        Assert.Equal(200, asked);
        Assert.True(service.IsHumanTurn);
        Assert.EndsWith("AI Red turn force-ended.", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task The_real_AI_plays_its_turn_and_hands_it_back()
    {
        var service = new ConflictService(new FakeJsRuntime(), new OriginalAiStrategy(), new FakeClock()) { CommandsBattles = false };
        await service.StartMissionAsync(seed: 1);

        await service.EndTurnAsync();

        Assert.True(service.IsHumanTurn);
        Assert.Equal(2, service.CurrentState!.TurnNumber);
        Assert.Contains(service.EventLog, l => l.Contains("AI ", StringComparison.Ordinal));
        Assert.DoesNotContain(service.EventLog, l => l.Contains("rejected", StringComparison.Ordinal) || l.Contains("force-ended", StringComparison.Ordinal));
    }
}
