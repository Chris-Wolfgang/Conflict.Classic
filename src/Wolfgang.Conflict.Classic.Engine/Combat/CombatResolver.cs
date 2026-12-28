using System;
using System.Collections.Generic;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// Resolves battles by the rules of the original game's AUTO mode, in which both
/// units choose their own actions round by round. For NORMAL mode, where a player
/// chooses them, see <see cref="GameEngine.CommandAttack(GameState, UnitId, UnitId, IReadOnlyCollection{Players.Side}, IReadOnlyList{BattleOrder})"/>.
/// </summary>
public static class CombatResolver
{
    /// <summary>
    /// Fights a battle between two units and returns how it ended. The state is
    /// not changed; the engine applies the result.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The unit that starts the battle.</param>
    /// <param name="defender">The unit being attacked. It fires back when it can.</param>
    /// <param name="weapon">
    /// <see cref="Weapon.Gun"/> to keep to the gun, or <see cref="Weapon.Special"/>
    /// to use the special weapon as well while it lasts.
    /// </param>
    /// <param name="rng">Source of all chances.</param>
    /// <param name="attackerMayRetreat">True if the attacker may run too. The defender always may.</param>
    /// <returns>What is left of both units.</returns>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    /// <exception cref="ArgumentException">A unit's model has no battle values.</exception>
    public static BattleResult Resolve(GameState state, Unit attacker, Unit defender, Weapon weapon, IRandomSource rng, bool attackerMayRetreat = false)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (rng is null)
        {
            throw new ArgumentNullException(nameof(rng));
        }
        if (defender is null)
        {
            throw new ArgumentNullException(nameof(defender));
        }

        return Automatic(state, attacker, defender, weapon, rng, attackerMayRetreat).Fight();
    }



    internal static Battle Automatic(GameState state, Unit attacker, Unit defender, Weapon weapon, IRandomSource rng, bool attackerMayRetreat)
        => new
        (
            Combatant.FromUnit(state, attacker, gunOnly: weapon == Weapon.Gun, mayRetreat: attackerMayRetreat),
            Combatant.FromUnit(state, defender, mayRetreat: true),
            rng
        );



    /// <summary>
    /// Fights a battle between a unit and a factory, whose defenders have 15
    /// LIFE and a missile. A factory never retreats.
    /// </summary>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attacker">The unit that attacks.</param>
    /// <param name="factoryCoord">The hex of the factory.</param>
    /// <param name="weapon">The weapon choice, as for a battle between units.</param>
    /// <param name="rng">Source of all chances.</param>
    /// <returns>What is left of the unit and the factory.</returns>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    /// <exception cref="ArgumentException">The unit's model has no battle values.</exception>
    public static BattleResult ResolveAgainstFactory(GameState state, Unit attacker, HexCoord factoryCoord, Weapon weapon, IRandomSource rng)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (rng is null)
        {
            throw new ArgumentNullException(nameof(rng));
        }

        return AutomaticAgainstFactory(state, attacker, factoryCoord, weapon, rng).Fight();
    }



    internal static Battle AutomaticAgainstFactory(GameState state, Unit attacker, HexCoord factoryCoord, Weapon weapon, IRandomSource rng)
        => new
        (
            Combatant.FromUnit(state, attacker, gunOnly: weapon == Weapon.Gun),
            Combatant.FromFactory(state.Map.Tiles[factoryCoord]),
            rng
        );



    /// <summary>
    /// The weapons a unit can use against another now, the best one first. A
    /// bomb or an anti-tank missile, for example, cannot hit an aircraft.
    /// </summary>
    /// <param name="attacker">The unit that fires.</param>
    /// <param name="defender">Its target.</param>
    /// <returns>The usable weapons; the gun is always one of them.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attacker"/> or <paramref name="defender"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">A unit's model has no battle values.</exception>
    public static IReadOnlyList<Weapon> WeaponsAgainst(Unit attacker, Unit defender)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (defender is null)
        {
            throw new ArgumentNullException(nameof(defender));
        }

        return WeaponsAgainst(attacker, BattleProfile.Of(defender));
    }



    /// <summary>The weapons a unit can use against a factory now, the best one first.</summary>
    /// <param name="attacker">The unit that fires.</param>
    /// <returns>The usable weapons; the gun is always one of them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    /// <exception cref="ArgumentException">The unit's model has no battle values.</exception>
    public static IReadOnlyList<Weapon> WeaponsAgainstFactory(Unit attacker)
    {
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        return WeaponsAgainst(attacker, BattleProfile.Factory);
    }



    /// <summary>LIFE one hit takes from a unit where it stands.</summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The unit that fires.</param>
    /// <param name="defender">Its target.</param>
    /// <param name="weapon">The weapon it fires.</param>
    /// <returns>The range of the damage.</returns>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    /// <exception cref="ArgumentException">A unit's model has no battle values.</exception>
    public static DamageRange DamagePerHit(GameState state, Unit attacker, Unit defender, Weapon weapon)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }
        if (defender is null)
        {
            throw new ArgumentNullException(nameof(defender));
        }

        return DamagePerHit(state, attacker, Combatant.FromUnit(state, defender), weapon);
    }



    /// <summary>LIFE one hit takes from a factory.</summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The unit that fires.</param>
    /// <param name="factoryCoord">The hex of the factory.</param>
    /// <param name="weapon">The weapon it fires.</param>
    /// <returns>The range of the damage.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="state"/> or <paramref name="attacker"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">The unit's model has no battle values.</exception>
    public static DamageRange DamagePerHit(GameState state, Unit attacker, HexCoord factoryCoord, Weapon weapon)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (attacker is null)
        {
            throw new ArgumentNullException(nameof(attacker));
        }

        return DamagePerHit(state, attacker, Combatant.FromFactory(state.Map.Tiles[factoryCoord]), weapon);
    }



    private static DamageRange DamagePerHit(GameState state, Unit attacker, Combatant target, Weapon weapon)
    {
        var full = Combatant.FromUnit(state, attacker).FullDamage(target, weapon);
        return new DamageRange(Battle.WithLuck(full, Battle.WorstLuck, Battle.WorstLuck), Battle.WithLuck(full, Battle.BestLuck, Battle.BestLuck));
    }



    private static IReadOnlyList<Weapon> WeaponsAgainst(Unit attacker, BattleProfile target)
    {
        var available = attacker.AvailableWeapons;
        return BattleProfile.Of(attacker).SpecialWorksAgainst(target) ? available : [Weapon.Gun];
    }
}
