using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;

namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>
/// A unit instance on the board. Units are immutable; turn-by-turn state
/// transitions are modeled by creating a new <see cref="Unit"/> with the
/// updated values and returning it through a new <c>GameState</c>.
/// </summary>
/// <param name="Id">Stable identifier for this unit.</param>
/// <param name="Side">Owning side.</param>
/// <param name="Type">The unit's data-driven type definition from the catalog.</param>
/// <param name="Coord">Current hex.</param>
/// <param name="HitPoints">Current LIFE, in <c>[0, <see cref="UnitStats.MaxHitPoints"/>]</c>.</param>
/// <param name="Fuel">
/// Current FUEL counter: the number of turns this unit can still act in
/// before needing to refuel. Drained by 1 at the end of any turn in which the
/// unit moved, attacked or was supplied, as in the original game. A unit at
/// Fuel = 0 cannot move until resupplied.
/// </param>
/// <param name="Ammo">Current SHELL (special-weapon ammo); standard weapon is unlimited.</param>
/// <param name="MovesRemaining">Remaining movement points this turn.</param>
/// <param name="HasMoved">True once the unit has moved this turn (gates production per manual).</param>
/// <param name="HasAttacked">True once the unit has attacked this turn.</param>
/// <param name="HasSupplied">True once the unit has used its one supply action this turn.</param>
/// <param name="IsCommander">True for the side's commander unit; losing it ends the game for its owner.</param>
public sealed record Unit(
    UnitId Id,
    Side Side,
    UnitTypeDefinition Type,
    HexCoord Coord,
    int HitPoints,
    int Fuel,
    int Ammo,
    int MovesRemaining,
    bool HasMoved,
    bool HasAttacked,
    bool HasSupplied,
    bool IsCommander)
{
    private const int CommanderTankMovementPoints = 6;



    /// <summary>True if the unit has zero HP.</summary>
    public bool IsDead => HitPoints <= 0;

    /// <summary>True once the unit has moved, attacked or been supplied this turn, which costs it 1 FUEL.</summary>
    public bool HasActed => HasMoved || HasAttacked || HasSupplied;

    /// <summary>The unit's functional category (shortcut for <c>Type.Category</c>).</summary>
    public UnitCategory Category => Type.Category;

    /// <summary>
    /// Hexes the unit can move per turn. A commander's tank moves 6 in the
    /// original game, one more than an ordinary tank of its model.
    /// </summary>
    public int MovementPoints => MovementPointsOf(Type, IsCommander);



    /// <summary>
    /// The weapons the unit can use now, the best one first: the special weapon
    /// while it has SHELL left, and always the gun. Not every special weapon works
    /// against every target; see <c>Combat.CombatResolver.WeaponsAgainst</c>.
    /// </summary>
    public IReadOnlyList<Weapon> AvailableWeapons
        => Type.SpecialWeapon is not null && Ammo > 0 ? [Weapon.Special, Weapon.Gun] : [Weapon.Gun];

    /// <summary>Creates a brand-new full-strength unit of the given type.</summary>
    /// <param name="id">Identifier for the new unit.</param>
    /// <param name="side">Owning side.</param>
    /// <param name="type">Unit type definition from the catalog.</param>
    /// <param name="coord">Initial hex.</param>
    /// <param name="isCommander">Whether this is the side's commander.</param>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
    public static Unit FullStrength(UnitId id, Side side, UnitTypeDefinition type, HexCoord coord, bool isCommander = false)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        return new Unit(
            id,
            side,
            type,
            coord,
            HitPoints: UnitStats.MaxHitPoints,
            Fuel: type.MaxFuel,
            Ammo: type.MaxAmmo,
            MovesRemaining: MovementPointsOf(type, isCommander),
            HasMoved: false,
            HasAttacked: false,
            HasSupplied: false,
            IsCommander: isCommander);
    }



    private static int MovementPointsOf(UnitTypeDefinition type, bool isCommander)
        => isCommander && type.Category == UnitCategory.BattleTank ? CommanderTankMovementPoints : type.MovementPoints;
}
