using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using UselessApp.Components.WeatherPage.Components;

namespace UselessApp.ComponentsTests;

public class ForecastPanelTests : BunitContext
{
    List<HourlyPeriod> hourlyPeriods = new List<HourlyPeriod>();
    List<HourlyPeriod> dailyPeriods = new List<HourlyPeriod>();

    const int NumPeriods = 10;
    string NameString = "NIGHT TIME";

    public ForecastPanelTests()
    {
        // fixed start time so the hourly labels are predictable (3 PM, 4 PM, ...)
        var fakeTime = new FakeTimeProvider();
        fakeTime.SetUtcNow(new DateTimeOffset(2026, 12, 2, 15, 0, 0, TimeSpan.Zero));

        FillPanels(10, fakeTime);
    }

    private void FillPanels(int NumPanels, FakeTimeProvider fakeTime)
    {
        for (int i = 0; i < NumPanels; ++i)
        {
            // hourly cards have no name, so ForecastCard falls back to the start time
            hourlyPeriods.Add(new HourlyPeriod
            {
                name = string.Empty,
                startTime = fakeTime.GetUtcNow()
            });
            fakeTime.Advance(TimeSpan.FromHours(1));

            // daily cards have a name, so ForecastCard shows the name
            dailyPeriods.Add(new HourlyPeriod
            {
                name = NameString + $" {i}"
            });
        }
    }

    private IRenderedComponent<ForecastPanel> RenderPanel()
    {
        return Render<ForecastPanel>(parameters => parameters
            .Add(p => p.hourlyPeriods, hourlyPeriods)
            .Add(p => p.dailyPeriods, dailyPeriods));
    }

    [Fact]
    public void ForecastPanel_ClickDaily()
    {
        // Setup
        var cut = RenderPanel();

        var labels = cut.FindAll(".forecast-label");
        Assert.Equal(NumPeriods, labels.Count);
        Assert.Equal("3 PM", labels[0].TextContent);
        Assert.DoesNotContain(NameString, cut.Markup);

        // Act
        cut.FindAll(".mode-button")[1].Click(); // Daily button

        // Assert
        labels = cut.FindAll(".forecast-label");
        Assert.Equal(NumPeriods, labels.Count);
        for (int i = 0; i < NumPeriods; ++i)
        {
            Assert.Equal($"{NameString} {i}", labels[i].TextContent);
        }

        var buttons = cut.FindAll(".mode-button");

        Assert.False(buttons[0].HasAttribute("aria-pressed")); // Hourly
        Assert.True(buttons[1].HasAttribute("aria-pressed"));  // Daily
    }

    [Fact]
    public void ForecastPanel_CapsHourlyAt16AndDailyAt14()
    {
        // Setup
        var fakeTime = new FakeTimeProvider();
        fakeTime.SetUtcNow(new DateTimeOffset(2026, 12, 2, 15, 0, 0, TimeSpan.Zero));

        hourlyPeriods.Clear();
        dailyPeriods.Clear();
        FillPanels(30, fakeTime);

        var cut = Render<ForecastPanel>(parameters => parameters
            .Add(p => p.forecastDataHourly, new ForecastData { hourlyPeriods = hourlyPeriods })
            .Add(p => p.forecastDataDaily, new ForecastData { hourlyPeriods = dailyPeriods }));

        // Assert: hourly view is capped at 16 panels
        Assert.Equal(16, cut.FindAll(".forecast-label").Count);

        // Act
        cut.FindAll(".mode-button")[1].Click(); // click daily

        // Assert: daily view is capped at 14 panels
        Assert.Equal(14, cut.FindAll(".forecast-label").Count);
    }
}
