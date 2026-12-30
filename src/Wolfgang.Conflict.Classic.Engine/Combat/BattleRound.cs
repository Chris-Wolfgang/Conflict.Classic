namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>What happened in one round of a battle.</summary>
/// <param name="AttackerOrder">What the side that started the battle did.</param>
/// <param name="DefenderOrder">What the other side did.</param>
/// <param name="AttackerHitPoints">LIFE the side that started the battle has left after the round.</param>
/// <param name="DefenderHitPoints">LIFE the other side has left after the round.</param>
public sealed record BattleRound(BattleOrder AttackerOrder, BattleOrder DefenderOrder, int AttackerHitPoints, int DefenderHitPoints);
