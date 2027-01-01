using Bunit;
using Microsoft.AspNetCore.Components;
using Wolfgang.Conflict.Classic.UI.Blazor.Components;
using Xunit;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Tests;

internal static class MenuChoiceExtensions
{
    /// <summary>Chooses the option with the given text from the menu line with the given CSS selector.</summary>
    public static void Choose<TComponent>(this IRenderedComponent<TComponent> component, string menu, string option)
        where TComponent : IComponent
        => component
            .FindAll(menu + " label")
            .Single(l => string.Equals(l.TextContent.Trim(), option, StringComparison.Ordinal))
            .QuerySelector("input")!
            .Change("on");
}



public class MenuChoiceTests : BunitContext
{
    private static readonly (int? Value, string Text)[] Options = [(null, "all"), (3, "three"), (5, "five")];



    private static string Chosen(IRenderedComponent<MenuChoice<int?>> menu)
        => menu.FindAll("label").Single(l => l.QuerySelector("input")!.HasAttribute("checked")).TextContent.Trim();



    [Theory]
    [InlineData(null, "all")]
    [InlineData(5, "five")]
    public void All_options_are_shown_and_the_chosen_one_is_marked(int? value, string expected)
    {
        var menu = Render<MenuChoice<int?>>(p => p
            .Add(x => x.Label, "Units")
            .Add(x => x.Class, "units")
            .Add(x => x.Options, Options)
            .Add(x => x.Value, value));

        Assert.Equal(["all", "three", "five"], menu.FindAll("label").Select(l => l.TextContent.Trim()));
        Assert.Equal("Units", menu.Find("[role=radiogroup]").GetAttribute("aria-label"));
        Assert.Equal(expected, Chosen(menu));
    }



    [Fact]
    public void Choosing_another_option_reports_its_value()
    {
        int? chosen = null;
        var menu = Render<MenuChoice<int?>>(p => p
            .Add(x => x.Label, "Units")
            .Add(x => x.Class, "units")
            .Add(x => x.Options, Options)
            .Add(x => x.ValueChanged, v => chosen = v));

        menu.Choose(".units", "three");

        Assert.Equal(3, chosen);
    }
}
