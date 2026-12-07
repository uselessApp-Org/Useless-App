using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using UselessApp.Models;

namespace UselessApp.UnitTests;

public class UserSerializationTests
{
    [Fact]
    public void LegacyStatisticsLoadAndSurviveUserReplacement()
    {
        var document = new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() },
            { "Username", "legacy-user" },
            { "Password", "test-only-hash" },
            { "Enters", 18 },
            { "#ofRecommendedMovies", 67 },
            { "AdditionalStats", new BsonDocument("count", 12) }
        };

        var user = BsonSerializer.Deserialize<User>(document);
        Assert.Equal(18, user.Enters);
        Assert.Equal(67, user.NumRecommendedMovies);
        Assert.False(user.ExtraElements.Contains("#ofRecommendedMovies"));

        user.DisplayName = "Updated name";
        var replacement = user.ToBsonDocument();
        Assert.Equal(67, replacement["#ofRecommendedMovies"].AsInt32);
        Assert.Equal(document["AdditionalStats"], replacement["AdditionalStats"]);
        Assert.Equal("Updated name", replacement["DisplayName"].AsString);
        Assert.False(replacement.Contains("ExtraElements"));
    }

    [Fact]
    public void NewUserNeedsNoExtraDatabaseFields()
    {
        var user = new User { Username = "new-user", Password = "test-only-hash" };
        var document = user.ToBsonDocument();
        Assert.False(document.Contains("ExtraElements"));
        Assert.Equal("new-user", BsonSerializer.Deserialize<User>(document).Username);
    }
}
