using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Map;

public class MapLoaderTests
{
    private const string TinyJson =
        """
        {
          "name": "tiny",
          "width": 2,
          "height": 1,
          "tiles": [
            { "q": 0, "r": 0, "terrain": "Plains" },
            { "q": 1, "r": 0, "terrain": "Forest", "building": "City", "owner": "Blue" }
          ]
        }
        """;

    [Fact]
    public void LoadFromJson_when_json_is_a_tiny_map_parses_it()
    {
        var map = MapLoader.LoadFromJson(TinyJson);

        Assert.Equal("tiny", map.Name);
        Assert.Equal(2, map.Width);
        Assert.Equal(1, map.Height);
        Assert.Equal(2, map.Tiles.Count);

        var t0 = map.Tiles[new HexCoord(0, 0)];
        Assert.Equal(Terrain.Plains, t0.Terrain);
        Assert.Null(t0.Building);
        Assert.Null(t0.Owner);

        var t1 = map.Tiles[new HexCoord(1, 0)];
        Assert.Equal(Terrain.Forest, t1.Terrain);
        Assert.Equal(BuildingKind.City, t1.Building);
        Assert.Equal(Side.Blue, t1.Owner);
    }

    [Fact]
    public void LoadFromJson_when_json_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => MapLoader.LoadFromJson(null!));
    }

    [Fact]
    public void LoadFromJson_when_json_is_malformed_throws()
    {
        Assert.Throws<ArgumentException>(() => MapLoader.LoadFromJson("{ not json"));
    }

    [Fact]
    public async Task LoadEmbeddedAsync_when_resource_is_mission01_loads_it()
    {
        var map = await MapLoader.LoadEmbeddedAsync("Wolfgang.Conflict.Classic.Engine.Maps.mission01.json");

        Assert.Equal(24, map.Width);
        Assert.Equal(12, map.Height);
        Assert.Equal(288, map.Tiles.Count);
    }

    [Fact]
    public async Task LoadEmbeddedAsync_when_resource_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => MapLoader.LoadEmbeddedAsync("Wolfgang.Conflict.Classic.Engine.Maps.does_not_exist.json"));
    }

    [Fact]
    public async Task LoadEmbeddedAsync_when_resource_is_mission01_has_one_factory_per_side()
    {
        // There is no separate HQ building in the manual's model — the
        // commander tank's "H" badge is the HQ. Each side has one Factory
        // its commander guards.
        var map = await MapLoader.LoadEmbeddedAsync("Wolfgang.Conflict.Classic.Engine.Maps.mission01.json");

        var factories = map.Tiles.Values.Where(t => t.Building == BuildingKind.LandFactory).ToList();

        Assert.Equal(2, factories.Count);
        Assert.Contains(factories, t => t.Owner == Side.Blue);
        Assert.Contains(factories, t => t.Owner == Side.Red);
        Assert.DoesNotContain(map.Tiles.Values, t => t.Building == BuildingKind.Hq);
    }

    [Fact]
    public async Task Mission_01_has_a_neutral_airport_equally_near_to_each_air_factory()
    {
        var map = await MapLoader.LoadEmbeddedAsync("Wolfgang.Conflict.Classic.Engine.Maps.mission01.json");

        var airports = map.Tiles.Values.Where(t => t.Building == BuildingKind.Airport).ToList();
        var airFactories = map.Tiles.Values.Where(t => t.Building == BuildingKind.AirFactory).ToList();

        Assert.Equal(2, airports.Count);
        Assert.All(airports, a => Assert.Null(a.Owner));
        Assert.All(airFactories, f => Assert.Equal(7, airports.Min(a => a.Coord.DistanceTo(f.Coord))));
    }



    [Fact]
    public void LoadFromJson_when_json_is_the_null_literal_throws_ArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => MapLoader.LoadFromJson("null"));

        Assert.Equal("json", ex.ParamName);
    }

    [Fact]
    public void LoadFromJson_when_tiles_array_is_missing_throws_ArgumentException()
    {
        const string json = """{ "name": "no-tiles", "width": 1, "height": 1 }""";

        var ex = Assert.Throws<ArgumentException>(() => MapLoader.LoadFromJson(json));

        Assert.Contains("'tiles'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_stream_is_null_throws_ArgumentNullException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => MapLoader.LoadFromStreamAsync(null!));

        Assert.Equal("stream", ex.ParamName);
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_json_is_malformed_throws_ArgumentException_wrapping_JsonException()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("{ not json"));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => MapLoader.LoadFromStreamAsync(stream));

        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_json_is_the_null_literal_throws_ArgumentException()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("null"));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => MapLoader.LoadFromStreamAsync(stream));

        Assert.Equal("stream", ex.ParamName);
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_json_is_a_tiny_map_parses_it()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(TinyJson));

        var map = await MapLoader.LoadFromStreamAsync(stream);

        Assert.Equal("tiny", map.Name);
        Assert.Equal(2, map.Tiles.Count);
    }

    [Fact]
    public async Task LoadEmbeddedAsync_when_resourceName_is_null_throws_ArgumentNullException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => MapLoader.LoadEmbeddedAsync(null!));

        Assert.Equal("resourceName", ex.ParamName);
    }



    [Theory]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0 } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": null } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": 0 } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": 99 } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "99" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Lava" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains", "building": 7 } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains", "building": "99" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains", "building": "City", "owner": "99" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains", "building": "City", "owner": "Green" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "r": 0, "terrain": "Plains" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "terrain": "Plains" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ null ] }""")]
    [InlineData("""{ "name": "m", "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 5, "r": 5, "terrain": "Plains" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1 }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ null ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "side": "Blue", "units": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "LandFactory", "units": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "LandFactory", "side": "Blue" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "LandFactory", "side": "Blue", "units": [ null ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "99", "side": "Blue", "units": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "LandFactory", "side": "99", "units": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ], "buildLists": [ { "building": "LandFactory", "side": "Blue", "units": [] }, { "building": "LandFactory", "side": "Blue", "units": [] } ] }""")]
    public async Task A_map_with_a_missing_or_invalid_value_is_rejected_naming_the_public_parameter(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var fromJson = Assert.Throws<ArgumentException>(() => MapLoader.LoadFromJson(json));
        var fromStream = await Assert.ThrowsAsync<ArgumentException>(() => MapLoader.LoadFromStreamAsync(stream));

        Assert.Equal("json", fromJson.ParamName);
        Assert.Equal("stream", fromStream.ParamName);
    }



    [Fact]
    public void Openings_are_read_by_side()
    {
        var map = MapLoader.LoadFromJson("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 0, "r": 0, "toQ": 0, "toR": 1 } ] } ] }""");

        Assert.Equal([Side.Red], map.Openings.Keys);
        Assert.Equal([new OpeningMove(new HexCoord(0, 0), new HexCoord(0, 1))], map.Openings[Side.Red]);
    }



    [Fact]
    public void A_map_without_openings_has_none()
    {
        var map = MapLoader.LoadFromJson("""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" } ] }""");

        Assert.Empty(map.Openings);
    }



    [Theory]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ null ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "moves": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red" } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "99", "moves": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [] }, { "side": "Red", "moves": [] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ null ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ {  "r": 0, "toQ": 0, "toR": 1 } ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 0,  "toQ": 0, "toR": 1 } ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 0, "r": 0,  "toR": 1 } ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 0, "r": 0, "toQ": 0 } ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 0, "r": 0, "toQ": 5, "toR": 0 } ] } ] }""")]
    [InlineData("""{ "name": "m", "width": 1, "height": 2, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains" }, { "q": 0, "r": 1, "terrain": "Plains" } ], "openings": [ { "side": "Red", "moves": [ { "q": 5, "r": 0, "toQ": 0, "toR": 0 } ] } ] }""")]
    public void An_incomplete_repeated_or_impossible_opening_is_rejected(string json)
    {
        Assert.Throws<ArgumentException>("json", () => MapLoader.LoadFromJson(json));
    }



    [Theory]
    [InlineData("LandFactory")]
    [InlineData("AirFactory")]
    public void A_factory_without_an_owner_is_refused(string factory)
    {
        static string Map(string building, string owner)
            => $$"""{ "name": "m", "width": 1, "height": 1, "tiles": [ { "q": 0, "r": 0, "terrain": "Plains", "building": "{{building}}", "owner": {{owner}} } ] }""";

        var refused = Assert.Throws<ArgumentException>(() => MapLoader.LoadFromJson(Map(factory, "null")));
        Assert.Contains("The factory at (0,0) has no 'owner'", refused.Message, StringComparison.Ordinal);

        Assert.Equal(Side.Red, MapLoader.LoadFromJson(Map(factory, "\"Red\"")).Tiles[new HexCoord(0, 0)].Owner);
        Assert.Null(MapLoader.LoadFromJson(Map("City", "null")).Tiles[new HexCoord(0, 0)].Owner);
    }
}
