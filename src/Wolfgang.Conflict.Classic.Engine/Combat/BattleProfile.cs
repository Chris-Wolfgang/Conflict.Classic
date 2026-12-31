using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// How a model fights, with the values of the original game. Both sides'
/// counterparts, such as the M1A1 and the T-80, are identical.
/// </summary>
/// <param name="Class">The kind of combatant.</param>
/// <param name="GunPower">Attack value of the gun.</param>
/// <param name="SpecialPower">Attack value of the special weapon; 0 if there is none.</param>
/// <param name="Armor">Damage is divided by this.</param>
/// <param name="Skill">The difference between two skills shifts every chance out of 256.</param>
/// <param name="Precision">
/// A combatant destroys a less precise one outright with a chance of the
/// difference out of 256.
/// </param>
/// <param name="RetreatChance">Chance out of 256 to retreat from a threat.</param>
/// <param name="Maneuvers">How it defends.</param>
internal sealed record BattleProfile(
    BattleClass Class,
    int GunPower,
    int SpecialPower,
    int Armor,
    int Skill,
    int Precision,
    int RetreatChance,
    ManeuverMenu Maneuvers)
{
    private const int Regular = 26;
    private const int Veteran = 51;
    private const int Ace = 77;

    private static readonly BattleProfile CommanderTank = new(BattleClass.Armor, 21, 200, 15, Ace, 255, 0, ManeuverMenu.Vehicle.With(SpecialDefense.Smoke));

    // Without the special defense of a type, which is in the unit catalog.
    private static readonly Dictionary<string, BattleProfile> ByType = Build
    (
        ("f4e", "mig23", new(BattleClass.Fighter, 24, 84, 6, Regular, 240, 16, ManeuverMenu.Aircraft)),
        ("f16c", "mig29", new(BattleClass.Fighter, 24, 84, 6, Veteran, 248, 8, ManeuverMenu.Aircraft)),
        ("f15e", "su27", new(BattleClass.Fighter, 24, 90, 6, Veteran, 248, 8, ManeuverMenu.Aircraft)),
        ("f23", "mig33", new(BattleClass.Fighter, 24, 90, 8, Veteran, 248, 8, ManeuverMenu.Aircraft)),
        ("a7", "su17", new(BattleClass.Attacker, 24, 180, 6, Regular, 240, 16, ManeuverMenu.Aircraft)),
        ("a10", "su25", new(BattleClass.Attacker, 36, 180, 8, Veteran, 248, 8, ManeuverMenu.Aircraft)),
        ("ah1s", "mi24", new(BattleClass.Attacker, 24, 84, 4, Regular, 240, 16, ManeuverMenu.LowFlier)),
        ("ah64", "mi28", new(BattleClass.Attacker, 36, 90, 6, Veteran, 248, 8, ManeuverMenu.LowFlier)),
        ("av8b", "yak38", new(BattleClass.Attacker, 30, 180, 6, Veteran, 248, 8, ManeuverMenu.LowFlier)),
        ("m1a1", "t80", new(BattleClass.Armor, 20, 180, 14, Veteran, 248, 8, ManeuverMenu.Vehicle)),
        ("m60a3", "t62", new(BattleClass.Armor, 15, 150, 12, Regular, 240, 16, ManeuverMenu.Vehicle)),
        ("m151", "brdm2", new(BattleClass.Armor, 8, 84, 4, Regular, 240, 16, ManeuverMenu.Vehicle)),
        ("m247", "zsu23", new(BattleClass.Flak, 56, 0, 10, Regular, 240, 16, ManeuverMenu.Vehicle)),
        ("m48", "sa8", new(BattleClass.Flak, 8, 108, 8, Veteran, 248, 8, ManeuverMenu.Vehicle)),
        ("us-infantry", "red-infantry", new(BattleClass.Soldiers, 4, 0, 1, Regular, 240, 16, ManeuverMenu.Soldiers)),
        ("us-commando", "red-commando", new(BattleClass.Soldiers, 4, 21, 1, Regular, 240, 8, ManeuverMenu.Soldiers)),
        ("kc135", "il76", new(BattleClass.SupplyPlane, 24, 0, 6, Regular, 240, 32, ManeuverMenu.Aircraft)),
        ("us-supply-truck", "red-supply-truck", new(BattleClass.SupplyTruck, 12, 0, 4, Regular, 240, 64, ManeuverMenu.Vehicle))
    );



    /// <summary>The commando team that defends a factory.</summary>
    public static BattleProfile Factory { get; } = new(BattleClass.Soldiers, 4, 42, 2, Veteran, 255, 0, ManeuverMenu.Soldiers);

    /// <summary>True for aircraft.</summary>
    public bool IsAir => Class is BattleClass.Fighter or BattleClass.Attacker or BattleClass.SupplyPlane;



    /// <summary>Returns how <paramref name="unit"/> fights. A commander's tank is better than its model.</summary>
    /// <exception cref="ArgumentException">The original game has no such model.</exception>
    public static BattleProfile Of(Unit unit)
    {
        if (!ByType.TryGetValue(unit.Type.Id, out var profile))
        {
            throw new ArgumentException($"Unit type '{unit.Type.Id}' has no battle profile.", nameof(unit));
        }

        return unit.IsCommander && unit.Category == UnitCategory.BattleTank
            ? CommanderTank
            : profile with { Maneuvers = profile.Maneuvers.With(unit.Type.SpecialDefense) };
    }



    /// <summary>How many steps <paramref name="one"/> is more skilled than <paramref name="other"/>, or 0.</summary>
    public static int SkillStepsAbove(BattleProfile one, BattleProfile other)
        => one.Skill > other.Skill ? (one.Skill - other.Skill) / (Veteran - Regular) : 0;



    /// <summary>True if the special weapon can hit a combatant of the given class.</summary>
    public bool SpecialWorksAgainst(BattleProfile target) => Class switch
    {
        BattleClass.Fighter or BattleClass.Flak => target.IsAir,
        BattleClass.Attacker or BattleClass.Armor => !target.IsAir,
        BattleClass.Soldiers => true,
        _ => false,
    };



    /// <summary>True if this combatant dodges <paramref name="shooter"/> twice as well as others.</summary>
    public bool OutmaneuversEasily(BattleProfile shooter) => Class switch
    {
        BattleClass.Fighter => shooter.Class is BattleClass.Attacker or BattleClass.Armor or BattleClass.Soldiers or BattleClass.SupplyTruck,
        BattleClass.Attacker => shooter.Class is BattleClass.Armor or BattleClass.Soldiers or BattleClass.SupplyTruck,
        _ => false,
    };



    /// <summary>True if this combatant would rather run from <paramref name="enemy"/> when it is damaged.</summary>
    public bool Fears(BattleProfile enemy) => Class switch
    {
        BattleClass.Fighter => enemy.Class is BattleClass.Flak,
        BattleClass.Attacker => enemy.Class is BattleClass.Fighter,
        BattleClass.SupplyPlane => enemy.Class is BattleClass.Fighter or BattleClass.Armor or BattleClass.Flak,
        BattleClass.Armor => enemy.Class is BattleClass.Attacker,
        BattleClass.Flak => enemy.Class is BattleClass.Armor,
        _ => false,
    };



    private static Dictionary<string, BattleProfile> Build(params (string Blue, string Red, BattleProfile Profile)[] pairs)
    {
        var result = new Dictionary<string, BattleProfile>(StringComparer.Ordinal);
        foreach (var (blue, red, profile) in pairs)
        {
            result.Add(blue, profile);
            result.Add(red, profile);
        }

        return result;
    }
}
