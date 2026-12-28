using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class ReportAttackTests : IClassFixture<CatalogFixture>
{
    private static readonly GameEngine Engine = new();
    private static readonly HexCoord Factory = new(0, 1);
    private static readonly UnitId Attacker = new(1);
    private static readonly UnitId Defender = new(2);



    /// <summary>A Blue tank between a Red tank and a Red factory.</summary>
    private static GameState Board(int seed)
    {
        var tiles = MapDefinition.EnumerateCoords(3, 3)
            .Select(c => new Tile(c, Terrain.Plains, c == Factory ? BuildingKind.LandFactory : null, c == Factory ? Side.Red : null));
        var units = new[]
        {
            Unit.FullStrength(Attacker, Side.Blue, TestCatalog.Get("m1a1"), new HexCoord(0, 0), isCommander: true),
            Unit.FullStrength(Defender, Side.Red, TestCatalog.Get("t80"), new HexCoord(1, 0), isCommander: true),
        };
        return new GameState
        (
            new MapDefinition("report", 3, 3, tiles),
            TestCatalog.Catalog,
            units.ToDictionary(u => u.Id),
            new Dictionary<HexCoord, Side>(),
            Side.Blue,
            turnNumber: 1,
            phase: GamePhase.PlayerTurn,
            funds: new Dictionary<Side, int> { [Side.Blue] = 5000, [Side.Red] = 5000 },
            winner: null,
            randomSeed: seed
        );
    }



    private static void AssertRoundsLeadTo(BattleReport report)
    {
        Assert.Null(report.Choice);
        var last = report.Rounds[report.Rounds.Count - 1];
        Assert.Equal((report.Standing.AttackerHitPoints, report.Standing.DefenderHitPoints), (last.AttackerHitPoints, last.DefenderHitPoints));
        Assert.Contains(report.Rounds, round => round.AttackerOrder.Action == BattleAction.Attack || round.DefenderOrder.Action == BattleAction.Attack);
    }



    [Fact]
    public void An_automatic_battle_between_units_is_told_round_by_round()
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var state = Board(seed);
            var report = Engine.ReportAttack(state, Attacker, Defender);

            AssertRoundsLeadTo(report);
            var after = Engine.AttackUnit(state, Attacker, Defender);
            Assert.Equal(after.Units, report.After!.Units);
            Assert.Equal(after.Funds, report.After.Funds);
        }
    }



    [Fact]
    public void An_automatic_battle_with_a_factory_is_told_round_by_round()
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var state = Board(seed);
            var report = Engine.ReportAttack(state, Attacker, Factory, Weapon.Gun);

            AssertRoundsLeadTo(report);
            Assert.All(report.Rounds, round => Assert.NotEqual(Weapon.Special, round.AttackerOrder.Weapon));
            Assert.Equal(Engine.AttackBuilding(state, Attacker, Factory, Weapon.Gun).Units, report.After!.Units);
        }
    }
}
