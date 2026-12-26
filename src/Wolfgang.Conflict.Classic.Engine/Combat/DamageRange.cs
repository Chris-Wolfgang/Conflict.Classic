namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>LIFE that one hit can take.</summary>
/// <param name="Minimum">The least a hit does.</param>
/// <param name="Maximum">The most a hit does, apart from the rare hit that destroys its target outright.</param>
public sealed record DamageRange(int Minimum, int Maximum);
