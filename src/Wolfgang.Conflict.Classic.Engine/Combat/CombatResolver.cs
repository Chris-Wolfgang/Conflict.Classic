using System;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// Resolves a single AUTO-mode attacker → defender exchange with optional
/// counter-attack. The attacker picks its weapon; NORMAL mode, where the
/// defender picks a maneuver, will replace or wrap this in a future milestone.
/// </summary>
public static class CombatResolver
{
    /// <summary>Bounds for the random damage modifier added per swing.</summary>
    private const int RollMin = -2;
    private const int RollMax = 2;

    /// <summary>
    /// Rounds after which a battle at a factory is broken off. Two badly
    /// damaged opponents may be unable to finish each other.
    /// </summary>
    private const int MaxFactoryRounds = 10;

    /// <summary>
    /// Resolves the exchange and returns the per-side damage. The state is
    /// not mutated; the engine layer applies damage and prunes dead units.
    /// </summary>
    /// <param name="state">The current game state.</param>
    /// <param name="attacker">The unit initiating the attack.</param>
    /// <param name="defender">
    /// The unit being attacked. It returns fire with its best available weapon.
    /// </param>
    /// <param name="weapon">The weapon <paramref name="attacker"/> uses.</param>
    /// <param name="rng">RNG source for damage variance.</param>
    /// <returns>The <see cref="CombatResult"/> describing both sides' losses.</returns>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    public static CombatResult Resolve(GameState state, Unit attacker, Unit defender, Weapon weapon, IRandomSource rng)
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
        if (rng is null)
        {
            throw new ArgumentNullException(nameof(rng));
        }

        var attackerTile = state.Map.Tiles[attacker.Coord];
        var defenderTile = state.Map.Tiles[defender.Coord];

        var dmgToDefender = ComputeDamage(attacker, defender, weapon, defenderTile, rng);
        var defenderHpAfter = Math.Max(0, defender.HitPoints - dmgToDefender);
        var defenderDestroyed = defenderHpAfter == 0;

        var defenderWeapon = defender.AvailableWeapons[0];
        var defenderCanCounter = !defenderDestroyed
            && CanHurt(defender, attacker, defenderWeapon);

        var dmgToAttacker = 0;
        var attackerDestroyed = false;
        if (defenderCanCounter)
        {
            // Defender's effective HP for the counter is its post-damage HP.
            var counterDefender = defender with { HitPoints = defenderHpAfter };
            dmgToAttacker = ComputeDamage(counterDefender, attacker, defenderWeapon, attackerTile, rng);
            attackerDestroyed = attacker.HitPoints - dmgToAttacker <= 0;
        }

        return new CombatResult(
            AttackerId: attacker.Id,
            DefenderId: defender.Id,
            DamageToDefender: dmgToDefender,
            DamageToAttacker: dmgToAttacker,
            DefenderDestroyed: defenderDestroyed,
            AttackerDestroyed: attackerDestroyed,
            DefenderCountered: defenderCanCounter,
            DefenderWeapon: defenderWeapon,
            AttackerOutlook: OutlookFor(attacker, defender),
            DefenderOutlook: OutlookFor(defender, attacker));
    }

    /// <summary>
    /// Resolves a battle between a unit and a factory. The factory fights like
    /// a unit with 15 LIFE and the chart's FACTORY line, and the two exchange
    /// fire until one of them is destroyed.
    /// </summary>
    /// <remarks>
    /// One exchange, as between units, could never destroy a factory: it does
    /// less than 15 damage, and a factory that survives a battle is back at full
    /// strength before the next one.
    /// </remarks>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attacker">The unit that attacks.</param>
    /// <param name="factoryCoord">The hex of the factory.</param>
    /// <param name="weapon">The weapon <paramref name="attacker"/> uses for the whole battle.</param>
    /// <param name="rng">RNG source for damage variance.</param>
    /// <returns>The LIFE both sides have left.</returns>
    /// <exception cref="ArgumentNullException">Any required argument is null.</exception>
    public static FactoryBattleResult ResolveAgainstFactory(GameState state, Unit attacker, HexCoord factoryCoord, Weapon weapon, IRandomSource rng)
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

        var attackerTile = state.Map.Tiles[attacker.Coord];
        var factoryTile = state.Map.Tiles[factoryCoord];
        var attackerOutlook = RelationsTable.OutlookAgainstFactory(attacker);
        var factoryOutlook = RelationsTable.SeenFromOtherSide(attackerOutlook);
        var attackerBase = RelationsTable.BaseAttack(RelationsTable.WithWeapon(attackerOutlook, attacker, weapon));
        var factoryBase = RelationsTable.BaseAttack(factoryOutlook);

        var attackerHp = attacker.HitPoints;
        var factoryHp = state.GetBuildingHitPoints(factoryCoord);
        for (var round = 0; round < MaxFactoryRounds; round++)
        {
            factoryHp -= ComputeDamage(attackerBase, attackerHp, factoryHp, factoryTile, rng);
            if (factoryHp == 0)
            {
                break;
            }

            attackerHp -= ComputeDamage(factoryBase, factoryHp, attackerHp, attackerTile, rng);
            if (attackerHp == 0)
            {
                break;
            }
        }

        return new FactoryBattleResult(attackerHp, factoryHp, attackerOutlook, factoryOutlook);
    }

    private static bool CanHurt(Unit shooter, Unit target, Weapon weapon)
        => RelationsTable.BaseAttack(shooter, target, weapon) > 0;



    private static MatchupTier OutlookFor(Unit shooter, Unit target)
        => RelationsTable.Outlook(shooter, target);



    private static int ComputeDamage(Unit shooter, Unit target, Weapon weapon, Tile targetTile, IRandomSource rng)
        => ComputeDamage(RelationsTable.BaseAttack(shooter, target, weapon), shooter.HitPoints, target.HitPoints, targetTile, rng);

    private static int ComputeDamage(int baseAttack, int shooterHitPoints, int targetHitPoints, Tile targetTile, IRandomSource rng)
    {
        if (baseAttack <= 0)
        {
            return 0;
        }

        var defense = UnitStats.DefenseBonus(targetTile.Terrain, targetTile.Building);
        var roll = rng.NextInt(RollMin, RollMax);

        // Scale damage by the shooter's current HP (weakened units hit weaker).
        var scaled = (baseAttack * shooterHitPoints) / UnitStats.MaxHitPoints;
        var raw = scaled - defense + roll;
        if (raw <= 0)
        {
            return 0;
        }

        // Damage cannot exceed the target's remaining HP.
        return Math.Min(raw, targetHitPoints);
    }
}
