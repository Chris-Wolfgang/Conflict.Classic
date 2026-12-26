using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>Outcome of a battle between a unit and a factory.</summary>
/// <param name="AttackerHitPoints">LIFE the attacker has left; 0 if it was destroyed.</param>
/// <param name="FactoryHitPoints">
/// LIFE the factory had left at the end of the battle; 0 if it was destroyed.
/// A factory that survives is back at full strength before the next battle.
/// </param>
/// <param name="AttackerOutlook">The chart's matchup tier from the attacker's perspective, whatever weapon it used.</param>
/// <param name="FactoryOutlook">The chart's matchup tier from the factory's perspective.</param>
public sealed record FactoryBattleResult(
    int AttackerHitPoints,
    int FactoryHitPoints,
    MatchupTier AttackerOutlook,
    MatchupTier FactoryOutlook)
{
    /// <summary>True if the attacker lost all its LIFE.</summary>
    public bool AttackerDestroyed => AttackerHitPoints == 0;

    /// <summary>True if the factory lost all its LIFE.</summary>
    public bool FactoryDestroyed => FactoryHitPoints == 0;
}
