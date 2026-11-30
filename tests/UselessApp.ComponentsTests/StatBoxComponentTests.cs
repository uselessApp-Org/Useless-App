using Bunit;
using UselessApp.Components.SharedComps;

namespace UselessApp.ComponentsTests;

public class StatBoxComponentTests : BunitContext
{
    [Fact]
    public void StatBox_RendersExpectedStructure()
    {
        var cut = Render<StatBox>(parameters => parameters
            .Add(p => p.Label, "Clicks")
            .Add(p => p.Value, 42));

        cut.MarkupMatches(
            """
            <div class="stat-box">
                <div class="stat-label">Clicks</div>
                <div class="stat-value">42</div>
            </div>
            """);
    }

    [Fact]
    public void StatBox_RendersLabel()
    {
        var cut = Render<StatBox>(parameters => parameters
            .Add(p => p.Label, "Total Visits"));

        Assert.Equal("Total Visits", cut.Find(".stat-label").TextContent);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(123, "123")]
    [InlineData("hello", "hello")]
    [InlineData(true, "True")]
    public void StatBox_RendersValueOfAnyType(object value, string expected)
    {
        var cut = Render<StatBox>(parameters => parameters
            .Add(p => p.Label, "Stat")
            .Add(p => p.Value, value));

        Assert.Equal(expected, cut.Find(".stat-value").TextContent);
    }

    [Fact]
    public void StatBox_WithNoParameters_RendersEmptyLabelAndValue()
    {
        var cut = Render<StatBox>();

        Assert.Equal(string.Empty, cut.Find(".stat-label").TextContent);
        Assert.Equal(string.Empty, cut.Find(".stat-value").TextContent);
    }

    [Fact]
    public void StatBox_UpdatesWhenParametersChange()
    {
        var cut = Render<StatBox>(parameters => parameters
            .Add(p => p.Label, "Score")
            .Add(p => p.Value, 1));

        cut.Render(parameters => parameters
            .Add(p => p.Label, "High Score")
            .Add(p => p.Value, 99));

        Assert.Equal("High Score", cut.Find(".stat-label").TextContent);
        Assert.Equal("99", cut.Find(".stat-value").TextContent);
    }
}
