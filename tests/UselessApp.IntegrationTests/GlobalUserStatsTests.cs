using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.IntegrationTests;

/// <summary>
/// Tests MongodbUserService.UpdateGlobalUser, which the Home page calls on first render
/// to aggregate every user's calculator "Enters" into the "Default" user's stats.
/// </summary>
public class GlobalUserStatsTests
{
    private readonly Mock<IMongoCollection<User>> _collection = new();
    private readonly MongodbUserService _service;
    private List<User> _allUsers = new();

    private FilterDefinition<User>? _capturedFilter;
    private UpdateDefinition<User>? _capturedUpdate;

    public GlobalUserStatsTests()
    {
        var client = new Mock<IMongoClient>();
        var database = new Mock<IMongoDatabase>();
        client.Setup(c => c.GetDatabase("Users", null)).Returns(database.Object);
        database.Setup(d => d.GetCollection<User>("users", null)).Returns(_collection.Object);

        _collection
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<FindOptions<User, User>>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => new FakeCursor(_allUsers));

        _collection
            .Setup(c => c.UpdateOneAsync(
                It.IsAny<FilterDefinition<User>>(),
                It.IsAny<UpdateDefinition<User>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<FilterDefinition<User>, UpdateDefinition<User>, UpdateOptions, CancellationToken>(
                (filter, update, _, _) => { _capturedFilter = filter; _capturedUpdate = update; })
            .ReturnsAsync(new UpdateResult.Acknowledged(1, 1, null));

        var settings = Options.Create(new MongoDbSettings { DatabaseName = "Users" });
        _service = new MongodbUserService(client.Object, settings);
    }

    private static User MakeUser(string username, int enters) =>
        new() { Username = username, Password = "x", Enters = enters };

    private static BsonDocument Render<T>(T definition) where T : class
    {
        var args = new RenderArgs<User>(BsonSerializer.SerializerRegistry.GetSerializer<User>(), BsonSerializer.SerializerRegistry);
        return definition switch
        {
            FilterDefinition<User> f => f.Render(args),
            UpdateDefinition<User> u => u.Render(args).AsBsonDocument,
            _ => throw new ArgumentException("Unsupported definition type")
        };
    }

    [Fact]
    public async Task UpdateGlobalUser_SumsEntersOfAllNonDefaultUsers()
    {
        _allUsers = [MakeUser("alice", 3), MakeUser("bob", 4), MakeUser("carol", 5)];

        await _service.UpdateGlobalUser();

        Assert.NotNull(_capturedUpdate);
        Assert.Equal(12, Render(_capturedUpdate)["$set"]["Enters"].AsInt32);
    }

    [Fact]
    public async Task UpdateGlobalUser_ExcludesDefaultUserFromTotal()
    {
        _allUsers = [MakeUser("alice", 3), MakeUser("Default", 1000), MakeUser("bob", 4)];

        await _service.UpdateGlobalUser();

        Assert.NotNull(_capturedUpdate);
        Assert.Equal(7, Render(_capturedUpdate)["$set"]["Enters"].AsInt32);
    }

    [Fact]
    public async Task UpdateGlobalUser_WritesToDefaultUser()
    {
        _allUsers = [MakeUser("alice", 2)];

        await _service.UpdateGlobalUser();

        Assert.NotNull(_capturedFilter);
        Assert.Equal("Default", Render(_capturedFilter)["Username"].AsString);
    }

    [Fact]
    public async Task UpdateGlobalUser_WhenTotalIsZero_DoesNotWrite()
    {
        _allUsers = [MakeUser("alice", 0), MakeUser("Default", 50)];

        await _service.UpdateGlobalUser();

        _collection.Verify(c => c.UpdateOneAsync(
            It.IsAny<FilterDefinition<User>>(),
            It.IsAny<UpdateDefinition<User>>(),
            It.IsAny<UpdateOptions>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateGlobalUser_WithNoUsers_DoesNotWrite()
    {
        _allUsers = [];

        await _service.UpdateGlobalUser();

        Assert.Null(_capturedUpdate);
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
