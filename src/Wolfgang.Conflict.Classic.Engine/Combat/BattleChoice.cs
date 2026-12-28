using System.Collections.Generic;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>A battle that waits for the player's next order.</summary>
/// <param name="Orders">The orders the player can choose from.</param>
/// <param name="SeesEnemy">True if the player's side has the enemy in its sights.</param>
/// <param name="IsSeen">True if the enemy has the player's side in its sights.</param>
/// <param name="EnemyOrder">
/// What the enemy does this round if it chose first; <see langword="null"/> if
/// it chooses after the player.
/// </param>
public sealed record BattleChoice(IReadOnlyList<BattleOrder> Orders, bool SeesEnemy, bool IsSeen, BattleOrder? EnemyOrder);
