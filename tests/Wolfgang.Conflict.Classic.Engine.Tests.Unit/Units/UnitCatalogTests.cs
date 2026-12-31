using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Xunit;

namespace Wolfgang.Conflict.Classic.Engine.Tests.Units;

public class UnitCatalogTests
{
    private static Task<UnitCatalog> Catalog() => UnitCatalog.LoadEmbeddedAsync();

    [Fact]
    public async Task LoadEmbeddedAsync_when_called_loads_full_roster()
    {
        var catalog = await Catalog();

        Assert.Equal(36, catalog.All.Count);
    }

    [Fact]
    public async Task ForSide_when_side_is_given_returns_eighteen_units()
    {
        var catalog = await Catalog();

        Assert.Equal(18, catalog.ForSide(Side.Blue).Count);
        Assert.Equal(18, catalog.ForSide(Side.Red).Count);
    }

    [Theory]
    [InlineData("m1a1", "M1A1 Abrams", UnitCategory.BattleTank, 5, 8, 14, 6000)]
    [InlineData("f4e", "F-4E Phantom II", UnitCategory.Fighter, 10, 6, 8, 5000)]
    [InlineData("us-infantry", "US Infantry", UnitCategory.Infantry, 4, 10, 0, 0)]
    [InlineData("t80", "T-80", UnitCategory.BattleTank, 5, 8, 14, 6000)]
    public async Task Get_when_id_is_known_returns_expected_definition(
        string id, string name, UnitCategory category, int moving, int fuel, int shell, int cost)
    {
        var catalog = await Catalog();

        var def = catalog.Get(id);

        Assert.Equal(name, def.Name);
        Assert.Equal(category, def.Category);
        Assert.Equal(moving, def.MovementPoints);
        Assert.Equal(fuel, def.MaxFuel);
        Assert.Equal(shell, def.MaxAmmo);
        Assert.Equal(cost, def.ProductionCost);
    }

    [Fact]
    public async Task Get_when_id_is_unknown_throws()
    {
        var catalog = await Catalog();

        Assert.Throws<KeyNotFoundException>(() => catalog.Get("does-not-exist"));
    }

    [Fact]
    public async Task Only_the_newest_tanks_and_the_newer_fighters_have_a_special_defense()
    {
        var catalog = await Catalog();

        foreach (var def in catalog.All)
        {
            var expected = def.Id switch
            {
                "m1a1" or "t80" => SpecialDefense.Smoke,
                "f16c" or "mig29" or "f15e" or "su27" => SpecialDefense.Chaff,
                "f23" or "mig33" => SpecialDefense.Jam,
                _ => SpecialDefense.None,
            };
            Assert.Equal(expected, def.SpecialDefense);
        }
    }

    [Fact]
    public async Task ForSide_when_side_is_blue_excludes_red_only_units()
    {
        var catalog = await Catalog();

        var blue = catalog.ForSide(Side.Blue);

        Assert.Contains(blue, d => string.Equals(d.Id, "m1a1", StringComparison.Ordinal));
        Assert.DoesNotContain(blue, d => string.Equals(d.Id, "t80", StringComparison.Ordinal));
    }

    [Fact]
    public async Task All_when_enumerated_ids_are_unique()
    {
        var catalog = await Catalog();

        var ids = catalog.All.Select(d => d.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_stream_is_null_throws_ArgumentNullException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => UnitCatalog.LoadFromStreamAsync(null!));

        Assert.Equal("stream", ex.ParamName);
    }

    [Fact]
    public async Task LoadFromStreamAsync_when_json_is_malformed_throws_ArgumentException_wrapping_JsonException()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("{ not json"));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => UnitCatalog.LoadFromStreamAsync(stream));

        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task LoadFromStreamAsync_when_unitTypes_is_missing_throws_ArgumentException(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => UnitCatalog.LoadFromStreamAsync(stream));

        Assert.Equal("stream", ex.ParamName);
    }

    [Fact]
    public async Task Get_when_id_is_null_throws_ArgumentNullException()
    {
        var catalog = await Catalog();

        var ex = Assert.Throws<ArgumentNullException>(() => catalog.Get(null!));

        Assert.Equal("id", ex.ParamName);
    }

    [Fact]
    public async Task Get_when_id_is_m1a1_returns_short_name_and_standard_weapon()
    {
        var catalog = await Catalog();

        var def = catalog.Get("m1a1");

        Assert.Equal("M1A1", def.ShortName);
        Assert.Equal("12.7mm Machine Gun", def.StandardWeapon);
    }



    [Theory]
    [InlineData("us-commando", "Carbine Gun", "Stinger ATM")]
    [InlineData("red-commando", "Carbine Gun", "RPG-7")]
    [InlineData("m60a3", "12.7mm Machine Gun", "105mm Tank Gun")]
    [InlineData("m1a1", "12.7mm Machine Gun", "120mm Tank Gun")]
    [InlineData("m247", "40mm Machine Gun", null)]
    [InlineData("f23", "M61 Vulcan", "AMRAAM")]
    [InlineData("ah1s", "20mm Machine Gun", "TOW ATM")]
    [InlineData("kc135", "20mm Machine Gun", null)]
    [InlineData("us-supply-truck", "12.7mm Machine Gun", null)]
    [InlineData("brdm2", "Carbine Gun", "Swatter ATM")]
    [InlineData("t62", "12.7mm Machine Gun", "115mm Tank Gun")]
    [InlineData("t80", "14.5mm Machine Gun", "125mm Tank Gun")]
    [InlineData("zsu23", "23mm Machine Gun", null)]
    [InlineData("mig29", "30mm Machine Gun", "AA-11 AAM")]
    [InlineData("mi24", "23mm Machine Gun", "Swatter ATM")]
    [InlineData("mi28", "30mm Machine Gun", "Spiral ATM")]
    [InlineData("red-supply-truck", "12.7mm Machine Gun", null)]
    public async Task Weapon_names_match_the_original_game(string id, string standardWeapon, string? specialWeapon)
    {
        var type = (await Catalog()).Get(id);

        Assert.Equal(standardWeapon, type.StandardWeapon);
        Assert.Equal(specialWeapon, type.SpecialWeapon);
    }



    [Theory]
    [InlineData("f15e", 11, 8)]
    [InlineData("su27", 11, 8)]
    [InlineData("av8b", 8, 6)]
    [InlineData("yak38", 8, 6)]
    [InlineData("us-supply-truck", 6, 6)]
    [InlineData("red-supply-truck", 6, 6)]
    public async Task Moving_and_fuel_follow_the_original_game_where_the_manual_differs(string id, int moving, int fuel)
    {
        var type = (await Catalog()).Get(id);

        Assert.Equal(moving, type.MovementPoints);
        Assert.Equal(fuel, type.MaxFuel);
    }



    [Theory]
    [InlineData("us-infantry", 0, 100)]
    [InlineData("red-infantry", 0, 100)]
    [InlineData("a7", 3400, 1700)]
    [InlineData("su17", 3400, 1700)]
    [InlineData("m1a1", 6000, 3000)]
    [InlineData("us-commando", 800, 400)]
    public async Task Losing_a_unit_costs_half_its_price_and_infantry_costs_100(string id, int unlockedAt, int lossPenalty)
    {
        var type = (await Catalog()).Get(id);

        Assert.Equal(unlockedAt, type.ProductionCost);
        Assert.Equal(lossPenalty, type.LossPenalty);
    }



    private const string ValidUnit =
        """
        { "id": "x", "name": "X", "shortName": "X", "category": "Jeep", "side": null, "movementDomain": "Tread",
          "movementPoints": 5, "maxFuel": 6, "maxAmmo": 0, "productionCost": 0, "specialDefense": "None",
          "standardWeapon": "Gun" }
        """;



    private static async Task<UnitCatalog> LoadUnits(params string[] units)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes($$"""{ "unitTypes": [ {{string.Join(",", units)}} ] }"""));
        return await UnitCatalog.LoadFromStreamAsync(stream);
    }



    [Fact]
    public async Task A_unit_type_without_a_side_or_special_weapon_loads()
    {
        var catalog = await LoadUnits(ValidUnit);

        var def = Assert.Single(catalog.All);
        Assert.Equal
        (
            new UnitTypeDefinition("x", "X", "X", UnitCategory.Jeep, Side: null, MovementDomain.Tread, 5, 6, 0, 0, SpecialDefense.None, "Gun", SpecialWeapon: null),
            def
        );
    }



    [Theory]
    [InlineData("\"id\": \"x\"", "\"id\": \" \"")]
    [InlineData("\"id\": \"x\",", "")]
    [InlineData("\"name\": \"X\",", "")]
    [InlineData("\"shortName\": \"X\",", "")]
    [InlineData("\"category\": \"Jeep\",", "")]
    [InlineData("\"category\": \"Jeep\"", "\"category\": 2")]
    [InlineData("\"category\": \"Jeep\"", "\"category\": \"99\"")]
    [InlineData("\"category\": \"Jeep\"", "\"category\": \"Submarine\"")]
    [InlineData("\"side\": null", "\"side\": \"99\"")]
    [InlineData("\"side\": null", "\"side\": 1")]
    [InlineData("\"movementDomain\": \"Tread\",", "")]
    [InlineData("\"movementDomain\": \"Tread\"", "\"movementDomain\": \"99\"")]
    [InlineData("\"movementPoints\": 5,", "")]
    [InlineData("\"movementPoints\": 5", "\"movementPoints\": 0")]
    [InlineData("\"maxFuel\": 6,", "")]
    [InlineData("\"maxFuel\": 6", "\"maxFuel\": 0")]
    [InlineData("\"maxAmmo\": 0,", "")]
    [InlineData("\"maxAmmo\": 0", "\"maxAmmo\": -1")]
    [InlineData("\"productionCost\": 0,", "")]
    [InlineData("\"productionCost\": 0", "\"productionCost\": -1")]
    [InlineData("\"productionCost\": 0", "\"productionCost\": 0, \"lossPenalty\": -1")]
    [InlineData("\"specialDefense\": \"None\",", "")]
    [InlineData("\"specialDefense\": \"None\"", "\"specialDefense\": \"Flares\"")]
    [InlineData("\"specialDefense\": \"None\"", "\"specialDefense\": \"99\"")]
    [InlineData(", \"standardWeapon\": \"Gun\"", "")]
    public async Task A_unit_type_with_a_missing_or_invalid_value_is_rejected(string valid, string invalid)
    {
        var flat = System.Text.RegularExpressions.Regex.Replace(ValidUnit, "\\s+", " ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
        var broken = flat.Replace(valid, invalid);
        Assert.NotEqual(flat, broken);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => LoadUnits(broken));

        Assert.Equal("stream", ex.ParamName);
    }



    [Fact]
    public async Task A_null_unit_type_is_rejected()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => LoadUnits(ValidUnit, "null"));

        Assert.Equal("stream", ex.ParamName);
    }



    [Fact]
    public async Task A_duplicate_unit_type_id_is_rejected()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => LoadUnits(ValidUnit, ValidUnit));

        Assert.Equal("stream", ex.ParamName);
        Assert.Contains("'x'", ex.Message, StringComparison.Ordinal);
    }
}
