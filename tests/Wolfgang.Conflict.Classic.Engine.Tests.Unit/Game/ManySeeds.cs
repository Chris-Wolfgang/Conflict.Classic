using System;
using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

/// <summary>
/// Plays one action from the same state with many different seeds. A battle has
/// many possible courses, so a test picks the ones it is about.
/// </summary>
internal static class ManySeeds
{
    public static List<GameState> Play(GameState state, Func<GameState, GameState> action, int count = 200)
        => States(state, count).Select(action).ToList();



    /// <summary>The state itself with each of the seeds.</summary>
    public static IEnumerable<GameState> States(GameState state, int count)
        => Enumerable.Range(1, count).Select(seed => WithSeed(state, seed));



    private static GameState WithSeed(GameState state, int seed) => new(
        state.Map,
        state.Catalog,
        state.Units,
        state.BuildingOwners,
        state.NextToAct,
        state.TurnNumber,
        state.Phase,
        state.Funds,
        state.Winner,
        seed,
        state.BuildingHitPoints);
}
