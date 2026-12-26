using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Search;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyConnect.Tests;

public sealed class SearchTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly User ann = new() { DisplayName = "Ann Lee", Email = "ann@company.com", Department = "Finance" };
    private readonly User bob = new() { DisplayName = "Bob Ray", Email = "bob@company.com" };

    public SearchTests()
    {
        connection.Open();
        db = new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();

        var secret = new Group { Name = "Budget board", OwnerId = ann.Id };
        var hobby = new Group { Name = "Hiking", Description = "No budget needed", OwnerId = ann.Id, IsPublic = true };
        var feedPost = new Post { AuthorId = ann.Id, Content = "The travel budget is ready #budget2027" };
        var groupPost = new Post { AuthorId = ann.Id, GroupId = secret.Id, Content = "Secret budget cuts #budgetcuts" };
        var hidden = new Post { AuthorId = ann.Id, Content = "Hidden budget", IsHidden = true };

        db.DomainUsers.AddRange(ann, bob);
        db.Groups.AddRange(secret, hobby);
        db.GroupMembers.Add(new GroupMember { GroupId = secret.Id, UserId = ann.Id });
        db.Posts.AddRange(feedPost, groupPost, hidden);
        db.PostTags.AddRange(
            new PostTag { PostId = feedPost.Id, Tag = "budget2027" },
            new PostTag { PostId = groupPost.Id, Tag = "budgetcuts" });
        db.SaveChanges();
    }

    [Fact]
    public async Task Outsider_DoesNotSeePrivatePostsOrTheirHashtags()
    {
        var results = await Search(bob, "budget");

        Assert.Equal("The travel budget is ready #budget2027", Assert.Single(results.Posts.Items).Content);
        Assert.Equal(1, results.Posts.Total);
        Assert.Equal("budget2027", Assert.Single(results.Tags).Tag);
    }

    [Fact]
    public async Task Member_SeesPostsOfTheirGroup()
    {
        var results = await Search(ann, "budget");

        Assert.Equal(2, results.Posts.Total);
        Assert.Equal(2, results.Tags.Count);
    }

    [Fact]
    public async Task Posts_MatchEveryWordInAnyOrder()
    {
        Assert.Equal(1, (await Search(bob, "ready  travel")).Posts.Total);
        Assert.Equal(0, (await Search(bob, "travel missing")).Posts.Total);
    }

    [Fact]
    public async Task Wildcards_AreSearchedLiterally()
        => Assert.Equal(0, (await Search(bob, "b%t")).Posts.Total);

    [Fact]
    public async Task Symbols_FindThePersonAndTheHashtag()
    {
        Assert.Equal(ann.Id, Assert.Single((await Search(bob, "@Ann")).People.Items).Id);
        Assert.Single((await Search(bob, "#budget2027")).Tags);
    }

    [Fact]
    public async Task Groups_WithTheWordInTheirNameComeFirst()
    {
        db.Groups.Add(new Group { Name = "Archive", Description = "Old Budget files", OwnerId = ann.Id });
        await db.SaveChangesAsync();

        Assert.Equal(["Budget board", "Archive"], (await Search(bob, "Budget")).Groups.Items.Select(g => g.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  a ")]
    [InlineData("#a")]
    public async Task ShortQueries_AreRejected(string? query)
        => await Assert.ThrowsAsync<ArgumentException>(() => Search(bob, query));

    private Task<SearchResultsDto> Search(User user, string? query)
    {
        var current = new CurrentUser(user);
        return new SearchService(db, current, new CommunityService(db, current)).SearchAsync(query, 1, 10);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class CurrentUser(User user) : ICurrentUser
    {
        public Guid UserId => user.Id;
        public string DisplayName => user.DisplayName;
    }

    // SQLite cannot compare DateTimeOffset values, which the directory does for deactivated accounts.
    private sealed class SqliteAppDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
            => builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
