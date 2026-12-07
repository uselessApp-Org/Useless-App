using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.IntegrationTests;

/// <summary>
/// Tests MongodbUserService.UpdateUserStatsAsync for the stats the Calculator page records
/// (Enters, LastExpression, LastResult). MainLayout calls this on navigation when stats are dirty.
/// </summary>
public class CalculatorStatsPersistenceTests
{
    private readonly Mock<IMongoCollection<User>> _collection = new();
    private readonly MongodbUserService _service;

    private FilterDefinition<User>? _capturedFilter;
    private UpdateDefinition<User>? _capturedUpdate;
    private UpdateResult _updateResult = new UpdateResult.Acknowledged(1, 1, null);

    public CalculatorStatsPersistenceTests()
    {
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
                (filter, update, _, _) => { _capturedFilter = filter; _capturedUpdate = update; })
            .ReturnsAsync(() => _updateResult);

        var settings = Options.Create(new MongoDbSettings { DatabaseName = "Users" });
        _service = new MongodbUserService(client.Object, settings);
    }

    private static UserStatsService CalcStats(int enters, string expression, string result) =>
        new() { CalcEnters = enters, LastExpression = expression, LastResult = result, IsDirty = true };

    private static BsonDocument RenderFilter(FilterDefinition<User> filter) =>
        filter.Render(new RenderArgs<User>(
            BsonSerializer.SerializerRegistry.GetSerializer<User>(), BsonSerializer.SerializerRegistry));

    private static BsonDocument RenderUpdate(UpdateDefinition<User> update) =>
        update.Render(new RenderArgs<User>(
            BsonSerializer.SerializerRegistry.GetSerializer<User>(), BsonSerializer.SerializerRegistry)).AsBsonDocument;

    private void VerifyNoWrite() =>
        _collection.Verify(c => c.UpdateOneAsync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<UpdateDefinition<User>>(),
            It.IsAny<UpdateOptions>(),
            It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task MovieStatsIncrementMappedCountAndSaveRecommendation()
    {
        var stats = new UserStatsService();
        stats.RecordMovie("First movie", "first.jpg");
        stats.RecordMovie("Latest movie", "latest.jpg");
        await _service.UpdateUserStatsAsync("alice", stats);
        var update = RenderUpdate(_capturedUpdate!);
        Assert.Equal(2, update["$inc"]["#ofRecommendedMovies"].AsInt32);
        Assert.Equal("Latest movie", update["$set"]["LastMovieRecommended"].AsString);
        Assert.Equal("latest.jpg", update["$set"]["LastMoviePoster"].AsString);
        Assert.False(update["$set"].AsBsonDocument.Contains("#ofRecommendedMovies"));
    }

    [Fact]
    public async Task UpdateUserStats_IncrementsEntersBySessionCount()
    {
        await _service.UpdateUserStatsAsync("alice", CalcStats(3, "2+3", "5"));

        Assert.NotNull(_capturedUpdate);
        var update = RenderUpdate(_capturedUpdate);
        Assert.Equal(3, update["$inc"]["Enters"].AsInt32);
    }

    [Fact]
    public async Task UpdateUserStats_DoesNotOverwriteStoredEntersTotal()
    {
        // Regression: Enters used to be $set to the per-session count, wiping the stored total.
        await _service.UpdateUserStatsAsync("alice", CalcStats(2, "1+1", "2"));

        Assert.NotNull(_capturedUpdate);
        var update = RenderUpdate(_capturedUpdate);
        Assert.False(update.Contains("$set") && update["$set"].AsBsonDocument.Contains("Enters"));
    }

    [Fact]
    public async Task UpdateUserStats_SetsLastExpressionAndLastResult()
    {
        await _service.UpdateUserStatsAsync("alice", CalcStats(1, "7*6", "42"));

        Assert.NotNull(_capturedUpdate);
        var set = RenderUpdate(_capturedUpdate)["$set"].AsBsonDocument;
        Assert.Equal("7*6", set["LastExpression"].AsString);
        Assert.Equal("42", set["LastResult"].AsString);
    }

    [Fact]
    public async Task UpdateUserStats_TargetsGivenUsername()
    {
        await _service.UpdateUserStatsAsync("alice", CalcStats(1, "1+1", "2"));

        Assert.NotNull(_capturedFilter);
        Assert.Equal("alice", RenderFilter(_capturedFilter)["Username"].AsString);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task UpdateUserStats_WithNoUsername_TargetsDefaultUser(string? username)
    {
        await _service.UpdateUserStatsAsync(username, CalcStats(1, "1+1", "2"));

        Assert.NotNull(_capturedFilter);
        Assert.Equal("Default", RenderFilter(_capturedFilter)["Username"].AsString);
    }

    [Fact]
    public async Task UpdateUserStats_CalculatorOnly_DoesNotTouchOtherPagesFields()
    {
        await _service.UpdateUserStatsAsync("alice", CalcStats(1, "1+1", "2"));

        Assert.NotNull(_capturedUpdate);
        var set = RenderUpdate(_capturedUpdate)["$set"].AsBsonDocument;
        var allowed = new[] { "LastExpression", "LastResult" };
        Assert.All(set.Names, name => Assert.Contains(name, allowed));
    }

    [Fact]
    public async Task UpdateUserStats_WithEmptyResult_StillWritesExpressionButNotResult()
    {
        await _service.UpdateUserStatsAsync("alice", CalcStats(1, "1/", ""));

        Assert.NotNull(_capturedUpdate);
        var set = RenderUpdate(_capturedUpdate)["$set"].AsBsonDocument;
        Assert.Equal("1/", set["LastExpression"].AsString);
        Assert.False(set.Contains("LastResult"));
    }

    [Fact]
    public async Task UpdateUserStats_WithNothingRecorded_DoesNotWrite()
    {
        await _service.UpdateUserStatsAsync("alice", new UserStatsService());

        VerifyNoWrite();
    }

    [Fact]
    public async Task UpdateUserStats_WhenUserNotFound_DoesNotThrow()
    {
        _updateResult = new UpdateResult.Acknowledged(0, 0, null);

        var ex = await Record.ExceptionAsync(() =>
            _service.UpdateUserStatsAsync("ghost", CalcStats(1, "1+1", "2")));

        Assert.Null(ex);
    }
}
