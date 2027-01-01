using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;

namespace Wolfgang.Conflict.Classic.Engine.Map;

/// <summary>
/// Loads <see cref="MapDefinition"/> instances from the verbose JSON map format.
/// </summary>
/// <remarks>
/// JSON shape:
/// <code>
/// {
///   "name": "Mission 01: First Strike",
///   "width": 12,
///   "height": 10,
///   "buildLists": [
///     { "building": "LandFactory", "side": "Blue", "units": ["us-infantry", "m1a1"] },
///     ...
///   ],
///   "openings": [
///     { "side": "Red", "moves": [ { "q": 5, "r": 1, "toQ": 4, "toR": 3 } ] }
///   ],
///   "tiles": [
///     { "q": 0, "r": 0, "terrain": "Plains", "building": null, "owner": null },
///     ...
///   ]
/// }
/// </code>
/// </remarks>
public static class MapLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    /// <summary>Loads a map from a JSON string.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="ArgumentException">The JSON is malformed or violates map rules.</exception>
    public static MapDefinition LoadFromJson(string json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }

        MapDocument? doc;
        try
        {
            doc = JsonSerializer.Deserialize<MapDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Map JSON is malformed.", nameof(json), ex);
        }

        if (doc is null)
        {
            throw new ArgumentException("Map JSON is empty.", nameof(json));
        }

        return Build(doc, nameof(json));
    }

    /// <summary>Loads a map from a stream of UTF-8 JSON.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">The JSON is malformed or violates map rules.</exception>
    public static async Task<MapDefinition> LoadFromStreamAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        MapDocument? doc;
        try
        {
            doc = await JsonSerializer.DeserializeAsync<MapDocument>(stream, Options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Map JSON is malformed.", nameof(stream), ex);
        }

        if (doc is null)
        {
            throw new ArgumentException("Map JSON is empty.", nameof(stream));
        }

        return Build(doc, nameof(stream));
    }

    /// <summary>
    /// Loads a map from an embedded JSON resource in the engine assembly.
    /// </summary>
    /// <param name="resourceName">
    /// Fully-qualified resource name, e.g. <c>"Wolfgang.Conflict.Classic.Engine.Maps.mission01.json"</c>.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="resourceName"/> is null.</exception>
    /// <exception cref="ArgumentException">The resource does not exist or its JSON violates map rules.</exception>
    public static async Task<MapDefinition> LoadEmbeddedAsync(string resourceName, CancellationToken cancellationToken = default)
    {
        if (resourceName is null)
        {
            throw new ArgumentNullException(nameof(resourceName));
        }

        var assembly = typeof(MapLoader).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new ArgumentException($"Embedded resource '{resourceName}' not found in {assembly.GetName().Name}.", nameof(resourceName));
        return await LoadFromStreamAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    private static MapDefinition Build(MapDocument doc, string paramName)
    {
        if (doc.Tiles is null)
        {
            throw new ArgumentException("Map JSON is missing the 'tiles' array.", paramName);
        }

        var tiles = new List<Tile>(doc.Tiles.Count);
        foreach (var t in doc.Tiles)
        {
            tiles.Add(BuildTile(t, tiles.Count, paramName));
        }

        var buildLists = ReadBuildLists(doc.BuildLists, paramName);
        var openings = ReadOpenings(doc.Openings, paramName);
        try
        {
            return new MapDefinition(doc.Name ?? string.Empty, doc.Width, doc.Height, tiles, buildLists, openings);
        }
        catch (ArgumentException ex)
        {
            // MapDefinition names its own parameters; the caller of the loader
            // only knows the JSON it passed in.
            throw new ArgumentException("Map JSON does not describe a valid map: " + ex.Message, paramName, ex);
        }
    }



    private static Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>> ReadBuildLists(
        List<BuildListDocument?>? documents,
        string paramName)
    {
        var lists = new Dictionary<(BuildingKind Building, Side Side), IReadOnlyList<string>>();
        foreach (var document in documents ?? [])
        {
            if (document is not { Building: { } building, Side: { } side, Units: { } units } || units.Contains(null)
                || !Enum.IsDefined(typeof(BuildingKind), building) || !Enum.IsDefined(typeof(Side), side))
            {
                throw new ArgumentException("A build list of the map JSON has a missing or unknown 'building', 'side' or 'units'.", paramName);
            }
            if (lists.ContainsKey((building, side)))
            {
                throw new ArgumentException($"The map JSON has two build lists for {side}'s {building}.", paramName);
            }

            lists.Add((building, side), units!);
        }

        return lists;
    }



    private static Dictionary<Side, IReadOnlyList<OpeningMove>> ReadOpenings(List<OpeningDocument?>? documents, string paramName)
    {
        var openings = new Dictionary<Side, IReadOnlyList<OpeningMove>>();
        foreach (var document in documents ?? [])
        {
            if (document is not { Side: { } side, Moves: { } moves } || !Enum.IsDefined(typeof(Side), side))
            {
                throw new ArgumentException("An opening of the map JSON has a missing or unknown 'side' or 'moves'.", paramName);
            }
            if (openings.ContainsKey(side))
            {
                throw new ArgumentException($"The map JSON has two openings for {side}.", paramName);
            }

            openings.Add(side, moves.ConvertAll(move => ReadOpeningMove(move, side, paramName)));
        }

        return openings;
    }



    private static OpeningMove ReadOpeningMove(OpeningMoveDocument? move, Side side, string paramName)
        => move is { Q: { } q, R: { } r, ToQ: { } toQ, ToR: { } toR }
            ? new OpeningMove(new HexCoord(q, r), new HexCoord(toQ, toR))
            : throw new ArgumentException($"A move of {side}'s opening in the map JSON is missing 'q', 'r', 'toQ' or 'toR'.", paramName);



    private static Tile BuildTile(TileDocument? tile, int index, string paramName)
    {
        if (tile is null)
        {
            throw new ArgumentException($"Map JSON has a null tile at index {index}.", paramName);
        }
        if (tile.Q is not { } q || tile.R is not { } r)
        {
            throw new ArgumentException($"The map tile at index {index} is missing 'q' or 'r'.", paramName);
        }
        if (tile.Terrain is not { } terrain || !Enum.IsDefined(typeof(Terrain), terrain))
        {
            throw new ArgumentException($"The map tile at ({q},{r}) has a missing or unknown 'terrain'.", paramName);
        }
        if (tile.Building is { } building && !Enum.IsDefined(typeof(BuildingKind), building))
        {
            throw new ArgumentException($"The map tile at ({q},{r}) has an unknown 'building'.", paramName);
        }
        if (tile.Owner is { } owner && !Enum.IsDefined(typeof(Side), owner))
        {
            throw new ArgumentException($"The map tile at ({q},{r}) has an unknown 'owner'.", paramName);
        }
        // No unit can move onto a factory, so nobody could ever capture one that starts without an owner.
        if (tile is { Building: BuildingKind.LandFactory or BuildingKind.AirFactory, Owner: null })
        {
            throw new ArgumentException($"The factory at ({q},{r}) has no 'owner'. A factory must belong to Blue or Red, because it cannot be captured.", paramName);
        }

        return new Tile(new HexCoord(q, r), terrain, tile.Building, tile.Owner);
    }

    private sealed class MapDocument
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }

        [JsonPropertyName("buildLists")]
        public List<BuildListDocument?>? BuildLists { get; set; }

        [JsonPropertyName("openings")]
        public List<OpeningDocument?>? Openings { get; set; }

        [JsonPropertyName("tiles")]
        public List<TileDocument?>? Tiles { get; set; }
    }

    // The JSON serializer sets these properties; InspectCode does not see that
    // for a class that is only used as the item of a list.
    // ReSharper disable UnusedAutoPropertyAccessor.Local
    private sealed class BuildListDocument
    {
        [JsonPropertyName("building")]
        public BuildingKind? Building { get; set; }

        [JsonPropertyName("side")]
        public Side? Side { get; set; }

        [JsonPropertyName("units")]
        public List<string?>? Units { get; set; }
    }

    private sealed class OpeningDocument
    {
        [JsonPropertyName("side")]
        public Side? Side { get; set; }

        [JsonPropertyName("moves")]
        public List<OpeningMoveDocument?>? Moves { get; set; }
    }

    private sealed class OpeningMoveDocument
    {
        [JsonPropertyName("q")]
        public int? Q { get; set; }

        [JsonPropertyName("r")]
        public int? R { get; set; }

        [JsonPropertyName("toQ")]
        public int? ToQ { get; set; }

        [JsonPropertyName("toR")]
        public int? ToR { get; set; }
    }

    private sealed class TileDocument
    {
        [JsonPropertyName("q")]
        public int? Q { get; set; }

        [JsonPropertyName("r")]
        public int? R { get; set; }

        [JsonPropertyName("terrain")]
        public Terrain? Terrain { get; set; }

        [JsonPropertyName("building")]
        public BuildingKind? Building { get; set; }

        [JsonPropertyName("owner")]
        public Side? Owner { get; set; }
    }
    // ReSharper restore UnusedAutoPropertyAccessor.Local
}
