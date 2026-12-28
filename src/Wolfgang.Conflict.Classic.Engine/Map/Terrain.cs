namespace Wolfgang.Conflict.Classic.Engine.Map;

/// <summary>
/// The terrain category of a hex. Terrain governs movement cost, defense bonus,
/// and what unit kinds may enter.
/// </summary>
public enum Terrain
{
    /// <summary>Open ground; cheap to cross, no defense bonus.</summary>
    Plains = 0,

    /// <summary>Wooded ground; slow to cross, defense bonus.</summary>
    Forest = 1,

    /// <summary>Rough high ground; the slowest hex for ground units (3 MP), defense bonus.</summary>
    Mountain = 2,

    /// <summary>Flowing water; impassable to ground units except at a <see cref="Bridge"/>. Aircraft fly over it.</summary>
    River = 4,

    /// <summary>A steel bridge across a <see cref="River"/>; passable to ground at cost 2.</summary>
    Bridge = 5,

    /// <summary>Shallow water near shore — passable to ground at extra cost (2 MP).</summary>
    Shoal = 6,

    /// <summary>Open water; only aircraft can enter it.</summary>
    Sea = 7,

    /// <summary>Hazardous sea hex; only aircraft can enter it.</summary>
    Reef = 8,

    /// <summary>Broken, bare ground — slow to cross (2 MP), no defense bonus.</summary>
    Barren = 9,
}
