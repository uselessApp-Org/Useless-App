using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using UselessApp.Components.Layout;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.ComponentsTests;

/// <summary>
/// MainLayout saves dirty UserStatsService data (e.g. calculator Enters) to Mongo whenever the
/// user navigates. These tests drive that through NavigationManager with the Mongo collection mocked.
/// </summary>
public class MainLayoutStatsSaveTests : BunitContext
{
    private readonly Mock<IMongoCollection<User>> _collection = new();
    private FilterDefinition<User>? _capturedFilter;

    public MainLayoutStatsSaveTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var client = new Mock<IMongoClient>();
        var database = new Mock<IMongoDatabase>();
        client.Setup(c => c.GetDatabase("Users", null)).Returns(database.Object);
        database.Setup(d => d.GetCollection<User>("users", null)).Returns(_collection.Object);

        _collection
            .Setup(c => c.UpdateOneAsync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<UpdateDefinition<User>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<FilterDefinition<User>, UpdateDefinition<User>, UpdateOptions, CancellationToken>(
                (filter, _, _, _) => _capturedFilter = filter)
            .ReturnsAsync(new UpdateResult.Acknowledged(1, 1, null));

        var settings = Options.Create(new MongoDbSettings { DatabaseName = "Users" });
        Services.AddSingleton(new MongodbUserService(client.Object, settings));
        Services.AddSingleton<UserStatsService>();
        Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        Services.AddScoped<ProtectedSessionStorage>();
        Services.AddScoped<DisplayNameService>();
    }

    private UserStatsService Stats => Services.GetRequiredService<UserStatsService>();

    private void Navigate() => Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

    private void VerifyUpdateCalls(Times times) =>
        _collection.Verify(c => c.UpdateOneAsync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<UpdateDefinition<User>>(),
            It.IsAny<UpdateOptions>(),
            It.IsAny<CancellationToken>()), times);

    [Fact]
    public async Task Navigation_WithDirtyStats_SavesForLoggedInUserAndResets()
    {
        var cut = Render<MainLayout>();
        // Set the user after render: Banner's first render reloads the (empty) session and clears it.
        // SetUserAsync fires OnChange -> Banner.StateHasChanged, so it must run on the renderer's dispatcher.
        await cut.InvokeAsync(() =>
            Services.GetRequiredService<DisplayNameService>().SetUserAsync("alice", "Alice", "Bob"));
        Stats.RecordCalcEnter("2+3", "5");

        Navigate();

        cut.WaitForAssertion(() => VerifyUpdateCalls(Times.Once()));
        var filter = _capturedFilter!.Render(new RenderArgs<User>(
            BsonSerializer.SerializerRegistry.GetSerializer<User>(), BsonSerializer.SerializerRegistry));
        Assert.Equal("alice", filter["Username"].AsString);
        cut.WaitForAssertion(() =>
        {
            Assert.False(Stats.IsDirty);
            Assert.Equal(0, Stats.CalcEnters);
        });
    }

    [Fact]
    public void Navigation_WithCleanStats_DoesNotWrite()
    {
        Render<MainLayout>();

        Navigate();

        VerifyUpdateCalls(Times.Never());
    }

    [Fact]
    public void Navigation_WhenSaveFails_KeepsStatsSoTheyCanRetry()
    {
        _collection
            .Setup(c => c.UpdateOneAsync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<UpdateDefinition<User>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new MongoException("db down"));

        var cut = Render<MainLayout>();
        Stats.RecordCalcEnter("2+3", "5");

        Navigate();

        cut.WaitForAssertion(() => VerifyUpdateCalls(Times.Once()));
        Assert.True(Stats.IsDirty);
        Assert.Equal(1, Stats.CalcEnters);
        Assert.Equal("2+3", Stats.LastExpression);
    }
}
