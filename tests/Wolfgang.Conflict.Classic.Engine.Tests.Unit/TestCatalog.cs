using System;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Tests;

/// <summary>
/// Shared test helper exposing the embedded unit catalog plus convenient
/// accessors for representative unit types, so tests need not thread the
/// catalog or unit-type ids everywhere. The catalog is loaded asynchronously
/// by <see cref="CatalogFixture"/>; test classes that use this helper
/// implement <c>IClassFixture&lt;CatalogFixture&gt;</c>.
/// </summary>
internal static class TestCatalog
{
    private static UnitCatalog? _catalog;



    /// <summary>
    /// Loads the embedded catalog if no test class has loaded it yet. Test classes
    /// run in parallel, so two may load it at once; the first result is kept and
    /// never replaced.
    /// </summary>
    public static async Task EnsureLoadedAsync()
    {
        if (Volatile.Read(ref _catalog) is null)
        {
            var loaded = await UnitCatalog.LoadEmbeddedAsync();
            Interlocked.CompareExchange(ref _catalog, loaded, comparand: null);
        }
    }



    /// <summary>
    /// The full embedded catalog. Valid once <see cref="CatalogFixture"/> has
    /// run for the calling test class.
    /// </summary>
    /// <exception cref="InvalidOperationException">The catalog has not been loaded yet.</exception>
    public static UnitCatalog Catalog
        => Volatile.Read(ref _catalog)
            ?? throw new InvalidOperationException("TestCatalog used before CatalogFixture loaded it. Add IClassFixture<CatalogFixture> to the test class.");

    /// <summary>US Infantry — Blue foot soldier.</summary>
    public static UnitTypeDefinition Infantry => Catalog.Get("us-infantry");

    /// <summary>M60A3 — Blue battle tank (the MBT in the land-factory roster; the M1A1 is not in it).</summary>
    public static UnitTypeDefinition Tank => Catalog.Get("m60a3");

    /// <summary>F-4E Phantom II — Blue fighter.</summary>
    public static UnitTypeDefinition Fighter => Catalog.Get("f4e");

    /// <summary>Looks up any unit type by catalog id.</summary>
    public static UnitTypeDefinition Get(string id) => Catalog.Get(id);
}
