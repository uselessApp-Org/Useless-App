using System.Net;
using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UselessApp.Components.MovieRecommender;
using UselessApp.Services;

namespace UselessApp.ComponentsTests;

public class OptionalServiceFailureTests : BunitContext
{
    [Fact]
    public async Task MissingRandomCoordsTokenReturnsErrorWithoutSendingRequest()
    {
        var handler = new Handler(_ => throw new Exception("No HTTP request expected"));
        var service = new RandomUSCoordsService(new HttpClient(handler), new ConfigurationBuilder().Build());
        var (coordinates, error) = await service.GetRandomUSCoords();
        Assert.Null(coordinates);
        Assert.Contains("token is missing", error);
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public void MissingMovieKeyRendersMessageAndDisablesRecommendation()
    {
        var handler = new Handler(_ => throw new Exception("No HTTP request expected"));
        Configure(handler, key: null);
        var cut = Render<MovieRecommender>();
        Assert.Contains("not configured", cut.Find("[role=alert]").TextContent);
        Assert.True(cut.Find("button.btn-primary").HasAttribute("disabled"));
        Assert.Equal(0, handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void RejectedMovieKeyRendersMessageAndCanRetry(HttpStatusCode status)
    {
        var handler = new Handler(request => request == 1
            ? new HttpResponseMessage(status)
            : Genres());
        Configure(handler, "test-key");
        var cut = Render<MovieRecommender>();
        cut.WaitForAssertion(() => Assert.Contains("rejected its credentials", cut.Find("[role=alert]").TextContent));
        cut.Find("button.btn-secondary").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role=alert]")));
        Assert.False(cut.Find("button.btn-primary").HasAttribute("disabled"));
    }

    [Fact]
    public void SuccessfulRecommendationRecordsMovieForPersistence()
    {
        var handler = new Handler(request => request == 1 ? Genres() : new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"results":[{"title":"Test movie","overview":"A movie","poster_path":"/poster.jpg"}]}""")
        });
        Configure(handler, "test-key");
        var cut = Render<MovieRecommender>();
        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Equal("Test movie", cut.Find(".movie h2").TextContent));
        var stats = Services.GetRequiredService<UserStatsService>();
        Assert.Equal(1, stats.MovieEnters);
        Assert.Equal("Test movie", stats.LastMovie);
        Assert.True(stats.IsDirty);
        stats.Reset();
        Assert.Equal(0, stats.MovieEnters);
        Assert.Empty(stats.LastMoviePoster);
    }

    [Fact]
    public void RecommendationFailurePreservesInteractivePage()
    {
        var handler = new Handler(request => request == 1 ? Genres() : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        Configure(handler, "test-key");
        var cut = Render<MovieRecommender>();
        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("unavailable right now", cut.Find("[role=alert]").TextContent));
        Assert.False(cut.Find("button.btn-primary").HasAttribute("disabled"));
    }

    private void Configure(Handler handler, string? key)
    {
        Services.AddSingleton<UserStatsService>();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["MovieAPI:ApiKey"] = key }).Build();
        Services.AddSingleton(new TMDBService(configuration, new HttpClient(handler)));
    }
    private static HttpResponseMessage Genres() => new(HttpStatusCode.OK) { Content = new StringContent("""{"genres":[{"id":1,"name":"Comedy"}]}""") };
    private sealed class Handler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(++Requests));
    }
}
