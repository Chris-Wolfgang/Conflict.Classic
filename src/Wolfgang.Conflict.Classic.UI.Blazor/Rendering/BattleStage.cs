using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Rendering;

/// <summary>
/// Where everything is on the battle screen. All drawings face right around
/// their own middle; the one on the right of the screen is mirrored.
/// </summary>
public static class BattleStage
{
    /// <summary>Width of the scene.</summary>
    public const int Width = 800;

    /// <summary>Height of the scene.</summary>
    public const int Height = 480;

    /// <summary>Where the ground begins.</summary>
    public const int Horizon = 320;

    private const int FromEdge = 180;
    private const int GroundY = 385;
    private const int HelicopterY = 175;
    private const int AircraftY = 130;

    private const int PastTarget = 70;



    /// <summary>The drawing for a unit or factory.</summary>
    /// <param name="fighter">One side of the battle.</param>
    /// <returns>Its drawing.</returns>
    public static BattleSprite SpriteFor(BattleFighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        if (fighter.Unit is not { Type: var type })
        {
            return fighter.Tile.Building == BuildingKind.AirFactory ? BattleSprite.AirFactory : BattleSprite.LandFactory;
        }

        return type.Category switch
        {
            UnitCategory.Commando => BattleSprite.Commandos,
            UnitCategory.BattleMissileLauncher or UnitCategory.Jeep => BattleSprite.Jeep,
            UnitCategory.BattleTank => BattleSprite.Tank,
            UnitCategory.FlakPanzer => type.SpecialWeapon is null ? BattleSprite.FlakGun : BattleSprite.FlakMissile,
            UnitCategory.SupplyVehicle => BattleSprite.Truck,
            UnitCategory.Fighter => BattleSprite.Fighter,
            UnitCategory.Attacker => BattleSprite.Attacker,
            UnitCategory.Helicopter => BattleSprite.Helicopter,
            UnitCategory.SupplyPlane => BattleSprite.SupplyPlane,
            _ => BattleSprite.Infantry,
        };
    }



    /// <summary>True for what is drawn in the sky.</summary>
    /// <param name="sprite">A drawing.</param>
    /// <returns><see langword="true"/> for aircraft.</returns>
    public static bool Flies(BattleSprite sprite)
        => sprite is BattleSprite.Fighter or BattleSprite.Attacker or BattleSprite.Helicopter or BattleSprite.SupplyPlane;



    /// <summary>The middle of a drawing on the screen.</summary>
    /// <param name="sprite">A drawing.</param>
    /// <param name="isLeft">True for the left side.</param>
    /// <returns>Its place.</returns>
    public static (int X, int Y) PlaceOf(BattleSprite sprite, bool isLeft)
    {
        var y = GroundY;
        if (Flies(sprite))
        {
            y = sprite == BattleSprite.Helicopter ? HelicopterY : AircraftY;
        }

        return (isLeft ? FromEdge : Width - FromEdge, y);
    }



    /// <summary>The shot one side fires at the other.</summary>
    /// <param name="shooter">Who fires.</param>
    /// <param name="weapon">With what.</param>
    /// <param name="target">At what.</param>
    /// <param name="isFromLeft">True if the shooter is on the left.</param>
    /// <param name="hits">False to let it pass the target.</param>
    /// <returns>The shot.</returns>
    public static BattleShot Aim(BattleSprite shooter, Weapon weapon, BattleSprite target, bool isFromLeft, bool hits)
    {
        var forward = isFromLeft ? 1 : -1;
        var from = PlaceOf(shooter, isFromLeft);
        var to = PlaceOf(target, !isFromLeft);
        var muzzle = MuzzleOf(shooter, weapon);
        var x = from.X + (forward * muzzle.X);
        var y = from.Y + muzzle.Y;
        var endX = to.X;
        var endY = to.Y;
        if (!hits)
        {
            // Past an aircraft, or into the ground in front of anything else.
            endX += forward * (Flies(target) ? 2 * PastTarget : -2 * PastTarget);
            endY += Flies(target) ? -PastTarget : PastTarget / 2;
        }

        return new BattleShot(KindOf(shooter, weapon), x, y, endX - x, endY - y);
    }



    private static ShotKind KindOf(BattleSprite shooter, Weapon weapon)
    {
        if (weapon == Weapon.Gun)
        {
            return ShotKind.Tracer;
        }

        return shooter switch
        {
            BattleSprite.Tank => ShotKind.Shell,
            BattleSprite.Attacker => ShotKind.Bomb,
            _ => ShotKind.Missile,
        };
    }



    private static (int X, int Y) MuzzleOf(BattleSprite shooter, Weapon weapon) => (shooter, weapon) switch
    {
        (BattleSprite.Tank, Weapon.Special) => (124, -23),
        (BattleSprite.Tank, _) => (22, -45),
        (BattleSprite.Jeep, Weapon.Special) => (30, -42),
        (BattleSprite.Jeep, _) => (62, -18),
        (BattleSprite.FlakGun, _) => (84, -62),
        (BattleSprite.FlakMissile, Weapon.Special) => (48, -66),
        (BattleSprite.Commandos, Weapon.Special) => (40, -14),
        (BattleSprite.Truck, _) => (62, -50),
        (BattleSprite.Fighter or BattleSprite.Attacker, Weapon.Gun) => (100, 2),
        (BattleSprite.Fighter or BattleSprite.Attacker, _) => (6, 24),
        (BattleSprite.Helicopter, Weapon.Gun) => (74, 26),
        (BattleSprite.Helicopter, _) => (24, 26),
        (BattleSprite.SupplyPlane, _) => (100, 18),
        (BattleSprite.LandFactory or BattleSprite.AirFactory, _) => (104, 4),
        _ => (52, -2),
    };
}
