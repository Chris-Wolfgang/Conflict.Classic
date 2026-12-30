namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// A defensive action from the original game's battle menu. All values are
/// chances out of 256.
/// </summary>
/// <param name="Name">What the menu calls it.</param>
/// <param name="GunDodge">Chance to dodge a gun.</param>
/// <param name="SpecialDodge">Chance to dodge a special weapon.</param>
/// <param name="Sighting">How well the unit keeps an eye on the enemy meanwhile.</param>
/// <param name="Evasion">How far the maneuver takes the unit out of a position to strike back.</param>
public sealed record Maneuver(string Name, int GunDodge, int SpecialDodge, int Sighting, int Evasion)
{
    internal static Maneuver Loop { get; } = new("Loop", 77, 77, 153, 204);
    internal static Maneuver Roll { get; } = new("Roll", 0, 128, 51, 77);
    internal static Maneuver Accelerate { get; } = new("Accelerate", 128, 0, 51, 77);
    internal static Maneuver Descend { get; } = new("Descend", 128, 128, 0, 0);
    internal static Maneuver Chaff { get; } = new("Chaff", 0, 153, 0, 77) { IsWeakAgainstGuns = true };
    internal static Maneuver Jam { get; } = new("Jam", 0, 153, 51, 102) { IsWeakAgainstGuns = true };
    internal static Maneuver Look { get; } = new("Look", 0, 0, 204, 204);
    internal static Maneuver Turn { get; } = new("Turn", 51, 51, 153, 204);
    internal static Maneuver Swing { get; } = new("Swing", 51, 128, 51, 77);
    internal static Maneuver Move { get; } = new("Move", 51, 102, 102, 77);
    internal static Maneuver Adjust { get; } = new("Adjust", 102, 51, 102, 77);
    internal static Maneuver Hide { get; } = new("Hide", 128, 77, 0, 0);
    internal static Maneuver Smoke { get; } = new("Smoke", 77, 128, 0, 0) { IsWeakAgainstGuns = true };
    internal static Maneuver TakeCover { get; } = new("Take cover", 51, 51, 102, 128);



    /// <summary>True if an opponent that can choose answers this maneuver with its gun.</summary>
    internal bool IsWeakAgainstGuns { get; init; }
}
