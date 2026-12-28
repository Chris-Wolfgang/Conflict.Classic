using Microsoft.JSInterop;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Strategy;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

/// <summary>Records the calls made to JavaScript.</summary>
internal sealed class FakeJsRuntime : IJSRuntime
{
    public List<(string Identifier, object?[] Args)> Calls { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        Calls.Add((identifier, args ?? []));
        return ValueTask.FromResult<TValue>(default!);
    }
}



/// <summary>An AI that asks the test what to do.</summary>
internal sealed class ScriptedStrategy(Func<GameState, StrategyAction> choose) : IPlayerStrategy
{
    /// <summary>Runs each time the strategy is asked for an action.</summary>
    public Action? BeforeChoosing { get; set; }



    public Task<StrategyAction> ChooseNextActionAsync(GameState state, Side side, CancellationToken cancellationToken = default)
    {
        BeforeChoosing?.Invoke();
        return Task.FromResult(choose(state));
    }

    /// <summary>Plays the given actions in order.</summary>
    public static ScriptedStrategy Playing(params StrategyAction[] actions)
    {
        var queue = new Queue<StrategyAction>(actions);
        return new ScriptedStrategy(_ => queue.Dequeue());
    }
}



/// <summary>A clock whose delays end at once, or never if <paramref name="frozen"/>.</summary>
internal sealed class FakeClock(bool frozen = false) : TimeProvider
{
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        => base.CreateTimer(callback, state, frozen ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, period);
}
