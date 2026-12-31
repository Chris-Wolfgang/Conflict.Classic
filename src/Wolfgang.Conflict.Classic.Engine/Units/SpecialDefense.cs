namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>
/// The extra way some units have to avoid a special weapon in battle.
/// </summary>
public enum SpecialDefense
{
    /// <summary>The unit only has the maneuvers every unit of its kind has.</summary>
    None = 0,

    /// <summary>Hides behind a smoke screen.</summary>
    Smoke = 1,

    /// <summary>Drops chaff to draw a missile away.</summary>
    Chaff = 2,

    /// <summary>Jams the radar that guides a missile.</summary>
    Jam = 3,
}
