using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>
/// Plays with the tactics of the original game's computer player. It gives one
/// unit one order at a time and starts again from the top of its list after each:
/// build, guard its commander, guard its factories, repair, hunt the enemy
/// commander, raid enemy factories, strike from the air, capture, advance. On the
/// first turn it plays the map's opening moves, if there are any. When only a few
/// units may act each turn, a long opening goes on in the next turns, and a unit
/// is supplied only as part of its own order or because it needs repairs.
/// </summary>
/// <remarks>
/// It differs from the original on purpose where that gets stuck or wastes
/// units. It follows real routes, tries the next damaged unit when the first can't
/// get anywhere, leaves a unit where it is being repaired, and goes for the enemy
/// commander when no building is left to take. Units step back from the enemy
/// commander for one that can fight it, and take turns to advance when only a few
/// may act each turn.
/// </remarks>
public sealed class OriginalAiStrategy : IPlayerStrategy
{
    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public Task<StrategyAction> ChooseNextActionAsync(GameState state, Side side, CancellationToken cancellationToken = default)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new Orders(state, side).Next());
    }



    /// <summary>The orders one side can give in one state of the game.</summary>
    private sealed class Orders
    {
        /// <summary>A unit with less LIFE than this goes for repairs.</summary>
        private const int DamagedBelow = 10;

        /// <summary>A unit with this many turns of FUEL or fewer goes to refuel.</summary>
        private const int LowFuel = 3;

        /// <summary>The computer player keeps its units and factories together below this number.</summary>
        private const int MaxForces = 16;

        /// <summary>Below this many F.P. it saves instead of building infantry.</summary>
        private const int MinFundsToBuild = 800;

        private readonly GameState _state;
        private readonly Side _side;
        private readonly LandAreas _areas;
        private readonly List<Unit> _own;
        private readonly List<Unit> _enemies;
        private readonly List<Tile> _buildings;



        public Orders(GameState state, Side side)
        {
            _state = state;
            _side = side;
            _areas = new LandAreas(state.Map);
            _own = UnitsOf(own: true);
            _enemies = UnitsOf(own: false);
            _buildings = state.Map.Tiles.Values
                .Where(tile => state.HasIntactBuilding(tile.Coord))
                .OrderBy(tile => tile.Coord.Q)
                .ThenBy(tile => tile.Coord.R)
                .ToList();

            List<Unit> UnitsOf(bool own) => state.Units.Values
                .Where(unit => unit.Side == side == own)
                .OrderBy(unit => unit.Id.Value)
                .ToList();
        }



        public StrategyAction Next()
            => Supply(_state.UnitQuota is null ? _own : _own.Where(unit => unit.HasActed))
                ?? AttackAfterMoving()
                ?? Build()
                ?? SupplyFirst(Order())
                ?? Supply(_own)
                ?? StrategyAction.EndTurn;



        private StrategyAction? Order()
            => Open()
                ?? GuardCommander()
                ?? GuardFactories()
                ?? Supply(_own.Where(NeedsRepair))
                ?? Repair()
                ?? HuntCommander()
                ?? RaidFactories()
                ?? StrikeFromTheAir()
                ?? Capture()
                ?? Advance()
                ?? MakeRoom();



        /// <summary>A unit that can use supplies where it stands takes them before it carries out an order.</summary>
        private StrategyAction? SupplyFirst(StrategyAction? order)
            => order is null ? null : Supply(_own.Where(unit => unit.Id == order.UnitId)) ?? order;



        private StrategyAction? Supply(IEnumerable<Unit> units)
            => units
                .Where(unit => SupplyRules.HelpsNow(_state, unit))
                .Select(unit => StrategyAction.Supply(unit.Id))
                .FirstOrDefault();



        /// <summary>A unit that has moved finishes its order by attacking what it now stands beside.</summary>
        private StrategyAction? AttackAfterMoving()
            => FirstOrder(_own.Where(unit => unit is { HasMoved: true, HasAttacked: false }), AttackBeside);



        private StrategyAction? Build()
        {
            if (_state.HasBuiltThisTurn(_side)
                || _state.PendingProduction.ContainsKey(_side)
                || _state.Funds[_side] < MinFundsToBuild
                || _own.Count + FactoriesOf(_side).Count() >= MaxForces
                || !ProductionRules.CanSideProduce(_state, _side))
            {
                return null;
            }

            return FactoriesOf(_side)
                .Where(factory => _state.GetUnitAt(factory.Coord) is null)
                .Select(factory => BuildAt(factory.Coord, factory.Building!.Value))
                .FirstOrDefault(build => build is not null);
        }



        /// <summary>
        /// At first the original plays the map's opening, then gives its
        /// other units their usual orders.
        /// </summary>
        private StrategyAction? Open()
        {
            if (!_state.Map.Openings.TryGetValue(_side, out var moves) || _state.TurnNumber > TurnsFor(moves.Count))
            {
                return null;
            }

            return moves
                .Select(move => _own.Find(own => own.Coord == move.From && CanAct(own)) is { } unit
                    && MovementRules.FindPath(_state, unit, move.To) is not null
                        ? StrategyAction.Move(unit.Id, move.To)
                        : null)
                .FirstOrDefault(move => move is not null);
        }



        private int TurnsFor(int moves) => _state.UnitQuota is { } quota ? (moves + quota.Limit - 1) / quota.Limit : 1;



        private StrategyAction? BuildAt(HexCoord factory, BuildingKind kind)
        {
            var unlocked = ProductionRules.AffordableAt(_state, kind, _side);
            var needsAntiAir = NeedsAntiAir();
            var type = unlocked.LastOrDefault(t => needsAntiAir ? IsForAirDefense(t) : IsForGroundAttack(t))
                ?? unlocked.LastOrDefault(t => t.Category == UnitCategory.Commando);
            return type is null ? null : StrategyAction.Build(factory, type.Id);
        }



        /// <summary>
        /// Compares the two forces as the original does, factories counted as
        /// ground units: the enemy's aircraft are answered unless the ground is
        /// the bigger worry.
        /// </summary>
        private bool NeedsAntiAir()
        {
            var enemyAircraft = _enemies.Count(IsAircraft);
            var airLead = enemyAircraft - _own.Count(IsAircraft);
            var groundLead = _enemies.Count(IsGround) + FactoriesOf(Opponent).Count()
                - _own.Count(IsGround) - FactoriesOf(_side).Count();
            return enemyAircraft > 0 && (airLead >= 0 || (groundLead < 0 && airLead >= groundLead));
        }



        private static bool IsForAirDefense(UnitTypeDefinition type)
            => type.Category is UnitCategory.Fighter or UnitCategory.FlakPanzer or UnitCategory.Helicopter;



        private static bool IsForGroundAttack(UnitTypeDefinition type)
            => type.Category is UnitCategory.Attacker or UnitCategory.Helicopter or UnitCategory.BattleMissileLauncher or UnitCategory.BattleTank
                || type is { Category: UnitCategory.FlakPanzer, SpecialWeapon: null };



        // As in the original, each guard order looks at one threat only. Answering
        // every threat would leave no unit for the orders further down.
        private StrategyAction? GuardCommander()
            => _own.FirstOrDefault(unit => unit.IsCommander) is { } commander
                ? FirstOrder(ThreatsTo(commander.Coord).Where(enemy => !GoodMatchups.IsGood(commander.Type, enemy.Type)).Take(1), AttackWithAny)
                : null;



        private StrategyAction? GuardFactories()
            => FirstOrder(FactoriesOf(_side).SelectMany(factory => ThreatsTo(factory.Coord)).Take(1), AttackWithAny);



        /// <summary>The enemies that can get next to a hex in one turn, as the original judges it: by straight distance.</summary>
        private IEnumerable<Unit> ThreatsTo(HexCoord hex)
            => _enemies.Where(enemy => enemy.Coord.DistanceTo(hex) - 1 <= enemy.MovementPoints
                && (IsAircraft(enemy) || _areas.AreConnected(enemy.Coord, hex)));



        private StrategyAction? Repair()
            => FirstOrder(_own.Where(unit => CanAct(unit) && NeedsRepair(unit) && !IsAtItsRepairPlace(unit)), GoForRepair);



        private StrategyAction? GoForRepair(Unit unit)
        {
            var place = _buildings
                .Where(building => building.Building == RepairPlaceOf(unit)
                    && (IsAircraft(unit) || _areas.AreConnected(unit.Coord, building.Coord))
                    && (_state.GetUnitAt(building.Coord) is not { } guest || CanMakeWay(guest)))
                .OrderBy(building => building.Coord.DistanceTo(unit.Coord))
                .FirstOrDefault();
            if (place is null)
            {
                return null;
            }

            return _state.GetUnitAt(place.Coord) is { } occupant
                ? CaptureWith(occupant) ?? AdvanceWith(occupant)
                : MoveToward(unit, place.Coord);
        }



        private bool CanMakeWay(Unit unit)
            => unit.Side == _side && !unit.IsCommander && CanAct(unit) && !NeedsRepair(unit);



        private StrategyAction? HuntCommander()
            => FirstOrder(_enemies.Where(enemy => enemy.IsCommander), AttackWithAny);



        private StrategyAction? RaidFactories()
            => FactoriesOf(Opponent)
                .Where(factory => _state.GetUnitAt(factory.Coord) is null)
                .Select(factory => FirstOrder
                (
                    Free().Where(unit => IsInRange(unit, factory.Coord) && GoodMatchups.IsGoodAgainstFactory(unit.Type)),
                    unit => MoveToward(unit, factory.Coord) ?? AttackBeside(unit)
                ))
                .FirstOrDefault(order => order is not null);



        private StrategyAction? StrikeFromTheAir()
            => FirstOrder(_enemies, enemy => AttackWith(Free().Where(IsAircraft), enemy));



        /// <summary>Takes the building nearest to home that its area still lacks, with the unit nearest to it.</summary>
        private StrategyAction? Capture()
            => PlacesNearHome()
                .Select(place => FirstOrder
                (
                    Free()
                        .Where(unit => CanCapture(unit, place))
                        .OrderBy(unit => unit.Coord.DistanceTo(place)),
                    unit => Take(unit, place)
                ))
                .FirstOrDefault(order => order is not null);



        private StrategyAction? CaptureWith(Unit unit)
            => PlacesNearHome()
                .Where(place => CanCapture(unit, place))
                .Select(place => Take(unit, place))
                .FirstOrDefault(order => order is not null);



        private bool CanCapture(Unit unit, HexCoord place)
            => !unit.IsCommander && (IsAircraft(unit) || _areas.AreConnected(unit.Coord, place));



        private IEnumerable<HexCoord> PlacesNearHome()
        {
            var homes = FactoriesOf(_side)
                .Select(factory => factory.Coord)
                .Concat(_own.Where(unit => unit.IsCommander).Select(unit => unit.Coord))
                .Take(1)
                .ToList();
            return homes.SelectMany(home => PlacesToTake()
                .Where(place => _areas.AreConnected(home, place))
                .OrderBy(place => place.DistanceTo(home)));
        }



        private StrategyAction? Advance()
            => FirstOrder(TakingTurns(Free().Where(unit => !unit.IsCommander).ToList()), AdvanceWith);



        /// <summary>
        /// When only a few units may act each turn, a different unit goes first
        /// each turn. Otherwise the first few would use up every turn.
        /// </summary>
        private IEnumerable<Unit> TakingTurns(List<Unit> units)
        {
            var first = _state.UnitQuota is { } quota && units.Count > 0 ? _state.TurnNumber * quota.Limit % units.Count : 0;
            return units
                .Skip(first)
                .Concat(units.Take(first));
        }



        /// <summary>
        /// A unit that is no match for the enemy commander but stands beside it
        /// steps back, so that one that is can get there.
        /// </summary>
        private StrategyAction? MakeRoom()
        {
            var commander = _enemies.Find(enemy => enemy.IsCommander);
            if (commander is null || !Free().Any(unit => !unit.IsCommander && IsMatch(unit) && unit.Coord.DistanceTo(commander.Coord) > 1))
            {
                return null;
            }

            return FirstOrder(Free().Where(unit => !unit.IsCommander && !IsMatch(unit) && unit.Coord.DistanceTo(commander.Coord) == 1), StepBack);

            bool IsMatch(Unit unit) => GoodMatchups.IsGood(unit.Type, commander.Type);

            StrategyAction? StepBack(Unit unit) => MovementRules
                .GetReachable(_state, unit)
                .Where(hex => hex.DistanceTo(commander.Coord) > 1)
                .OrderByDescending(hex => hex.DistanceTo(commander.Coord))
                .Select(hex => StrategyAction.Move(unit.Id, hex))
                .FirstOrDefault();
        }



        /// <summary>
        /// Sends a unit to the nearest building left to take, a ground unit to its
        /// own area first. With none left it goes for the enemy commander.
        /// </summary>
        private StrategyAction? AdvanceWith(Unit unit)
        {
            var places = PlacesToTake()
                .OrderByDescending(place => IsAircraft(unit) || _areas.AreConnected(unit.Coord, place))
                .ThenBy(place => place.DistanceTo(unit.Coord));
            var commander = _enemies
                .Where(enemy => enemy.IsCommander && !GoodMatchups.IsSupply(unit.Type))
                .Select(enemy => enemy.Coord);
            return places
                .Concat(commander)
                .Select(goal => Take(unit, goal))
                .FirstOrDefault(order => order is not null)
                ?? AttackBeside(unit);
        }



        /// <summary>Moves toward a goal, or attacks the enemy that stands on it once the unit is there.</summary>
        private StrategyAction? Take(Unit unit, HexCoord goal)
            => MoveToward(unit, goal) ?? FirstOrder(_enemies.Where(enemy => enemy.Coord == goal && AttackRules.CanAttack(unit, enemy)), enemy => AttackWith([unit], enemy));



        private IEnumerable<HexCoord> PlacesToTake()
            => _buildings
                .Where(tile => CaptureRules.IsCapturable(tile.Building!.Value)
                    && _state.GetBuildingOwner(tile.Coord) != _side
                    && _state.GetUnitAt(tile.Coord)?.Side != _side)
                .Select(tile => tile.Coord);



        private StrategyAction? AttackWithAny(Unit enemy) => AttackWith(_own.Where(CanAct), enemy);



        /// <summary>Sends the first of the units that suits the enemy and has it in range.</summary>
        private StrategyAction? AttackWith(IEnumerable<Unit> units, Unit enemy)
            => FirstOrder
            (
                units.Where(unit => IsInRange(unit, enemy.Coord) && GoodMatchups.IsGood(unit.Type, enemy.Type)),
                unit => AttackRules.CanAttack(unit, enemy)
                    ? StrategyAction.Attack(unit.Id, enemy.Id)
                    : MoveToward(unit, enemy.Coord)
            );



        /// <summary>
        /// Attacks from where the unit stands, if it suits anything there: the enemy
        /// commander, else a factory, else the unit with the best outlook.
        /// </summary>
        private StrategyAction? AttackBeside(Unit unit)
        {
            var targets = AttackRules
                .GetLegalTargets(_state, unit)
                .Select(id => _state.Units[id])
                .Where(enemy => GoodMatchups.IsGood(unit.Type, enemy.Type))
                .OrderByDescending(enemy => enemy.IsCommander)
                .ThenByDescending(enemy => (int)RelationsTable.Outlook(unit, enemy))
                .ToList();
            if (targets.Count > 0 && targets[0].IsCommander)
            {
                return StrategyAction.Attack(unit.Id, targets[0].Id);
            }

            var raid = AttackRules
                .GetAttackableBuildings(_state, unit)
                .Where(hex => GoodMatchups.IsGoodAgainstFactory(unit.Type) && _state.GetUnitAt(hex) is null)
                .Select(hex => StrategyAction.AttackBuilding(unit.Id, hex))
                .FirstOrDefault();
            return raid ?? (targets.Count > 0 ? StrategyAction.Attack(unit.Id, targets[0].Id) : null);
        }



        private StrategyAction? MoveToward(Unit unit, HexCoord goal)
            => RoutePlanner.NextStop(_state, unit, goal) is { } stop ? StrategyAction.Move(unit.Id, stop) : null;



        private static StrategyAction? FirstOrder(IEnumerable<Unit> units, Func<Unit, StrategyAction?> order)
            => units
                .Select(order)
                .FirstOrDefault(action => action is not null);



        /// <summary>The units that can take an order that is not urgent; one under repair stays there.</summary>
        private IEnumerable<Unit> Free()
            => _own.Where(unit => CanAct(unit) && !(NeedsRepair(unit) && IsAtItsRepairPlace(unit)));



        // A unit gets one order per turn, so one that has moved or attacked is done.
        private bool CanAct(Unit unit) => unit is { HasMoved: false, HasAttacked: false, Fuel: > 0 } && _state.IsWithinQuota(unit);



        private static bool NeedsRepair(Unit unit) => unit.HitPoints < DamagedBelow || unit.Fuel is > 0 and <= LowFuel;



        private bool IsAtItsRepairPlace(Unit unit)
            => _buildings.Exists(building => building.Coord == unit.Coord && building.Building == RepairPlaceOf(unit));



        private static BuildingKind RepairPlaceOf(Unit unit) => IsAircraft(unit) ? BuildingKind.Airport : BuildingKind.City;



        /// <summary>The original ignores terrain here: a target counts as in range by straight distance.</summary>
        private static bool IsInRange(Unit unit, HexCoord target) => unit.Coord.DistanceTo(target) <= unit.MovementPoints;



        /// <summary>The standing factories of a side, the air factory first.</summary>
        private IEnumerable<Tile> FactoriesOf(Side side)
            => _buildings
                .Where(tile => tile.Building is BuildingKind.AirFactory or BuildingKind.LandFactory && _state.GetBuildingOwner(tile.Coord) == side)
                .OrderBy(tile => tile.Building == BuildingKind.AirFactory ? 0 : 1);



        private Side Opponent => _side == Side.Blue ? Side.Red : Side.Blue;



        private static bool IsAircraft(Unit unit) => unit.Type.MovementDomain is MovementDomain.Helicopter or MovementDomain.Fighter;



        private static bool IsGround(Unit unit) => !IsAircraft(unit);
    }
}
