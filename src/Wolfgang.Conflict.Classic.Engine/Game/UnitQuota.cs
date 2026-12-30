using System;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// How many units a side may give orders to in one turn, as in the original
/// game's "3 units" mode. A unit counts once it moves, attacks or is supplied,
/// and can then finish its other orders. One that is lost in its attack counts too.
/// </summary>
public sealed record UnitQuota
{
    /// <summary>Creates a quota of which nothing is used yet.</summary>
    /// <param name="limit">The number of units per turn; at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is less than 1.</exception>
    public UnitQuota(int limit)
    {
        if (limit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "A side must be able to give orders to at least one unit.");
        }

        Limit = limit;
    }



    /// <summary>The number of units per turn.</summary>
    public int Limit { get; }

    /// <summary>The number of units that have acted this turn.</summary>
    public int Used { get; private init; }

    /// <summary>True if no other unit can act this turn.</summary>
    public bool IsUsedUp => Used >= Limit;



    /// <summary>The quota after an order to <paramref name="unit"/>, given as it was before that order.</summary>
    internal UnitQuota After(Unit unit) => unit.HasActed ? this : this with { Used = Used + 1 };

    /// <summary>The quota at the start of a turn.</summary>
    internal UnitQuota Renewed() => this with { Used = 0 };
}
