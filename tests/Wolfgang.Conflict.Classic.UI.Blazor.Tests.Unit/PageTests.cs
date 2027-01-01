using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Rules;
using Wolfgang.Conflict.Classic.Engine.Strategy;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Wolfgang.Conflict.Classic.UI.Blazor.Pages;
using Wolfgang.Conflict.Classic.UI.Blazor.Services;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class PageTests : BunitContext
{
    private readonly FakeJsRuntime _js = new();



    private ConflictService AddService(GameState? state = null)
    {
        var service = new ConflictService(_js, ScriptedStrategy.Playing(StrategyAction.EndTurn), new FakeClock()) { CommandsBattles = false, CurrentState = state };
        Services.AddSingleton(service);
        JSInterop.SetupVoid("conflictBoardZoom.attach", _ => true).SetVoidResult();
        JSInterop.Setup<string?>("conflictLandPainter.paint", _ => true).SetResult(result: null);
        return service;
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<Game> page, string text)
        => page.FindAll("button").Single(b => b.TextContent.Trim().StartsWith(text, StringComparison.Ordinal));



    [Fact]
    public void The_home_page_shows_the_product_name_and_links_to_the_game()
    {
        var page = Render<Home>();

        Assert.Equal("Conflict Classic", page.Find("h1").TextContent);
        Assert.Equal("game", page.Find("a").GetAttribute("href"));
    }



    [Theory]
    [InlineData("", "Conflict Classic")]
    [InlineData("game", "Mission 01: First Strike")]
    public void The_router_shows_each_page(string path, string heading)
    {
        AddService();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        Assert.Equal(heading, Render<App>().Find("main h1").TextContent);
    }



    [Fact]
    public void The_router_says_so_when_there_is_no_such_page()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.GetRequiredService<NavigationManager>().NavigateTo("nowhere");

        Assert.Contains("nothing at this address", Render<App>().Find("main [role=alert]").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public void Start_shows_the_board_the_status_and_the_log()
    {
        var service = AddService();
        var page = Render<Game>();

        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");

        Assert.NotNull(service.CurrentState);
        Assert.Equal("Turn 1", page.Find(".turn").TextContent);
        Assert.Equal("Blue's turn", page.Find(".side").TextContent);
        Assert.Contains("Click one of your units", page.Find(".hint").TextContent, StringComparison.Ordinal);
        Assert.Contains("Mission 01: First Strike started at level 1", page.Find(".event-log-line").TextContent, StringComparison.Ordinal);
    }



    /// <summary>board-zoom.js looks for the board in the element right after the buttons.</summary>
    [Fact]
    public void The_zoom_buttons_stand_right_before_the_window_with_the_board()
    {
        AddService();
        var page = Render<Game>();

        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");

        var window = page.Find(".board-zoom").NextElementSibling!;
        Assert.Equal("board-view", window.ClassName);
        Assert.Equal("0", window.GetAttribute("tabindex"));
        Assert.NotNull(window.QuerySelector("svg.hex-board"));
    }



    [Theory]
    [InlineData(null, "Blue F.P.: 5000", "Red F.P.: 10000")]
    [InlineData("2", "Blue F.P.: 2000", "Red F.P.: 8000")]
    [InlineData("3", "Blue F.P.: 0", "Red F.P.: 5000")]
    public void The_chosen_level_sets_the_starting_F_P(string? level, string blue, string red)
    {
        AddService();
        var page = Render<Game>();
        if (level is not null)
        {
            page.Choose(".level-picker", level);
        }

        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");

        Assert.Equal([blue, red], page.FindAll(".funds").Select(e => e.TextContent));
    }



    [Fact]
    public async Task With_three_units_per_turn_the_page_counts_them_and_says_when_they_are_used()
    {
        var service = AddService();
        var page = Render<Game>();
        page.Choose(".units-picker", "3");
        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");
        Assert.Equal("Units used: 0 of 3", page.Find(".quota").TextContent);

        for (var used = 1; used <= 3; used++)
        {
            var state = service.CurrentState!;
            var unit = state.Units.Values.First(u => u.Side == Side.Blue && !u.HasActed && MovementRules.GetReachable(state, u).Count > 0);
            await page.InvokeAsync(() =>
            {
                service.OnHexClicked(unit.Coord);
                service.OnHexClicked(MovementRules.GetReachable(state, unit)[0]);
                service.ClearSelection();
            });
        }

        Assert.Equal("Units used: 3 of 3", page.Find(".quota").TextContent);
        Assert.Contains("All units for this turn are used", page.Find(".hint").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public void Without_a_limit_no_units_are_counted()
    {
        var service = AddService();
        service.UnitsPerTurn = 3;
        var page = Render<Game>();
        page.Choose(".units-picker", "all");
        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");

        Assert.Empty(page.FindAll(".quota"));
    }



    [Fact]
    public async Task The_page_says_what_Red_is_building_until_that_is_hidden()
    {
        var state = (await TestGame.CreateAsync()).With(nextToAct: Side.Red);
        var engine = new GameEngine();
        AddService(engine.EndTurn(engine.BuildUnit(state, TestGame.RedLandFactory, "red-infantry")));
        var page = Render<Game>();

        Assert.StartsWith("Red is building: ", page.Find(".enemy-order").TextContent, StringComparison.Ordinal);
        page.Choose(".enemy-builds", "hidden");
        Assert.Empty(page.FindAll(".enemy-order"));
        page.Choose(".enemy-builds", "shown");
        Assert.Single(page.FindAll(".enemy-order"));
    }



    [Fact]
    public async Task The_lines_between_the_hexes_can_be_hidden_without_the_marks_for_moves()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();
        service.OnHexClicked(new HexCoord(3, 0));
        int Lines() => page.FindAll(".hex-board polygon[stroke-width='1']").Count(p => !string.Equals(p.GetAttribute("stroke"), p.GetAttribute("fill"), StringComparison.Ordinal));
        int Marks() => page.FindAll(".hex-board polygon[fill-opacity]").Count;
        var hexes = service.CurrentState!.Map.Tiles.Count;
        var marks = Marks();

        Assert.Equal(hexes, Lines());
        page.Choose(".hexes", "hidden");
        Assert.Equal(0, Lines());
        Assert.NotEqual(0, marks);
        Assert.Equal(marks, Marks());
        page.Choose(".hexes", "shown");
        Assert.Equal(hexes, Lines());
    }



    [Fact]
    public async Task A_mission_file_can_be_played_instead_of_Mission_01()
    {
        AddService();
        var page = Render<Game>();

        ChooseFile(page, (await Mission01Async()).Replace("Mission 01: First Strike", "My mission", StringComparison.Ordinal));
        page.WaitForAssertion(() => Assert.Equal("My mission", page.Find("h1").TextContent));
        Button(page, "Start My mission").Click();
        page.WaitForElement("svg.hex-board");

        Assert.Contains("My mission started at level 1", page.Find(".event-log-line").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task After_choosing_a_mission_file_the_player_can_go_back_to_Mission_01()
    {
        AddService();
        var page = Render<Game>();
        ChooseFile(page, (await Mission01Async()).Replace("Mission 01: First Strike", "My mission", StringComparison.Ordinal));
        page.WaitForState(() => page.FindAll(".mission-file button").Count == 1);

        Button(page, "Back to Mission 01").Click();
        Button(page, "Start Mission 01").Click();
        page.WaitForElement("svg.hex-board");

        Assert.Equal("Mission 01: First Strike", page.Find("h1").TextContent);
    }



    [Fact]
    public async Task After_a_game_another_mission_can_be_chosen()
    {
        AddService((await TestGame.CreateAsync()).With(phase: GamePhase.GameOver, winner: Side.Red));
        var page = Render<Game>();

        ChooseFile(page, (await Mission01Async()).Replace("Mission 01: First Strike", "My mission", StringComparison.Ordinal));
        page.WaitForAssertion(() => Assert.Equal("Start My mission", page.Find(".start-button").TextContent));
        Button(page, "Start My mission").Click();
        page.WaitForState(() => page.FindAll(".game-over").Count == 0);

        Assert.Equal("My mission", page.Find("h1").TextContent);
    }



    [Theory]
    [InlineData("not a mission", "malformed")]
    [InlineData("{}", "can't be played")]
    public void A_file_that_is_no_mission_is_refused_with_the_reason(string content, string reason)
    {
        AddService();
        var page = Render<Game>();

        ChooseFile(page, content);
        page.WaitForElement(".file-error");

        Assert.Contains(reason, page.Find(".file-error").TextContent, StringComparison.Ordinal);
        Assert.Equal("Mission 01: First Strike", page.Find("h1").TextContent);
    }



    [Fact]
    public async Task A_mission_with_impossible_units_is_refused()
    {
        AddService();
        var page = Render<Game>();

        ChooseFile(page, (await Mission01Async()).Replace("\"type\": \"m151\"", "\"type\": \"sword\"", StringComparison.Ordinal));
        page.WaitForElement(".file-error");

        Assert.Contains("Unknown unit type 'sword'", page.Find(".file-error").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public void A_file_over_1_MB_is_refused()
    {
        AddService();
        var page = Render<Game>();

        ChooseFile(page, new string(' ', (1024 * 1024) + 1));

        Assert.Contains("too big", page.Find(".file-error").TextContent, StringComparison.Ordinal);
    }



    private static void ChooseFile(IRenderedComponent<Game> page, string content)
        => page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(content, "mission.json"));



    private static async Task<string> Mission01Async()
    {
        await using var stream = typeof(MissionLoader).Assembly.GetManifestResourceStream("Wolfgang.Conflict.Classic.Engine.Maps.mission01.json")!;
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }



    [Fact]
    public async Task The_side_panel_shows_the_selected_unit()
    {
        var service = AddService((await TestGame.CreateAsync()).WithUnit(TestGame.BlueCommander, u => u with { Fuel = 0, HasMoved = true, HasAttacked = true }));
        var page = Render<Game>();

        service.OnHexClicked(new HexCoord(3, 0));
        Assert.Equal("M60A3", page.Find(".side-panel h2").TextContent.Trim());
        Assert.Contains("not moved, not attacked", page.Find(".unit-stats").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".low"));

        service.OnHexClicked(new HexCoord(1, 0));
        Assert.Equal("M1A1 Abrams (H)", page.Find(".side-panel h2").TextContent.Trim());
        Assert.Contains("(out of fuel)", page.Find(".low").TextContent, StringComparison.Ordinal);

        Button(page, "Deselect").Click();
        Assert.Empty(page.FindAll(".unit-stats"));
    }



    [Theory]
    [InlineData("red-infantry", "Total Victory likely")]
    [InlineData("zsu23", "Total Victory likely")]
    [InlineData("brdm2", "At advantage")]
    [InlineData("t62", "Even fight")]
    [InlineData("t80", "At disadvantage")]
    [InlineData("su25", "Heavy losses likely")]
    public async Task The_attack_prompt_shows_the_outlook_from_the_manuals_chart(string redTypeId, string outlook)
    {
        var state = await TestGame.CreateAsync();
        var service = AddService(state.WithUnit(TestGame.RedTank, u => u with { Type = state.Catalog.Get(redTypeId) }));
        var page = Render<Game>();
        service.OnHexClicked(new HexCoord(3, 0));

        service.OnHexClicked(new HexCoord(4, 0));

        Assert.Equal($"Manual's chart: {outlook}", page.Find(".chart").TextContent);
    }



    [Fact]
    public async Task The_supply_button_says_whether_the_supplier_can_repair()
    {
        var state = await TestGame.CreateAsync();
        var service = AddService(state
            .WithUnit(TestGame.BlueTank, u => u with { Fuel = 1 })
            .WithUnit(TestGame.BlueInfantry, u => u with { Type = state.Catalog.Get("us-supply-truck"), Coord = new HexCoord(2, 0) }));
        var page = Render<Game>();

        service.OnHexClicked(new HexCoord(3, 0));
        Assert.Equal("Supply (refuel + rearm)", Button(page, "Supply").TextContent.Trim());
        Button(page, "Supply").Click();

        var tank = service.CurrentState!.Units[TestGame.BlueTank];
        Assert.Equal(tank.Type.MaxFuel, tank.Fuel);
        Assert.Empty(page.FindAll("button.supply"));
    }



    [Fact]
    public async Task The_supply_button_offers_repair_in_a_city()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();

        service.OnHexClicked(TestGame.City);

        Assert.Equal("Supply (refuel + repair)", Button(page, "Supply").TextContent.Trim());
    }



    [Fact]
    public async Task The_attack_prompt_can_be_cancelled_or_confirmed()
    {
        var service = AddService((await TestGame.CreateAsync()).WithSeedFor(TestGame.RedTank, Weapon.Special, r => r.Units.ContainsKey(TestGame.BlueTank)));
        var page = Render<Game>();
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(TestGame.RedLandFactory);
        Assert.Equal("LandFactory", page.Find(".attack-confirm .red").TextContent);
        Assert.Equal("Manual's chart: At advantage", page.Find(".chart").TextContent);

        Button(page, "Cancel").Click();
        Assert.Empty(page.FindAll(".attack-confirm"));
        Assert.Null(service.PendingAttack);

        service.OnHexClicked(new HexCoord(4, 0));
        Button(page, "105mm Tank Gun").Click();
        Assert.Empty(page.FindAll(".attack-confirm"));
        Assert.True(service.CurrentState!.Units[TestGame.BlueTank].HasAttacked);
    }



    [Fact]
    public async Task The_attack_prompt_offers_each_weapon_and_the_gun_costs_no_shell()
    {
        var service = AddService((await TestGame.CreateAsync()).WithSeedFor(TestGame.RedTank, Weapon.Gun, r => r.Units.ContainsKey(TestGame.BlueTank)));
        var page = Render<Game>();
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(new HexCoord(4, 0));

        Assert.Equal(["105mm Tank Gun", "12.7mm Machine Gun"], page.FindAll(".weapon").Select(w => w.TextContent));
        Assert.Equal(["7-12 LIFE a hit", "1 LIFE a hit"], page.FindAll(".damage").Select(o => o.TextContent));
        Assert.Equal("1 SHELL a shot, 14 left", Assert.Single(page.FindAll(".shells")).TextContent);

        Button(page, "12.7mm Machine Gun").Click();
        Assert.Equal(14, service.CurrentState!.Units[TestGame.BlueTank].Ammo);
        Assert.Contains("12.7mm Machine Gun", service.EventLog[^1], StringComparison.Ordinal);
    }



    [Fact]
    public async Task The_attack_prompt_offers_only_the_gun_once_the_shells_are_gone()
    {
        var service = AddService((await TestGame.CreateAsync()).WithUnit(TestGame.BlueTank, u => u with { Ammo = 0 }));
        var page = Render<Game>();
        service.OnHexClicked(new HexCoord(3, 0));
        service.OnHexClicked(new HexCoord(4, 0));

        Assert.Equal("12.7mm Machine Gun", Assert.Single(page.FindAll(".weapon")).TextContent);
        Assert.Empty(page.FindAll(".shells"));
    }



    [Fact]
    public async Task The_side_panel_shows_SHELL_only_for_a_unit_with_a_special_weapon()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();

        service.OnHexClicked(new HexCoord(3, 0));
        Assert.Contains("SHELL: 14 / 14", page.Find(".unit-stats").TextContent, StringComparison.Ordinal);

        service.OnHexClicked(TestGame.City);
        Assert.DoesNotContain("SHELL", page.Find(".unit-stats").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task The_supply_button_shows_only_for_a_unit_that_can_supply()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();
        Assert.Empty(page.FindAll(".supply"));
        service.OnHexClicked(TestGame.City);

        page.Find(".supply").Click();

        Assert.True(service.CurrentState!.Units[TestGame.BlueInfantry].HasSupplied);
        Assert.Empty(page.FindAll(".supply"));
    }



    [Fact]
    public async Task Clicking_the_board_opens_the_production_menu_and_Build_orders_the_unit()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();

        page.FindAll("polygon[style]")[0].Click();
        Assert.Equal(TestGame.BlueLandFactory, page.FindComponent<ProductionMenu>().Instance.Factory);
        page.FindAll(".production-slot")[0].Click();
        page.Find(".build").Click();

        Assert.Empty(page.FindAll(".production-menu"));
        Assert.Equal("us-infantry", service.CurrentState!.PendingProduction[Side.Blue].TypeId);
    }



    [Fact]
    public async Task End_Turn_plays_the_AI_turn()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();

        Button(page, "End Turn").Click();

        page.WaitForAssertion(() => Assert.Equal("Turn 2", page.Find(".turn").TextContent));
        Assert.True(service.IsHumanTurn);
    }



    [Fact]
    public async Task On_the_AI_turn_End_Turn_is_disabled_and_the_hint_says_who_moves()
    {
        AddService((await TestGame.CreateAsync()).With(nextToAct: Side.Red));
        var page = Render<Game>();

        Assert.Equal("Red is moving...", page.Find(".hint").TextContent);
        Assert.Equal("Red's turn", page.Find(".side.red").TextContent);
        Assert.True(Button(page, "End Turn").HasAttribute("disabled"));
    }



    [Theory]
    [InlineData(Side.Blue, "blue")]
    [InlineData(Side.Red, "red")]
    public async Task Game_over_names_the_winner_and_Play_again_starts_a_new_game(Side winner, string cssClass)
    {
        var service = AddService((await TestGame.CreateAsync()).With(phase: GamePhase.GameOver, winner: winner));
        var page = Render<Game>();
        Assert.Equal(winner.ToString(), page.Find($".game-over strong.{cssClass}").TextContent);
        Assert.Equal("Game over.", page.Find(".hint").TextContent);

        Button(page, "Play again").Click();

        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".game-over")));
        Assert.Equal(GamePhase.PlayerTurn, service.CurrentState!.Phase);
    }



    [Fact]
    public async Task The_log_shows_the_newest_500_entries_first_and_saves_them_all()
    {
        var service = AddService(await TestGame.CreateAsync());
        service.OnHexClicked(TestGame.BlueLandFactory);
        for (var i = 0; i < 510; i++)
        {
            // A rejected build is the cheapest thing that adds a log entry.
            service.BuildAtOpenedFactory($"type-{i}");
        }
        service.CloseFactoryMenu();
        var page = Render<Game>();

        var lines = page.FindAll(".event-log-line");
        Assert.Equal(501, lines.Count);
        Assert.Contains("type-509", lines[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("10 earlier entries", lines[^1].TextContent, StringComparison.Ordinal);

        Button(page, "Save log to file").Click();
        Assert.Contains("type-0'", (string)Assert.Single(_js.Calls).Args[1]!, StringComparison.Ordinal);
    }



    [Fact]
    public async Task A_page_that_is_gone_no_longer_listens_to_the_service()
    {
        var service = AddService(await TestGame.CreateAsync());
        var page = Render<Game>();
        var renders = page.RenderCount;
        page.Instance.Dispose();

        service.OnHexClicked(new HexCoord(3, 0));

        Assert.Equal(renders, page.RenderCount);
    }
}
