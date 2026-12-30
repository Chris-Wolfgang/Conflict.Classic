using System.Collections.Generic;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>What a combatant does in each situation in which it has to defend.</summary>
/// <param name="CounterAttack">Sets up a counter-attack.</param>
/// <param name="Hide">Avoids any weapon, at the cost of losing sight of the enemy.</param>
/// <param name="AgainstSpecial">Avoids a special weapon.</param>
/// <param name="AgainstGun">Avoids a gun.</param>
/// <param name="Search">Looks for the enemy.</param>
internal sealed record ManeuverMenu(
    Maneuver CounterAttack,
    Maneuver Hide,
    Maneuver AgainstSpecial,
    Maneuver AgainstGun,
    Maneuver Search)
{
    /// <summary>One more maneuver, which only a player who gives the orders uses.</summary>
    public Maneuver? Extra { get; init; }

    /// <summary>Every maneuver a player can pick, in the order of the menu.</summary>
    public IReadOnlyList<Maneuver> All => Extra is null
        ? [CounterAttack, Hide, AgainstSpecial, AgainstGun, Search]
        : [CounterAttack, Hide, Extra, AgainstSpecial, AgainstGun, Search];

    public static ManeuverMenu Aircraft { get; } = new(Maneuver.Loop, Maneuver.Descend, Maneuver.Roll, Maneuver.Accelerate, Maneuver.Look);
    public static ManeuverMenu AircraftWithChaff { get; } = Aircraft with { AgainstSpecial = Maneuver.Chaff, Extra = Maneuver.Roll };
    public static ManeuverMenu AircraftWithJammer { get; } = Aircraft with { AgainstSpecial = Maneuver.Jam, Extra = Maneuver.Roll };
    public static ManeuverMenu LowFlier { get; } = new(Maneuver.Turn, Maneuver.Descend, Maneuver.Swing, Maneuver.Accelerate, Maneuver.Look);
    public static ManeuverMenu Vehicle { get; } = new(Maneuver.Turn, Maneuver.Hide, Maneuver.Move, Maneuver.Adjust, Maneuver.Look);
    public static ManeuverMenu VehicleWithSmoke { get; } = Vehicle with { AgainstSpecial = Maneuver.Smoke, Extra = Maneuver.Move };
    public static ManeuverMenu Soldiers { get; } = Vehicle with { CounterAttack = Maneuver.TakeCover };
}
