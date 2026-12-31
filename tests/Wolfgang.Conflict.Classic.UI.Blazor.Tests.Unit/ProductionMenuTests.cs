using Bunit;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class ProductionMenuTests : BunitContext
{
    private readonly List<string> _built = [];
    private readonly List<BuildingKind> _switched = [];



    private IRenderedComponent<ProductionMenu> RenderMenu(GameState? state, HexCoord factory, string? aiPreview = null)
        => Render<ProductionMenu>(p => p
            .Add(x => x.State, state)
            .Add(x => x.Factory, factory)
            .Add(x => x.HumanSide, Side.Blue)
            .Add(x => x.AiPreviewTypeId, aiPreview)
            .Add(x => x.OnBuild, _built.Add)
            .Add(x => x.OnSwitch, _switched.Add));



    private static bool CanBuild(IRenderedComponent<ProductionMenu> menu) => !menu.Find(".build").HasAttribute("disabled");



    private static string Hint(IRenderedComponent<ProductionMenu> menu) => menu.Find(".production-hint").TextContent;



    [Fact]
    public void Without_a_game_there_is_no_menu()
    {
        Assert.Empty(RenderMenu(state: null, HexCoord.Zero).Markup.Trim());
    }



    [Fact]
    public async Task Locked_units_show_no_name_and_cannot_be_picked()
    {
        var menu = RenderMenu(await TestGame.CreateAsync(), TestGame.BlueAirFactory);

        // Blue holds 5000 F.P., so the A-10 (5800) and the F-16C (6200) are locked.
        var locked = menu.FindAll(".production-slot.empty");
        Assert.Equal(2, locked.Count);
        Assert.All(locked, slot => Assert.True(slot.HasAttribute("disabled")));
        Assert.DoesNotContain("A-10", menu.Markup, StringComparison.Ordinal);
        Assert.Equal(["Inf", "AH-1S", "AH-64", "F-4E"], menu.FindAll(".slot-name").Select(n => n.TextContent));
    }



    [Fact]
    public async Task Picking_a_unit_enables_Build_and_picking_it_again_drops_it()
    {
        var menu = RenderMenu(await TestGame.CreateAsync(), TestGame.BlueLandFactory);
        Assert.False(CanBuild(menu));

        menu.FindAll(".production-slot")[1].Click();
        Assert.True(CanBuild(menu));
        Assert.Equal("Press Build to confirm.", Hint(menu));

        menu.FindAll(".production-slot")[1].Click();
        Assert.False(CanBuild(menu));
        Assert.Equal("Tap a unit to select it.", Hint(menu));

        menu.FindAll(".production-slot")[1].Click();
        menu.Find(".build").Click();
        Assert.Equal(["us-commando"], _built);
    }



    [Fact]
    public async Task Switching_factory_drops_the_pick()
    {
        var menu = RenderMenu(await TestGame.CreateAsync(), TestGame.BlueLandFactory);
        menu.FindAll(".production-slot")[0].Click();

        menu.FindAll("button.factory-tab")[1].Click();
        menu.Render(p => p.Add(x => x.Factory, TestGame.BlueAirFactory));
        menu.FindAll("button.factory-tab")[0].Click();

        Assert.Equal([BuildingKind.AirFactory, BuildingKind.LandFactory], _switched);
        Assert.Empty(menu.FindAll(".production-slot.selected"));
        Assert.False(CanBuild(menu));
    }



    [Fact]
    public async Task Build_stays_disabled_whenever_the_engine_would_refuse()
    {
        var state = await TestGame.CreateAsync();
        var factory = TestGame.BlueLandFactory;

        AssertRefused(state.WithDestroyed(factory), "This factory has been destroyed.");
        AssertRefused(state.WithUnit(TestGame.BlueTank, u => u with { Coord = factory }), "Factory blocked");
        AssertRefused(state.With(units: state.Units.Values.Select(u => u with { HasMoved = true })), "All units have moved");

        void AssertRefused(GameState refused, string hint)
        {
            var menu = RenderMenu(refused, factory);
            menu.FindAll(".production-slot")[0].Click();

            Assert.StartsWith(hint, Hint(menu), StringComparison.Ordinal);
            Assert.False(CanBuild(menu));
        }
    }



    [Fact]
    public async Task After_a_build_the_ordered_unit_is_marked_and_nothing_else_can_be_ordered()
    {
        var state = new GameEngine().BuildUnit(await TestGame.CreateAsync(), TestGame.BlueLandFactory, "us-commando");

        var menu = RenderMenu(state, TestGame.BlueLandFactory);

        Assert.Equal("Cmdo", menu.Find(".production-slot.built .slot-name").TextContent);
        Assert.All(menu.FindAll(".production-slot"), slot => Assert.True(slot.HasAttribute("disabled")));
        Assert.Contains("Commando ordered at the land factory.", Hint(menu), StringComparison.Ordinal);
    }



    [Fact]
    public async Task After_a_build_the_other_factory_says_what_was_ordered_and_offers_nothing()
    {
        var state = new GameEngine().BuildUnit(await TestGame.CreateAsync(), TestGame.BlueLandFactory, "us-commando");

        var menu = RenderMenu(state, TestGame.BlueAirFactory);

        Assert.All(menu.FindAll(".production-slot"), slot => Assert.True(slot.HasAttribute("disabled")));
        Assert.False(CanBuild(menu));
        Assert.Contains("Commando ordered at the land factory.", Hint(menu), StringComparison.Ordinal);
        Assert.Contains("one factory per turn", Hint(menu), StringComparison.Ordinal);
    }



    [Fact]
    public async Task On_the_AI_turn_the_menu_highlights_the_AIs_choice_and_is_locked()
    {
        var state = (await TestGame.CreateAsync()).With(nextToAct: Side.Red);

        var menu = RenderMenu(state, TestGame.RedLandFactory, aiPreview: "t62");

        Assert.Equal("T-62", menu.Find(".ai-preview .slot-name").TextContent);
        Assert.StartsWith("Red is building", Hint(menu), StringComparison.Ordinal);
        Assert.All(menu.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
    }



    [Fact]
    public async Task An_enemy_factory_can_only_be_viewed()
    {
        var menu = RenderMenu(await TestGame.CreateAsync(), TestGame.RedLandFactory);

        Assert.Equal("Viewing enemy factory.", Hint(menu));
        Assert.Empty(menu.FindAll("button.factory-tab"));
        Assert.False(CanBuild(menu));
    }
}
