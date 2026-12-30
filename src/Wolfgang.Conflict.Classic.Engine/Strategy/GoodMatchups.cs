using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>
/// Which units the original game's computer player sends against which. It
/// treats both rosters alike, so this goes by the kind of unit. The two flak
/// panzers of a side differ: the one with missiles (M48, SA-8) only fights
/// aircraft and factories, the one with guns (M247, ZSU-23) fights everything.
/// </summary>
internal static class GoodMatchups
{
    /// <summary>True if the computer player sends <paramref name="attacker"/> against <paramref name="target"/>.</summary>
    public static bool IsGood(UnitTypeDefinition attacker, UnitTypeDefinition target) => target.Category switch
    {
        UnitCategory.Fighter or UnitCategory.SupplyPlane => IsAntiAir(attacker) || attacker.Category == UnitCategory.Commando,
        UnitCategory.Attacker or UnitCategory.Helicopter => IsAntiAir(attacker),
        UnitCategory.BattleTank => IsTankKiller(attacker),
        UnitCategory.BattleMissileLauncher or UnitCategory.Jeep => IsArmor(attacker) || IsGunFlak(attacker),
        UnitCategory.FlakPanzer when IsGunFlak(target) => attacker.Category == UnitCategory.BattleTank || IsGunFlak(attacker),
        UnitCategory.FlakPanzer => IsArmor(attacker) || IsGunFlak(attacker) || attacker.Category == UnitCategory.Commando,
        _ => !IsSupply(attacker) && !IsMissileFlak(attacker),
    };



    /// <summary>True if the computer player sends <paramref name="attacker"/> against a factory.</summary>
    public static bool IsGoodAgainstFactory(UnitTypeDefinition attacker)
        => !IsSupply(attacker) && attacker.Category is not (UnitCategory.Infantry or UnitCategory.Commando);



    /// <summary>True for a truck or a supply plane, which never attack.</summary>
    public static bool IsSupply(UnitTypeDefinition type)
        => type.Category is UnitCategory.SupplyVehicle or UnitCategory.SupplyPlane;



    private static bool IsAntiAir(UnitTypeDefinition type)
        => type.Category is UnitCategory.Fighter or UnitCategory.FlakPanzer;



    private static bool IsTankKiller(UnitTypeDefinition type)
        => type.Category is UnitCategory.Attacker or UnitCategory.Helicopter or UnitCategory.BattleTank;



    private static bool IsArmor(UnitTypeDefinition type)
        => type.Category is UnitCategory.BattleTank or UnitCategory.BattleMissileLauncher;



    private static bool IsGunFlak(UnitTypeDefinition type)
        => type.Category == UnitCategory.FlakPanzer && type.SpecialWeapon is null;



    private static bool IsMissileFlak(UnitTypeDefinition type)
        => type.Category == UnitCategory.FlakPanzer && type.SpecialWeapon is not null;
}
