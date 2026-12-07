using System.Net;
using Bunit;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using UselessApp.Components.Pages;
using UselessApp.Services;
namespace UselessApp.ComponentsTests;
public class WikidataConverterTests : BunitContext
{
    private WikidataHandler Configure()
    {
        var handler = new WikidataHandler();
        Services.AddMemoryCache();
        Services.AddSingleton(sp => new WikidataMeasurementService(new HttpClient(handler), sp.GetRequiredService<IMemoryCache>()));
        return handler;
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmallerUnitResultIsAutomaticInEitherSelectionOrder(bool reverse)
    {
        Configure();
        var cut = Render<Converter>();
        Load(cut, "converter-source", "first-object");
        Load(cut, "converter-target", "second-object");
        var first = reverse ? 1 : 0;
        var second = reverse ? 0 : 1;
        cut.FindAll("#converter-source .lookup-actions button")[first].Click();
        cut.FindAll("#converter-target .lookup-actions button")[second].Click();
        Assert.Contains("1.1", cut.Find(".conversion-result h2").TextContent);
        Assert.Contains("300 m and 330 m", cut.Find(".result-method").TextContent);
        Assert.NotNull(cut.Find("#converter-source a[href='https://www.wikidata.org/wiki/Q243']"));
        Assert.Empty(cut.FindAll(".swap-measurements, .conversion-controls"));
        Assert.Empty(cut.FindAll(".lookup-form, .lookup-measurement"));
        Assert.Equal(2, cut.FindAll(".selection-badge").Count);
        Assert.Contains("feet", cut.Find("#converter-source .length-equivalents").TextContent);
        Assert.Contains("meters", cut.Find("#converter-source .length-equivalents").TextContent);
        cut.Find(".reset-comparison").Click();
        Assert.Empty(cut.FindAll(".conversion-result, .measurement-value"));
        Assert.Equal("", cut.Find("#first-object-query").GetAttribute("value"));
    }
    [Fact]
    public void IncompatibleDimensionsExplainProblemAndRecover()
    {
        Configure();
        var cut = Render<Converter>();
        Load(cut, "converter-source", "first-object");
        Load(cut, "converter-target", "second-object");
        cut.FindAll("#converter-source .lookup-actions button")[0].Click();
        cut.Find("#converter-target .measurement-filter select").Change("mass");
        cut.Find("#converter-target .lookup-actions button").Click();
        Assert.Contains("two masses", cut.Find("[role=alert]").TextContent);
        Assert.Empty(cut.FindAll(".conversion-result"));
        cut.Find("#converter-target .new-search").Click();
        Load(cut, "converter-target", "second-object", 2);
        cut.Find("#converter-target .measurement-filter select").Change("length");
        cut.FindAll("#converter-target .lookup-actions button")[0].Click();
        Assert.Empty(cut.FindAll("[role=alert]"));
        Assert.Contains("1 ×", cut.Find(".conversion-result h2").TextContent);
    }
    [Fact]
    public void SearchFailurePreservesSelectedComparison()
    {
        var handler = Configure();
        var cut = Render<Converter>();
        Load(cut, "converter-source", "first-object");
        Load(cut, "converter-target", "second-object");
        cut.FindAll("#converter-source .lookup-actions button")[0].Click();
        cut.FindAll("#converter-target .lookup-actions button")[1].Click();
        handler.Unavailable = true;
        cut.Find("#converter-source .new-search").Click();
        cut.Find("#first-object-query").Input("Another landmark");
        cut.Find("#converter-source .lookup-form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("unavailable right now", cut.Markup));
        Assert.Contains("1.1", cut.Find(".conversion-result h2").TextContent);
    }
    private static void Load(IRenderedComponent<Converter> cut, string panel, string prefix, int expectedMeasurements = 3)
    {
        cut.Find("#" + prefix + "-query").Input("Eiffel Tower");
        cut.Find("#" + panel + " .lookup-form").Submit();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#" + panel + " .lookup-items button")));
        cut.Find("#" + panel + " .lookup-items button").Click();
        cut.WaitForAssertion(() => Assert.Equal(expectedMeasurements, cut.FindAll("#" + panel + " .lookup-measurement").Count));
    }
    private sealed class WikidataHandler : HttpMessageHandler
    {
        public bool Unavailable;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Unavailable) throw new HttpRequestException("Simulated outage");
            var json = request.RequestUri!.AbsolutePath.Contains("EntityData") ? """
                {"entities":{"Q243":{"labels":{"en":{"value":"Eiffel Tower"}},"claims":{
                  "P2048":[
                    {"id":"Q243$height","rank":"preferred","mainsnak":{"datavalue":{"value":{"amount":"+330","unit":"http://www.wikidata.org/entity/Q11573"}}}},
                    {"id":"Q243$architectural","rank":"normal","mainsnak":{"datavalue":{"value":{"amount":"+300","unit":"http://www.wikidata.org/entity/Q11573"}}}}
                  ],
                  "P2067":[{"id":"Q243$mass","rank":"normal","mainsnak":{"datavalue":{"value":{"amount":"+10100","unit":"http://www.wikidata.org/entity/Q191118"}}}}]
                }}}}
                """ : """{"search":[{"id":"Q243","label":"Eiffel Tower","description":"Tower in Paris"}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
