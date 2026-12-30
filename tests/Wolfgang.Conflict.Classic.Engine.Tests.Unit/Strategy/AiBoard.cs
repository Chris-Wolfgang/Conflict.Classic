using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Strategy;

/// <summary>
/// A board for tests of the computer player: 24 columns by 5 rows of plains.
/// Column 12 is a river with one bridge, so there are two land areas. The
/// commanders stand in far corners, Red's in the right-hand area.
/// Hexes are written as column and row, both from 0.
/// </summary>
internal sealed class AiBoard
{
    private const int Columns = 24;
    private const int Rows = 5;
    private const int RiverColumn = 12;
    private const int BridgeRow = 2;

    private static readonly Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> BuildLists = new()
    {
        [(BuildingKind.AirFactory, Side.Red)] = ["red-infantry", "red-commando", "mi24", "su17", "mig29"],
        [(BuildingKind.LandFactory, Side.Red)] = ["red-infantry", "red-commando", "brdm2", "sa8", "t80"],
    };

    private readonly Dictionary<HexCoord, (BuildingKind Kind, Side? Owner)> _buildings = [];
    private readonly List<Unit> _units = [];



    public AiBoard()
    {
        BlueCommander = Add("m1a1", 0, 0, isCommander: true);
        Add("t80", 23, 4, isCommander: true);
    }



    public UnitId BlueCommander { get; }

    public int RedFunds { get; set; }

    public int Turn { get; set; } = 2;

    /// <summary>How many units may act each turn; all of them if null.</summary>
    public int? UnitsPerTurn { get; set; }

    public Dictionary<Side, IReadOnlyList<OpeningMove>> Openings { get; } = [];

    public Dictionary<Side, HexCoord> BuiltThisTurn { get; } = [];

    public Dictionary<Side, PendingProductionOrder> Pending { get; } = [];



    public static HexCoord At(int column, int row) => new(column, row - (column / 2));



    /// <summary>Adds a unit of the side its type belongs to.</summary>
    public UnitId Add(string type, int column, int row, int life = 15, int? fuel = null, bool done = false, bool moved = false, bool isCommander = false)
    {
        var definition = TestCatalog.Get(type);
        var unit = Unit.FullStrength(new UnitId(_units.Count + 1), definition.Side!.Value, definition, At(column, row), isCommander);
        _units.Add(unit with
        {
            HitPoints = life,
            Fuel = fuel ?? unit.Fuel,
            HasMoved = done || moved,
            HasAttacked = done,
        });
        return unit.Id;
    }



    public HexCoord Add(BuildingKind building, int column, int row, Side? owner = null)
    {
        _buildings.Add(At(column, row), (building, owner));
        return At(column, row);
    }



    public GameState ToState(IReadOnlyDictionary<HexCoord, int>? buildingHitPoints = null)
    {
        var tiles = MapDefinition
            .EnumerateCoords(Columns, Rows)
            .Select(hex => _buildings.TryGetValue(hex, out var building)
                ? new Tile(hex, Terrain.Plains, building.Kind, building.Owner)
                : new Tile(hex, TerrainAt(hex), Building: null, Owner: null));

        return new GameState
        (
            new MapDefinition("ai", Columns, Rows, tiles, BuildLists, Openings),
            TestCatalog.Catalog,
            _units.ToDictionary(unit => unit.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Red,
            Turn,
            GamePhase.PlayerTurn,
            new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = RedFunds },
            winner: null,
            randomSeed: 1,
            buildingHitPoints: buildingHitPoints,
            buildThisTurn: BuiltThisTurn,
            pendingProduction: Pending,
            unitQuota: UnitsPerTurn is { } limit ? new UnitQuota(limit) : null
        );
    }



    private static Terrain TerrainAt(HexCoord hex)
    {
        if (hex.Q != RiverColumn)
        {
            return Terrain.Plains;
        }

        return hex == At(RiverColumn, BridgeRow) ? Terrain.Bridge : Terrain.River;
    }
}
