namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// A defensive action from the original game's battle menu. All values are
/// chances out of 256.
/// </summary>
/// <param name="GunDodge">Chance to dodge a gun.</param>
/// <param name="SpecialDodge">Chance to dodge a special weapon.</param>
/// <param name="Sighting">How well the unit keeps an eye on the enemy meanwhile.</param>
/// <param name="Evasion">How far the maneuver takes the unit out of a position to strike back.</param>
internal sealed record Maneuver(int GunDodge, int SpecialDodge, int Sighting, int Evasion)
{
    public static Maneuver Loop { get; } = new(77, 77, 153, 204);
    public static Maneuver Roll { get; } = new(0, 128, 51, 77);
    public static Maneuver Accelerate { get; } = new(128, 0, 51, 77);
    public static Maneuver Descend { get; } = new(128, 128, 0, 0);
    public static Maneuver Chaff { get; } = new(0, 153, 0, 77) { IsWeakAgainstGuns = true };
    public static Maneuver Jam { get; } = new(0, 153, 51, 102) { IsWeakAgainstGuns = true };
    public static Maneuver Look { get; } = new(0, 0, 204, 204);
    public static Maneuver Turn { get; } = new(51, 51, 153, 204);
    public static Maneuver Swing { get; } = new(51, 128, 51, 77);
    public static Maneuver Move { get; } = new(51, 102, 102, 77);
    public static Maneuver Adjust { get; } = new(102, 51, 102, 77);
    public static Maneuver Hide { get; } = new(128, 77, 0, 0);
    public static Maneuver Smoke { get; } = new(77, 128, 0, 0) { IsWeakAgainstGuns = true };
    public static Maneuver TakeCover { get; } = new(51, 51, 102, 128);



    /// <summary>True if an opponent that can choose answers this maneuver with its gun.</summary>
    public bool IsWeakAgainstGuns { get; init; }
}
