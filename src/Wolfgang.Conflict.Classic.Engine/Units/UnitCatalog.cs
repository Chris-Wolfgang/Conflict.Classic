using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Players;

namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>
/// An immutable, data-driven catalog of every <see cref="UnitTypeDefinition"/>
/// available in the game, loaded from the <c>unit-types.json</c> embedded
/// resource. A new unit is added by editing the JSON, and needs a place on
/// the matchup chart in <c>Combat.RelationsTable</c>.
/// </summary>
public sealed class UnitCatalog
{
    private const string EmbeddedResourceName = "Wolfgang.Conflict.Classic.Engine.Units.unit-types.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    private readonly IReadOnlyDictionary<string, UnitTypeDefinition> _byId;

    /// <summary>All unit type definitions, in catalog order.</summary>
    public IReadOnlyList<UnitTypeDefinition> All { get; }

    private UnitCatalog(IReadOnlyList<UnitTypeDefinition> types, IReadOnlyDictionary<string, UnitTypeDefinition> byId)
    {
        All = types;
        _byId = byId;
    }

    /// <summary>Loads the catalog from the embedded <c>unit-types.json</c> resource.</summary>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The fully populated catalog.</returns>
    /// <exception cref="InvalidOperationException">The embedded resource is missing.</exception>
    /// <exception cref="ArgumentException">The JSON is malformed or contains duplicate ids.</exception>
    public static async Task<UnitCatalog> LoadEmbeddedAsync(CancellationToken cancellationToken = default)
    {
        var assembly = typeof(UnitCatalog).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{EmbeddedResourceName}' not found.");
        return await LoadFromStreamAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads the catalog from a stream of UTF-8 JSON.</summary>
    /// <param name="stream">The JSON stream.</param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The fully populated catalog.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The JSON is malformed, contains duplicate ids, or has a unit type with
    /// a missing or invalid value.
    /// </exception>
    public static async Task<UnitCatalog> LoadFromStreamAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        CatalogDocument? doc;
        try
        {
            doc = await JsonSerializer.DeserializeAsync<CatalogDocument>(stream, Options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Unit catalog JSON is malformed.", nameof(stream), ex);
        }

        if (doc?.UnitTypes is null)
        {
            throw new ArgumentException("Unit catalog JSON is empty or missing 'unitTypes'.", nameof(stream));
        }

        return Build(doc.UnitTypes, nameof(stream));
    }



    private static UnitCatalog Build(List<UnitTypeDocument?> documents, string paramName)
    {
        var types = new List<UnitTypeDefinition>(documents.Count);
        var byId = new Dictionary<string, UnitTypeDefinition>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            if (document is null)
            {
                throw new ArgumentException($"Unit catalog JSON has a null unit type at index {types.Count}.", paramName);
            }

            var type = BuildType(document, types.Count, paramName);
            if (byId.ContainsKey(type.Id))
            {
                throw new ArgumentException($"Duplicate unit type id '{type.Id}'.", paramName);
            }
            byId.Add(type.Id, type);
            types.Add(type);
        }

        return new UnitCatalog(types, byId);
    }



    private static UnitTypeDefinition BuildType(UnitTypeDocument document, int index, string paramName)
    {
        if (document.Side is { } side && !Enum.IsDefined(typeof(Side), side))
        {
            throw Invalid("side");
        }

        var type = new UnitTypeDefinition
        (
            Id: Text(document.Id, "id"),
            Name: Text(document.Name, "name"),
            ShortName: Text(document.ShortName, "shortName"),
            Category: Defined(document.Category, "category"),
            Side: document.Side,
            MovementDomain: Defined(document.MovementDomain, "movementDomain"),
            MovementPoints: AtLeast(1, document.MovementPoints, "movementPoints"),
            MaxFuel: AtLeast(1, document.MaxFuel, "maxFuel"),
            MaxAmmo: AtLeast(0, document.MaxAmmo, "maxAmmo"),
            ProductionCost: AtLeast(0, document.ProductionCost, "productionCost"),
            SpecialDefense: Defined(document.SpecialDefense, "specialDefense"),
            StandardWeapon: Text(document.StandardWeapon, "standardWeapon"),
            SpecialWeapon: document.SpecialWeapon
        );

        return document.LossPenalty is null
            ? type
            : type with { LossPenalty = AtLeast(0, document.LossPenalty, "lossPenalty") };

        string Text(string? value, string property)
            => value is { } v && !string.IsNullOrWhiteSpace(v) ? v : throw Invalid(property);

        T Defined<T>(T? value, string property) where T : struct, Enum
            => value is { } v && Enum.IsDefined(typeof(T), v) ? v : throw Invalid(property);

        int AtLeast(int minimum, int? value, string property)
            => value is { } v && v >= minimum ? v : throw Invalid(property);

        ArgumentException Invalid(string property)
            => new($"Unit type '{document.Id}' at index {index} has a missing or invalid '{property}'.", paramName);
    }

    /// <summary>Returns the definition for <paramref name="id"/>.</summary>
    /// <param name="id">The unit type id.</param>
    /// <returns>The matching definition.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">No unit type has that id.</exception>
    public UnitTypeDefinition Get(string id)
    {
        if (id is null)
        {
            throw new ArgumentNullException(nameof(id));
        }
        if (!_byId.TryGetValue(id, out var def))
        {
            throw new KeyNotFoundException($"No unit type with id '{id}'.");
        }
        return def;
    }

    /// <summary>Returns <see langword="true"/> if a unit type with that id exists.</summary>
    public bool Contains(string? id) => id is not null && _byId.ContainsKey(id);

    /// <summary>
    /// Returns the unit types a side may field — those with a matching
    /// <see cref="UnitTypeDefinition.Side"/> or no side affinity at all.
    /// </summary>
    public IReadOnlyList<UnitTypeDefinition> ForSide(Side side)
    {
        var result = new List<UnitTypeDefinition>();
        foreach (var t in All)
        {
            if (t.Side is null || t.Side == side)
            {
                result.Add(t);
            }
        }
        return result;
    }

    private sealed class CatalogDocument
    {
        [JsonPropertyName("unitTypes")]
        public List<UnitTypeDocument?>? UnitTypes { get; set; }
    }



    // The JSON serializer sets these properties; InspectCode does not see that
    // for a class that is only used as the item of a list.
    // ReSharper disable UnusedAutoPropertyAccessor.Local

    /// <summary>
    /// One unit type as written in the JSON. Every value is nullable so that a
    /// field missing from the file is seen as missing instead of as zero.
    /// </summary>
    private sealed class UnitTypeDocument
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("shortName")]
        public string? ShortName { get; set; }

        [JsonPropertyName("category")]
        public UnitCategory? Category { get; set; }

        [JsonPropertyName("side")]
        public Side? Side { get; set; }

        [JsonPropertyName("movementDomain")]
        public MovementDomain? MovementDomain { get; set; }

        [JsonPropertyName("movementPoints")]
        public int? MovementPoints { get; set; }

        [JsonPropertyName("maxFuel")]
        public int? MaxFuel { get; set; }

        [JsonPropertyName("maxAmmo")]
        public int? MaxAmmo { get; set; }

        [JsonPropertyName("productionCost")]
        public int? ProductionCost { get; set; }

        [JsonPropertyName("lossPenalty")]
        public int? LossPenalty { get; set; }

        [JsonPropertyName("specialDefense")]
        public SpecialDefense? SpecialDefense { get; set; }

        [JsonPropertyName("standardWeapon")]
        public string? StandardWeapon { get; set; }

        [JsonPropertyName("specialWeapon")]
        public string? SpecialWeapon { get; set; }
    }
    // ReSharper restore UnusedAutoPropertyAccessor.Local
}
