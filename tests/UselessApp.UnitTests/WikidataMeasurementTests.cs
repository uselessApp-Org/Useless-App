using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using UselessApp.Services;

namespace UselessApp.UnitTests;

public class WikidataMeasurementTests
{
    private static JsonDocument Entity(string property, string amount, string unit, string extra = "", string rank = "normal") => JsonDocument.Parse("""
        {"labels":{"en":{"value":"Test object"}},"claims":{"PROPERTY":[
          {"id":"Q1$test","rank":"RANK","mainsnak":{"snaktype":"value","datavalue":{"value":{"amount":"AMOUNT","unit":"http://www.wikidata.org/entity/UNIT"EXTRA}}}}
        ]}}
        """.Replace("PROPERTY", property).Replace("RANK", rank).Replace("AMOUNT", amount).Replace("UNIT", unit).Replace("EXTRA", extra));

    [Theory]
    [InlineData("P2048", "Q11573", "2", "length", 78.74015748031496)]
    [InlineData("P2043", "Q174789", "25.4", "length", 1)]
    [InlineData("P2067", "Q100995", "2", "mass", .90718474)]
    [InlineData("P2067", "Q41803", "1000", "mass", 1)]
    [InlineData("P2067", "Q613726", "2", "mass", 2e21)]
    public void NormalizesPublishedUnits(string property, string unit, string amount, string kind, double expected)
    {
        using var json = Entity(property, amount, unit);
        var measurement = Assert.Single(WikidataMeasurementService.ParseMeasurements("Q1", json.RootElement));
        Assert.Equal(kind, measurement.Kind);
        Assert.Equal(expected, measurement.BaseValue, 9);
        Assert.Contains("exactness not established", measurement.Evidence);
    }

    [Theory]
    [InlineData("Q355198", "2", "normal")] // A pixel is not a pound.
    [InlineData("Q11570", "0", "normal")]
    [InlineData("Q11570", "-1", "normal")]
    [InlineData("Q11570", "NaN", "normal")]
    [InlineData("Q11570", "2", "deprecated")]
    public void RejectsUnsupportedOrInvalidMeasurements(string unit, string amount, string rank)
    {
        using var json = Entity("P2067", amount, unit, rank: rank);
        Assert.Empty(WikidataMeasurementService.ParseMeasurements("Q1", json.RootElement));
    }

    [Fact]
    public void PreservesBoundsWithoutClaimingExactness()
    {
        using var json = Entity("P2067", "+5", "Q11570", ",\"lowerBound\":\"+4\",\"upperBound\":\"+6\"");
        var measurement = Assert.Single(WikidataMeasurementService.ParseMeasurements("Q1", json.RootElement));
        Assert.Contains("range 4–6 kg", measurement.DisplayValue);
        Assert.Contains("supplied bounds retained", measurement.Evidence);
        Assert.Equal(5, measurement.BaseValue);
    }

    [Fact]
    public void KeepsDatedAlternativesSeparateAndLabelsAnExplicitMean()
    {
        using var json = JsonDocument.Parse("""
        {"claims":{"P2048":[
          {"id":"Q1$old","rank":"normal","mainsnak":{"datavalue":{"value":{"amount":"+300","unit":"http://www.wikidata.org/entity/Q11573"}}},"qualifiers":{"P582":[{"datavalue":{"value":{"time":"+2022-03-15T00:00:00Z","precision":11}}}]}},
          {"id":"Q1$new","rank":"preferred","mainsnak":{"datavalue":{"value":{"amount":"+330","unit":"http://www.wikidata.org/entity/Q11573"}}},"qualifiers":{"P459":[{"datavalue":{"value":{"id":"Q2"}}}]},"references":[{"snaks":{"P854":[{"datavalue":{"value":"javascript:alert(1)"}},{"datavalue":{"value":"https://example.org/source"}}]}}]}
        ]}}
        """);
        var measurements = WikidataMeasurementService.ParseMeasurements("Q1", json.RootElement, new Dictionary<string,string> { ["Q2"] = "arithmetic mean" });
        Assert.Equal(2, measurements.Count);
        Assert.Equal("330 m", measurements[0].DisplayValue);
        Assert.Equal("Reported average", measurements[0].Evidence);
        Assert.Equal("https://example.org/source", measurements[0].ReferenceUrl);
        Assert.Contains("Until: 2022-03-15", measurements[1].Context);
        Assert.Equal("300 m", measurements[1].DisplayValue);
    }

    [Fact]
    public async Task CachesRepeatedSearchAndEntityRequests()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new WikidataMeasurementService(client, cache);
        Assert.Single(await service.SearchAsync("test"));
        Assert.Single(await service.SearchAsync("test"));
        Assert.Single(await service.GetMeasurementsAsync("Q1"));
        Assert.Single(await service.GetMeasurementsAsync("Q1"));
        Assert.Equal(2, handler.Requests);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetMeasurementsAsync("../../invalid"));
        Assert.Equal(2, handler.Requests);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            using var entity = Entity("P2067", "5", "Q11570");
            var json = request.RequestUri!.AbsolutePath.Contains("EntityData")
                ? "{\"entities\":{\"Q1\":" + entity.RootElement.GetRawText() + "}}"
                : "{\"search\":[{\"id\":\"Q1\",\"label\":\"Test object\",\"description\":\"A test item\"}]}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
