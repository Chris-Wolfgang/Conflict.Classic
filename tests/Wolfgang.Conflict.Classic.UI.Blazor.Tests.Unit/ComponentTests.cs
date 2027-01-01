using System.Globalization;
using Bunit;
using Wolfgang.Conflict.Classic.Engine.Game;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Wolfgang.Conflict.Classic.UI.Blazor.Rendering;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class ComponentTests : BunitContext
{
    private const string PaintLand = "conflictLandPainter.paint";

    private readonly JSRuntimeInvocationHandler<string?> _landPainter;



    public ComponentTests() => _landPainter = JSInterop.Setup<string?>(PaintLand, _ => true);



    private IRenderedComponent<HexBoardSvg> RenderBoard(GameState state, UnitId? selected = null, Action<HexCoord>? onClick = null)
        => Render<HexBoardSvg>(p => p
            .Add(x => x.State, state)
            .Add(x => x.SelectedUnitId, selected)
            .Add(x => x.OnHexClick, onClick ?? (_ => { })));



    private static AngleSharp.Dom.IElement HexTarget(IRenderedComponent<HexBoardSvg> board, HexCoord hex)
        => board.FindAll("polygon[style]")[MapDefinition.EnumerateCoords(8, 3).ToList().IndexOf(hex)];



    [Fact]
    public async Task The_board_draws_every_hex_building_and_unit()
    {
        var board = RenderBoard(await TestGame.CreateAsync());

        Assert.Equal(24, board.FindComponents<HexTile>().Count);
        Assert.Equal(4, board.FindComponents<BuildingGlyph>().Count);
        Assert.Equal(5, board.FindComponents<UnitGlyph>().Count);
        Assert.Empty(board.FindAll("polygon[fill-opacity]"));
    }



    [Fact]
    public async Task The_painted_land_takes_the_place_of_the_drawn_hexes_when_it_is_ready()
    {
        var board = RenderBoard(await TestGame.CreateAsync(), TestGame.BlueTank);
        var marks = board.FindAll("polygon[fill-opacity]").Count;

        Assert.Empty(board.FindAll(".land-picture"));
        Assert.Equal(24, board.FindComponents<HexTile>().Count);

        _landPainter.SetResult("blob:land");

        board.WaitForAssertion(() => Assert.Equal("blob:land", board.Find(".land-picture").GetAttribute("href")));
        Assert.Empty(board.FindComponents<HexTile>());
        Assert.Equal(24, board.FindAll(".hex-line").Count);
        Assert.Equal(marks, board.FindAll("polygon[fill-opacity]").Count);
        Assert.Equal(5, board.FindComponents<UnitGlyph>().Count);

        board.Render(p => p.Add(x => x.ShowsHexes, value: false));
        Assert.Empty(board.FindAll(".hex-line"));
        Assert.Single(JSInterop.Invocations[PaintLand]);
    }



    [Fact]
    public async Task The_painter_gets_the_ground_and_the_buildings_of_the_map()
    {
        RenderBoard(await TestGame.CreateAsync());

        var land = Assert.IsType<HexBoardSvg.Land>(JSInterop.Invocations[PaintLand].Single().Arguments[0]);

        Assert.Equal((8, 3, 375.0), (land.Width, land.Height, land.BoardWidth));
        Assert.Equal(24, land.Tiles.Length);
        Assert.Equal(4, land.Tiles.Count(t => t.HasBuilding));
        Assert.All(land.Tiles, t => Assert.True(Enum.TryParse<Terrain>(t.Terrain, out _)));
    }



    [Fact]
    public async Task The_drawn_hexes_stay_when_the_browser_cannot_paint_the_land()
    {
        var board = RenderBoard(await TestGame.CreateAsync());

        _landPainter.SetResult(result: null);
        board.Render();

        Assert.Empty(board.FindAll(".land-picture"));
        Assert.Equal(24, board.FindComponents<HexTile>().Count);
    }



    [Fact]
    public async Task A_picture_that_is_ready_too_late_does_not_show_under_another_map()
    {
        var board = RenderBoard(await TestGame.CreateAsync());
        var next = JSInterop.Setup<string?>(PaintLand, _ => true);
        var other = await TestGame.CreateAsync();
        board.Render(p => p.Add(x => x.State, other));

        _landPainter.SetResult("blob:first");
        board.Render();
        Assert.Empty(board.FindAll(".land-picture"));

        next.SetResult("blob:second");
        board.WaitForAssertion(() => Assert.Equal("blob:second", board.Find(".land-picture").GetAttribute("href")));
    }



    [Fact]
    public async Task Selecting_a_unit_marks_where_it_can_move_and_what_it_can_attack()
    {
        var state = await TestGame.CreateAsync();
        var board = RenderBoard(state, TestGame.BlueTank);

        Assert.NotEmpty(board.FindAll($"polygon[fill-opacity='0.30'][fill='{NesPalette.BlueSide}']"));
        Assert.Equal(2, board.FindAll($"polygon[fill-opacity='0.35'][fill='{NesPalette.Damage}']").Count);
        Assert.Single(board.FindAll($"polygon[stroke='{NesPalette.Selection}']"));

        board.Render(p => p.Add(x => x.State, state.WithUnit(TestGame.BlueTank, u => u with { HasMoved = true, HasAttacked = true })));
        Assert.Empty(board.FindAll("polygon[fill-opacity]"));

        board.Render(p => p.Add(x => x.SelectedUnitId, value: null));
        Assert.Empty(board.FindAll($"polygon[stroke='{NesPalette.Selection}']"));
    }



    [Fact]
    public async Task Clicking_a_hex_reports_it()
    {
        var clicked = new List<HexCoord>();
        var board = RenderBoard(await TestGame.CreateAsync(), onClick: clicked.Add);

        HexTarget(board, TestGame.City).Click();

        Assert.Equal([TestGame.City], clicked);
    }



    [Fact]
    public async Task Hovering_a_unit_shows_its_card_without_drawing_the_board_again()
    {
        var state = (await TestGame.CreateAsync())
            .WithUnit(TestGame.BlueTank, u => u with { HasMoved = true, HasAttacked = true })
            .WithUnit(TestGame.RedTank, u => u with { Fuel = 0 });
        var board = RenderBoard(state);
        var tile = board.FindComponents<HexTile>()[0];
        var renders = tile.RenderCount;

        HexTarget(board, TestGame.EmptyFarAway).MouseOver();
        HexTarget(board, TestGame.EmptyFarAway).MouseOut();
        Assert.Empty(board.FindAll(".unit-cue-card"));

        HexTarget(board, new HexCoord(3, 0)).MouseOver();
        Assert.Equal("moved, fired", board.Find(".unit-cue-card.blue .cue-status").TextContent);
        Assert.Equal("none", board.Find("foreignObject").GetAttribute("pointer-events")); // it covers hexes that must stay clickable

        HexTarget(board, new HexCoord(4, 0)).MouseOver();
        HexTarget(board, new HexCoord(3, 0)).MouseOut();
        Assert.Equal("Out of fuel", board.Find(".unit-cue-card.red .cue-status").TextContent);

        HexTarget(board, new HexCoord(7, -2)).MouseOver();
        Assert.Contains("(HQ)", board.Find(".cue-sub").TextContent, StringComparison.Ordinal);
        Assert.Equal("ready, armed", board.Find(".cue-status").TextContent);

        HexTarget(board, new HexCoord(7, -2)).MouseOut();
        Assert.Empty(board.FindAll(".unit-cue-card"));
        Assert.Equal(renders, tile.RenderCount);
    }



    [Fact]
    public void Each_terrain_has_its_own_drawing()
    {
        var drawings = Enum
            .GetValues<Terrain>()
            .Select(terrain => Render<HexTile>(p => p
                .Add(x => x.Tile, new Tile(HexCoord.Zero, terrain, Building: null, Owner: null))
                .Add(x => x.Cx, 20)
                .Add(x => x.Cy, 20)).Markup)
            .ToList();

        Assert.Equal(drawings.Count, drawings.Distinct(StringComparer.Ordinal).Count());
    }



    [Theory]
    [InlineData(BuildingKind.Hq)]
    [InlineData(BuildingKind.Port)]
    public void A_drawn_building_shows_its_owner_until_it_is_destroyed(BuildingKind kind)
    {
        string Draw(Side? owner, bool destroyed = false)
            => Render<BuildingGlyph>(p => p.Add(x => x.Kind, kind).Add(x => x.Owner, owner).Add(x => x.Destroyed, destroyed)).Markup;

        Assert.Contains(NesPalette.BlueSide, Draw(Side.Blue), StringComparison.Ordinal);
        Assert.Contains(NesPalette.RedSide, Draw(Side.Red), StringComparison.Ordinal);
        Assert.Contains(NesPalette.NeutralBuilding, Draw(owner: null), StringComparison.Ordinal);

        var ruin = Draw(Side.Blue, destroyed: true);
        Assert.Contains(NesPalette.DestroyedBuilding, ruin, StringComparison.Ordinal);
        Assert.Contains(NesPalette.Damage, ruin, StringComparison.Ordinal);
        Assert.DoesNotContain($"\"{NesPalette.BlueSide}\"", ruin, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(BuildingKind.LandFactory, Side.Blue, false, "land-factory-blue")]
    [InlineData(BuildingKind.LandFactory, Side.Red, true, "destroyed-land-factory-red")]
    [InlineData(BuildingKind.LandFactory, null, false, "land-factory-neutral")]
    [InlineData(BuildingKind.AirFactory, Side.Red, false, "air-factory-red")]
    [InlineData(BuildingKind.AirFactory, Side.Blue, true, "destroyed-air-factory-blue")]
    [InlineData(BuildingKind.AirFactory, null, true, "destroyed-air-factory-neutral")]
    [InlineData(BuildingKind.Airport, null, false, "airport")]
    public void A_picture_shows_what_the_building_is_and_whose(BuildingKind kind, Side? owner, bool destroyed, string picture)
    {
        var building = RenderBuilding(kind, owner, destroyed);

        Assert.Equal($"images/buildings/{picture}.webp", building.Find(".building-picture").GetAttribute("href"));
        Assert.Empty(building.FindAll(".building-flag"));
        Assert.Empty(building.FindAll($"[stroke='{NesPalette.Damage}']"));
    }



    [Theory]
    [InlineData(BuildingKind.City)]
    [InlineData(BuildingKind.Airport)]
    public void A_captured_building_flies_the_flag_of_its_owner(BuildingKind kind)
    {
        Assert.Empty(RenderBuilding(kind, owner: null).FindAll(".building-flag"));
        Assert.Single(RenderBuilding(kind, Side.Blue).FindAll($".building-flag [fill='{NesPalette.BlueSide}']"));
        Assert.Single(RenderBuilding(kind, Side.Red).FindAll($".building-flag [fill='{NesPalette.RedSide}']"));
    }



    [Fact]
    public void Every_picture_of_a_building_is_part_of_the_game()
    {
        var folder = Path.Combine(RepositoryRoot(), "src", "Wolfgang.Conflict.Classic.UI.Blazor", "wwwroot");
        var shown = MapDefinition.EnumerateCoords(8, 6)
            .Select(HexLayout.Centre)
            .Select(c => Render<BuildingGlyph>(p => p.Add(x => x.Kind, BuildingKind.City).Add(x => x.Cx, c.X).Add(x => x.Cy, c.Y)))
            .Append(RenderBuilding(BuildingKind.Airport, owner: null))
            .Concat
            (
                from kind in new[] { BuildingKind.LandFactory, BuildingKind.AirFactory }
                from owner in new Side?[] { Side.Blue, Side.Red, null }
                from destroyed in new[] { false, true }
                select RenderBuilding(kind, owner, destroyed)
            )
            .Select(b => b.Find(".building-picture").GetAttribute("href")!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(17, shown.Count);
        Assert.All(shown, picture => Assert.True(File.Exists(Path.Combine(folder, picture)), picture));
    }



    private IRenderedComponent<BuildingGlyph> RenderBuilding(BuildingKind kind, Side? owner, bool destroyed = false)
        => Render<BuildingGlyph>(p => p.Add(x => x.Kind, kind).Add(x => x.Owner, owner).Add(x => x.Destroyed, destroyed));



    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(folder.FullName, "src")))
        {
            folder = folder.Parent ?? throw new DirectoryNotFoundException("The repository was not found.");
        }
        return folder.FullName;
    }



    [Theory]
    [InlineData(10, "#3cd44c")]
    [InlineData(5, "#d4b020")]
    [InlineData(1, NesPalette.Damage)]
    public async Task A_damaged_unit_has_a_life_bar_whose_colour_shows_how_badly(int hitPoints, string colour)
    {
        var state = await TestGame.CreateAsync();
        var tank = state.Units[TestGame.BlueTank];
        Assert.Empty(Render<UnitGlyph>(p => p.Add(x => x.Unit, tank)).FindAll("rect[height='3']"));

        var bar = Render<UnitGlyph>(p => p.Add(x => x.Unit, tank with { HitPoints = hitPoints })).FindAll("rect[height='3']");

        Assert.Equal(2, bar.Count);
        Assert.Equal(colour, bar[1].GetAttribute("fill"));
        var share = Width(bar[1]) / Width(bar[0]);
        Assert.Equal(hitPoints / 15.0, share, precision: 2);

        static double Width(AngleSharp.Dom.IElement rect) => double.Parse(rect.GetAttribute("width")!, CultureInfo.InvariantCulture);
    }



    [Fact]
    public async Task A_commander_carries_an_H_badge_and_a_long_name_a_smaller_font()
    {
        var state = await TestGame.CreateAsync();

        var commander = Render<UnitGlyph>(p => p.Add(x => x.Unit, state.Units[TestGame.RedCommander]));
        Assert.Equal(["T-80", "H"], commander.FindAll("text").Select(t => t.TextContent));
        Assert.Equal("7.0", commander.Find("text").GetAttribute("font-size"));

        var kc135 = state.Units[TestGame.BlueTank] with { Type = state.Catalog.Get("kc135") };
        Assert.Equal("5.6", Render<UnitGlyph>(p => p.Add(x => x.Unit, kc135)).Find("text").GetAttribute("font-size"));
    }
}
