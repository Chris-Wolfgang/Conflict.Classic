namespace Wolfgang.Conflict.Classic.Engine.Map;

/// <summary>
/// The category of a fixed structure on a tile. Buildings can be owned by a
/// <see cref="Players.Side"/>, captured by a unit that ends its turn on them
/// (see <c>Rules.CaptureRules</c>), and may produce or repair units depending
/// on their kind.
/// </summary>
public enum BuildingKind
{
    /// <summary>Generic city; provides income, can be captured, refuels/repairs ground units.</summary>
    City = 0,

    /// <summary>Headquarters. The built-in mission has none: the commander unit plays that role, and losing it ends the game.</summary>
    Hq = 1,

    /// <summary>Air Factory; produces air units. No unit can move onto it.</summary>
    AirFactory = 2,

    /// <summary>Port; can be captured and is open to aircraft only. It produces nothing yet, because there are no sea units.</summary>
    Port = 3,

    /// <summary>Land Factory; produces armoured ground units. No unit can move onto it.</summary>
    LandFactory = 4,

    /// <summary>Airport; provides income, can be captured, refuels/repairs aircraft.</summary>
    Airport = 5,
}
