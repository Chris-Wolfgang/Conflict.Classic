type: internal

The `netstandard2.0` build no longer references `System.Memory` and `Microsoft.Bcl.HashCode` directly, because the engine uses neither; `System.Memory` still arrives through `System.Text.Json`.
