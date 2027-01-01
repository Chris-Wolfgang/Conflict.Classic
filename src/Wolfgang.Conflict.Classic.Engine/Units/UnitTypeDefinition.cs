using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;

namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>
/// An immutable, data-driven definition of one unit model (e.g. the M1A1
/// Abrams). Loaded from the <c>unit-types.json</c> catalog, which follows the
/// manual, or the original game where the two differ. All units share
/// <see cref="UnitStats.MaxHitPoints"/> for LIFE; everything else is per-model.
/// </summary>
/// <param name="Id">Stable lower-case identifier, e.g. <c>"m1a1"</c>.</param>
/// <param name="Name">Human-readable display name, e.g. <c>"M1A1 Abrams"</c>.</param>
/// <param name="ShortName">Compact designation for on-board tiles, e.g. <c>"M1A1"</c>.</param>
/// <param name="Category">Functional role used by combat, movement and AI.</param>
/// <param name="Side">
/// The faction whose roster this model belongs to, or <see langword="null"/>
/// if usable by either side.
/// </param>
/// <param name="MovementDomain">How the unit pays terrain costs.</param>
/// <param name="MovementPoints">Manual "MOVING": hexes per turn.</param>
/// <param name="MaxFuel">Manual "FUEL": turns the unit can act in before refuelling.</param>
/// <param name="MaxAmmo">Manual "SHELL": special-weapon ammunition capacity.</param>
/// <param name="ProductionCost">
/// Manual "F.P." value. Building is free: this is the F.P. a side must hold to
/// unlock the type. <see cref="LossPenalty"/> is what losing the unit costs.
/// </param>
/// <param name="SpecialDefense">The extra way the unit has to avoid a special weapon, if any.</param>
/// <param name="StandardWeapon">Name of the unlimited-ammo standard weapon, <see cref="Weapon.Gun"/>.</param>
/// <param name="SpecialWeapon">Name of the SHELL-limited special weapon, <see cref="Weapon.Special"/>, or null if the unit only has its gun.</param>
public sealed record UnitTypeDefinition(
    string Id,
    string Name,
    string ShortName,
    UnitCategory Category,
    Side? Side,
    MovementDomain MovementDomain,
    int MovementPoints,
    int MaxFuel,
    int MaxAmmo,
    int ProductionCost,
    SpecialDefense SpecialDefense,
    string StandardWeapon,
    string? SpecialWeapon)
{
    /// <summary>
    /// F.P. the owner loses when the unit is destroyed: half of
    /// <see cref="ProductionCost"/> unless the catalog gives another value.
    /// </summary>
    public int LossPenalty { get; init; } = EconomyRules.LoserPenalty(ProductionCost);



    /// <summary>The name of the given weapon of this unit type.</summary>
    /// <param name="weapon">The weapon.</param>
    /// <returns>The name; the standard weapon's if the type has no special weapon.</returns>
    public string WeaponName(Weapon weapon)
        => weapon == Weapon.Special && SpecialWeapon is not null ? SpecialWeapon : StandardWeapon;
}
