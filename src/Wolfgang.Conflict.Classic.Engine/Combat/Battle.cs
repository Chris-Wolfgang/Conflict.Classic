using System;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// One battle, fought by the rules of the original game's AUTO mode. Whoever has
/// the other in its sights attacks and the other defends. After an attack the
/// defender may find its attacker and strike back, or both lose sight of each
/// other and search. It ends when one is destroyed or escapes, or when either
/// has attacked five times. All chances are out of 256.
/// </summary>
internal sealed class Battle
{
    internal const int WorstLuck = 192;
    internal const int BestLuck = 255;

    private const int MaxAttacks = 5;

    /// <summary>Only stops a random source that never lets anybody find the other.</summary>
    private const int MaxRounds = 1000;

    /// <summary>Chance that a full-strength gun, or two units firing at once, hit.</summary>
    private const int BaseAccuracy = 204;

    private readonly Combatant _attacker;
    private readonly Combatant _defender;
    private readonly IRandomSource _rng;

    /// <summary>The one that acts first in the next round.</summary>
    private Combatant _first;



    public Battle(Combatant attacker, Combatant defender, IRandomSource rng)
    {
        _attacker = attacker;
        _defender = defender;
        _rng = rng;
        _first = attacker;
    }



    public BattleResult Fight()
    {
        FirstSighting();
        for (var round = 0; round < MaxRounds; round++)
        {
            var second = Opponent(_first);
            Choose(_first, second);
            Choose(second, _first);
            if (!FightRound())
            {
                break;
            }
        }

        return new BattleResult
        (
            _attacker.HitPoints,
            _attacker.Ammo,
            _defender.HitPoints,
            _defender.Ammo,
            WinnerReward(),
            _attacker.Escaped,
            _defender.Escaped
        );
    }



    private Combatant Opponent(Combatant one) => ReferenceEquals(one, _attacker) ? _defender : _attacker;

    private bool Chance(int outOf256) => _rng.NextInt(0, 255) < outOf256;



    private void FirstSighting()
    {
        var roll = _rng.NextInt(0, 255);
        _attacker.HasSight = roll < 205;
        _defender.HasSight = roll < 103;
    }



    private void Choose(Combatant self, Combatant enemy)
    {
        if (self.HasSight)
        {
            self.Action = BattleAction.Attack;
            self.Attacks++;
            self.Weapon = ChooseWeapon(self, enemy);
            if (self.Weapon == Weapon.Special)
            {
                self.Ammo--;
            }

            return;
        }

        self.Action = WantsToRetreat(self, enemy) ? BattleAction.Retreat : BattleAction.Defend;
        self.Maneuver = ChooseManeuver(self, enemy);
    }



    private Weapon ChooseWeapon(Combatant self, Combatant enemy)
    {
        if (!self.CanUseSpecial(enemy))
        {
            return Weapon.Gun;
        }

        // Only the one that acts second knows how the enemy maneuvers. A
        // commander or a factory is worth a SHELL all the same.
        var seesWeakSpot = !ReferenceEquals(self, _first)
            && enemy.Action != BattleAction.Attack
            && enemy.Maneuver.IsWeakAgainstGuns
            && enemy.Profile.Precision < 255;
        return seesWeakSpot ? Weapon.Gun : Weapon.Special;
    }



    private bool WantsToRetreat(Combatant self, Combatant enemy)
        => self.MayRetreat
            && self.HitPoints <= 11
            && self.LossPenalty > 1000
            && self.Profile.Fears(enemy.Profile)
            && enemy.Ammo > 0
            && enemy.HitPoints >= 4
            && Chance(self.Profile.RetreatChance);



    private Maneuver ChooseManeuver(Combatant self, Combatant enemy)
    {
        var menu = self.Profile.Maneuvers;
        if (!enemy.HasSight)
        {
            return menu.Search;
        }
        if (ReferenceEquals(self, _first))
        {
            return self.HitPoints < 6 ? menu.Hide : menu.CounterAttack;
        }

        return enemy.Weapon == Weapon.Gun ? menu.AgainstGun : menu.AgainstSpecial;
    }



    /// <summary>Resolves the chosen actions. Returns false if the battle is over.</summary>
    private bool FightRound()
    {
        if (_attacker.Action == BattleAction.Attack && _defender.Action == BattleAction.Attack)
        {
            return FireAtOnce();
        }
        if (_attacker.Action == BattleAction.Attack)
        {
            return AttackDefender(_attacker, _defender);
        }
        if (_defender.Action == BattleAction.Attack)
        {
            return AttackDefender(_defender, _attacker);
        }

        // No unit fears one that fears it, so at most one of them runs.
        if (_attacker.Action == BattleAction.Retreat)
        {
            return Pursue(_attacker);
        }

        return _defender.Action == BattleAction.Retreat ? Pursue(_defender) : Search();
    }



    // Both shots leave the barrel, so a unit that is hit first still fires.
    private bool FireAtOnce()
    {
        Fire(_first, Opponent(_first));
        Fire(Opponent(_first), _first);
        _attacker.HasSight = false;
        _defender.HasSight = false;

        return !IsOver();

        void Fire(Combatant shooter, Combatant target)
        {
            var chance = LessWhenWeaker(BaseAccuracy, shooter, target);
            if (shooter.Profile.IsAir && !target.Profile.IsAir)
            {
                chance = Less(chance, Cover(target.Tile).HeadOn);
            }

            if (Chance(WithSkill(chance, shooter, target)))
            {
                Hit(shooter, target);
            }
        }
    }



    private bool AttackDefender(Combatant shooter, Combatant target)
    {
        _first = target;
        if (Chance(HitChance(shooter, target)))
        {
            Hit(shooter, target);
        }
        else if (target.Action == BattleAction.Retreat)
        {
            target.Escaped = true;
        }

        if (target.Escaped || IsOver())
        {
            return false;
        }
        if (target.Action == BattleAction.Retreat)
        {
            return true; // the shooter keeps it in its sights
        }

        target.HasSight = Chance(CounterChance(shooter, target));
        shooter.HasSight = !target.HasSight && !Chance(LoseSightChance(shooter, target));
        return true;
    }



    private bool Pursue(Combatant runner)
    {
        var pursuer = Opponent(runner);
        pursuer.HasSight = Chance(SightingChance(pursuer, runner));
        _first = pursuer;
        runner.Escaped = !pursuer.HasSight;
        return pursuer.HasSight;
    }



    private bool Search()
    {
        do
        {
            _defender.HasSight = Chance(SightingChance(_defender, _attacker));
            _attacker.HasSight = Chance(SightingChance(_attacker, _defender));
        }
        while (!_attacker.HasSight && !_defender.HasSight && Chance(170));

        if (_attacker.HasSight != _defender.HasSight)
        {
            _first = _attacker.HasSight ? _attacker : _defender;
        }

        return true;
    }



    private bool IsOver()
        => _attacker.IsDestroyed || _defender.IsDestroyed || Math.Max(_attacker.Attacks, _defender.Attacks) >= MaxAttacks;



    private void Hit(Combatant shooter, Combatant target)
    {
        var luck = _rng.NextInt(0, 255);
        if (luck >= target.Profile.Precision && luck < shooter.Profile.Precision)
        {
            target.HitPoints = 0;
            return;
        }

        var damage = shooter.FullDamage(target, shooter.Weapon);
        damage = WithLuck(damage, _rng.NextInt(WorstLuck, BestLuck), _rng.NextInt(WorstLuck, BestLuck));
        target.HitPoints = Less(target.HitPoints, damage);
    }



    /// <summary>The LIFE a hit takes. Luck lowers it twice, each time by up to a quarter.</summary>
    internal static int WithLuck(int fullDamage, int firstLuck, int secondLuck)
        => fullDamage * firstLuck / 256 * secondLuck / 256;



    private static int HitChance(Combatant shooter, Combatant target)
    {
        var dodge = shooter.Weapon == Weapon.Gun ? target.Maneuver.GunDodge : target.Maneuver.SpecialDodge;
        if (target.Action == BattleAction.Retreat)
        {
            dodge /= 2;
        }

        dodge = Less(Outmaneuver(dodge, shooter, target), DamageHandicap(target));
        var accuracy = LessWhenWeaker(shooter.Weapon == Weapon.Gun ? BaseAccuracy : 255, shooter, target);
        if (shooter.Profile.IsAir && !target.Profile.IsAir)
        {
            accuracy = Less(accuracy, Cover(target.Tile).Defending);
        }

        return WithSkill(255 - dodge, shooter, target) * accuracy / 256;
    }



    /// <summary>Chance that a unit that was just attacked gets its attacker in its sights.</summary>
    private static int CounterChance(Combatant shooter, Combatant target)
    {
        var stay = WithSkill(255 - Outmaneuver(target.Maneuver.Evasion, shooter, target), shooter, target);
        return 255 - Less(stay, DamageHandicap(target));
    }



    /// <summary>Chance that a shooter loses a target that has not struck back.</summary>
    private static int LoseSightChance(Combatant shooter, Combatant target)
    {
        var slip = Outmaneuver(Less(target.Maneuver.Sighting, DamageHandicap(target)), shooter, target);
        return 255 - WithSkill(255 - slip, shooter, target);
    }



    private static int SightingChance(Combatant searcher, Combatant enemy)
    {
        var chance = Less(searcher.Maneuver.Sighting, DamageHandicap(searcher));
        if (enemy.Action == BattleAction.Retreat)
        {
            chance = 255 - (255 - chance) / 2;
        }

        return WithSkill(chance, searcher, enemy);
    }



    private static int Outmaneuver(int dodge, Combatant shooter, Combatant target)
        => target.Profile.OutmaneuversEasily(shooter.Profile) ? Math.Min(255, dodge * 2) : dodge;

    private static int WithSkill(int chance, Combatant self, Combatant enemy)
        => Math.Min(255, Less(chance + self.Profile.Skill, enemy.Profile.Skill));

    private static int Less(int value, int reduction) => Math.Max(0, value - reduction);

    /// <summary>How much a damaged combatant's own maneuvers suffer.</summary>
    private static int DamageHandicap(Combatant one) => one.HitPoints switch
    {
        0 => 255,
        <= 2 => 102,
        <= 6 => 51,
        <= 10 => 26,
        _ => 0,
    };



    /// <summary>Lowers a hit chance for a shooter in a worse state than its target.</summary>
    private static int LessWhenWeaker(int chance, Combatant shooter, Combatant target)
    {
        // Only a unit that was destroyed in the same exchange can be four steps
        // worse. The original game takes nothing off its last shot then.
        var steps = Less(Condition(target), Condition(shooter));
        return steps == 4 ? chance : Less(chance, steps * 51);

        static int Condition(Combatant one) => one.HitPoints switch
        {
            0 => 0,
            <= 2 => 1,
            <= 6 => 2,
            <= 10 => 3,
            _ => 4,
        };
    }



    /// <summary>What the hex of a ground target takes off the hit chance of an aircraft.</summary>
    private static (int HeadOn, int Defending) Cover(Tile tile) => tile.Building switch
    {
        BuildingKind.City or BuildingKind.Hq => (51, 26),
        BuildingKind.LandFactory or BuildingKind.AirFactory => (26, 0),
        null => tile.Terrain switch
        {
            Terrain.Forest => (51, 51),
            Terrain.Mountain => (26, 51),
            Terrain.Bridge => (26, 26),
            _ => (0, 0),
        },
        _ => (0, 0),
    };



    private int WinnerReward()
    {
        if (_attacker.IsDestroyed == _defender.IsDestroyed)
        {
            return 0;
        }

        return _attacker.IsDestroyed
            ? EconomyRules.WinnerReward(_defender.Profile, _attacker.Profile)
            : EconomyRules.WinnerReward(_attacker.Profile, _defender.Profile);
    }
}
