using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Game;

/// <summary>
/// Loads missions. A mission file is a map file (see <see cref="MapLoader"/>)
/// that also has the starting units and, for each level, the starting F.P.
/// </summary>
/// <remarks>
/// The JSON a mission file has on top of the map:
/// <code>
/// "startingFunds": [
///   { "Blue": 5000, "Red": 10000 },
///   { "Blue": 2000, "Red": 8000 },
///   { "Blue": 0, "Red": 5000 }
/// ],
/// "units": [
///   { "side": "Blue", "type": "m1a1", "q": 6, "r": 6, "commander": true },
///   { "side": "Red", "type": "red-infantry", "q": 21, "r": -8 }
/// ]
/// </code>
/// </remarks>
public static class MissionLoader
{
    private const string Mission01 = "Wolfgang.Conflict.Classic.Engine.Maps.mission01.json";

    private const int LevelCount = 3;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };



    /// <summary>
    /// Loads Mission 01: First Strike at level 1. It has the terrain, units and
    /// starting F.P. of the original game's first map.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the underlying I/O.</param>
    /// <returns>The composed <see cref="MissionDefinition"/>.</returns>
    public static Task<MissionDefinition> LoadMission01Async(CancellationToken cancellationToken = default)
        => LoadMission01Async(MissionLevel.One, cancellationToken);



    /// <summary>Loads Mission 01: First Strike at the given level.</summary>
    /// <param name="level">The level, which sets the starting F.P.</param>
    /// <param name="cancellationToken">Token used to cancel the underlying I/O.</param>
    /// <returns>The composed <see cref="MissionDefinition"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is not one of the three levels.</exception>
    public static async Task<MissionDefinition> LoadMission01Async(MissionLevel level, CancellationToken cancellationToken = default)
    {
        using var stream = typeof(MissionLoader).GetTypeInfo().Assembly.GetManifestResourceStream(Mission01)!;
        return await LoadFromStreamAsync(stream, level, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>Loads a mission from a stream of UTF-8 JSON.</summary>
    /// <param name="stream">The mission file.</param>
    /// <param name="level">The level, which sets the starting F.P.</param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The composed <see cref="MissionDefinition"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is not one of the three levels.</exception>
    /// <exception cref="ArgumentException">The JSON is malformed or does not describe a valid mission.</exception>
    public static async Task<MissionDefinition> LoadFromStreamAsync(
        Stream stream,
        MissionLevel level,
        CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        if (level is < MissionLevel.One or > MissionLevel.Three)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "There are three levels.");
        }

        MissionDocument? document;
        MapDefinition map;
        try
        {
            using var json = await JsonDocument.ParseAsync(stream, default, cancellationToken).ConfigureAwait(false);
            document = json.RootElement.Deserialize<MissionDocument>(Options);
            map = MapLoader.LoadFromJson(json.RootElement.GetRawText());
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Mission JSON is malformed.", nameof(stream), ex);
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException("Mission JSON does not describe a valid map: " + ex.Message, nameof(stream), ex);
        }

        var catalog = await UnitCatalog.LoadEmbeddedAsync(cancellationToken).ConfigureAwait(false);
        return new MissionDefinition(
            map,
            catalog,
            ReadUnits(document!.Units, nameof(stream)),
            ReadStartingFunds(document.StartingFunds, level, nameof(stream)));
    }



    private static List<UnitPlacement> ReadUnits(List<UnitDocument?>? documents, string paramName)
    {
        if (documents is null)
        {
            throw new ArgumentException("Mission JSON is missing the 'units' array.", paramName);
        }

        return documents.ConvertAll(document => document is { Side: { } side, Type: { } type, Q: { } q, R: { } r }
            ? new UnitPlacement(side, type, new HexCoord(q, r), document.IsCommander)
            : throw new ArgumentException("A unit of the mission JSON is missing 'side', 'type', 'q' or 'r'.", paramName));
    }



    private static Dictionary<Side, int> ReadStartingFunds(
        List<Dictionary<Side, int>?>? levels,
        MissionLevel level,
        string paramName)
    {
        if (levels is not { Count: LevelCount } || levels[(int)level - 1] is not { } funds)
        {
            throw new ArgumentException($"Mission JSON needs 'startingFunds' for all {LevelCount} levels.", paramName);
        }

        return funds;
    }



    private sealed class MissionDocument
    {
        [JsonPropertyName("startingFunds")]
        public List<Dictionary<Side, int>?>? StartingFunds { get; set; }

        [JsonPropertyName("units")]
        public List<UnitDocument?>? Units { get; set; }
    }



    // The JSON serializer sets these properties; InspectCode does not see that
    // for a class that is only used as the item of a list.
    // ReSharper disable UnusedAutoPropertyAccessor.Local
    private sealed class UnitDocument
    {
        [JsonPropertyName("side")]
        public Side? Side { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("q")]
        public int? Q { get; set; }

        [JsonPropertyName("r")]
        public int? R { get; set; }

        [JsonPropertyName("commander")]
        public bool IsCommander { get; set; }
    }
    // ReSharper restore UnusedAutoPropertyAccessor.Local
}
