namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>Outcome of a battle. The defender is a unit or a factory.</summary>
/// <param name="AttackerHitPoints">LIFE the attacker has left; 0 if it was destroyed.</param>
/// <param name="AttackerAmmo">SHELL the attacker has left.</param>
/// <param name="DefenderHitPoints">LIFE the defender has left; 0 if it was destroyed.</param>
/// <param name="DefenderAmmo">SHELL the defender has left.</param>
/// <param name="WinnerReward">F.P. for the side that destroyed the other; 0 if neither or both were destroyed.</param>
/// <param name="AttackerEscaped">True if the attacker retreated, which costs its owner F.P.</param>
/// <param name="DefenderEscaped">True if the defender retreated, which costs its owner F.P.</param>
public sealed record BattleResult(
    int AttackerHitPoints,
    int AttackerAmmo,
    int DefenderHitPoints,
    int DefenderAmmo,
    int WinnerReward,
    bool AttackerEscaped,
    bool DefenderEscaped)
{
    /// <summary>True if the attacker lost all its LIFE.</summary>
    public bool AttackerDestroyed => AttackerHitPoints == 0;

    /// <summary>True if the defender lost all its LIFE.</summary>
    public bool DefenderDestroyed => DefenderHitPoints == 0;
}
