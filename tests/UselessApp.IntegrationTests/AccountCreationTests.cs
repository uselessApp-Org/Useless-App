using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Moq;
using UselessApp.Models;
using UselessApp.Services;

namespace UselessApp.IntegrationTests;

public class AccountCreationTests
{
    [Theory]
    [InlineData("google-123", true)]
    [InlineData("", false)]
    public async Task PasswordlessCreationRequiresGoogleIdentity(string googleId, bool allowed)
    {
        var client = new Mock<IMongoClient>();
        var database = new Mock<IMongoDatabase>();
        var collection = new Mock<IMongoCollection<User>>();
        client.Setup(x => x.GetDatabase("Users", null)).Returns(database.Object);
        database.Setup(x => x.GetCollection<User>("users", null)).Returns(collection.Object);
        var service = new Mock<MongodbUserService>(client.Object, Options.Create(new MongoDbSettings { DatabaseName = "Users" })) { CallBase = true };
        service.Setup(x => x.UserExistsAsync("test-user")).ReturnsAsync(false);
        var user = new User { Username = "test-user", Password = "", GoogleId = googleId };
        if (allowed)
        {
            await service.Object.AddUserAsync(user);
            collection.Verify(x => x.InsertOneAsync(user, null, default), Times.Once);
            Assert.Empty(user.Password);
        }
        else
        {
            await Assert.ThrowsAsync<ArgumentException>(() => service.Object.AddUserAsync(user));
            collection.Verify(x => x.InsertOneAsync(It.IsAny<User>(), null, default), Times.Never);
        }
    }
}
