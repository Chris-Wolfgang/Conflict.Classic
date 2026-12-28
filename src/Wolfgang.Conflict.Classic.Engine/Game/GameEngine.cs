using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// Stateless orchestrator for the Conflict game. Each public method takes a
/// <see cref="GameState"/> (and parameters) and returns a new <see cref="GameState"/>.
/// </summary>
[SuppressMessage
(
    "Minor Code Smell",
    "S2325:Methods and properties that don't access instance data should be static",
    Justification = "The engine is used as an object on purpose: callers hold one, and making the methods static would break them."
)]
public sealed class GameEngine
{
    /// <summary>
    /// Creates the initial <see cref="GameState"/> for a mission, placing each
    /// side's starting units. Blue moves first.
    /// </summary>
    /// <param name="mission">The mission to start.</param>
    /// <param name="randomSeed">Seed for the combat RNG; each attack advances it.</param>
    /// <param name="unitsPerTurn">
    /// How many units a side can give orders to in one turn, 3 in the original's
    /// "3 units" mode; <see langword="null"/> for all of them.
    /// </param>
    /// <returns>The starting state with <c>NextToAct = Blue</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mission"/> is null.</exception>
    /// <exception cref="ArgumentException">A unit placement is invalid (off-map, duplicate hex, unknown type, or duplicate commander for a side), or the map has a build list with an unknown type or one of the other side.</exception>
    public GameState StartGame(MissionDefinition mission, int randomSeed, int? unitsPerTurn = null)
    {
        if (mission is null)
        {
            throw new ArgumentNullException(nameof(mission));
        }

        ValidateBuildLists(mission);
        var units = BuildStartingUnits(mission);

        return new GameState(
            map: mission.Map,
            catalog: mission.Catalog,
            units: units,
            buildingOwners: new Dictionary<HexCoord, Side>(),
            nextToAct: Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: CopyStartingFunds(mission),
            winner: null,
            randomSeed: randomSeed,
            unitQuota: unitsPerTurn is { } limit ? new UnitQuota(limit) : null);
    }

    private static Dictionary<Side, int> CopyStartingFunds(MissionDefinition mission)
    {
        var funds = new Dictionary<Side, int>();
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            if (!mission.StartingFunds.TryGetValue(side, out var amount) || amount < 0)
            {
                throw new ArgumentException($"The mission must give {side} starting F.P. of 0 or more.", nameof(mission));
            }
            funds.Add(side, amount);
        }

        return funds;
    }



    private static void ValidateBuildLists(MissionDefinition mission)
    {
        foreach (var list in mission.Map.BuildLists)
        {
            foreach (var id in list.Value)
            {
                if (!mission.Catalog.Contains(id) || (mission.Catalog.Get(id).Side ?? list.Key.Side) != list.Key.Side)
                {
                    throw new ArgumentException($"{list.Key.Side} cannot build '{id}', which is on its {list.Key.Building} list.", nameof(mission));
                }
            }
        }
    }



    private static Dictionary<UnitId, Unit> BuildStartingUnits(MissionDefinition mission)
    {
        var units = new Dictionary<UnitId, Unit>();
        var occupied = new HashSet<HexCoord>();
        var commanderCount = new Dictionary<Side, int> { [Side.Blue] = 0, [Side.Red] = 0 };
        var nextId = 1;

        foreach (var placement in mission.StartingUnits)
        {
            if (!mission.Map.Contains(placement.Coord))
            {
                throw new ArgumentException($"Placement {placement.Coord} is outside the map.", nameof(mission));
            }
            if (!occupied.Add(placement.Coord))
            {
                throw new ArgumentException($"Duplicate starting hex {placement.Coord}.", nameof(mission));
            }
            if (!mission.Catalog.Contains(placement.TypeId))
            {
                throw new ArgumentException($"Unknown unit type '{placement.TypeId}'.", nameof(mission));
            }

            if (placement.IsCommander)
            {
                commanderCount[placement.Side]++;
            }

            var type = mission.Catalog.Get(placement.TypeId);
            var id = new UnitId(nextId++);
            units[id] = Unit.FullStrength(id, placement.Side, type, placement.Coord, placement.IsCommander);
        }

        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            if (commanderCount[side] != 1)
            {
                throw new ArgumentException($"Side {side} must have exactly one commander; got {commanderCount[side]}.", nameof(mission));
            }
        }

        return units;
    }

    /// <summary>
    /// Returns every hex the named unit can legally move to this turn. Empty
    /// when the game is over or it is not the turn of the unit's side.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The unit does not exist.</exception>
    public IReadOnlyList<HexCoord> GetLegalMoves(GameState state, UnitId id)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (!state.Units.TryGetValue(id, out var unit))
        {
            throw new InvalidOperationException($"Unit {id} does not exist.");
        }

        return MovementRules.GetReachable(state, unit);
    }

    /// <summary>
    /// Moves the named unit along the cheapest legal path to
    /// <paramref name="destination"/>, deducting movement points.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The game is over, it is not the unit's owner's turn, the unit doesn't
    /// exist, or the destination is not reachable.
    /// </exception>
    public GameState MoveUnit(GameState state, UnitId id, HexCoord destination)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more moves accepted.");
        }

        if (!state.Units.TryGetValue(id, out var unit))
        {
            throw new InvalidOperationException($"Unit {id} does not exist.");
        }

        if (unit.Side != state.NextToAct)
        {
            throw new InvalidOperationException($"It is not {unit.Side}'s turn.");
        }

        CheckQuota(state, unit);
        if (unit.HasMoved)
        {
            throw new InvalidOperationException($"Unit {id} has already moved this turn.");
        }

        if (destination == unit.Coord)
        {
            throw new InvalidOperationException("Destination is the unit's current hex.");
        }

        var path = MovementRules.FindPath(state, unit, destination)
            ?? throw new InvalidOperationException($"Unit {id} cannot reach {destination}.");

        var moved = unit with
        {
            Coord = destination,
            MovesRemaining = unit.MovesRemaining - path.TotalCost,
            HasMoved = true,
        };

        var newUnits = CopyUnits(state.Units);
        newUnits[id] = moved;

        return WithUnits(state, newUnits, unit);
    }

    /// <summary>
    /// Returns every enemy unit the named attacker can engage this turn. Empty
    /// when the game is over or it is not the turn of the attacker's side.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The unit does not exist.</exception>
    public IReadOnlyList<UnitId> GetLegalTargets(GameState state, UnitId attackerId)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (!state.Units.TryGetValue(attackerId, out var attacker))
        {
            throw new InvalidOperationException($"Unit {attackerId} does not exist.");
        }
        return AttackRules.GetLegalTargets(state, attacker);
    }

    /// <summary>
    /// Resolves an AUTO-mode attack. Applies damage to both sides, prunes
    /// destroyed units, awards F.P. per the manual's economy rules, and
    /// advances the combat RNG seed so subsequent attacks differ.
    /// </summary>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="defenderId">The unit it attacks, which fights back or may retreat.</param>
    /// <param name="weapon">
    /// <see cref="Weapon.Gun"/> to save SHELL and keep to the gun. Otherwise the
    /// unit uses its special weapon where that works, for one SHELL a shot.
    /// </param>
    /// <param name="attackerMayRetreat">
    /// True if the attacker may run from a battle it is losing, as the units of
    /// a computer player do on their own turn. The defender always may.
    /// </param>
    /// <returns>The state after the attack.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The attack is illegal under <see cref="AttackRules"/>.</exception>
    public GameState AttackUnit(GameState state, UnitId attackerId, UnitId defenderId, Weapon? weapon = null, bool attackerMayRetreat = false)
        => ReportAttack(state, attackerId, defenderId, weapon, attackerMayRetreat).After!;



    /// <summary>
    /// Does what <see cref="AttackUnit"/> does and also tells how the battle
    /// went, round by round.
    /// </summary>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="defenderId">The unit it attacks.</param>
    /// <param name="weapon">As for <see cref="AttackUnit"/>.</param>
    /// <param name="attackerMayRetreat">As for <see cref="AttackUnit"/>.</param>
    /// <returns>The rounds, the result and the game after the battle.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The attack is illegal.</exception>
    public BattleReport ReportAttack(GameState state, UnitId attackerId, UnitId defenderId, Weapon? weapon = null, bool attackerMayRetreat = false)
    {
        var (attacker, defender) = CheckAttack(state, attackerId, defenderId);
        var rng = new SeededRandomSource(state.RandomSeed);
        var used = PickWeapon(attacker, CombatResolver.WeaponsAgainst(attacker, defender), weapon);
        var battle = CombatResolver.Automatic(state, attacker, defender, used, rng, attackerMayRetreat);
        return Report(battle, result => AfterBattle(state, attacker, defender, result));
    }



    /// <summary>
    /// Does what <see cref="AttackBuilding"/> does and also tells how the battle
    /// went, round by round.
    /// </summary>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="buildingCoord">The hex of the factory.</param>
    /// <param name="weapon">As for <see cref="AttackBuilding"/>.</param>
    /// <returns>The rounds, the result and the game after the battle.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The attack is illegal.</exception>
    public BattleReport ReportAttack(GameState state, UnitId attackerId, HexCoord buildingCoord, Weapon? weapon = null)
    {
        var attacker = CheckFactoryAttack(state, attackerId, buildingCoord);
        var rng = new SeededRandomSource(state.RandomSeed);
        var used = PickWeapon(attacker, CombatResolver.WeaponsAgainstFactory(attacker), weapon);
        var battle = CombatResolver.AutomaticAgainstFactory(state, attacker, buildingCoord, used, rng);
        return Report(battle, result => AfterFactoryBattle(state, attacker, buildingCoord, result));
    }



    /// <summary>
    /// Fights an attack on a unit in the original game's NORMAL mode, in which a
    /// player, or two, give the orders round by round. Call it with no orders
    /// first, then again with one order more each time, taken from
    /// <see cref="BattleReport.Choice"/>, until the battle is over.
    /// </summary>
    /// <param name="state">The game before the battle. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="defenderId">The unit it attacks.</param>
    /// <param name="commandedSides">The side whose orders a player gives, or both sides for two players.</param>
    /// <param name="orders">All orders given in this battle, in the order they were asked for.</param>
    /// <returns>What happened so far, and either the next choice or the game after the battle.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <exception cref="InvalidOperationException">The attack or an order is illegal.</exception>
    public BattleReport CommandAttack(GameState state, UnitId attackerId, UnitId defenderId, IReadOnlyCollection<Side> commandedSides, IReadOnlyList<BattleOrder> orders)
    {
        var (attacker, defender) = CheckAttack(state, attackerId, defenderId);
        if (commandedSides is null)
        {
            throw new ArgumentNullException(nameof(commandedSides));
        }

        var battle = new Battle
        (
            Combatant.FromUnit(state, attacker, mayRetreat: true, isCommanded: commandedSides.Contains(attacker.Side)),
            Combatant.FromUnit(state, defender, mayRetreat: true, isCommanded: commandedSides.Contains(defender.Side)),
            new SeededRandomSource(state.RandomSeed),
            orders ?? throw new ArgumentNullException(nameof(orders))
        );
        return Report(battle, result => AfterBattle(state, attacker, defender, result));
    }



    /// <summary>
    /// Fights an attack on a factory with a player's orders, as
    /// <see cref="CommandAttack(GameState, UnitId, UnitId, IReadOnlyCollection{Side}, IReadOnlyList{BattleOrder})"/>
    /// does an attack on a unit. A factory cannot retreat.
    /// </summary>
    /// <param name="state">The game before the battle. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="buildingCoord">The hex of the factory.</param>
    /// <param name="commandedSides">The side whose orders a player gives, or both sides for two players.</param>
    /// <param name="orders">All orders given in this battle, in the order they were asked for.</param>
    /// <returns>What happened so far, and either the next choice or the game after the battle.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <exception cref="InvalidOperationException">The attack or an order is illegal.</exception>
    public BattleReport CommandAttack(GameState state, UnitId attackerId, HexCoord buildingCoord, IReadOnlyCollection<Side> commandedSides, IReadOnlyList<BattleOrder> orders)
    {
        var attacker = CheckFactoryAttack(state, attackerId, buildingCoord);
        if (commandedSides is null)
        {
            throw new ArgumentNullException(nameof(commandedSides));
        }

        var battle = new Battle
        (
            Combatant.FromUnit(state, attacker, mayRetreat: true, isCommanded: commandedSides.Contains(attacker.Side)),
            Combatant.FromFactory(state.Map.Tiles[buildingCoord], isCommanded: state.GetBuildingOwner(buildingCoord) is { } owner && commandedSides.Contains(owner)),
            new SeededRandomSource(state.RandomSeed),
            orders ?? throw new ArgumentNullException(nameof(orders))
        );
        return Report(battle, result => AfterFactoryBattle(state, attacker, buildingCoord, result));
    }



    private static BattleReport Report(Battle battle, Func<BattleResult, GameState> settle)
    {
        var standing = battle.Fight();
        return new BattleReport(battle.Rounds, standing, battle.Choice, battle.Choice is null ? settle(standing) : null);
    }



    private static (Unit Attacker, Unit Defender) CheckAttack(GameState state, UnitId attackerId, UnitId defenderId)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more attacks accepted.");
        }
        if (!state.Units.TryGetValue(attackerId, out var attacker))
        {
            throw new InvalidOperationException($"Attacker {attackerId} does not exist.");
        }
        if (!state.Units.TryGetValue(defenderId, out var defender))
        {
            throw new InvalidOperationException($"Defender {defenderId} does not exist.");
        }
        if (attacker.Side != state.NextToAct)
        {
            throw new InvalidOperationException($"It is not {attacker.Side}'s turn.");
        }

        CheckQuota(state, attacker);
        if (!AttackRules.CanAttack(attacker, defender))
        {
            throw new InvalidOperationException($"{attackerId} cannot attack {defenderId}.");
        }

        return (attacker, defender);
    }



    private static GameState AfterBattle(GameState state, Unit attacker, Unit defender, BattleResult result)
    {
        var updatedUnits = CopyUnits(state.Units);
        ApplyToAttacker(updatedUnits, attacker, result);
        if (result.DefenderDestroyed)
        {
            updatedUnits.Remove(defender.Id);
        }
        else
        {
            updatedUnits[defender.Id] = defender with { HitPoints = result.DefenderHitPoints, Ammo = result.DefenderAmmo };
        }

        var updatedFunds = SettleBattle(state.Funds, attacker, defender.Side, defender.Type.LossPenalty, result);

        var after = WithUnitsAndFunds(state, updatedUnits, updatedFunds, attacker, advanceSeed: true);
        return CheckVictory(after);
    }

    /// <summary>
    /// Attacks the factory at <paramref name="buildingCoord"/> with the named
    /// unit. The factory fights back
    /// (<see cref="CombatResolver.ResolveAgainstFactory"/>), and the F.P. are
    /// settled as for a battle between units. Its owner loses 1000 F.P. with it.
    /// A factory that survives is at full strength again before the next attack.
    /// </summary>
    /// <param name="state">The current game state. It is not changed.</param>
    /// <param name="attackerId">The attacking unit.</param>
    /// <param name="buildingCoord">The hex of the factory.</param>
    /// <param name="weapon">
    /// <see cref="Weapon.Gun"/> to save SHELL and keep to the gun. Otherwise the
    /// unit uses its special weapon where that works, for one SHELL a shot.
    /// </param>
    /// <returns>The state after the attack.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The attack is illegal.</exception>
    public GameState AttackBuilding(GameState state, UnitId attackerId, HexCoord buildingCoord, Weapon? weapon = null)
        => ReportAttack(state, attackerId, buildingCoord, weapon).After!;



    private static Unit CheckFactoryAttack(GameState state, UnitId attackerId, HexCoord buildingCoord)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more attacks accepted.");
        }
        if (!state.Units.TryGetValue(attackerId, out var attacker))
        {
            throw new InvalidOperationException($"Attacker {attackerId} does not exist.");
        }
        if (attacker.Side != state.NextToAct)
        {
            throw new InvalidOperationException($"It is not {attacker.Side}'s turn.");
        }

        CheckQuota(state, attacker);
        if (!AttackRules.CanAttackBuilding(state, attacker, buildingCoord))
        {
            throw new InvalidOperationException($"{attackerId} cannot attack the building at {buildingCoord}.");
        }

        return attacker;
    }



    private static GameState AfterFactoryBattle(GameState state, Unit attacker, HexCoord buildingCoord, BattleResult result)
    {
        var newHits = UpdateBuildingHits(state.BuildingHitPoints, buildingCoord, result.DefenderHitPoints);

        var newUnits = CopyUnits(state.Units);
        ApplyToAttacker(newUnits, attacker, result);

        var newFunds = SettleBattle(state.Funds, attacker, state.GetBuildingOwner(buildingCoord), EconomyRules.FactoryLossPenalty, result);

        return CheckVictory(new GameState(
            map: state.Map,
            catalog: state.Catalog,
            units: newUnits,
            buildingOwners: state.BuildingOwners,
            nextToAct: state.NextToAct,
            turnNumber: state.TurnNumber,
            phase: state.Phase,
            funds: newFunds,
            winner: state.Winner,
            randomSeed: unchecked(state.RandomSeed * 1103515245 + 12345),
            buildingHitPoints: newHits,
            buildThisTurn: state.BuildThisTurn,
            pendingProduction: state.PendingProduction,
            nextUnitId: state.NextUnitId,
            unitQuota: state.UnitQuota?.After(attacker)));
    }

    // Factories self-repair between attacks: one that survives a battle is back
    // at full HP before the next attack (even on the same turn), so only its
    // destruction is recorded. Nothing else on the board heals by itself.
    private static Dictionary<HexCoord, int> UpdateBuildingHits(
        IReadOnlyDictionary<HexCoord, int> source,
        HexCoord coord,
        int newHp)
    {
        var copy = CopyBuildingHits(source);
        if (newHp == 0)
        {
            copy[coord] = 0;
        }
        else
        {
            copy.Remove(coord);
        }
        return copy;
    }

    private static Dictionary<HexCoord, int> CopyBuildingHits(IReadOnlyDictionary<HexCoord, int> source)
    {
        var copy = new Dictionary<HexCoord, int>(source.Count);
        foreach (var kv in source)
        {
            copy[kv.Key] = kv.Value;
        }
        return copy;
    }

    private static void ApplyToAttacker(Dictionary<UnitId, Unit> units, Unit attacker, BattleResult result)
    {
        if (result.AttackerDestroyed)
        {
            units.Remove(attacker.Id);
            return;
        }

        units[attacker.Id] = attacker with
        {
            HitPoints = result.AttackerHitPoints,
            Ammo = result.AttackerAmmo,
            HasAttacked = true,
        };
    }



    private static Dictionary<Side, int> SettleBattle(
        IReadOnlyDictionary<Side, int> source,
        Unit attacker,
        Side? defenderSide,
        int defenderLossPenalty,
        BattleResult result)
    {
        var funds = CopyFunds(source);
        if (result.DefenderDestroyed)
        {
            Lose(defenderSide, defenderLossPenalty);
        }
        if (result.AttackerDestroyed)
        {
            Lose(attacker.Side, attacker.Type.LossPenalty);
        }
        if (result.AttackerEscaped)
        {
            Lose(attacker.Side, EconomyRules.RetreatPenalty);
        }
        if (result.DefenderEscaped)
        {
            Lose(defenderSide, EconomyRules.RetreatPenalty);
        }

        var winner = result.AttackerDestroyed ? defenderSide : attacker.Side;
        if (winner is { } side)
        {
            funds[side] += result.WinnerReward;
        }

        return funds;

        // F.P. never go below zero. A neutral factory has nobody to charge.
        void Lose(Side? loser, int amount)
        {
            if (loser is { } payer)
            {
                funds[payer] = Math.Max(0, funds[payer] - amount);
            }
        }
    }

    /// <summary>
    /// Orders a new unit of the catalog type <paramref name="typeId"/> at the
    /// building at <paramref name="buildingCoord"/>. The unit appears there at
    /// the start of the ordering side's next turn (see <see cref="EndTurn"/>).
    /// </summary>
    /// <remarks>
    /// Building is free: no F.P. is deducted. It is limited by the side's
    /// current F.P., which must be at least the type's
    /// <see cref="UnitTypeDefinition.ProductionCost"/>, and by one build per
    /// side per turn.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The build is illegal.</exception>
    public GameState BuildUnit(GameState state, HexCoord buildingCoord, string typeId)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more commands accepted.");
        }

        var side = state.NextToAct;
        if (state.HasBuiltThisTurn(side))
        {
            throw new InvalidOperationException($"{side} has already built a unit this turn.");
        }
        _ = ProductionRules.ValidateBuild(state, side, buildingCoord, typeId);

        // Building is FREE. A unit's ProductionCost is its F.P. *value*
        // (used for the half-value loser penalty and the kill-bounty math),
        // not the price to produce it. Funds only decide which types are
        // unlocked (checked by ValidateBuild above); throughput is capped by
        // the "one build per turn per side" rule.

        // Per the original game, ordered units do not appear on the board
        // immediately — they show up on the factory hex at the start of
        // the ordering side's next turn (materialised in EndTurn).
        var newBuildThisTurn = CopyBuildThisTurn(state.BuildThisTurn);
        newBuildThisTurn[side] = buildingCoord;
        var newPending = CopyPending(state.PendingProduction);
        newPending[side] = new PendingProductionOrder(buildingCoord, typeId);

        return new GameState(
            map: state.Map,
            catalog: state.Catalog,
            units: state.Units,
            buildingOwners: state.BuildingOwners,
            nextToAct: state.NextToAct,
            turnNumber: state.TurnNumber,
            phase: state.Phase,
            funds: state.Funds,
            winner: state.Winner,
            buildingHitPoints: state.BuildingHitPoints,
            randomSeed: state.RandomSeed,
            buildThisTurn: newBuildThisTurn,
            pendingProduction: newPending,
            nextUnitId: state.NextUnitId,
            unitQuota: state.UnitQuota);
    }

    private static Dictionary<Side, HexCoord> CopyBuildThisTurn(IReadOnlyDictionary<Side, HexCoord> source)
    {
        var copy = new Dictionary<Side, HexCoord>(source.Count);
        foreach (var kv in source)
        {
            copy[kv.Key] = kv.Value;
        }
        return copy;
    }

    private static Dictionary<Side, PendingProductionOrder> CopyPending(IReadOnlyDictionary<Side, PendingProductionOrder> source)
    {
        var copy = new Dictionary<Side, PendingProductionOrder>(source.Count);
        foreach (var kv in source)
        {
            copy[kv.Key] = kv.Value;
        }
        return copy;
    }

    /// <summary>
    /// Ends the current side's turn. Captures the cities, airports and ports
    /// its units stand on, drains fuel from the units that acted,
    /// transfers control to the other side, delivers that side's pending
    /// order, refreshes per-turn fields on its units, accrues its +100 income
    /// per owned city and airport, and checks for victory.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The game has already ended.</exception>
    public GameState EndTurn(GameState state)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more commands accepted.");
        }

        var endingSide = state.NextToAct;
        var nextSide = endingSide == Side.Blue ? Side.Red : Side.Blue;

        // 1. Capture the buildings the ending side has units on.
        var flips = CaptureRules.ComputeFlips(state, endingSide);
        var newOwners = MergeOwners(state.BuildingOwners, flips);

        // 2. Drain one fuel from every unit on the ending side that moved,
        //    attacked or was supplied.
        var fuelDrained = DrainFuelOfUnitsThatActed(state.Units, endingSide);

        // 2b. Materialise any production the incoming side ordered last
        //     turn — the unit appears on its factory hex now, at the
        //     START of that side's turn.
        var (withPending, newPending, nextUnitId) = MaterialisePendingFor(fuelDrained, state, nextSide);

        // 3. Refresh the next side's per-turn fields (including the freshly
        //    materialised unit so it gets full movement this turn).
        var refreshedUnits = RefreshUnitsForTurn(withPending, nextSide);

        // 4. Accrue income for the next side from its cities and airports.
        var newFunds = CopyFunds(state.Funds);
        newFunds[nextSide] += ComputeIncome(state.Map, newOwners, nextSide, state.BuildingHitPoints);

        // Turn number increments when Blue is about to act again (a full round).
        var newTurnNumber = nextSide == Side.Blue ? state.TurnNumber + 1 : state.TurnNumber;

        var next = new GameState(
            map: state.Map,
            catalog: state.Catalog,
            units: refreshedUnits,
            buildingOwners: newOwners,
            nextToAct: nextSide,
            turnNumber: newTurnNumber,
            phase: state.Phase,
            funds: newFunds,
            winner: state.Winner,
            randomSeed: state.RandomSeed,
            buildingHitPoints: state.BuildingHitPoints,
            buildThisTurn: null, // only meaningful within a turn, so both sides can build again
            pendingProduction: newPending,
            nextUnitId: nextUnitId,
            unitQuota: state.UnitQuota?.Renewed());

        return CheckVictory(next);
    }

    /// <summary>
    /// Supplies the named unit if it is currently eligible. Refuels, refills
    /// ammo, and (for buildings) repairs LIFE. Once per turn.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The game is over, it is not the unit's owner's turn, the unit doesn't
    /// exist, or no supply source is available.
    /// </exception>
    public GameState SupplyUnit(GameState state, UnitId id)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
        if (state.Phase != GamePhase.PlayerTurn)
        {
            throw new InvalidOperationException("Game is over; no more commands accepted.");
        }
        if (!state.Units.TryGetValue(id, out var unit))
        {
            throw new InvalidOperationException($"Unit {id} does not exist.");
        }
        if (unit.Side != state.NextToAct)
        {
            throw new InvalidOperationException($"It is not {unit.Side}'s turn.");
        }

        CheckQuota(state, unit);
        var source = SupplyRules.AvailableSource(state, unit)
            ?? throw new InvalidOperationException($"Unit {id} has no supply source available.");

        var supplied = SupplyRules.ApplySupply(unit, source);
        var newUnits = CopyUnits(state.Units);
        newUnits[id] = supplied;

        return WithUnits(state, newUnits, unit);
    }

    private static void CheckQuota(GameState state, Unit unit)
    {
        if (!state.IsWithinQuota(unit))
        {
            throw new InvalidOperationException($"{state.NextToAct} has already given orders to {state.UnitQuota!.Limit} units this turn.");
        }
    }



    private static int ComputeIncome(
        MapDefinition map,
        IReadOnlyDictionary<HexCoord, Side> owners,
        Side side,
        IReadOnlyDictionary<HexCoord, int> buildingHitPoints)
    {
        var income = 0;
        foreach (var tile in map.Tiles.Values)
        {
            if (tile.Building is not { } building)
            {
                continue;
            }
            var currentOwner = owners.TryGetValue(tile.Coord, out var o) ? o : tile.Owner;
            if (currentOwner != side)
            {
                continue;
            }
            // Destroyed buildings produce no income.
            var hp = buildingHitPoints.TryGetValue(tile.Coord, out var h) ? h : GameState.MaxBuildingHitPoints;
            if (hp <= 0)
            {
                continue;
            }
            income += EconomyRules.BuildingIncomePerTurn(building);
        }
        return income;
    }

    private static GameState CheckVictory(GameState state)
    {
        var winner = VictoryRules.DetermineWinner(state);
        if (winner is null)
        {
            return state;
        }
        return new GameState(
            map: state.Map,
            catalog: state.Catalog,
            units: state.Units,
            buildingOwners: state.BuildingOwners,
            nextToAct: state.NextToAct,
            turnNumber: state.TurnNumber,
            phase: GamePhase.GameOver,
            funds: state.Funds,
            winner: winner,
            buildingHitPoints: state.BuildingHitPoints,
            randomSeed: state.RandomSeed,
            buildThisTurn: state.BuildThisTurn,
            pendingProduction: state.PendingProduction,
            nextUnitId: state.NextUnitId,
            unitQuota: state.UnitQuota);
    }


    private static Dictionary<HexCoord, Side> MergeOwners(
        IReadOnlyDictionary<HexCoord, Side> existing,
        IReadOnlyDictionary<HexCoord, Side> additions)
    {
        var merged = new Dictionary<HexCoord, Side>(existing.Count + additions.Count);
        foreach (var kv in existing)
        {
            merged[kv.Key] = kv.Value;
        }
        foreach (var kv in additions)
        {
            merged[kv.Key] = kv.Value;
        }
        return merged;
    }

    private static Dictionary<UnitId, Unit> DrainFuelOfUnitsThatActed(IReadOnlyDictionary<UnitId, Unit> units, Side endingSide)
    {
        var drained = new Dictionary<UnitId, Unit>(units.Count);
        foreach (var kv in units)
        {
            var u = kv.Value;
            if (u.Side == endingSide && u.HasActed && u.Fuel > 0)
            {
                drained[kv.Key] = u with { Fuel = u.Fuel - 1 };
            }
            else
            {
                drained[kv.Key] = u;
            }
        }
        return drained;
    }

    private static (IReadOnlyDictionary<UnitId, Unit> Units, Dictionary<Side, PendingProductionOrder> Pending, UnitId NextUnitId)
        MaterialisePendingFor(IReadOnlyDictionary<UnitId, Unit> units, GameState state, Side incomingSide)
    {
        var pending = CopyPending(state.PendingProduction);
        if (!pending.TryGetValue(incomingSide, out var order))
        {
            return (units, pending, state.NextUnitId);
        }

        // Drop the order; if the factory has been destroyed, lost, or is
        // standing under a unit we silently abandon the production.
        // (The order was free, but it used up that turn's one build.)
        pending.Remove(incomingSide);

        if (!state.HasIntactBuilding(order.FactoryCoord)) { return (units, pending, state.NextUnitId); }
        if (state.GetBuildingOwner(order.FactoryCoord) != incomingSide) { return (units, pending, state.NextUnitId); }
        foreach (var existing in units.Values)
        {
            if (existing.Coord == order.FactoryCoord) { return (units, pending, state.NextUnitId); }
        }
        if (!state.Catalog.Contains(order.TypeId)) { return (units, pending, state.NextUnitId); }

        var type = state.Catalog.Get(order.TypeId);
        var newId = state.NextUnitId;
        var fresh = Unit.FullStrength(newId, incomingSide, type, order.FactoryCoord);
        var newUnits = CopyUnits(units);
        newUnits[newId] = fresh;
        return (newUnits, pending, new UnitId(newId.Value + 1));
    }

    private static Dictionary<UnitId, Unit> RefreshUnitsForTurn(IReadOnlyDictionary<UnitId, Unit> units, Side sideStartingTurn)
    {
        var refreshed = new Dictionary<UnitId, Unit>(units.Count);
        foreach (var kv in units)
        {
            var u = kv.Value;
            if (u.Side == sideStartingTurn)
            {
                refreshed[kv.Key] = u with
                {
                    MovesRemaining = u.MovementPoints,
                    HasMoved = false,
                    HasAttacked = false,
                    HasSupplied = false,
                };
            }
            else
            {
                refreshed[kv.Key] = u;
            }
        }
        return refreshed;
    }

    private static Dictionary<Side, int> CopyFunds(IReadOnlyDictionary<Side, int> source)
    {
        var copy = new Dictionary<Side, int>(source.Count);
        foreach (var kv in source)
        {
            copy[kv.Key] = kv.Value;
        }
        return copy;
    }

    private static Weapon PickWeapon(Unit attacker, IReadOnlyList<Weapon> available, Weapon? weapon)
    {
        if (weapon is not { } wanted)
        {
            return available[0];
        }

        return available.Contains(wanted)
            ? wanted
            : throw new InvalidOperationException($"{attacker.Id} cannot use its {wanted} weapon now.");
    }

    private static Dictionary<UnitId, Unit> CopyUnits(IReadOnlyDictionary<UnitId, Unit> source)
    {
        var copy = new Dictionary<UnitId, Unit>(source.Count);
        foreach (var kv in source)
        {
            copy[kv.Key] = kv.Value;
        }
        return copy;
    }

    private static GameState WithUnits(GameState state, IReadOnlyDictionary<UnitId, Unit> newUnits, Unit acting) =>
        new(
            map: state.Map,
            catalog: state.Catalog,
            units: newUnits,
            buildingOwners: state.BuildingOwners,
            nextToAct: state.NextToAct,
            turnNumber: state.TurnNumber,
            phase: state.Phase,
            funds: state.Funds,
            winner: state.Winner,
            randomSeed: state.RandomSeed,
            buildingHitPoints: state.BuildingHitPoints,
            buildThisTurn: state.BuildThisTurn,
            pendingProduction: state.PendingProduction,
            nextUnitId: state.NextUnitId,
            unitQuota: state.UnitQuota?.After(acting));

    private static GameState WithUnitsAndFunds(
        GameState state,
        IReadOnlyDictionary<UnitId, Unit> newUnits,
        IReadOnlyDictionary<Side, int> newFunds,
        Unit acting,
        bool advanceSeed) =>
        new(
            map: state.Map,
            catalog: state.Catalog,
            units: newUnits,
            buildingOwners: state.BuildingOwners,
            nextToAct: state.NextToAct,
            turnNumber: state.TurnNumber,
            phase: state.Phase,
            funds: newFunds,
            winner: state.Winner,
            randomSeed: advanceSeed ? unchecked(state.RandomSeed * 1103515245 + 12345) : state.RandomSeed,
            buildingHitPoints: state.BuildingHitPoints,
            buildThisTurn: state.BuildThisTurn,
            pendingProduction: state.PendingProduction,
            nextUnitId: state.NextUnitId,
            unitQuota: state.UnitQuota?.After(acting));
}
