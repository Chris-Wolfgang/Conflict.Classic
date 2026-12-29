using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Services;

/// <summary>A battle on the battle screen, fought automatically or with the player's orders.</summary>
/// <param name="Before">The game before the battle.</param>
/// <param name="Attack">Who attacks what.</param>
/// <param name="Orders">The orders the player has given so far.</param>
/// <param name="Report">How the battle went, or stands after those orders.</param>
/// <param name="How">What the event log says about how it was fought.</param>
public sealed record ShownBattle(
    GameState Before,
    PendingAttackInfo Attack,
    IReadOnlyList<BattleOrder> Orders,
    BattleReport Report,
    string How = "own orders")
{
    /// <summary>The unit that started the battle.</summary>
    public BattleFighter Attacker
    {
        get
        {
            var unit = Before.Units[Attack.AttackerId];
            return new BattleFighter(unit, unit.Side, Before.Map.Tiles[unit.Coord], IsAttacker: true);
        }
    }

    /// <summary>The unit or factory under attack.</summary>
    public BattleFighter Defender
    {
        get
        {
            if (Attack.TargetUnitId is { } id)
            {
                var unit = Before.Units[id];
                return new BattleFighter(unit, unit.Side, Before.Map.Tiles[unit.Coord], IsAttacker: false);
            }

            var factory = Attack.TargetBuildingCoord!.Value;
            return new BattleFighter(Unit: null, Before.GetBuildingOwner(factory), Before.Map.Tiles[factory], IsAttacker: false);
        }
    }

    /// <summary>The one on the left of the screen: Blue's, as on the map.</summary>
    public BattleFighter Left => Attacker.Side == Side.Blue ? Attacker : Defender;

    /// <summary>The one on the right of the screen.</summary>
    public BattleFighter Right => Attacker.Side == Side.Blue ? Defender : Attacker;



    /// <summary>The LIFE a fighter has left after a number of rounds.</summary>
    /// <param name="fighter">One of the two in this battle.</param>
    /// <param name="rounds">How many rounds have been fought.</param>
    /// <returns>Its LIFE.</returns>
    public int LifeOf(BattleFighter fighter, int rounds)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        if (rounds == 0)
        {
            return fighter.Unit?.HitPoints ?? GameState.MaxBuildingHitPoints;
        }

        var round = Report.Rounds[rounds - 1];
        return fighter.IsAttacker ? round.AttackerHitPoints : round.DefenderHitPoints;
    }



    /// <summary>The SHELL a unit has left after a number of rounds.</summary>
    /// <param name="fighter">One of the two in this battle.</param>
    /// <param name="rounds">How many rounds have been fought.</param>
    /// <returns>Its SHELL, or <see langword="null"/> if it has no special weapon to show.</returns>
    public int? ShellsOf(BattleFighter fighter, int rounds)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        return fighter.Unit is { Type.SpecialWeapon: not null } unit
            ? unit.Ammo - Report.Rounds.Take(rounds).Count(round => OrderOf(fighter, round).Weapon == Weapon.Special)
            : null;
    }



    /// <summary>What a fighter does in a round.</summary>
    /// <param name="fighter">One of the two in this battle.</param>
    /// <param name="round">A round of this battle.</param>
    /// <returns>Its order.</returns>
    public static BattleOrder OrderOf(BattleFighter fighter, BattleRound round)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        ArgumentNullException.ThrowIfNull(round);
        return fighter.IsAttacker ? round.AttackerOrder : round.DefenderOrder;
    }



    /// <summary>True if a fighter has left the battle, once it is over.</summary>
    /// <param name="fighter">One of the two in this battle.</param>
    /// <returns><see langword="true"/> if it got away.</returns>
    public bool HasEscaped(BattleFighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        return fighter.IsAttacker ? Report.Standing.AttackerEscaped : Report.Standing.DefenderEscaped;
    }



    /// <summary>One line about a round.</summary>
    /// <param name="index">The round, from 0.</param>
    /// <returns>What both sides did and lost.</returns>
    public string RoundText(int index)
    {
        return $"{Part(Attacker)} {Part(Defender)}";

        string Part(BattleFighter fighter)
        {
            var lost = LifeOf(fighter, index) - LifeOf(fighter, index + 1);
            var loss = lost == 0 ? string.Empty : $", loses {lost} LIFE";
            return $"{fighter.Name}: {Describe(OrderOf(fighter, Report.Rounds[index]), fighter.Unit)}{loss}.";
        }
    }



    /// <summary>The name of an order: the weapon or the maneuver.</summary>
    /// <param name="order">The order.</param>
    /// <param name="unit">Who carries it out; <see langword="null"/> for a factory, whose weapons have no names.</param>
    /// <returns>The name.</returns>
    public static string OrderName(BattleOrder order, Unit? unit)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (order.Weapon is not { } weapon)
        {
            return order.Maneuver!.Name;
        }

        return unit?.Type.WeaponName(weapon) ?? (weapon == Weapon.Gun ? "gun" : "missile");
    }



    /// <summary>What a side does, as part of a sentence.</summary>
    /// <param name="order">The order.</param>
    /// <param name="unit">Who carries it out; <see langword="null"/> for a factory.</param>
    /// <returns>For example "fires TOW ATM".</returns>
    public static string Describe(BattleOrder order, Unit? unit)
    {
        ArgumentNullException.ThrowIfNull(order);
        return order.Action switch
        {
            BattleAction.Attack => $"fires {OrderName(order, unit)}",
            BattleAction.Retreat => $"retreats ({OrderName(order, unit)})",
            _ => OrderName(order, unit),
        };
    }
}
