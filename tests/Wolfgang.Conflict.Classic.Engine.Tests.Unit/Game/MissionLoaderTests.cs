using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Game;

public class MissionLoaderTests
{
    private const string Map =
        """
        "name": "tiny", "width": 2, "height": 1,
        "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 1, "r": 0, "terrain": "Plains" } ]
        """;

    private const string Funds =
        """
        "startingFunds": [ { "Blue": 1, "Red": 2 }, { "Blue": 3, "Red": 4 }, { "Blue": 5, "Red": 6 } ]
        """;

    private const string Units =
        """
        "units": [
          { "side": "Blue", "type": "m1a1", "q": 0, "r": 0, "commander": true },
          { "side": "Red", "type": "t62", "q": 1, "r": 0 }
        ]
        """;



    private static async Task<MissionDefinition> LoadAsync(string json, MissionLevel level = MissionLevel.One)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return await MissionLoader.LoadFromStreamAsync(stream, level);
    }



    [Theory]
    [InlineData(MissionLevel.One, 5000, 10000)]
    [InlineData(MissionLevel.Two, 2000, 8000)]
    [InlineData(MissionLevel.Three, 0, 5000)]
    public async Task Mission_01_starts_with_the_originals_F_P_at_each_level(MissionLevel level, int blue, int red)
    {
        var mission = await MissionLoader.LoadMission01Async(level);

        Assert.Equal(blue, mission.StartingFunds[Side.Blue]);
        Assert.Equal(red, mission.StartingFunds[Side.Red]);
    }



    [Fact]
    public async Task Mission_01_starts_at_level_1_unless_told_otherwise()
    {
        var mission = await MissionLoader.LoadMission01Async();

        Assert.Equal(5000, mission.StartingFunds[Side.Blue]);
    }



    [Fact]
    public async Task A_mission_file_gives_the_map_the_units_and_the_F_P()
    {
        var mission = await LoadAsync($"{{ {Map}, {Funds}, {Units} }}", MissionLevel.Two);

        Assert.Equal("tiny", mission.Map.Name);
        Assert.Equal(3, mission.StartingFunds[Side.Blue]);
        Assert.Equal(4, mission.StartingFunds[Side.Red]);
        Assert.Equal
        (
            [
                new UnitPlacement(Side.Blue, "m1a1", new HexCoord(0, 0), IsCommander: true),
                new UnitPlacement(Side.Red, "t62", new HexCoord(1, 0), IsCommander: false),
            ],
            mission.StartingUnits
        );
    }



    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ " + Funds + ", " + Units + " }")]
    [InlineData("{ " + Map + ", " + Units + " }")]
    [InlineData("{ " + Map + ", " + Units + ", \"startingFunds\": [ { \"Blue\": 1, \"Red\": 2 } ] }")]
    [InlineData("{ " + Map + ", " + Units + ", \"startingFunds\": [ null, null, null ] }")]
    [InlineData("{ " + Map + ", " + Units + ", \"startingFunds\": [ { \"Green\": 1 }, {}, {} ] }")]
    [InlineData("{ " + Map + ", " + Funds + " }")]
    [InlineData("{ " + Map + ", " + Funds + ", \"units\": [ null ] }")]
    [InlineData("{ " + Map + ", " + Funds + ", \"units\": [ { \"type\": \"m1a1\", \"q\": 0, \"r\": 0 } ] }")]
    [InlineData("{ " + Map + ", " + Funds + ", \"units\": [ { \"side\": \"Blue\", \"q\": 0, \"r\": 0 } ] }")]
    [InlineData("{ " + Map + ", " + Funds + ", \"units\": [ { \"side\": \"Blue\", \"type\": \"m1a1\", \"r\": 0 } ] }")]
    [InlineData("{ " + Map + ", " + Funds + ", \"units\": [ { \"side\": \"Blue\", \"type\": \"m1a1\", \"q\": 0 } ] }")]
    public async Task A_malformed_or_incomplete_mission_file_is_rejected(string json)
    {
        await Assert.ThrowsAsync<ArgumentException>("stream", () => LoadAsync(json));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task There_are_only_three_levels(int level)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("level", () => MissionLoader.LoadMission01Async((MissionLevel)level));
    }



    [Fact]
    public async Task A_missing_stream_is_rejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("stream", () => MissionLoader.LoadFromStreamAsync(null!, MissionLevel.One));
    }
}
