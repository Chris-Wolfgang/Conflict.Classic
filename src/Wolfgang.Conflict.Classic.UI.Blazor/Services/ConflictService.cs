using Microsoft.JSInterop;
using Wolfgang.Conflict.Classic.Engine.Combat;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Services;

/// <summary>
/// Holds the current <see cref="GameState"/> for the Blazor UI, surfaces
/// turn-by-turn state to view models, and dispatches player commands
/// through <see cref="GameEngine"/>. Mirrors Hawsey's <c>GameService</c>.
/// </summary>
public sealed class ConflictService
{
    /// <summary>Delay between successive AI actions so the player can follow the AI's turn.</summary>
    private const int AiActionDelayMs = 650;

    /// <summary>How long the AI's production-menu preview lingers before closing.</summary>
    private const int AiBuildPreviewMs = 3200;

    private const string Mission01Name = "Mission 01: First Strike";

    private readonly GameEngine _engine = new();
    private readonly IPlayerStrategy _aiStrategy;
    private readonly IJSRuntime _js;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConflictService"/> class.
    /// </summary>
    /// <param name="js">
    /// The JavaScript runtime used to call the page's <c>conflictDownloadText</c> shim
    /// when <see cref="SaveLogAsync"/> saves the event log.
    /// </param>
    public ConflictService(IJSRuntime js)
        : this(js, new OriginalAiStrategy(), TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance with a given AI and clock, so tests can script
    /// the AI's turn and need not wait for its pacing delays.
    /// </summary>
    internal ConflictService(IJSRuntime js, IPlayerStrategy aiStrategy, TimeProvider timeProvider)
    {
        _js = js;
        _aiStrategy = aiStrategy;
        _timeProvider = timeProvider;
    }

    /// <summary>Every event since the mission started; newest entries appended at the end.</summary>
    private readonly List<string> _eventLog = new();
    private byte[]? _missionFile;

    /// <summary>
    /// Read-only view of the in-game event log. It is complete — the first
    /// entry holds the RNG seed — so a saved log covers the whole game; a view
    /// that shows it should limit how many entries it renders.
    /// </summary>
    public IReadOnlyList<string> EventLog => _eventLog;

    /// <summary>
    /// Pushes the current event log to the user's browser download folder
    /// as a plain-text file. The requested filename is always
    /// <c>conflict-log.txt</c>, but the browser has the last word: it may
    /// rename a repeated save, for example to <c>conflict-log (1).txt</c>.
    /// </summary>
    public async Task SaveLogAsync()
    {
        var text = string.Join("\n", _eventLog);
        await _js.InvokeVoidAsync("conflictDownloadText", "conflict-log.txt", text).ConfigureAwait(false);
    }

    private void Log(string entry)
    {
        var prefix = CurrentState is { } s ? $"T{s.TurnNumber}:{s.NextToAct}" : "T?:?";
        _eventLog.Add($"[{prefix}] {entry}");
    }

    /// <summary>
    /// The side that the person at the screen plays now: always Blue against the
    /// computer, and the side whose turn it is in a game for two.
    /// </summary>
    public Side HumanSide => _isGameForTwo && CurrentState is { } s ? s.NextToAct : Side.Blue;

    /// <summary>
    /// True if the next game is for two people who take turns at this screen;
    /// false if the computer plays Red.
    /// </summary>
    public bool TwoPlayers { get; set; }

    /// <summary>
    /// How many units a side can give orders to each turn of the next game, as in
    /// the original's "3 units" mode; <see langword="null"/> for all units.
    /// </summary>
    public int? UnitsPerTurn { get; set; }

    /// <summary>
    /// True to show the player what the other side builds: in its production
    /// menu, in the event log and as <see cref="EnemyOrder"/>. When false, only
    /// the fact that it built something is logged.
    /// </summary>
    public bool ShowsEnemyBuilds { get; set; } = true;

    /// <summary>
    /// What the other side has on order during the player's turn, or
    /// <see langword="null"/> if nothing is or it is kept hidden.
    /// </summary>
    public PendingProductionOrder? EnemyOrder
        => ShowsEnemyBuilds
            && IsHumanTurn
            && CurrentState!.PendingProduction.TryGetValue(EnemySide, out var order)
                ? order
                : null;

    /// <summary>The side that <see cref="HumanSide"/> plays against.</summary>
    public Side EnemySide => HumanSide == Side.Blue ? Side.Red : Side.Blue;

    /// <summary>What <see cref="TwoPlayers"/> was when the current game started.</summary>
    private bool _isGameForTwo;

    /// <summary>Fired whenever <see cref="CurrentState"/> changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>The current game state, or <see langword="null"/> if no mission has been started.</summary>
    public GameState? CurrentState { get; internal set; }

    /// <summary>The id of the currently-selected unit, if any.</summary>
    public UnitId? SelectedUnitId { get; private set; }

    /// <summary>
    /// A pending attack awaiting player confirmation. Exactly one of
    /// <see cref="PendingAttackInfo.TargetUnitId"/> or
    /// <see cref="PendingAttackInfo.TargetBuildingCoord"/> is set.
    /// </summary>
    public PendingAttackInfo? PendingAttack { get; private set; }

    /// <summary>
    /// The factory hex whose production screen is open, or <see langword="null"/>
    /// when no menu is up. The player can open any factory's menu to browse
    /// even after they've already built this turn.
    /// </summary>
    public HexCoord? OpenedFactory { get; private set; }

    /// <summary>
    /// While the AI is showing its build choice, this carries the chosen
    /// unit type id; the menu highlights it for <see cref="AiBuildPreviewMs"/>
    /// and then closes.
    /// </summary>
    public string? AiBuildPreviewTypeId { get; private set; }

    /// <summary>True if it is currently the human's turn.</summary>
    public bool IsHumanTurn => CurrentState is { Phase: GamePhase.PlayerTurn } s && s.NextToAct == HumanSide && Battle is null;

    /// <summary>
    /// True if the player gives the orders in battles, as in the original game's
    /// NORMAL mode; false if units fight on their own, as in its AUTO mode.
    /// </summary>
    public bool CommandsBattles { get; set; } = true;

    /// <summary>
    /// True to show automatic battles on the battle screen, round by round.
    /// Battles in which the player gives the orders are always shown.
    /// </summary>
    public bool ShowsBattles { get; set; } = true;

    /// <summary>The clock that paces the computer's turn and the battle screen.</summary>
    public TimeProvider Clock => _timeProvider;

    /// <summary>The battle on the battle screen, until <see cref="CloseBattle"/>.</summary>
    public ShownBattle? Battle { get; private set; }

    /// <summary>Completed when the player closes a battle the AI started.</summary>
    private TaskCompletionSource? _battleClosed;

    /// <summary>The name of the mission <see cref="StartMissionAsync"/> starts.</summary>
    public string MissionName { get; private set; } = Mission01Name;

    /// <summary>True when the player chose a mission file of their own.</summary>
    public bool HasMissionFile => _missionFile is not null;

    /// <summary>
    /// Makes the mission in a file the next one to start. A file that doesn't hold a
    /// playable mission changes nothing.
    /// </summary>
    /// <param name="file">The mission file.</param>
    /// <param name="cancellationToken">Token used to cancel reading the file.</param>
    /// <exception cref="ArgumentException">The file does not hold a playable mission.</exception>
    public async Task ChooseMissionFileAsync(Stream file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        using var copy = new MemoryStream();
        await file.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
        copy.Position = 0;

        // Starting a game is what checks the units and build lists.
        var mission = await MissionLoader.LoadFromStreamAsync(copy, MissionLevel.One, cancellationToken).ConfigureAwait(false);
        _engine.StartGame(mission, randomSeed: 0);

        _missionFile = copy.ToArray();
        MissionName = mission.Map.Name;
    }

    /// <summary>Makes Mission 01 the next one to start.</summary>
    public void ChooseMission01()
    {
        _missionFile = null;
        MissionName = Mission01Name;
    }

    /// <summary>Starts a new game of the chosen mission, which is Mission 01 to begin with.</summary>
    /// <param name="seed">The RNG seed, or <see langword="null"/> for a fresh one.</param>
    /// <param name="level">The level, which sets the F.P. each side starts with.</param>
    /// <param name="cancellationToken">Token used to cancel loading the mission.</param>
    public async Task StartMissionAsync(
        int? seed = null,
        MissionLevel level = MissionLevel.One,
        CancellationToken cancellationToken = default)
    {
        var mission = await LoadChosenMissionAsync(level, cancellationToken).ConfigureAwait(false);
        var rngSeed = seed ?? unchecked((int)DateTime.UtcNow.Ticks);
        CurrentState = _engine.StartGame(mission, rngSeed, UnitsPerTurn);
        _isGameForTwo = TwoPlayers;
        ResetTransientUiState();
        _eventLog.Clear();
        Log($"{mission.Map.Name} started at level {(int)level} (seed {rngSeed}). Blue F.P. {CurrentState.Funds[Side.Blue]}, Red F.P. {CurrentState.Funds[Side.Red]}.");
        Notify();
    }

    private async Task<MissionDefinition> LoadChosenMissionAsync(MissionLevel level, CancellationToken cancellationToken)
    {
        if (_missionFile is null)
        {
            return await MissionLoader.LoadMission01Async(level, cancellationToken).ConfigureAwait(false);
        }

        using var file = new MemoryStream(_missionFile);
        return await MissionLoader.LoadFromStreamAsync(file, level, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Handles a click on <paramref name="hex"/>. Selects friendly units,
    /// moves a selected unit to a reachable hex, or attacks an enemy with
    /// the selected unit. No-ops if not the human's turn.
    /// </summary>
    public void OnHexClicked(HexCoord hex)
    {
        if (CurrentState is null || !IsHumanTurn)
        {
            return;
        }

        // While an attack is awaiting confirmation, board clicks are ignored
        // — the player must resolve the prompt first.
        if (PendingAttack is not null)
        {
            return;
        }

        // Clicking one of your own factories opens its production screen
        // (browseable any time; one build per turn).
        if (TryOpenFactoryMenu(hex))
        {
            return;
        }

        HandleUnitOrEmptyClick(hex);
    }

    private void HandleUnitOrEmptyClick(HexCoord hex)
    {
        var unitAtHex = CurrentState!.GetUnitAt(hex);

        if (SelectedUnitId is null)
        {
            // No selection yet: clicking a friendly unit selects it.
            if (unitAtHex is { } u && u.Side == HumanSide)
            {
                SelectedUnitId = u.Id;
                Notify();
            }
            return;
        }

        var selected = CurrentState.Units[SelectedUnitId.Value];

        // Clicking another friendly unit reselects.
        if (unitAtHex is { } other && other.Side == HumanSide && other.Id != selected.Id)
        {
            SelectedUnitId = other.Id;
            Notify();
            return;
        }

        // Clicking an enemy on the selected unit's target list raises a
        // pending attack; the player must then confirm it.
        if (unitAtHex is { } target && target.Side != HumanSide)
        {
            var targets = _engine.GetLegalTargets(CurrentState, selected.Id);
            if (targets.Contains(target.Id))
            {
                PendingAttack = PendingAttackInfo.Unit(selected.Id, target.Id);
                Notify();
            }
            return;
        }

        // Clicking an empty hex: building attack takes precedence over move
        // if the hex contains an attackable enemy/neutral building.
        if (unitAtHex is null)
        {
            HandleEmptyHexClick(selected, hex);
        }
    }

    private void HandleEmptyHexClick(Unit selected, HexCoord hex)
    {
        var attackableBuildings = AttackRules.GetAttackableBuildings(CurrentState!, selected);
        if (attackableBuildings.Contains(hex))
        {
            PendingAttack = PendingAttackInfo.Building(selected.Id, hex);
            Notify();
            return;
        }

        var moves = _engine.GetLegalMoves(CurrentState!, selected.Id);
        if (moves.Contains(hex))
        {
            var from = selected.Coord;
            CurrentState = _engine.MoveUnit(CurrentState!, selected.Id, hex);
            SelectedUnitId = CurrentState.Units.ContainsKey(selected.Id) ? selected.Id : null;
            Log($"{selected.Type.ShortName} #{selected.Id.Value} moved ({from.Q},{from.R}) -> ({hex.Q},{hex.R})");
            Notify();
        }
    }

    /// <summary>
    /// Returns true if the selected unit is currently eligible to invoke
    /// the once-per-turn Supply command.
    /// </summary>
    public bool CanSupplySelected() => SelectedSupplySource() is not null;



    /// <summary>
    /// Returns where the selected unit can take supplies from right now, or
    /// <see langword="null"/> if it cannot.
    /// </summary>
    public SupplyRules.SupplySource? SelectedSupplySource()
    {
        if (CurrentState is null || !IsHumanTurn || SelectedUnitId is null)
        {
            return null;
        }
        var unit = CurrentState.Units[SelectedUnitId.Value];
        return SupplyRules.AvailableSource(CurrentState, unit);
    }

    /// <summary>
    /// Invokes the Supply command on the currently selected unit. Throws via
    /// the engine if the unit is not eligible (caller should gate the UI
    /// with <see cref="CanSupplySelected"/>).
    /// </summary>
    public void SupplySelected()
    {
        if (CurrentState is null || !IsHumanTurn || SelectedUnitId is null)
        {
            return;
        }
        var unit = CurrentState.Units[SelectedUnitId.Value];
        CurrentState = _engine.SupplyUnit(CurrentState, SelectedUnitId.Value);
        Log($"{unit.Type.ShortName} #{unit.Id.Value} supplied at ({unit.Coord.Q},{unit.Coord.R})");
        Notify();
    }

    /// <summary>
    /// Fights the pending attack automatically. The game goes on at once, or
    /// after <see cref="CloseBattle"/> if <see cref="ShowsBattles"/>.
    /// </summary>
    public void ConfirmAttack(Weapon weapon)
    {
        if (CurrentState is null || PendingAttack is not { } pending)
        {
            return;
        }

        var battle = FightAutomatically(CurrentState, pending, weapon, attackerMayRetreat: false) with
        {
            How = CurrentState.Units[pending.AttackerId].Type.WeaponName(weapon),
        };
        if (ShowsBattles)
        {
            PendingAttack = null;
            Battle = battle;
            Notify();
            return;
        }

        FinishAttack(pending, battle.Report.After!, battle.How);
    }



    /// <summary>Starts the pending attack as a battle in which the player gives the orders.</summary>
    public void CommandAttack()
    {
        if (CurrentState is null || PendingAttack is not { } pending)
        {
            return;
        }

        PendingAttack = null;
        Battle = Fight(CurrentState, pending, []);
        Notify();
    }



    /// <summary>Gives the next order of the current battle.</summary>
    /// <param name="order">One of the orders the battle's <see cref="BattleReport.Choice"/> offers.</param>
    /// <exception cref="InvalidOperationException">The battle does not offer that order now.</exception>
    public void GiveOrder(BattleOrder order)
    {
        if (Battle is not { Report.Choice: not null } battle)
        {
            return;
        }

        Battle = Fight(battle.Before, battle.Attack, [.. battle.Orders, order]);
        Notify();
    }



    /// <summary>Leaves a battle that is over, so that the game goes on.</summary>
    public void CloseBattle()
    {
        if (Battle is not { Report.After: { } after } battle)
        {
            return;
        }

        if (_battleClosed is not null)
        {
            _battleClosed.TrySetResult();
            return;
        }

        Battle = null;
        FinishAttack(battle.Attack, after, battle.How);
    }



    private IReadOnlyCollection<Side> CommandedSides => _isGameForTwo ? [Side.Blue, Side.Red] : [HumanSide];



    private ShownBattle Fight(GameState before, PendingAttackInfo attack, IReadOnlyList<BattleOrder> orders)
    {
        var report = attack.TargetUnitId is { } target
            ? _engine.CommandAttack(before, attack.AttackerId, target, CommandedSides, orders)
            : _engine.CommandAttack(before, attack.AttackerId, attack.TargetBuildingCoord!.Value, CommandedSides, orders);
        return new ShownBattle(before, attack, orders, report);
    }



    private ShownBattle FightAutomatically(GameState before, PendingAttackInfo attack, Weapon? weapon, bool attackerMayRetreat)
    {
        var report = attack.TargetUnitId is { } target
            ? _engine.ReportAttack(before, attack.AttackerId, target, weapon, attackerMayRetreat)
            : _engine.ReportAttack(before, attack.AttackerId, attack.TargetBuildingCoord!.Value, weapon);
        return new ShownBattle(before, attack, [], report);
    }



    private void FinishAttack(PendingAttackInfo pending, GameState after, string how)
    {
        var before = CurrentState!;
        var attacker = before.Units[pending.AttackerId];
        var blueBefore = before.Funds[Side.Blue];
        var redBefore = before.Funds[Side.Red];
        CurrentState = after;
        if (pending.TargetUnitId is { } targetUnit)
        {
            var defender = before.Units[targetUnit];
            Log($"{attacker.Type.ShortName} #{attacker.Id.Value} -> {defender.Type.ShortName} #{defender.Id.Value} : "
                + $"{how}, atk {LifeLeft(pending.AttackerId)}, def {LifeLeft(targetUnit)}"
                + FundsSwing(blueBefore, redBefore));
        }
        else if (pending.TargetBuildingCoord is { } buildingCoord)
        {
            var building = before.Map.Tiles[buildingCoord].Building;
            Log($"{attacker.Type.ShortName} #{attacker.Id.Value} -> {building} ({buildingCoord.Q},{buildingCoord.R}) : "
                + $"{how}, atk {LifeLeft(pending.AttackerId)}, factory {(CurrentState.HasIntactBuilding(buildingCoord) ? "survived" : "DESTROYED")}"
                + FundsSwing(blueBefore, redBefore));
        }

        PendingAttack = null;
        SelectedUnitId = CurrentState.Units.ContainsKey(pending.AttackerId) ? pending.AttackerId : null;
        if (CurrentState.Phase == GamePhase.GameOver)
        {
            // Nothing can be commanded any more, so don't leave the attacker
            // selected with its move overlay showing.
            ResetTransientUiState();
        }
        Notify();
    }

    private string LifeLeft(UnitId id)
        => CurrentState!.Units.TryGetValue(id, out var unit) ? $"{unit.HitPoints}/{UnitStats.MaxHitPoints}" : "DESTROYED";

    /// <summary>
    /// If anyone died, the F.P. swing for the log, so the loser sees the
    /// half-value penalty land and the winner sees the bounty; else empty.
    /// </summary>
    private string FundsSwing(int blueBefore, int redBefore)
    {
        var blueDelta = CurrentState!.Funds[Side.Blue] - blueBefore;
        var redDelta = CurrentState.Funds[Side.Red] - redBefore;
        return blueDelta == 0 && redDelta == 0
            ? string.Empty
            : $" | F.P. Blue {Signed(blueDelta)}, Red {Signed(redDelta)}";
    }

    /// <summary>Discards the pending attack without applying it.</summary>
    public void CancelAttack()
    {
        if (PendingAttack is not null)
        {
            PendingAttack = null;
            Notify();
        }
    }

    private bool TryOpenFactoryMenu(HexCoord hex)
    {
        if (CurrentState is null)
        {
            return false;
        }
        if (!CurrentState.Map.Tiles.TryGetValue(hex, out var tile) || tile.Building is not { } building)
        {
            return false;
        }
        if (!ProductionRules.IsProductionBuilding(building))
        {
            return false;
        }
        if (CurrentState.GetBuildingOwner(hex) != HumanSide || !CurrentState.HasIntactBuilding(hex))
        {
            return false;
        }
        // If a unit is standing on the factory hex (one built there that has
        // not left yet), the click belongs to that unit — the player must
        // move it off before the factory becomes available again.
        if (CurrentState.GetUnitAt(hex) is not null)
        {
            return false;
        }
        OpenedFactory = hex;
        SelectedUnitId = null;
        // Defensive: any lingering AI build preview state is unrelated
        // to the human opening their own factory, so wipe it.
        AiBuildPreviewTypeId = null;
        Notify();
        return true;
    }

    /// <summary>Closes the production menu without buying anything.</summary>
    public void CloseFactoryMenu()
    {
        if (OpenedFactory is not null)
        {
            OpenedFactory = null;
            Notify();
        }
    }

    /// <summary>
    /// Builds <paramref name="typeId"/> at the currently-open factory.
    /// No-op if the human has already built somewhere this turn or no menu
    /// is open. A successful build closes the menu; a build the engine
    /// rejects is logged and leaves it open.
    /// </summary>
    public void BuildAtOpenedFactory(string typeId)
    {
        if (CurrentState is null || !IsHumanTurn || OpenedFactory is not { } factory)
        {
            return;
        }
        if (CurrentState.HasBuiltThisTurn(HumanSide))
        {
            return;
        }
        try
        {
            CurrentState = _engine.BuildUnit(CurrentState, factory, typeId);
            Log(ShowsEnemyBuilds || !_isGameForTwo
                ? $"Build queued: {typeId} at ({factory.Q},{factory.R}) — appears next {HumanSide} turn."
                : $"{HumanSide} has ordered a unit.");
        }
        catch (InvalidOperationException ex)
        {
            // UI is meant to gate this (occupied factory, etc.) — swallow
            // any race that slipped past so the page doesn't crash with
            // Blazor's red error bar.
            Log($"Build rejected: {ex.Message}");
            return;
        }
        // Close the menu once the build is queued. The unit appears on the
        // factory hex at the start of the player's next turn.
        OpenedFactory = null;
        Notify();
    }

    /// <summary>Clears any current selection.</summary>
    public void ClearSelection()
    {
        if (SelectedUnitId is not null || PendingAttack is not null)
        {
            SelectedUnitId = null;
            PendingAttack = null;
            Notify();
        }
    }

    /// <summary>
    /// Ends the human's turn, then runs the AI strategy to completion on
    /// the AI side. Returns control to the UI when it is the human's turn
    /// again (or when the game ends).
    /// </summary>
    public async Task EndTurnAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentState is null || !IsHumanTurn)
        {
            return;
        }

        var endingSide = CurrentState.NextToAct;
        CurrentState = _engine.EndTurn(CurrentState);
        Log($"{endingSide} ended turn. Now {CurrentState.NextToAct}'s turn. F.P. Blue {CurrentState.Funds[Side.Blue]}, Red {CurrentState.Funds[Side.Red]}.");
        // Among other things this closes any production menu, so it doesn't
        // carry into the AI's turn showing the wrong side's label.
        ResetTransientUiState();
        Notify();

        // Run the AI's whole phase before returning. It is paced with delays
        // between actions so the player can follow it, so this takes a while.
        await RunAiPhaseAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Switches the open production menu to an intact production building
    /// of the given kind on the human's side — used by the Land/Air tabs
    /// inside the menu so the player can browse both without going back
    /// to the map.
    /// </summary>
    public void SwitchFactoryView(BuildingKind targetKind)
    {
        if (CurrentState is null || OpenedFactory is null)
        {
            return;
        }
        foreach (var tile in CurrentState.Map.Tiles.Values)
        {
            if (tile.Building != targetKind)
            {
                continue;
            }
            if (CurrentState.GetBuildingOwner(tile.Coord) != HumanSide || !CurrentState.HasIntactBuilding(tile.Coord))
            {
                continue;
            }
            OpenedFactory = tile.Coord;
            Notify();
            return;
        }
    }

    private async Task RunAiPhaseAsync(CancellationToken cancellationToken)
    {
        const int safetyCap = 200;
        var actions = 0;
        try
        {
            while (CurrentState is { Phase: GamePhase.PlayerTurn } s
                   && s.NextToAct != HumanSide
                   && actions++ < safetyCap)
            {
                await RunAiActionAsync(s, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException ex)
        {
            // The engine rejected the AI's command. Asking the strategy again
            // would most likely get the same answer, so give up on its turn.
            Log($"AI action rejected: {ex.Message}");
        }
        finally
        {
            // However the loop ended (safety cap, rejected action, cancelled
            // delay), never leave the game on the AI's turn: every human
            // command is ignored until the turn comes back.
            ForceEndAiTurn();
        }
    }

    private void ForceEndAiTurn()
    {
        if (CurrentState is not { Phase: GamePhase.PlayerTurn } s || s.NextToAct == HumanSide)
        {
            return;
        }

        Log($"AI {s.NextToAct} turn force-ended.");
        CurrentState = _engine.EndTurn(s);
        Notify();
    }

    private async Task RunAiActionAsync(GameState s, CancellationToken cancellationToken)
    {
        var action = await _aiStrategy.ChooseNextActionAsync(s, s.NextToAct, cancellationToken).ConfigureAwait(false);

        if (action.Kind == StrategyActionKind.Build && !ShowsEnemyBuilds)
        {
            CurrentState = ApplyAction(action, s);
            Log($"AI {s.NextToAct} has ordered a unit.");
        }
        else if (action.Kind == StrategyActionKind.Build)
        {
            // Pop the factory menu open with the chosen unit highlighted
            // so the player can see what the AI is buying. The try/finally
            // guarantees we tear that preview down even if BuildUnit
            // throws — otherwise the menu would stay locked on the next
            // human turn with Cancel disabled and "Red is building..."
            // stuck on screen.
            try
            {
                OpenedFactory = action.Hex;
                AiBuildPreviewTypeId = action.ProduceTypeId;
                Notify();
                await Task.Delay(TimeSpan.FromMilliseconds(AiBuildPreviewMs), _timeProvider, cancellationToken).ConfigureAwait(false);
                CurrentState = ApplyAction(action, s);
                Log($"AI build queued: {action.ProduceTypeId} at ({action.Hex.Q},{action.Hex.R})");
            }
            finally
            {
                OpenedFactory = null;
                AiBuildPreviewTypeId = null;
            }
        }
        else
        {
            LogAiAction(action, s);
            var blueBefore = s.Funds[Side.Blue];
            var redBefore = s.Funds[Side.Red];
            CurrentState = action.Kind is StrategyActionKind.Attack or StrategyActionKind.AttackBuilding && (ShowsBattles || PlayerCommandsDefense(action, s))
                ? await ShowAiBattleAsync(action, s, cancellationToken).ConfigureAwait(false)
                : ApplyAction(action, s);
            if (action.Kind is StrategyActionKind.Attack or StrategyActionKind.AttackBuilding)
            {
                var blueDelta = CurrentState.Funds[Side.Blue] - blueBefore;
                var redDelta = CurrentState.Funds[Side.Red] - redBefore;
                if (blueDelta != 0 || redDelta != 0)
                {
                    Log($"  F.P. swing: Blue {Signed(blueDelta)}, Red {Signed(redDelta)}");
                }
            }
        }

        Notify();

        // Pace the AI so the player can watch each move/attack/supply
        // play out one step at a time rather than all at once.
        if (action.Kind != StrategyActionKind.EndTurn && action.Kind != StrategyActionKind.Build)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(AiActionDelayMs), _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private bool PlayerCommandsDefense(StrategyAction action, GameState state)
        => CommandsBattles
            && (action.Kind == StrategyActionKind.Attack
                || (action.Kind == StrategyActionKind.AttackBuilding && state.GetBuildingOwner(action.Hex) == HumanSide));



    /// <summary>Shows a battle the AI started and waits until the player has seen or fought it and closed it.</summary>
    private async Task<GameState> ShowAiBattleAsync(StrategyAction action, GameState state, CancellationToken cancellationToken)
    {
        var attack = action.Kind == StrategyActionKind.Attack
            ? PendingAttackInfo.Unit(action.UnitId, action.TargetId)
            : PendingAttackInfo.Building(action.UnitId, action.Hex);
        try
        {
            _battleClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Battle = PlayerCommandsDefense(action, state)
                ? Fight(state, attack, [])
                : FightAutomatically(state, attack, weapon: null, attackerMayRetreat: true);
            Notify();
            await _battleClosed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return Battle.Report.After!;
        }
        finally
        {
            _battleClosed = null;
            Battle = null;
        }
    }



    private GameState ApplyAction(StrategyAction action, GameState state) => action.Kind switch
    {
        StrategyActionKind.EndTurn => _engine.EndTurn(state),
        StrategyActionKind.Move    => _engine.MoveUnit(state, action.UnitId, action.Hex),
        StrategyActionKind.Attack  => _engine.AttackUnit(state, action.UnitId, action.TargetId, attackerMayRetreat: true),
        StrategyActionKind.AttackBuilding => _engine.AttackBuilding(state, action.UnitId, action.Hex),
        StrategyActionKind.Supply  => _engine.SupplyUnit(state, action.UnitId),
        StrategyActionKind.Build   => _engine.BuildUnit(state, action.Hex, action.ProduceTypeId),
        _ => throw new InvalidOperationException($"Unknown action kind {action.Kind}."),
    };

    private static string Signed(int n) => n >= 0 ? "+" + n : n.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private void LogAiAction(StrategyAction action, GameState before)
    {
        switch (action.Kind)
        {
            case StrategyActionKind.Move:
                if (before.Units.TryGetValue(action.UnitId, out var moveUnit))
                {
                    Log($"AI {moveUnit.Type.ShortName} #{moveUnit.Id.Value} moves ({moveUnit.Coord.Q},{moveUnit.Coord.R}) -> ({action.Hex.Q},{action.Hex.R})");
                }
                break;
            case StrategyActionKind.Attack:
                if (before.Units.TryGetValue(action.UnitId, out var atk)
                    && before.Units.TryGetValue(action.TargetId, out var def))
                {
                    Log($"AI {atk.Type.ShortName} #{atk.Id.Value} attacks {def.Type.ShortName} #{def.Id.Value}");
                }
                break;
            case StrategyActionKind.AttackBuilding:
                if (before.Units.TryGetValue(action.UnitId, out var raider))
                {
                    Log($"AI {raider.Type.ShortName} #{raider.Id.Value} attacks the {before.Map.Tiles[action.Hex].Building} at ({action.Hex.Q},{action.Hex.R})");
                }
                break;
            case StrategyActionKind.Supply:
                if (before.Units.TryGetValue(action.UnitId, out var sup))
                {
                    Log($"AI {sup.Type.ShortName} #{sup.Id.Value} supplied");
                }
                break;
            case StrategyActionKind.EndTurn:
                Log($"AI {before.NextToAct} ends turn.");
                break;
        }
    }

    /// <summary>
    /// Clears everything the player has selected, opened or left unconfirmed.
    /// Call it whenever a new state makes those stale. Does not raise
    /// <see cref="StateChanged"/>; the caller does.
    /// </summary>
    private void ResetTransientUiState()
    {
        SelectedUnitId = null;
        PendingAttack = null;
        OpenedFactory = null;
        AiBuildPreviewTypeId = null;
    }

    private void Notify() => StateChanged?.Invoke(this, EventArgs.Empty);
}
