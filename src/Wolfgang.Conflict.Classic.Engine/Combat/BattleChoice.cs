using System.Collections.Generic;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>A battle that waits for a player's next order.</summary>
/// <param name="ByAttacker">True if the side that started the battle has to choose, false if the other has.</param>
/// <param name="Orders">The orders the player can choose from.</param>
/// <param name="SeesEnemy">True if the player's side has the enemy in its sights.</param>
/// <param name="IsSeen">True if the enemy has the player's side in its sights.</param>
/// <param name="EnemyOrder">
/// What the enemy does this round if it chose first; <see langword="null"/> if
/// it chooses after the player.
/// </param>
public sealed record BattleChoice(bool ByAttacker, IReadOnlyList<BattleOrder> Orders, bool SeesEnemy, bool IsSeen, BattleOrder? EnemyOrder);
