using Bunit;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Moq;
using UselessApp.Components.Layout;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.ComponentsTests;

public class AccountBannerTests : BunitContext
{
    private readonly Mock<IMongoCollection<User>> collection = new();
    public AccountBannerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        Services.AddScoped<ProtectedSessionStorage>();
        Services.AddScoped<DisplayNameService>();
        var client = new Mock<IMongoClient>();
        var database = new Mock<IMongoDatabase>();
        client.Setup(x => x.GetDatabase("Users", null)).Returns(database.Object);
        database.Setup(x => x.GetCollection<User>("users", null)).Returns(collection.Object);
        Services.AddSingleton(new MongodbUserService(client.Object, Options.Create(new MongoDbSettings { DatabaseName = "Users" })));
    }

    [Fact]
    public void GoogleCookiePopulatesBannerAfterFullPageRedirect()
    {
        var user = new User { Username = "google-user", Password = "", GoogleId = "123", DisplayName = "Google name" };
        collection.Setup(x => x.FindAsync(It.IsAny<FilterDefinition<User>>(), It.IsAny<FindOptions<User, User>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Cursor<User>([user]));
        collection.Setup(x => x.FindAsync(It.IsAny<FilterDefinition<User>>(), It.IsAny<FindOptions<User, string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Cursor<string>(["Random friend"]));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "google-user")], "Cookies"));
        var cut = Render<CascadingValue<Task<AuthenticationState>>>(p => p
            .Add(x => x.Value, Task.FromResult(new AuthenticationState(principal)))
            .AddChildContent<Banner>());
        cut.WaitForAssertion(() => Assert.Contains("Random friend", cut.Find(".user-menu-trigger").TextContent));
        var names = Services.GetRequiredService<DisplayNameService>();
        Assert.True(names.IsGoogleUser);
        Assert.Equal("google-user", names.Username);
    }

    private sealed class Cursor<T>(IEnumerable<T> values) : IAsyncCursor<T>
    {
        private bool moved;
        public IEnumerable<T> Current => values;
        public bool MoveNext(CancellationToken cancellationToken = default) { if (moved) return false; moved = true; return true; }
        public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) => Task.FromResult(MoveNext(cancellationToken));
        public void Dispose() { }
    }

    [Theory]
    [InlineData(false, "/")]
    [InlineData(true, "/auth/logout")]
    public async Task NameUpdatesImmediatelyAndLogoutClearsSession(bool google, string destination)
    {
        var cut = Render<Banner>();
        var names = Services.GetRequiredService<DisplayNameService>();
        await cut.InvokeAsync(() => names.SetUserAsync("test-user", "Original", "Random original", google));
        Assert.Contains("Random original", cut.Find(".user-menu-trigger").TextContent);
        await cut.InvokeAsync(() => names.SetDisplayNameAsync("Updated", "New random name"));
        Assert.Contains("New random name", cut.Find(".user-menu-trigger").TextContent);
        cut.Find(".user-menu-trigger").Click();
        cut.Find("button.dropdown-link").Click();
        cut.WaitForAssertion(() => Assert.False(names.IsLoggedIn));
        Assert.False(names.IsGoogleUser);
        Assert.EndsWith(destination, Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("Sign Up", cut.Markup);
    }
}
