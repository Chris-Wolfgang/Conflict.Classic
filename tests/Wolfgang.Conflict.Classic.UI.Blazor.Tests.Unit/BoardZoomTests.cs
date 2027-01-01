using Bunit;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

public class BoardZoomTests : BunitContext
{
    private const string Attach = "conflictBoardZoom.attach";
    private const string Set = "conflictBoardZoom.set";



    private IRenderedComponent<BoardZoom> RenderZoom()
    {
        JSInterop.SetupVoid(Attach, _ => true).SetVoidResult();
        JSInterop.SetupVoid(Set, _ => true).SetVoidResult();
        return Render<BoardZoom>();
    }



    private static void Press(IRenderedComponent<BoardZoom> zoom, string button) => zoom.Find("." + button).Click();



    private static string Level(IRenderedComponent<BoardZoom> zoom) => zoom.Find(".zoom-level").TextContent;



    private static bool IsDisabled(IRenderedComponent<BoardZoom> zoom, string button) => zoom.Find("." + button).HasAttribute("disabled");



    private double[] ZoomsSent() => JSInterop.Invocations[Set].Select(i => (double)i.Arguments[1]!).ToArray();



    [Fact]
    public void The_board_starts_at_the_whole_map()
    {
        var zoom = RenderZoom();

        Assert.Equal("100%", Level(zoom));
        Assert.True(IsDisabled(zoom, "zoom-fit"));
        Assert.Equal([0.5, 4.0], JSInterop.Invocations[Attach].Single().Arguments.Skip(2).Cast<double>());
        Assert.Empty(ZoomsSent());
    }



    [Fact]
    public void Zooming_in_goes_step_by_step_up_to_400_percent()
    {
        var zoom = RenderZoom();

        while (!IsDisabled(zoom, "zoom-in"))
        {
            Press(zoom, "zoom-in");
        }

        Assert.Equal([1.5, 2.0, 3.0, 4.0], ZoomsSent());
        Assert.Equal("400%", Level(zoom));
    }



    [Fact]
    public void Zooming_out_goes_step_by_step_down_to_50_percent()
    {
        var zoom = RenderZoom();

        while (!IsDisabled(zoom, "zoom-out"))
        {
            Press(zoom, "zoom-out");
        }

        Assert.Equal([0.75, 0.5], ZoomsSent());
        Assert.Equal("50%", Level(zoom));
    }



    [Fact]
    public void Fit_goes_back_to_the_whole_map()
    {
        var zoom = RenderZoom();
        Press(zoom, "zoom-in");
        Press(zoom, "zoom-in");

        Press(zoom, "zoom-fit");

        Assert.Equal(1.0, ZoomsSent()[^1]);
        Assert.Equal("100%", Level(zoom));
        Assert.True(IsDisabled(zoom, "zoom-fit"));
    }



    [Theory]
    [InlineData("zoom-in", 2.0)]
    [InlineData("zoom-out", 1.5)]
    public async Task The_buttons_go_on_from_where_a_pinch_stopped(string button, double expected)
    {
        var zoom = RenderZoom();

        await zoom.InvokeAsync(() => zoom.Instance.ShowZoom(1.73));
        Assert.Equal("173%", Level(zoom));
        Press(zoom, button);

        Assert.Equal([expected], ZoomsSent());
    }



    [Fact]
    public async Task A_pinch_that_stops_almost_on_a_step_does_not_repeat_that_step()
    {
        var zoom = RenderZoom();

        await zoom.InvokeAsync(() => zoom.Instance.ShowZoom(1.499));
        Press(zoom, "zoom-in");

        Assert.Equal([2.0], ZoomsSent());
    }



    /// <summary>The board still has its zoomed-in window then, which only Fit takes away.</summary>
    [Fact]
    public async Task Fit_still_works_when_a_pinch_stops_just_above_the_whole_map()
    {
        var zoom = RenderZoom();

        await zoom.InvokeAsync(() => zoom.Instance.ShowZoom(1.0025));
        Assert.Equal("100%", Level(zoom));
        Press(zoom, "zoom-fit");

        Assert.Equal([1.0], ZoomsSent());
        Assert.True(IsDisabled(zoom, "zoom-fit"));
    }
}
