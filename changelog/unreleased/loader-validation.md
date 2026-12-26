type: fix

`MapLoader` and `UnitCatalog` reject map and unit JSON with missing fields, numeric or unknown enum values, out-of-range numbers or null entries. They throw an `ArgumentException` that names the public parameter, where such data used to load silently or fail with a `NullReferenceException`.
