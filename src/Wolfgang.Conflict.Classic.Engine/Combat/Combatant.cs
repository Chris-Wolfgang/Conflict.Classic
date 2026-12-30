using System;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>One side of a battle: a unit or a factory, with what changes while it fights.</summary>
internal sealed class Combatant
{
    /// <summary>SHELL of the team that defends a factory. It is full again for every battle.</summary>
    private const int FactoryAmmo = 14;

    private Combatant(BattleProfile profile, Tile tile, int hitPoints, int ammo, int lossPenalty)
    {
        Profile = profile;
        Tile = tile;
        HitPoints = hitPoints;
        Ammo = ammo;
        LossPenalty = lossPenalty;
        Maneuver = profile.Maneuvers.CounterAttack;
    }



    public BattleProfile Profile { get; }

    public Tile Tile { get; }

    /// <summary>F.P. its owner loses with it.</summary>
    public int LossPenalty { get; }

    public int HitPoints { get; set; }

    public int Ammo { get; set; }

    /// <summary>True if it may only fire its gun, because its commander chose so.</summary>
    public bool GunOnly { get; init; }

    /// <summary>True if it may run from a battle it is losing.</summary>
    public bool MayRetreat { get; init; }

    /// <summary>True if a player gives its orders.</summary>
    public bool IsCommanded { get; init; }

    /// <summary>True if it has the enemy in its sights and so attacks next.</summary>
    public bool HasSight { get; set; }

    public BattleAction Action { get; set; }

    /// <summary>The weapon of its latest attack.</summary>
    public Weapon Weapon { get; set; }

    /// <summary>Its latest defensive maneuver.</summary>
    public Maneuver Maneuver { get; set; }

    /// <summary>How many times it has attacked in this battle.</summary>
    public int Attacks { get; set; }

    /// <summary>True if it ran from the battle.</summary>
    public bool Escaped { get; set; }

    public bool IsDestroyed => HitPoints == 0;



    public static Combatant FromUnit(GameState state, Unit unit, bool gunOnly = false, bool mayRetreat = false, bool isCommanded = false)
        => new(BattleProfile.Of(unit), state.Map.Tiles[unit.Coord], unit.HitPoints, unit.Ammo, unit.Type.LossPenalty)
        {
            GunOnly = gunOnly,
            MayRetreat = mayRetreat,
            IsCommanded = isCommanded,
        };



    public static Combatant FromFactory(Tile tile, bool isCommanded = false)
        => new(BattleProfile.Factory, tile, GameState.MaxBuildingHitPoints, FactoryAmmo, Rules.EconomyRules.FactoryLossPenalty)
        {
            IsCommanded = isCommanded,
        };



    /// <summary>What it does this round.</summary>
    public BattleOrder CurrentOrder => Action switch
    {
        BattleAction.Attack => BattleOrder.Attack(Weapon),
        BattleAction.Retreat => BattleOrder.Retreat(Maneuver),
        _ => BattleOrder.Defend(Maneuver),
    };



    /// <summary>True if it has a special weapon it can fire at <paramref name="target"/> now.</summary>
    public bool CanUseSpecial(Combatant target)
        => !GunOnly && Ammo > 0 && Profile.SpecialPower > 0 && Profile.SpecialWorksAgainst(target.Profile);



    /// <summary>
    /// LIFE a hit on <paramref name="target"/> takes before luck lowers it.
    /// Only soldiers shoot worse as they lose LIFE.
    /// </summary>
    public int FullDamage(Combatant target, Weapon weapon)
    {
        var power = Profile.SpecialPower;
        if (weapon == Weapon.Gun)
        {
            power = Profile.GunPower;
            if (Profile.Class == BattleClass.Soldiers && HitPoints >= 4)
            {
                power = power * (HitPoints / 4 + 1) + HitPoints / 2 % 2;
            }
        }

        var armor = target.Profile.Armor;
        if (!target.Profile.IsAir)
        {
            armor += UnitStats.DefenseBonus(target.Tile.Terrain, target.Tile.Building);
        }

        return Math.Min(255, power * (254 / armor + 1) / 256 + 2);
    }
}
