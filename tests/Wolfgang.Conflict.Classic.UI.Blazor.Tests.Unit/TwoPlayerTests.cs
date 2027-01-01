using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.UI.Blazor.Pages;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class TwoPlayerTests : BunitContext
{
    private static ConflictService Service()
        => new(new FakeJsRuntime(), new ScriptedStrategy(_ => throw new InvalidOperationException("The computer must not play.")), new FakeClock())
        {
            TwoPlayers = true,
        };



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_other_players_build_is_named_only_when_builds_are_shown(bool shown)
    {
        var service = Service();
        service.ShowsEnemyBuilds = shown;
        await service.StartMissionAsync(seed: 1);
        var state = service.CurrentState!;
        var factory = state.Map.Tiles.Values.First(t => t.Building == BuildingKind.LandFactory && t.Owner == Side.Blue).Coord;

        service.OnHexClicked(factory);
        service.BuildAtOpenedFactory("us-infantry");
        Assert.Null(service.EnemyOrder);
        await service.EndTurnAsync();

        Assert.Equal(shown ? "us-infantry" : null, service.EnemyOrder?.TypeId);
        Assert.Equal(shown, service.EventLog.Any(l => l.Contains("us-infantry", StringComparison.Ordinal)));
    }



    [Fact]
    public async Task Both_players_command_their_own_side_in_turn()
    {
        var service = Service();
        await service.StartMissionAsync(seed: 1);

        Assert.Equal(Side.Blue, service.HumanSide);
        await service.EndTurnAsync();
        Assert.Equal(Side.Red, service.HumanSide);
        Assert.True(service.IsHumanTurn);
        var red = service.CurrentState!.Units.Values.First(u => u.Side == Side.Red);
        service.OnHexClicked(red.Coord);
        Assert.Equal(red.Id, service.SelectedUnitId);
        await service.EndTurnAsync();

        Assert.Equal(Side.Blue, service.HumanSide);
        Assert.Equal(2, service.CurrentState.TurnNumber);
    }



    [Fact]
    public async Task Changing_the_number_of_players_waits_for_the_next_game()
    {
        var service = Service();
        await service.StartMissionAsync(seed: 1);
        await service.EndTurnAsync();

        service.TwoPlayers = false;
        Assert.Equal(Side.Red, service.HumanSide);
        await service.StartMissionAsync(seed: 1);

        Assert.Equal(Side.Blue, service.HumanSide);
    }



    [Fact]
    public async Task In_a_battle_both_players_give_orders()
    {
        var service = Service();
        await service.StartMissionAsync(seed: 1);
        service.CurrentState = await TestGame.CreateAsync();
        service.OnHexClicked(service.CurrentState.Units[TestGame.BlueTank].Coord);
        service.OnHexClicked(service.CurrentState.Units[TestGame.RedTank].Coord);
        service.CommandAttack();
        var asked = new HashSet<bool>();

        while (service.Battle is { Report.Choice: { } choice })
        {
            asked.Add(choice.ByAttacker);
            service.GiveOrder(choice.Orders[0]);
        }

        Assert.Equal(2, asked.Count);
    }



    [Fact]
    public void The_start_screen_offers_a_game_for_two()
    {
        var service = Service();
        service.TwoPlayers = false;
        Services.AddSingleton(service);
        JSInterop.SetupVoid("conflictBoardZoom.attach", _ => true).SetVoidResult();
        JSInterop.Setup<string?>("conflictLandPainter.paint", _ => true).SetResult(result: null);
        var page = Render<Game>();

        page.Choose(".players-picker", "a second player");
        page.Find(".start-button").Click();
        page.WaitForElement("svg.hex-board");
        page.FindAll("button").Single(b => string.Equals(b.TextContent.Trim(), "End Turn", StringComparison.Ordinal)).Click();

        page.WaitForAssertion(() => Assert.Equal("Red's turn", page.Find(".side").TextContent));
        Assert.Contains("Click one of your units", page.Find(".hint").TextContent, StringComparison.Ordinal);
    }
}
