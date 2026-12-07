using Bunit;
using Microsoft.Extensions.DependencyInjection;
using UselessApp.Components.WeatherPage.Components;

namespace UselessApp.ComponentsTests;

public class RadarPanelTests : BunitContext
{
    [Fact]
    public void RadarRendersAlignedTilesForSuppliedRandomLocation()
    {
        Services.AddSingleton(new RainViewerService(new HttpClient()));
        var maps = new RainViewerMapsResponse
        {
            Host = "https://tilecache.rainviewer.com",
            Radar = new RainViewerRadar { Past = [new RadarFrame { Time = 1700000000, Path = "/v2/radar/test" }] }
        };
        var cut = Render<RadarPanel>(p => p.Add(x => x.Maps, maps)
            .Add(x => x.Latitude, 44.875f).Add(x => x.Longitude, -91.92f));
        Assert.Equal(15, cut.FindAll(".tile").Count);
        Assert.Contains("calc(50% - ", cut.Find(".tile-grid").GetAttribute("style"));
        Assert.DoesNotContain("@", cut.Find(".tile-grid").GetAttribute("style"));
        foreach (var tile in cut.FindAll(".tile"))
        {
            Assert.Contains("/7/", tile.QuerySelector(".base")!.GetAttribute("src"));
            Assert.Contains("/256/7/", tile.QuerySelector(".rain")!.GetAttribute("src"));
        }
    }
}
