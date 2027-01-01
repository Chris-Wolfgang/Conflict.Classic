using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class ConflictServiceTests
{
    private readonly FakeJsRuntime _js = new();



    private async Task<ConflictService> CreateAsync(Func<GameState, GameState>? change = null)
    {
        var state = await TestGame.CreateAsync();
        return new ConflictService(_js) { CommandsBattles = false, ShowsBattles = false, CurrentState = change is null ? state : change(state) };
    }



    private static HexCoord At(ConflictService service, UnitId id) => service.CurrentState!.Units[id].Coord;



    private static int CountChanges(ConflictService service, Action action)
    {
        var changes = 0;
        service.StateChanged += Count;
        action();
        service.StateChanged -= Count;
        return changes;

        void Count(object? sender, EventArgs e)
        {
            changes++;
        }
    }



    [Fact]
    public void Before_a_mission_starts_every_command_does_nothing()
    {
        var service = new ConflictService(_js);

        var changes = CountChanges
        (
            service,
            () =>
            {
                service.OnHexClicked(HexCoord.Zero);
                service.SupplySelected();
                service.ConfirmAttack(Weapon.Special);
                service.CancelAttack();
                service.BuildAtOpenedFactory("us-infantry");
                service.SwitchFactoryView(BuildingKind.AirFactory);
                service.CloseFactoryMenu();
                service.ClearSelection();
            }
        );

        Assert.Equal(0, changes);
        Assert.Null(service.CurrentState);
        Assert.False(service.IsHumanTurn);
        Assert.False(service.CanSupplySelected());
        Assert.Empty(service.EventLog);
    }



    [Fact]
    public async Task Starting_a_mission_raises_StateChanged_and_logs_the_seed()
    {
        var service = new ConflictService(_js);
        var changes = 0;
        service.StateChanged += (_, _) => changes++;

        await service.StartMissionAsync(seed: 42);

        Assert.Equal(1, changes);
        Assert.True(service.IsHumanTurn);
        Assert.Equal(42, service.CurrentState!.RandomSeed);
        Assert.Contains("seed 42", Assert.Single(service.EventLog), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Starting_again_clears_the_selection_the_pending_attack_and_the_log()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedTank));
        Assert.NotNull(service.PendingAttack);

        await service.StartMissionAsync();

        Assert.Null(service.SelectedUnitId);
        Assert.Null(service.PendingAttack);
        Assert.Null(service.OpenedFactory);
        Assert.Null(service.AiBuildPreviewTypeId);
        Assert.Single(service.EventLog);
    }



    [Theory]
    [InlineData(GamePhase.PlayerTurn, Side.Red)]
    [InlineData(GamePhase.GameOver, Side.Blue)]
    public async Task Clicks_are_ignored_on_the_AI_turn_and_after_the_game(GamePhase phase, Side nextToAct)
    {
        var service = await CreateAsync(s => s.With(phase: phase, nextToAct: nextToAct));

        var changes = CountChanges
        (
            service,
            () =>
            {
                service.OnHexClicked(At(service, TestGame.BlueTank));
                service.OnHexClicked(TestGame.BlueLandFactory);
            }
        );
        await service.EndTurnAsync();

        Assert.Equal(0, changes);
        Assert.Null(service.SelectedUnitId);
        Assert.Null(service.OpenedFactory);
        Assert.Equal(nextToAct, service.CurrentState!.NextToAct);
    }



    [Fact]
    public async Task Clicking_friendly_units_selects_the_last_one_clicked()
    {
        var service = await CreateAsync();

        Assert.Equal(1, CountChanges(service, () => service.OnHexClicked(At(service, TestGame.BlueTank))));
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);

        Assert.Equal(1, CountChanges(service, () => service.OnHexClicked(At(service, TestGame.BlueInfantry))));
        Assert.Equal(TestGame.BlueInfantry, service.SelectedUnitId);

        Assert.Equal(1, CountChanges(service, service.ClearSelection));
        Assert.Null(service.SelectedUnitId);
    }



    [Fact]
    public async Task Clicking_an_enemy_or_an_empty_hex_without_a_selection_does_nothing()
    {
        var service = await CreateAsync();

        var changes = CountChanges
        (
            service,
            () =>
            {
                service.OnHexClicked(At(service, TestGame.RedTank));
                service.OnHexClicked(TestGame.EmptyFarAway);
                service.OnHexClicked(new HexCoord(99, 99));
            }
        );

        Assert.Equal(0, changes);
        Assert.Null(service.SelectedUnitId);
    }



    [Fact]
    public async Task Clicking_a_reachable_hex_moves_the_selected_unit_and_keeps_it_selected()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));

        var changes = CountChanges(service, () => service.OnHexClicked(TestGame.EmptyNextToTank));

        Assert.Equal(1, changes);
        Assert.Equal(TestGame.EmptyNextToTank, At(service, TestGame.BlueTank));
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);
        Assert.Contains("moved (3,0) -> (3,1)", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task Clicking_a_hex_out_of_reach_or_an_enemy_out_of_range_changes_nothing()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueInfantry));
        var before = service.CurrentState;

        var changes = CountChanges
        (
            service,
            () =>
            {
                service.OnHexClicked(TestGame.EmptyFarAway);
                service.OnHexClicked(At(service, TestGame.RedTank));
            }
        );

        Assert.Equal(0, changes);
        Assert.Same(before, service.CurrentState);
        Assert.Null(service.PendingAttack);
    }



    [Fact]
    public async Task An_attack_waits_for_confirmation_and_blocks_other_clicks()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));
        var before = service.CurrentState;

        service.OnHexClicked(At(service, TestGame.RedTank));
        service.OnHexClicked(At(service, TestGame.BlueInfantry));

        Assert.Equal(PendingAttackInfo.Unit(TestGame.BlueTank, TestGame.RedTank), service.PendingAttack);
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);
        Assert.Same(before, service.CurrentState);
    }



    [Fact]
    public async Task Cancelling_an_attack_keeps_the_unit_selected_and_clearing_the_selection_drops_both()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedTank));

        Assert.Equal(1, CountChanges(service, service.CancelAttack));
        Assert.Null(service.PendingAttack);
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);

        service.OnHexClicked(At(service, TestGame.RedTank));
        service.ClearSelection();
        Assert.Null(service.PendingAttack);
        Assert.Null(service.SelectedUnitId);
    }



    [Fact]
    public async Task Confirming_an_attack_applies_it_and_logs_what_is_left_of_both_units()
    {
        var service = await CreateAsync(s => s.WithSeedFor(TestGame.RedTank, Weapon.Special, r => r.Units.ContainsKey(TestGame.BlueTank) && r.Units.ContainsKey(TestGame.RedTank) && r.Funds[Side.Red] == s.Funds[Side.Red]));
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedTank));

        Assert.Equal(1, CountChanges(service, () => service.ConfirmAttack(Weapon.Special)));

        Assert.Null(service.PendingAttack);
        Assert.Equal(TestGame.BlueTank, service.SelectedUnitId);
        Assert.True(service.CurrentState!.Units[TestGame.BlueTank].HasAttacked);
        Assert.Matches(@"M60A3 #2 -> T-62 #5 : 105mm Tank Gun, atk \d+/15, def \d+/15$", service.EventLog[^1]);
    }



    [Fact]
    public async Task Destroying_a_unit_logs_the_change_in_fame_points()
    {
        var service = await CreateAsync(s => s.WithSeedFor(TestGame.RedTank, Weapon.Special, r => r.Units.ContainsKey(TestGame.BlueTank) && !r.Units.ContainsKey(TestGame.RedTank)));
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedTank));

        service.ConfirmAttack(Weapon.Special);

        Assert.False(service.CurrentState!.Units.ContainsKey(TestGame.RedTank));
        Assert.Matches(@"def DESTROYED \| F\.P\. Blue \+\d+, Red -\d+$", service.EventLog[^1]);
    }



    [Fact]
    public async Task Losing_the_attacker_clears_the_selection()
    {
        var service = await CreateAsync(s => s.WithSeedFor(TestGame.RedTank, Weapon.Special, r => !r.Units.ContainsKey(TestGame.BlueTank)));
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedTank));

        service.ConfirmAttack(Weapon.Special);

        Assert.False(service.CurrentState!.Units.ContainsKey(TestGame.BlueTank));
        Assert.Null(service.SelectedUnitId);
        Assert.Contains("atk DESTROYED", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task Winning_the_game_clears_the_selection()
    {
        var service = await CreateAsync(s => s
            .WithUnit(TestGame.RedTank, u => u with { Coord = TestGame.EmptyFarAway })
            .WithUnit(TestGame.RedCommander, u => u with { Coord = new HexCoord(4, 0), HitPoints = 1 })
            .WithSeedFor(TestGame.RedCommander, Weapon.Special, r => r.Winner == Side.Blue));
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(At(service, TestGame.RedCommander));

        service.ConfirmAttack(Weapon.Special);

        Assert.Equal(GamePhase.GameOver, service.CurrentState!.Phase);
        Assert.False(service.IsHumanTurn);
        Assert.Null(service.SelectedUnitId);
    }



    [Theory]
    [InlineData("m60a3", Weapon.Special, true, @"M60A3 #2 -> LandFactory \(4,-1\) : 105mm Tank Gun, atk \d+/15, factory DESTROYED \| F\.P\. Blue \+600, Red -1000$")]
    [InlineData("us-infantry", Weapon.Gun, false, @"-> LandFactory \(4,-1\) : Carbine Gun, atk DESTROYED, factory survived \| F\.P\. Blue -100, Red \+300$")]
    public async Task Attacking_a_factory_waits_for_confirmation_and_logs_who_was_destroyed(string typeId, Weapon weapon, bool attackerWins, string logLine)
    {
        var service = await CreateAsync(s => s
            .WithUnit(TestGame.BlueTank, u => u with { Type = s.Catalog.Get(typeId) })
            .WithSeedForFactory(weapon, r => r.Units.ContainsKey(TestGame.BlueTank) == attackerWins && r.HasIntactBuilding(TestGame.RedLandFactory) != attackerWins));
        service.OnHexClicked(At(service, TestGame.BlueTank));

        service.OnHexClicked(TestGame.RedLandFactory);
        Assert.Equal(PendingAttackInfo.Building(TestGame.BlueTank, TestGame.RedLandFactory), service.PendingAttack);
        service.ConfirmAttack(weapon);

        Assert.Null(service.PendingAttack);
        Assert.Matches(logLine, service.EventLog[^1]);
        Assert.Equal(service.CurrentState!.Units.ContainsKey(TestGame.BlueTank), service.SelectedUnitId is not null);
    }



    [Fact]
    public async Task Supply_works_once_for_a_unit_on_a_city()
    {
        var service = await CreateAsync(s => s.WithUnit(TestGame.BlueInfantry, u => u with { Fuel = 1 }));
        Assert.False(service.CanSupplySelected());
        service.OnHexClicked(TestGame.City);
        Assert.True(service.CanSupplySelected());

        Assert.Equal(1, CountChanges(service, service.SupplySelected));

        var infantry = service.CurrentState!.Units[TestGame.BlueInfantry];
        Assert.Equal(infantry.Type.MaxFuel, infantry.Fuel);
        Assert.False(service.CanSupplySelected());
        Assert.Contains("supplied at (1,1)", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task Clicking_an_own_factory_opens_its_menu_and_drops_the_selection()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));

        service.OnHexClicked(TestGame.BlueLandFactory);

        Assert.Equal(TestGame.BlueLandFactory, service.OpenedFactory);
        Assert.Null(service.SelectedUnitId);
        Assert.Equal(1, CountChanges(service, service.CloseFactoryMenu));
        Assert.Null(service.OpenedFactory);
    }



    [Fact]
    public async Task An_enemy_or_destroyed_factory_has_no_menu()
    {
        var service = await CreateAsync(s => s.WithDestroyed(TestGame.BlueLandFactory));

        service.OnHexClicked(TestGame.RedLandFactory);
        service.OnHexClicked(TestGame.BlueLandFactory);

        Assert.Null(service.OpenedFactory);
    }



    [Fact]
    public async Task Clicking_a_factory_with_a_unit_on_it_selects_the_unit()
    {
        var service = await CreateAsync(s => s.WithUnit(TestGame.BlueInfantry, u => u with { Coord = TestGame.BlueLandFactory }));

        service.OnHexClicked(TestGame.BlueLandFactory);

        Assert.Null(service.OpenedFactory);
        Assert.Equal(TestGame.BlueInfantry, service.SelectedUnitId);
    }



    [Fact]
    public async Task The_menu_switches_between_the_two_factories_but_not_to_a_missing_or_destroyed_one()
    {
        var service = await CreateAsync();
        service.SwitchFactoryView(BuildingKind.AirFactory);
        Assert.Null(service.OpenedFactory);
        service.OnHexClicked(TestGame.BlueLandFactory);

        service.SwitchFactoryView(BuildingKind.AirFactory);
        Assert.Equal(TestGame.BlueAirFactory, service.OpenedFactory);

        service.SwitchFactoryView(BuildingKind.Port);
        Assert.Equal(TestGame.BlueAirFactory, service.OpenedFactory);

        service.CurrentState = service.CurrentState!.WithDestroyed(TestGame.BlueLandFactory);
        service.SwitchFactoryView(BuildingKind.LandFactory);
        Assert.Equal(TestGame.BlueAirFactory, service.OpenedFactory);
    }



    [Fact]
    public async Task A_side_builds_once_per_turn()
    {
        var service = await CreateAsync();
        service.OnHexClicked(TestGame.BlueLandFactory);

        service.BuildAtOpenedFactory("us-infantry");

        Assert.Null(service.OpenedFactory);
        Assert.Equal("us-infantry", service.CurrentState!.PendingProduction[Side.Blue].TypeId);
        Assert.Contains("Build queued: us-infantry", service.EventLog[^1], StringComparison.Ordinal);

        service.OnHexClicked(TestGame.BlueAirFactory);
        var before = service.CurrentState;
        service.BuildAtOpenedFactory("us-infantry");
        Assert.Same(before, service.CurrentState);
    }



    [Fact]
    public async Task A_build_the_engine_rejects_is_logged_and_leaves_the_menu_open()
    {
        var service = await CreateAsync();
        service.OnHexClicked(TestGame.BlueLandFactory);

        service.BuildAtOpenedFactory("a10");

        Assert.Equal(TestGame.BlueLandFactory, service.OpenedFactory);
        Assert.Contains("Build rejected:", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task The_saved_log_is_complete()
    {
        var service = await CreateAsync();
        service.OnHexClicked(At(service, TestGame.BlueTank));
        service.OnHexClicked(TestGame.EmptyNextToTank);
        service.OnHexClicked(TestGame.BlueLandFactory);
        service.BuildAtOpenedFactory("us-infantry");

        await service.SaveLogAsync();

        var (identifier, args) = Assert.Single(_js.Calls);
        Assert.Equal("conflictDownloadText", identifier);
        Assert.Equal(2, service.EventLog.Count);
        Assert.Equal(["conflict-log.txt", string.Join('\n', service.EventLog)], args);
    }
}
