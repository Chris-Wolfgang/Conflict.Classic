namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>
/// Movement domain of a unit. Decides which terrain costs apply.
/// </summary>
public enum MovementDomain
{
    /// <summary>Walks on land; slowed by forest, mountain, bridge and shoal, stopped by river, sea and reef.</summary>
    Foot = 0,

    /// <summary>Tracked / wheeled vehicle; same constraints as <see cref="Foot"/>.</summary>
    Tread = 1,

    /// <summary>Rotary aircraft; every hex it may enter costs 1, whatever the terrain.</summary>
    Helicopter = 2,

    /// <summary>Fixed-wing aircraft; pays the same costs as <see cref="Helicopter"/>.</summary>
    Fighter = 3,
}
