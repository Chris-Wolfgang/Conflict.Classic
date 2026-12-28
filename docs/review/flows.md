# Review flow map — Conflict.Classic

The thorough code review (`claude-sessions/standards/code-review.md`) uses this map. A **file pass** reads every file. A **flow pass** traces each flow below end to end, through every file it crosses, and checks the invariants listed against it. When a reviewer finds a flow that is missing, they add it here in the ledger PR.

Conflict.Classic is a Blazor WebAssembly remake of the 1991 NES strategy game *Conflict*. It has two projects: `Wolfgang.Conflict.Classic.Engine` (netstandard2.0 and net10.0), a rules engine that takes a `GameState` and a command and returns a new `GameState`, and `Wolfgang.Conflict.Classic.UI.Blazor` (net10.0), whose `ConflictService` drives the engine for one human side against the `OriginalAiStrategy`. The game code lives on `develop`, and every code and docs PR targets it; `main` still holds only the repo-template scaffold. This map describes `develop` as it is now. `images/Conflict-Game-Manual.pdf` is the rules reference the engine follows.

## Areas

A file belongs to the first area whose pattern it matches.

| # | Area | Paths | Files | Lines (approx.) |
|---|---|---|---|---|
| 1 | engine | `src/Wolfgang.Conflict.Classic.Engine/` (rules, combat, hex, map, units, strategy, and the embedded `Maps/mission01.json` and `Units/unit-types.json`) | 47 | 5.4k (about 1.4k of it is the two embedded JSON data files) |
| 2 | ui | `src/` (the rest: `Wolfgang.Conflict.Classic.UI.Blazor/` pages, components, rendering, `ConflictService`, `wwwroot/`, and `src/.gitkeep`) | 20 | 2.4k |
| 3 | tests | `tests/` (`Wolfgang.Conflict.Classic.Engine.Tests.Unit`, `Wolfgang.Conflict.Classic.UI.Blazor.Tests.Unit`) | 38 | 3.9k |
| 4 | ci-build-docs | `*` (everything else: `.github/`, `scripts/`, `docfx_project/`, `docs/`, `changelog/`, `images/`, `benchmarks/`, `examples/`, root `*.md`, `LICENSE`, and the root build and config files `Directory.Build.props`, `.editorconfig`, `.globalconfig`, `BannedSymbols.txt`, `*.slnx`, `coverlet.runsettings`, `.gitleaks.toml`, `.gitattributes`, `.gitignore`) | 54 | 8.1k |

Skipped from the line counts (binary): `images/Conflict-Game-Manual.pdf` (the scanned original manual, read as a reference, not reviewed) and `images/Tale of Mid Cities.gif` (artwork). Both belong to area 4.

## Invariants

| Id | Name | Meaning |
|---|---|---|
| I1 | immutable-state | Every `GameEngine` command (`MoveUnit`, `AttackUnit`, `AttackBuilding`, `BuildUnit`, `SupplyUnit`, `EndTurn`) returns a new `GameState` and leaves the input state and its collections untouched. The UI holds only the latest state (`ConflictService.CurrentState`). |
| I2 | rule-guard | A command is rejected (exception, no new state) when the game is over, it is not the acting unit's side's turn, the unit or building does not exist, or the rules forbid it. What `GetLegalMoves` / `GetLegalTargets` / `AttackRules.GetAttackableBuildings` / `ProductionRules.AffordableAt` offer is exactly what the matching command accepts. |
| I3 | determinism | Combat randomness comes only from `SeededRandomSource` seeded with `GameState.RandomSeed`, and the seed advances after each resolved attack. The same mission, seed and command sequence give the same game. |
| I4 | turn-order | `EndTurn` runs in a fixed order: capture flips for the ending side, fuel drain for its units that moved, attacked or were supplied, pending production materialised for the incoming side, per-turn refresh for the incoming side, income, turn number (increments when Blue acts again), victory check. Per-turn flags (moved, attacked, supplied, built this turn) reset once per turn for the side about to act. |
| I5 | economy | Funds never go negative. A build is free: it needs F.P. of at least the type's listed value but deducts nothing, and at most one build happens per side per turn. Income, winner reward and loser penalty follow `EconomyRules`. Building hit points and ownership change only through attack and capture. |
| I6 | data-load | `mission01.json` and `unit-types.json` load from embedded resources with async I/O, are validated on load (unknown terrain, building, unit type or bad coordinates fail loudly), and the catalog is the single source of unit stats. The map file says what its factories can build. |
| I7 | ui-sync | `ConflictService` is the only code that changes UI state. It raises `StateChanged` after every change. Selection, pending attack and the open factory menu are cleared when a new state makes them stale. Human input is ignored while the AI phase runs or after game over. |
| I8 | manual-fidelity | Unit stats, the relations (matchup) table, movement costs, supply, capture and production rosters match the 1991 manual, or the original game where the two differ. A deliberate departure is documented where the code makes it. |
| I9 | tfm-parity | The engine behaves the same on netstandard2.0 and net10.0. Polyfills and conditional code do not change results. `BannedSymbols.txt` rules hold (no blocking waits, no sync I/O), and the engine uses no randomness outside `SeededRandomSource`. |
| I10 | fail-closed | A CI or release gate that cannot evaluate fails instead of passing. Coverage floors read real results. |

## Flows

| Id | Flow | Path | Invariants |
|---|---|---|---|
| F1 | Start a mission | `Pages/Game.razor` `StartAsync` → `ConflictService.StartMission01Async(seed, level)` → `MissionLoader.LoadMission01Async(level)` / `LoadFromStreamAsync` → `MapLoader.LoadFromJson` / `LoadFromJson` (`MapDefinition`, `Tile`, `Terrain`, `BuildingKind`, `UnitPlacement`) and `UnitCatalog.LoadEmbeddedAsync` (`UnitTypeDefinition`, `UnitStats`) → `MissionDefinition` (map, catalog, starting units, starting F.P.) → `GameEngine.StartGame` → `BuildStartingUnits` and `CopyStartingFunds` → `GameState` → `StateChanged` → `HexBoardSvg` render | I1 I3 I6 I7 I9 |
| F2 | Select and move a unit | `HexBoardSvg` / `HexTile` click → `Game.razor` `HandleHexClick` → `ConflictService.OnHexClicked` → `HandleUnitOrEmptyClick` / `HandleEmptyHexClick` → `GameEngine.GetLegalMoves` (`MovementRules.GetReachable`) → `GameEngine.MoveUnit` → `MovementRules.FindPath` → `HexPathfinder.FindPath` → `HexPath` (`HexCoord`, `HexDirections`, `MovementDomain`) | I1 I2 I7 I8 |
| F3 | Attack a unit or building | `ConflictService.OnHexClicked` → `PendingAttackInfo` → `Game.razor` attack panel → `ConfirmAttack(weapon)` / `CancelAttack` → `GameEngine.GetLegalTargets` / `AttackUnit` / `AttackBuilding` → `AttackRules.CanAttack` / `CanAttackBuilding` → `CombatResolver.Resolve` / `ResolveAgainstFactory` → `Battle` (`Combatant`, `BattleProfile`, `Maneuver`, `SeededRandomSource` via `IRandomSource`) → `BattleResult` → `GameEngine.SettleBattle` (`UnitTypeDefinition.LossPenalty`, `EconomyRules.FactoryLossPenalty` / `RetreatPenalty`) → victory check (`VictoryRules.DetermineWinner`) | I1 I2 I3 I5 I8 |
| F4 | Produce a unit | `ConflictService.TryOpenFactoryMenu` → `Components/ProductionMenu.razor` (`SwitchFactoryView`, `CloseFactoryMenu`) → `BuildAtOpenedFactory(typeId)` → `GameEngine.BuildUnit` → `ProductionRules.ValidateBuild` (`ProducibleAt` from `MapDefinition.BuildLists`) → `PendingProductionOrder` → unit placed on the factory hex at the side's next turn start (F6) | I1 I2 I4 I5 I8 |
| F5 | Supply a unit | `Game.razor` supply button → `ConflictService.CanSupplySelected` / `SupplySelected` → `GameEngine.SupplyUnit` → `SupplyRules.AvailableSource` (building underfoot or adjacent supply vehicle) / `ApplySupply` (fuel, ammo, building repair) | I1 I2 I4 I8 |
| F6 | End turn and AI phase | `Game.razor` `EndTurnAsync` → `ConflictService.EndTurnAsync` → `GameEngine.EndTurn` (`CaptureRules.ComputeFlips`, fuel drain, pending production, refresh, `EconomyRules.BuildingIncomePerTurn`, `VictoryRules`) → `RunAiPhaseAsync` → `OriginalAiStrategy.ChooseNextActionAsync` → `StrategyAction` / `StrategyActionKind` → `ApplyAction` → the F2–F5 engine commands → `LogAiAction` → `GameEngine.EndTurn` back to the human side | I1 I2 I3 I4 I5 I7 |
| F7 | Headless game loop | `GameRunner.RunAsync` with two `IPlayerStrategy` instances → `ChooseNextActionAsync` → engine commands → `EndTurn` until `GamePhase.GameOver` or the `maxFullTurns` / `maxActionsPerTurn` limits (`GameRunnerSmokeTests` with `RandomTestStrategy`) | I1 I2 I3 I4 |
| F8 | Board rendering | `Game.razor` → `HexBoardSvg` → `HexTile`, `UnitGlyph`, `BuildingGlyph` → `Rendering/HexLayout` (hex to pixel), `NesPalette`, `TerrainColors` → `wwwroot/css/app.css` | I7 |
| F9 | Save the event log | `Game.razor` `SaveLogAsync` → `ConflictService.SaveLogAsync` → `IJSRuntime.InvokeVoidAsync("conflictDownloadText")` → `wwwroot/index.html` script | I7 |
| F10 | Build, packaging and release | `Directory.Build.props` → `Wolfgang.Conflict.Classic.Engine.csproj` (TFMs, embedded JSON resources) and `Wolfgang.Conflict.Classic.UI.Blazor.csproj` → `changelog/unreleased` fragments → `release.yaml` (pack, push) → `docfx.yaml` (`docfx_project/`) → `gh-pages` | I9 I10 |
| F11 | CI gates | `pr.yaml` (gitleaks, Detect .NET Projects, changelog fragment check, ReSharper InspectCode, Stage 1 Linux + coverage gate, Stage 2 Windows, Stage 3 macOS, Stage 4 Linux ARM64, Stage 5 Windows ARM64, DevSkim) with `scripts/build-pr.ps1`, `codeql.yaml`, `protected-files.yaml`, `build-all-versions.yaml`, `BannedSymbols.txt` and the analyzer config. `pr.yaml` and `codeql.yaml` run on `pull_request` into `main` and `develop`, with the PR's own copy of the workflow, and on push to `main`; `codeql.yaml` also runs weekly. `protected-files.yaml` is a `pull_request_target` workflow on the same two branches; it never checks out PR code and fails a PR that mixes protected files with others. `build-all-versions.yaml` runs only by hand | I10 I9 |
