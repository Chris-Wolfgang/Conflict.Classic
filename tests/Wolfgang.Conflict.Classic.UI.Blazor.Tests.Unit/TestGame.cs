using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

/// <summary>
/// A small 8 x 3 board on which every kind of click has a target: the Blue
/// tank stands next to a Red tank and the Red land factory, and the Blue
/// infantry stands on a city.
/// </summary>
internal static class TestGame
{
    public static readonly HexCoord BlueLandFactory = new(0, 0);
    public static readonly HexCoord BlueAirFactory = new(0, 1);
    public static readonly HexCoord City = new(1, 1);
    public static readonly HexCoord RedLandFactory = new(4, -1);
    public static readonly HexCoord EmptyNextToTank = new(3, 1);
    public static readonly HexCoord EmptyFarAway = new(7, -1);

    public static readonly UnitId BlueCommander = new(1);
    public static readonly UnitId BlueTank = new(2);
    public static readonly UnitId BlueInfantry = new(3);
    public static readonly UnitId RedCommander = new(4);
    public static readonly UnitId RedTank = new(5);



    private static readonly Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> BuildLists = new()
    {
        [(BuildingKind.LandFactory, Side.Blue)] = ["us-infantry", "us-commando", "m151", "m247", "m60a3", "m48"],
        [(BuildingKind.AirFactory, Side.Blue)] = ["us-infantry", "ah1s", "ah64", "f4e", "a10", "f16c"],
        [(BuildingKind.LandFactory, Side.Red)] = ["red-infantry", "t62"],
    };



    public static async Task<GameState> CreateAsync()
    {
        var catalog = await UnitCatalog.LoadEmbeddedAsync();
        var buildings = new Dictionary<HexCoord, (BuildingKind Kind, Side? Owner)>
        {
            [BlueLandFactory] = (BuildingKind.LandFactory, Side.Blue),
            [BlueAirFactory] = (BuildingKind.AirFactory, Side.Blue),
            [City] = (BuildingKind.City, null),
            [RedLandFactory] = (BuildingKind.LandFactory, Side.Red),
        };
        var tiles = MapDefinition
            .EnumerateCoords(8, 3)
            .Select(c => buildings.TryGetValue(c, out var b)
                ? new Tile(c, Terrain.Plains, b.Kind, b.Owner)
                : new Tile(c, Terrain.Plains, Building: null, Owner: null));

        return new GameState
        (
            new MapDefinition("Mission 01: First Strike", 8, 3, tiles, BuildLists),
            catalog,
            new[]
            {
                Unit.FullStrength(BlueCommander, Side.Blue, catalog.Get("m1a1"), new HexCoord(1, 0), isCommander: true),
                Unit.FullStrength(BlueTank, Side.Blue, catalog.Get("m60a3"), new HexCoord(3, 0)),
                Unit.FullStrength(BlueInfantry, Side.Blue, catalog.Get("us-infantry"), City),
                Unit.FullStrength(RedCommander, Side.Red, catalog.Get("t80"), new HexCoord(7, -2), isCommander: true),
                Unit.FullStrength(RedTank, Side.Red, catalog.Get("t62"), new HexCoord(4, 0)),
            }.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            GamePhase.PlayerTurn,
            new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = 5000 },
            winner: null,
            randomSeed: 1
        );
    }



    /// <summary>
    /// The same state with the first random seed for which an attack by the Blue
    /// tank ends as <paramref name="outcome"/> asks. A battle has many possible
    /// courses, so a test names the one it is about.
    /// </summary>
    public static GameState WithSeedFor(this GameState state, UnitId target, Weapon weapon, Func<GameState, bool> outcome)
        => state.WithSeedFor(s => new GameEngine().AttackUnit(s, BlueTank, target, weapon), outcome);

    /// <summary>As the other overload, for an attack on the Red land factory.</summary>
    public static GameState WithSeedForFactory(this GameState state, Weapon weapon, Func<GameState, bool> outcome)
        => state.WithSeedFor(s => new GameEngine().AttackBuilding(s, BlueTank, RedLandFactory, weapon), outcome);

    private static GameState WithSeedFor(this GameState state, Func<GameState, GameState> attack, Func<GameState, bool> outcome)
        => Enumerable.Range(1, 1000).Select(seed => state.With(randomSeed: seed)).First(s => outcome(attack(s)));



    /// <summary>A copy of <paramref name="state"/> with the given parts replaced.</summary>
    public static GameState With
    (
        this GameState state,
        IEnumerable<Unit>? units = null,
        IReadOnlyDictionary<HexCoord, int>? buildingHitPoints = null,
        GamePhase? phase = null,
        Side? nextToAct = null,
        Side? winner = null,
        int? randomSeed = null
    ) => new
    (
        state.Map,
        state.Catalog,
        units?.ToDictionary(u => u.Id) ?? state.Units,
        state.BuildingOwners,
        nextToAct ?? state.NextToAct,
        state.TurnNumber,
        phase ?? state.Phase,
        state.Funds,
        winner ?? state.Winner,
        randomSeed ?? state.RandomSeed,
        buildingHitPoints ?? state.BuildingHitPoints,
        state.BuildThisTurn,
        state.PendingProduction,
        unitQuota: state.UnitQuota
    );



    /// <summary>A copy of <paramref name="state"/> with one unit changed.</summary>
    public static GameState WithUnit(this GameState state, UnitId id, Func<Unit, Unit> change)
        => state.With(units: state.Units.Values.Select(u => u.Id == id ? change(u) : u));



    /// <summary>A copy of <paramref name="state"/> in which the building at <paramref name="coord"/> is destroyed.</summary>
    public static GameState WithDestroyed(this GameState state, HexCoord coord)
        => state.With(buildingHitPoints: new Dictionary<HexCoord, int> { [coord] = 0 });
}
