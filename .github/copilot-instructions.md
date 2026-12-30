# Copilot Instructions

## What this repository is

Conflict.Classic is a remake of the 1991 NES turn-based strategy game *Conflict*. It is a game, not a library, and is not published as a NuGet package. The code lives on the `develop` branch; open pull requests against it.

| Project | Target frameworks | Contents |
|---|---|---|
| `src/Wolfgang.Conflict.Classic.Engine` | `netstandard2.0`, `net10.0` | The rules engine. A `GameState` and a command go in, a new `GameState` comes out. No UI code. The mission and unit data are embedded JSON (`Maps/mission01.json`, `Units/unit-types.json`). |
| `src/Wolfgang.Conflict.Classic.UI.Blazor` | `net10.0` | The Blazor WebAssembly app. `Services/ConflictService` drives the engine for the human side against `OriginalAiStrategy`. |
| `tests/Wolfgang.Conflict.Classic.Engine.Tests.Unit` | .NET Framework 4.6.2 to 4.8.1, .NET Core 3.1, .NET 5.0 to 10.0 | Engine tests (xunit 2.9.3). The older frameworks run the engine's `netstandard2.0` build. |
| `tests/Wolfgang.Conflict.Classic.UI.Blazor.Tests.Unit` | `net10.0` | UI tests. |

`docs/review/flows.md` traces each flow through the code and lists the invariants in full. `images/Conflict-Game-Manual.pdf` is the rules reference.

## Build, run and test

The .NET 10.0 SDK is required; `global.json` pins it. The solution is `Conflict.Classic.slnx`.

```powershell
dotnet tool restore
dotnet build Conflict.Classic.slnx --configuration Release
dotnet test Conflict.Classic.slnx --configuration Release
dotnet run --project src/Wolfgang.Conflict.Classic.UI.Blazor

# The Windows part of the pull request checks: build, tests, coverage, DevSkim and gitleaks
pwsh ./scripts/build-pr.ps1
```

The .NET Framework tests run on Windows only. To test one framework, add `--framework net10.0` and name the test project.

## Invariants to check in every review

- **Immutable state.** Every `GameEngine` command returns a new `GameState` and leaves the input state and its collections untouched.
- **Rule guards.** A command throws when the game is over, it is not that side's turn, the unit or building does not exist, or the rules forbid it. What the engine offers (`GetLegalMoves`, `GetLegalTargets`, `ProductionRules.AffordableAt`) is exactly what the matching command accepts.
- **Determinism.** The engine gets randomness only from `SeededRandomSource`, seeded with `GameState.RandomSeed`. The same mission, seed and commands give the same game. Do not use `Random.Shared`, an unseeded `Random`, `Guid.NewGuid` or the clock in the engine.
- **Framework parity.** The engine behaves the same on `netstandard2.0` and `net10.0`. An API that is missing from `netstandard2.0` needs an equivalent there, not a different result.
- **Turn order and economy.** `EndTurn` runs its steps in a fixed order. Funds never go negative, and a side builds at most once per turn.
- **UI state.** Only `ConflictService` changes UI state, and it raises `StateChanged` after every change.
- **Manual fidelity.** Unit stats, movement costs, the matchup table and production rosters follow the manual. A deliberate departure is documented where the code makes it.

## Code rules

- Release builds treat warnings as errors. Fix a warning; do not suppress it unless there is no other way, and then as narrowly as possible.
- `BannedSymbols.txt` bans blocking waits, synchronous file and stream I/O, and `DateTime.Now`. Use the async APIs.
- Public members in `src/` need XML documentation (CS1591 is an error in Release).
- Use file-scoped namespaces, Allman braces and 4-space indentation. `.editorconfig` has the full set.
- Name tests as sentences that state the behaviour, with words joined by `_`. Existing `Method_when_condition_expected_result` names are fine.

## Pull request gates

`.github/workflows/pr.yaml` runs on pull requests to `main` and `develop`:

- Tests on Linux x64, Windows x64, macOS ARM64, Linux ARM64 and Windows ARM64.
- Line coverage of at least 95% for each `src/` assembly and 100% for each test assembly.
- gitleaks, ReSharper InspectCode, and DevSkim, where any finding fails.
- A changelog fragment in `changelog/unreleased/` for every change under `src/`, or the `no-changelog` label. Never edit `CHANGELOG.md` by hand.

CodeQL and Semgrep run in their own workflows.

`.github/workflows/protected-files.yaml` fails a pull request that mixes protected files with other files. Protected files include the workflows, `.github/requirements/`, `.editorconfig`, `Directory.Build.props`, `BannedSymbols.txt`, `coverlet.runsettings` and `scripts/build-pr.ps1`; that workflow has the full list. Put changes to them in their own pull request.
