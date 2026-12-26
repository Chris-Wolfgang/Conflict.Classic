# Getting Started

This guide will help you quickly get up and running with Wolfgang.Conflict.Classic.

## Prerequisites

- .NET 10.0 SDK (10.0.100 or a later 10.0 feature band, as pinned in `global.json`)
- A modern web browser (the game runs as Blazor WebAssembly)

## Running the game

Wolfgang.Conflict.Classic is a game, not a library, and is not published as a NuGet package. Every release publishes it to <https://chris-wolfgang.github.io/Conflict.Classic/play/>. To run it from source:

```bash
git clone https://github.com/Chris-Wolfgang/Conflict.Classic.git
cd Conflict.Classic
dotnet run --project src/Wolfgang.Conflict.Classic.UI.Blazor
```

The code is being built on the `develop` branch and has not reached `main` yet.

## Next Steps

- Explore the [API Reference](../api/index.md) for the engine's documentation
- Read the [Introduction](introduction.md) to learn more about Wolfgang.Conflict.Classic

## Additional Resources

- [GitHub Repository](https://github.com/Chris-Wolfgang/Conflict.Classic)
- [Contributing Guidelines](https://github.com/Chris-Wolfgang/Conflict.Classic/blob/main/CONTRIBUTING.md)
- [Report an Issue](https://github.com/Chris-Wolfgang/Conflict.Classic/issues)
