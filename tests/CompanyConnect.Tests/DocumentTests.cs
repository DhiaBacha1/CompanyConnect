using System.IO.Compression;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Tests;

public sealed class DocumentTests : IDisposable
{
    private static readonly byte[] Pdf = "%PDF-1.7 hello"u8.ToArray();
    private readonly SqliteConnection connection = new("Data Source=:memory:");

    [Fact]
    public void RealDocuments_AreAccepted()
        => DocumentRules.Validate([
            new(Pdf, "Policy.PDF"),
            new(Office("word/document.xml"), "Letter.docx"),
            new("a;b"u8.ToArray(), "list.csv")]);

    public static TheoryData<string, byte[]> BadFiles => new()
    {
        { "empty.pdf", [] },
        { "program.exe", "MZ"u8.ToArray() },
        { "page.html", "<script>"u8.ToArray() },
        { "macros.docm", Office("word/document.xml") },
        { "fake.pdf", "MZ program"u8.ToArray() },
        { "sheet.docx", Office("xl/workbook.xml") },
        { "damaged.docx", "PK\u0003\u0004 not a zip"u8.ToArray() },
        { "binary.txt", [1, 0, 2] },
        { "no-extension", Pdf },
        { "big.pdf", [.. Pdf, .. new byte[DocumentRules.MaxBytes]] }
    };

    [Theory]
    [MemberData(nameof(BadFiles))]
    public void OtherFiles_AreRefused(string name, byte[] data)
        => Assert.Throws<ArgumentException>(() => DocumentRules.Validate([new(data, name)]));

    [Fact]
    public void AtMostThreeDocuments()
        => Assert.Throws<ArgumentException>(() => DocumentRules.Validate(Enumerable.Repeat(new UploadedDocument(Pdf, "a.pdf"), 4).ToList()));

    [Fact]
    public void Names_AreCleaned()
    {
        Assert.Equal("plan.pdf", DocumentRules.CleanName(@"C:\Users\ann\plan.pdf"));
        Assert.Equal("plan.pdf", DocumentRules.CleanName("../../plan.pdf"));
        Assert.Equal("invoicefdp.exe", DocumentRules.CleanName("invoice\u202Efdp.exe"));
        var cut = DocumentRules.CleanName(new string('a', 300) + ".pdf");
        Assert.Equal(DocumentRules.MaxNameLength, cut.Length);
        Assert.EndsWith(".pdf", cut);
    }

    [Fact]
    public async Task OnlyPeopleWhoSeeThePost_CanDownload()
    {
        connection.Open();
        await using var db = new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var ann = new User { DisplayName = "Ann", Email = "ann@company.com" };
        var eve = new User { DisplayName = "Eve", Email = "eve@company.com" };
        var board = new Group { Name = "Board", OwnerId = ann.Id };
        var post = new Post { AuthorId = ann.Id, GroupId = board.Id, Content = "Plans" };
        db.DomainUsers.AddRange(ann, eve);
        db.Groups.Add(board);
        db.GroupMembers.Add(new GroupMember { GroupId = board.Id, UserId = ann.Id });
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        var store = new MemoryPhotoStore();
        var links = new MediaLinks("test", TimeProvider.System);
        PostExtrasService Extras(User user) => new(db, new CurrentUser(user), new NoNotifications(), store, links);

        var media = await Extras(ann).StoreAsync([], [new UploadedDocument(Pdf, "Budget.pdf")]);
        await Extras(ann).AttachAsync(post.Id, media);

        var document = Assert.Single((await Extras(ann).GetExtrasAsync([post.Id])).Single().Documents!);
        Assert.Equal(("Budget.pdf", (long)Pdf.Length), (document.FileName, document.Size));
        var token = await Extras(ann).GetDocumentTokenAsync(document.Id);
        Assert.True(links.IsValidForDocument(document.Id, token));
        Assert.False(links.IsValidForPostImage(document.Id, token));
        var file = (await Extras(ann).GetDocumentAsync(document.Id))!;
        Assert.Equal(Pdf, file.Data);
        Assert.Equal("application/pdf", file.ContentType);

        Assert.Empty((await Extras(eve).GetExtrasAsync([post.Id])).Single().Documents!);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Extras(eve).GetDocumentTokenAsync(document.Id));

        // The name of the file finds the post, for members only.
        Task<int> Found(User user) => FindAsync(db, new CurrentUser(user), "Budget");
        Assert.Equal((1, 0), (await Found(ann), await Found(eve)));

        // Hidden by a moderator: even an address already given stops working.
        post.IsHidden = true;
        await db.SaveChangesAsync();
        Assert.Null(await Extras(ann).GetDocumentAsync(document.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Extras(ann).GetDocumentTokenAsync(document.Id));
    }

    public void Dispose() => connection.Dispose();

    private static async Task<int> FindAsync(AppDbContext db, ICurrentUser user, string text)
        => (await new SearchService(db, user, new CommunityService(db, user)).SearchAsync(text, 1, 10)).Posts.Total;

    private static byte[] Office(string part)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntry("[Content_Types].xml");
            zip.CreateEntry(part);
        }
        return buffer.ToArray();
    }

    private sealed class CurrentUser(User user) : ICurrentUser
    {
        public Guid UserId => user.Id;
        public string DisplayName => user.DisplayName;
    }

    private sealed class NoNotifications : INotificationService
    {
        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default) => Task.CompletedTask;
    }
}
