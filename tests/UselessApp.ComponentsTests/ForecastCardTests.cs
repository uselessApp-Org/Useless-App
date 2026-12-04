using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using UselessApp.Components.WeatherPage.Components;

namespace UselessApp.ComponentsTests;

public class ForecastCardTests : BunitContext
{
    HourlyPeriod testHourlyPeriod = new HourlyPeriod();
    PrecipProb testPrecip = new PrecipProb();
    public ForecastCardTests()
    {
        testPrecip.precipValue = 676767;

        var fakeTime = new FakeTimeProvider();
        fakeTime.SetUtcNow(new DateTimeOffset(2026, 12, 2, 15, 30, 0, TimeSpan.Zero));

        testHourlyPeriod.name = string.Empty;
        testHourlyPeriod.temperature = 69420;
        testHourlyPeriod.precipProb = testPrecip;
        testHourlyPeriod.windSpeed = "69 MPH";
        testHourlyPeriod.windDirection = "WEST";
        testHourlyPeriod.startTime = fakeTime.GetUtcNow();
    }

    [Fact]
    public void ForecastCard_RenderInfo_WhenProvided()
    {
        // Setup
        var cut = Render<ForecastCard>(parameters => parameters
                .Add(p => p.period, testHourlyPeriod));
         
        // Assert
        Assert.Contains("69420°", cut.Find(".forecast-temp").TextContent);
        Assert.Contains("676767%", cut.Find(".forecast-precip").TextContent);
        Assert.Contains("WEST 69 MPH", cut.Markup);
        Assert.Equal("3 PM", cut.Find(".forecast-label").TextContent);
    }

    [Fact]
    public void ForecastCard_RenderInfo_DailyCard()
    {
        // setup
        testHourlyPeriod.name = "NIGHT TIME";

        var cut = Render<ForecastCard>(param => param
            .Add(p => p.period, testHourlyPeriod));
        
        // Assert
        Assert.Contains("NIGHT TIME", cut.Find(".forecast-label").TextContent);

        // restore
        testHourlyPeriod.name = string.Empty;
    }
}