using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Strategy;

public class GameRunnerSmokeTests
{
    [Fact]
    public async Task RunAsync_when_random_strategies_play_mission01_each_game_ends_with_a_winner_or_at_the_turn_cap()
    {
        // Modest count keeps net462 test runtimes reasonable while still
        // exercising the engine across many board states.
        const int games = 25;
        const int maxFullTurns = 100;

        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();

        for (var i = 0; i < games; i++)
        {
            var state = engine.StartGame(mission, randomSeed: 1000 + i);

            var final = await GameRunner.RunAsync(
                state,
                new RandomTestStrategy(seed: i * 31 + 1),
                new RandomTestStrategy(seed: i * 31 + 2),
                maxFullTurns: maxFullTurns);

            // A game either ends with a winner, or plays every allowed full
            // turn: the runner stops after maxFullTurns, when Blue is about to
            // start turn maxFullTurns + 1. Anything else means it stalled.
            if (final.Phase == GamePhase.GameOver)
            {
                Assert.NotNull(final.Winner);
            }
            else
            {
                Assert.Equal(maxFullTurns + 1, final.TurnNumber);
                Assert.Equal(Side.Blue, final.NextToAct);
            }
        }
    }

    [Fact]
    public async Task Greedy_strategies_playing_mission01_with_seed_42_always_reach_the_same_result()
    {
        var engine = new GameEngine();
        var mission = await MissionLoader.LoadMission01Async();
        var state = engine.StartGame(mission, randomSeed: 42);

        var final = await GameRunner.RunAsync(
            state,
            new GreedyAiStrategy(),
            new GreedyAiStrategy(),
            maxFullTurns: 500);

        // Greedy play and the engine seed are both deterministic, so seed 42
        // pins one exact outcome. A change here means the AI or the rules
        // changed behaviour; update the expected values only if that was
        // intended.
        Assert.Equal(GamePhase.GameOver, final.Phase);
        Assert.Equal(Side.Red, final.Winner);
        Assert.Equal(11, final.TurnNumber);
    }

    [Fact]
    public async Task RunAsync_when_initialState_is_null_throws_ArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            "initialState",
            () => GameRunner.RunAsync(null!, new RandomTestStrategy(1), new RandomTestStrategy(2)));
    }

    [Fact]
    public async Task RunAsync_when_blueStrategy_is_null_throws_ArgumentNullException()
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);

        await Assert.ThrowsAsync<ArgumentNullException>(
            "blueStrategy",
            () => GameRunner.RunAsync(state, null!, new RandomTestStrategy(2)));
    }

    [Fact]
    public async Task RunAsync_when_redStrategy_is_null_throws_ArgumentNullException()
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);

        await Assert.ThrowsAsync<ArgumentNullException>(
            "redStrategy",
            () => GameRunner.RunAsync(state, new RandomTestStrategy(1), null!));
    }



    [Fact]
    public async Task A_run_started_with_a_cancelled_token_throws_instead_of_playing_the_game()
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);
        var strategy = new FixedStrategy(onChoose: () => { });

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => GameRunner.RunAsync(state, strategy, strategy, cancellationToken: new CancellationToken(canceled: true))
        );

        Assert.Equal(0, strategy.Calls);
    }



    [Fact]
    public async Task A_token_cancelled_during_a_run_stops_it_before_the_next_action()
    {
        var state = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);
        using var cts = new CancellationTokenSource();
        var strategy = new FixedStrategy(onChoose: cts.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => GameRunner.RunAsync(state, strategy, strategy, cancellationToken: cts.Token)
        );

        Assert.Equal(1, strategy.Calls);
    }



    [Fact]
    public async Task A_strategy_can_attack_a_factory()
    {
        var start = new GameEngine().StartGame(await MissionLoader.LoadMission01Async(), randomSeed: 1);
        var factory = new HexCoord(19, -8);
        var tank = start.Units.Values.First(u => u is { Side: Side.Blue, IsCommander: true });
        var units = start.Units.ToDictionary(p => p.Key, p => p.Value);
        units[tank.Id] = tank with { Coord = new HexCoord(18, -8) };
        var state = new GameState(start.Map, start.Catalog, units, start.BuildingOwners, start.NextToAct, start.TurnNumber,
            start.Phase, start.Funds, start.Winner, start.RandomSeed);
        var attack = new FixedStrategy(onChoose: () => { }, StrategyAction.AttackBuilding(tank.Id, factory));

        var final = await GameRunner.RunAsync(state, attack, new FixedStrategy(onChoose: () => { }), maxFullTurns: 1);

        Assert.Equal(new GameEngine().AttackBuilding(state, tank.Id, factory).HasIntactBuilding(factory), final.HasIntactBuilding(factory));
        Assert.NotEqual(state.RandomSeed, final.RandomSeed);
    }



    /// <summary>
    /// Plays the given actions, then ends every turn at once and never looks at its token, so only the
    /// runner's own check can stop the game.
    /// </summary>
    private sealed class FixedStrategy : IPlayerStrategy
    {
        private readonly Action _onChoose;
        private readonly StrategyAction[] _actions;

        public FixedStrategy(Action onChoose, params StrategyAction[] actions)
        {
            _onChoose = onChoose;
            _actions = actions;
        }



        public int Calls { get; private set; }



        public Task<StrategyAction> ChooseNextActionAsync(GameState state, Side side, CancellationToken cancellationToken = default)
        {
            var action = Calls < _actions.Length ? _actions[Calls] : StrategyAction.EndTurn;
            Calls++;
            _onChoose();
            return Task.FromResult(action);
        }
    }
}
