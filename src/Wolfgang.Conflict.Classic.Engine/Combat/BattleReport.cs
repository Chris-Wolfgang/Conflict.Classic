using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Game;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// How far a battle has come in which a player gives the orders. Either
/// <paramref name="Choice"/> or <paramref name="After"/> has a value.
/// </summary>
/// <param name="Rounds">The rounds fought so far.</param>
/// <param name="Standing">LIFE and SHELL of both sides now, and who escaped.</param>
/// <param name="Choice">What the battle waits for; <see langword="null"/> once it is over.</param>
/// <param name="After">The game after the battle; <see langword="null"/> until it is over.</param>
public sealed record BattleReport(
    IReadOnlyList<BattleRound> Rounds,
    BattleResult Standing,
    BattleChoice? Choice,
    GameState? After);
