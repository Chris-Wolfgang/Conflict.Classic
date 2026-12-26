namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>What a combatant does in one round of a battle.</summary>
internal enum BattleAction
{
    /// <summary>Fires a weapon.</summary>
    Attack,

    /// <summary>Maneuvers to avoid the enemy or to find it.</summary>
    Defend,

    /// <summary>Maneuvers to get away from the battle.</summary>
    Retreat,
}
