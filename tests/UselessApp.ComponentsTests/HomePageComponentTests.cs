using Bunit;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Moq;
using UselessApp.Components.HomePage;
using UselessApp.Components.SharedComps;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.ComponentsTests;

/// <summary>
/// Home.razor's OnAfterRenderAsync / LoadProfileDataAsync are private lifecycle methods,
/// so they are tested through the rendered page with the Mongo layer mocked out.
/// </summary>
public class HomePageComponentTests : BunitContext
{
    private readonly Mock<IMongoCollection<User>> _collection = new();
    private User? _defaultUser;
    private List<User> _allUsers = new();

    public HomePageComponentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var client = new Mock<IMongoClient>();
        var database = new Mock<IMongoDatabase>();
        client.Setup(c => c.GetDatabase("Users", null)).Returns(database.Object);
        database.Setup(d => d.GetCollection<User>("users", null)).Returns(_collection.Object);

        // GetUserDataForProfilePage -> Find(...).FirstOrDefaultAsync()
        _collection
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<FindOptions<User, User>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new FakeCursor(_defaultUser is null ? [] : [_defaultUser]));

        // UpdateGlobalUser -> Find(...).ToList()
        _collection
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<FindOptions<User, User>>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => new FakeCursor(_allUsers));

        // UpdateGlobalUser -> UpdateUserStatsAsync -> UpdateOneAsync
        _collection
            .Setup(c => c.UpdateOneAsync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<UpdateDefinition<User>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdateResult.Acknowledged(1, 1, null));

        var settings = Options.Create(new MongoDbSettings { DatabaseName = "Users" });
        Services.AddSingleton(new MongodbUserService(client.Object, settings));

        Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        Services.AddScoped<ProtectedSessionStorage>();
        Services.AddScoped<DisplayNameService>();
    }

    private static User MakeUser(string username, int enters = 0, string lastExpression = "") =>
        new() { Username = username, Password = "x", Enters = enters, LastExpression = lastExpression };

    [Fact]
    public void Home_RendersHeroAndAllStatColumns()
    {
        var cut = Render<Home>();

        Assert.Equal("Global Usage Stats", cut.Find(".CenterHeader h1").TextContent.Trim());

        var headers = cut.FindAll(".Tool-Column .PageHeader").Select(h => h.TextContent.Trim()).ToList();
        Assert.Equal(new[] { "Calculator", "AI Info", "Dictionary Info", "Movie Recommender" }, headers);

        Assert.Equal(8, cut.FindComponents<StatBox>().Count);
    }

    [Fact]
    public void Home_RendersPlaceholderStats()
    {
        var cut = Render<Home>();

        var boxes = cut.FindComponents<StatBox>().ToDictionary(b => b.Instance.Label, b => b.Instance.Value);
        Assert.Equal(69, boxes["# of AI Prompts"]);
        Assert.Equal(67, boxes["# of Recommended Movies"]);
        Assert.Equal("You Can See Everything", boxes["Recent Movie Recommendation"]);
    }

    [Fact]
    public void Home_AfterFirstRender_ShowsCalculatorStatsFromDefaultUser()
    {
        _defaultUser = MakeUser("Default", enters: 12, lastExpression: "2+2");

        var cut = Render<Home>();

        cut.WaitForAssertion(() =>
        {
            var values = cut.FindAll(".stat-value").Select(v => v.TextContent).ToList();
            Assert.Equal("12", values[0]);
            Assert.Equal("2+2", values[1]);
        });
    }

    [Fact]
    public void Home_WhenDefaultUserMissing_KeepsCalculatorDefaults()
    {
        _defaultUser = null;

        var cut = Render<Home>();

        cut.WaitForState(() => _collection.Invocations.Any(i => i.Method.Name == nameof(IMongoCollection<User>.FindAsync)));
        var values = cut.FindAll(".stat-value").Select(v => v.TextContent).ToList();
        Assert.Equal("0", values[0]);
        Assert.Equal(string.Empty, values[1]);
    }

    [Fact]
    public void Home_AfterFirstRender_UpdatesGlobalUserStats()
    {
        _allUsers = [MakeUser("alice", 3), MakeUser("bob", 4), MakeUser("Default", 100)];

        var cut = Render<Home>();

        cut.WaitForAssertion(() => _collection.Verify(c => c.UpdateOneAsync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<UpdateDefinition<User>>(),
            It.IsAny<UpdateOptions>(),
            It.IsAny<CancellationToken>()), Times.Once));
        _collection.Verify(c => c.FindSync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<FindOptions<User, User>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Home_WhenNotLoggedIn_LoadsUserFromSessionStorage()
    {
        var cut = Render<Home>();

        cut.WaitForAssertion(() =>
            Assert.Contains(JSInterop.Invocations, i => i.Identifier == "sessionStorage.getItem"));
    }

    [Fact]
    public async Task Home_WhenAlreadyLoggedIn_DoesNotReloadUserFromSessionStorage()
    {
        await Services.GetRequiredService<DisplayNameService>().SetUserAsync("alice", "Alice", "Bob");

        var cut = Render<Home>();

        cut.WaitForAssertion(() => _collection.Verify(c => c.FindAsync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<FindOptions<User, User>>(),
            It.IsAny<CancellationToken>()), Times.Once));
        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier == "sessionStorage.getItem");
    }

    private sealed class FakeCursor(IEnumerable<User> items) : IAsyncCursor<User>
    {
        private readonly List<User> _items = items.ToList();
        private bool _consumed;

        public IEnumerable<User> Current => _items;

        public bool MoveNext(CancellationToken cancellationToken = default)
        {
            if (_consumed) return false;
            _consumed = true;
            return true;
        }

        public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(MoveNext(cancellationToken));

        public void Dispose() { }
    }
}
