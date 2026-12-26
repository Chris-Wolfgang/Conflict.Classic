# Wolfgang.Conflict.Classic

A modern implementation of the classic NES conflict game

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-Multi--Targeted-purple.svg)](https://dotnet.microsoft.com/)
[![GitHub](https://img.shields.io/badge/GitHub-Repository-181717?logo=github)](https://github.com/Chris-Wolfgang/Conflict.Classic)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/Chris-Wolfgang/Conflict.Classic/badge)](https://scorecard.dev/viewer/?uri=github.com/Chris-Wolfgang/Conflict.Classic)

---

## 🎮 Play

Every release publishes the game to <https://chris-wolfgang.github.io/Conflict.Classic/play/>. No version has been released yet, so until then run it from source (see Quick Start).

This is a game, not a library: it is not published as a NuGet package.

---

## 📄 License

This project is licensed under the **MIT License**. See the [LICENSE](LICENSE) file for details.

---

## 📚 Documentation

- **GitHub Repository:** [https://github.com/Chris-Wolfgang/Conflict.Classic](https://github.com/Chris-Wolfgang/Conflict.Classic)
- **API Documentation:** https://Chris-Wolfgang.github.io/Conflict.Classic/
- **Formatting Guide:** [README-FORMATTING.md](docs/README-FORMATTING.md)
- **Contributing Guide:** [CONTRIBUTING.md](CONTRIBUTING.md)

---

## 🚀 Quick Start

The game is a Blazor WebAssembly app (`src/Wolfgang.Conflict.Classic.UI.Blazor`) on top of a game engine library (`src/Wolfgang.Conflict.Classic.Engine`). Both are being built on the `develop` branch and have not reached `main` yet. Once they have:

```bash
git clone https://github.com/Chris-Wolfgang/Conflict.Classic.git
cd Conflict.Classic
dotnet run --project src/Wolfgang.Conflict.Classic.UI.Blazor
```

---

## ✨ Features

- A remake of the NES turn-based strategy game *Conflict*.
- Game rules in a UI-independent engine library (`Wolfgang.Conflict.Classic.Engine`).
- Playable in the browser through a Blazor WebAssembly front end.

---

## 🎯 Target Frameworks

| Project | Target frameworks |
|---------|-------------------|
| `Wolfgang.Conflict.Classic.Engine` | .NET Standard 2.0, .NET 10.0 |
| `Wolfgang.Conflict.Classic.UI.Blazor` | .NET 10.0 (Blazor WebAssembly) |

Pull requests run the tests on five legs: Linux x64 (`netcoreapp3.1` and `net5.0`+), Windows x64 (every TFM), macOS ARM64 (`net6.0`+), and two ARM64 gates, `Stage 4: Linux ARM64 Tests` (`ubuntu-24.04-arm`) and `Stage 5: Windows ARM64 Tests` (`windows-11-arm`), both `net6.0` and later. .NET Framework runs on Windows x64 only.

---

## 🔍 Code Quality & Static Analysis

This project enforces **strict code quality standards** through **7 specialized analyzers** and custom async-first rules:

### Analyzers in Use

1. **Microsoft.CodeAnalysis.NetAnalyzers** - Built-in .NET analyzers for correctness and performance
2. **Roslynator.Analyzers** - Advanced refactoring and code quality rules
3. **AsyncFixer** - Async/await best practices and anti-pattern detection
4. **Microsoft.VisualStudio.Threading.Analyzers** - Thread safety and async patterns
5. **Microsoft.CodeAnalysis.BannedApiAnalyzers** - Prevents usage of banned synchronous APIs
6. **Meziantou.Analyzer** - Comprehensive code quality rules
7. **SonarAnalyzer.CSharp** - Industry-standard code analysis

### Async-First Enforcement

This library uses **`BannedSymbols.txt`** to prohibit synchronous APIs and enforce async-first patterns:

**Blocked APIs Include:**
- ❌ `Task.Wait()`, `Task.Result` - Use `await` instead
- ❌ `Thread.Sleep()` - Use `await Task.Delay()` instead
- ❌ Synchronous file I/O (`File.ReadAllText`) - Use async versions
- ❌ Synchronous stream operations - Use `ReadAsync()`, `WriteAsync()`
- ❌ `Parallel.For/ForEach` - Use `Task.WhenAll()` or `Parallel.ForEachAsync()`
- ❌ Obsolete APIs (`WebClient`, `BinaryFormatter`)

**Why?** To ensure all code is **truly async** and **non-blocking** for optimal performance in async contexts.

---

## 🛠️ Building from Source

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (10.0.100 or a later 10.0 feature band, as pinned in `global.json`)
- Optional: [PowerShell Core](https://github.com/PowerShell/PowerShell) for formatting scripts

### Build Steps

```bash
# Clone the repository
git clone https://github.com/Chris-Wolfgang/Conflict.Classic.git
cd Conflict.Classic

# Restore dependencies
dotnet restore

# Build the solution
dotnet build --configuration Release

# Run tests
dotnet test --configuration Release

# Run code formatting (PowerShell Core)
pwsh ./scripts/format.ps1
```

### Code Formatting

This project uses `.editorconfig` and `dotnet format`:

```bash
# Format code
dotnet format

# Verify formatting (as CI does)
dotnet format --verify-no-changes
```

See [README-FORMATTING.md](docs/README-FORMATTING.md) for detailed formatting guidelines.

### Building Documentation

This project uses [DocFX](https://dotnet.github.io/docfx/) to generate API documentation:

```bash
# Restore the pinned DocFX local tool (.config/dotnet-tools.json)
dotnet tool restore

# Generate API metadata and build documentation
cd docfx_project
dotnet docfx metadata  # Extract API metadata from source code
dotnet docfx build     # Build HTML documentation

# Documentation is generated in docfx_project/_site/
```

The documentation is built and deployed to GitHub Pages when a GitHub Release is published. To deploy it at any other time, run the **Deploy DocFX Pages** workflow by hand.

**Local Preview:**
```bash
# Serve documentation locally (with live reload)
cd docfx_project
dotnet docfx build --serve

# Open http://localhost:8080 in your browser
```

**Documentation Structure:**
- `docfx_project/` - DocFX configuration and source files
- `docfx_project/_site/` - Generated HTML documentation (published to GitHub Pages)
- `docfx_project/index.md` - Main landing page content
- `docfx_project/docs/` - Additional documentation articles
- `docfx_project/api/` - Auto-generated API reference YAML files

---

## 🤝 Contributing

Contributions are welcome! Please see [CONTRIBUTING.md](CONTRIBUTING.md) for:
- Code quality standards
- Build and test instructions
- Pull request guidelines
- Analyzer configuration details
