// AppDbContext.cs
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole<Guid>, Guid>(options)
{
    public DbSet<GroupDeparture> GroupDepartures => Set<GroupDeparture>();
    public DbSet<PostImage> PostImages => Set<PostImage>();
    public DbSet<PostDocument> PostDocuments => Set<PostDocument>();
    public DbSet<User> DomainUsers => Set<User>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Reaction> Reactions => Set<Reaction>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupInvitation> GroupInvitations => Set<GroupInvitation>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();
    public DbSet<ContentReport> ContentReports => Set<ContentReport>();
    public DbSet<PostMention> PostMentions => Set<PostMention>();
    public DbSet<CommentMention> CommentMentions => Set<CommentMention>();
    public DbSet<PostTag> PostTags => Set<PostTag>();

    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ChatImage> ChatImages => Set<ChatImage>();
    public DbSet<ChatReaction> ChatReactions => Set<ChatReaction>();
    public DbSet<Kudos> Kudos => Set<Kudos>();
    public DbSet<PostPoll> PostPolls => Set<PostPoll>();
    public DbSet<PollOption> PollOptions => Set<PollOption>();
    public DbSet<PollVote> PollVotes => Set<PollVote>();
    public DbSet<SavedPost> SavedPosts => Set<SavedPost>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<QuizOption> QuizOptions => Set<QuizOption>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<QuizAnswer> QuizAnswers => Set<QuizAnswer>();
    public DbSet<SocialEvent> SocialEvents => Set<SocialEvent>();
    public DbSet<EventAttendee> EventAttendees => Set<EventAttendee>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.JobTitle).HasMaxLength(100).IsRequired();
            e.Property(x => x.Department).HasMaxLength(100).IsRequired();
            e.Property(x => x.Location).HasMaxLength(100).IsRequired();
            e.Property(x => x.Bio).HasMaxLength(500).IsRequired();
            e.HasData(new User
            {
                Id = DevCurrentUser.DevUserId,
                DisplayName = "Dev User",
                Email = "dev@company.local",
                CreatedAt = new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc)
            });
        });

        b.Entity<UserAvatar>(e =>
        {
            e.HasKey(x => x.UserId);   // one avatar per user
            e.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
            e.Property(x => x.BlobName).HasMaxLength(100);
            e.Property(x => x.Data).IsRequired();
            e.HasOne(x => x.User).WithOne().HasForeignKey<UserAvatar>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Post>(e =>
        {
            e.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId);
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.GroupId, x.CreatedAt });
            e.HasIndex(x => x.PinnedAt);
        });

        b.Entity<Comment>(e =>
        {
            e.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.PostId, x.CreatedAt });
        });

        b.Entity<Reaction>(e =>
        {
            e.Property(x => x.Type).HasMaxLength(50).IsRequired();
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.PostId, x.UserId, x.Type }).IsUnique();
        });

        b.Entity<Group>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<GroupMember>(e =>
        {
            e.HasKey(x => new { x.GroupId, x.UserId });
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<GroupInvitation>(e =>
        {
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.InvitedUser).WithMany().HasForeignKey(x => x.InvitedUserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.InvitedByUser).WithMany().HasForeignKey(x => x.InvitedByUserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.GroupId, x.InvitedUserId, x.Status })
                .IsUnique()
                .HasFilter("[Status] = 0");
            e.HasIndex(x => new { x.InvitedUserId, x.Status });
        });

        b.Entity<PostDocument>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(150).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.Property(x => x.BlobName).HasMaxLength(100);
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PostImage>(e =>
        {
            e.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
            e.Property(x => x.BlobName).HasMaxLength(100);
            e.Property(x => x.Data).IsRequired();
            e.HasIndex(x => x.PostId);
            // Deleting a post (by its author, a moderator, or with its group) deletes its photos.
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<PostMention>(e =>
        {
            e.Property(x => x.Label).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.PostId);
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CommentMention>(e =>
        {
            e.Property(x => x.Label).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.CommentId);
            e.HasOne(x => x.Comment).WithMany().HasForeignKey(x => x.CommentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PostTag>(e =>
        {
            e.HasKey(x => new { x.PostId, x.Tag });
            e.Property(x => x.Tag).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Tag);
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<GroupDeparture>(e =>
        {
            e.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.GroupId, x.LeftAt });
            // Deleting a group deletes its departure log too.
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Conversation>(e =>
        {
            e.Property(x => x.DirectKey).HasMaxLength(80).IsRequired();
            e.HasIndex(x => x.DirectKey).IsUnique();   // one conversation per pair of people
            e.HasIndex(x => x.LastMessageAt);
        });

        b.Entity<ConversationMember>(e =>
        {
            e.HasKey(x => new { x.ConversationId, x.UserId });
            e.HasOne(x => x.Conversation).WithMany().HasForeignKey(x => x.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<ChatMessage>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Conversation).WithMany().HasForeignKey(x => x.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.ConversationId, x.SentAt });
        });

        b.Entity<ChatImage>(e =>
        {
            e.HasKey(x => x.MessageId);   // one photo per message
            e.Property(x => x.MessageId).ValueGeneratedNever();
            e.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
            e.Property(x => x.BlobName).HasMaxLength(100);
            e.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ChatReaction>(e =>
        {
            e.HasKey(x => new { x.MessageId, x.UserId });   // one reaction per person
            e.Property(x => x.Emoji).HasMaxLength(16).IsRequired();
            e.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<Kudos>(e =>
        {
            e.Property(x => x.Badge).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Message).HasMaxLength(280).IsRequired();
            e.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Recipient).WithMany().HasForeignKey(x => x.RecipientId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.RecipientId, x.CreatedAt });
            e.HasIndex(x => new { x.SenderId, x.CreatedAt });
        });

        b.Entity<PostPoll>(e =>
        {
            e.HasKey(x => x.PostId);   // one poll per post
            e.Property(x => x.PostId).ValueGeneratedNever();
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PollOption>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.Poll).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PollVote>(e =>
        {
            e.HasKey(x => new { x.PostId, x.UserId });   // one vote per person
            e.HasOne(x => x.Poll).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<SavedPost>(e =>
        {
            e.HasKey(x => new { x.UserId, x.PostId });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Quiz>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.CreatedAt);
        });

        b.Entity<QuizQuestion>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(300).IsRequired();
            e.HasOne(x => x.Quiz).WithMany().HasForeignKey(x => x.QuizId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QuizOption>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QuizAttempt>(e =>
        {
            e.HasOne(x => x.Quiz).WithMany().HasForeignKey(x => x.QuizId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.QuizId, x.UserId }).IsUnique();
            e.HasIndex(x => x.FinishedAt);
        });

        b.Entity<QuizAnswer>(e =>
        {
            e.HasKey(x => new { x.AttemptId, x.QuestionId });
            e.HasOne(x => x.Attempt).WithMany().HasForeignKey(x => x.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Option).WithMany().HasForeignKey(x => x.OptionId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<SocialEvent>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Location).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Organizer).WithMany().HasForeignKey(x => x.OrganizerId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.StartsAt);
        });

        b.Entity<EventAttendee>(e =>
        {
            e.HasKey(x => new { x.EventId, x.UserId });   // one answer per person
            e.Property(x => x.Response).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<ContentReport>(e =>
        {
            e.Property(x => x.TargetType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reason).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Details).HasMaxLength(500).IsRequired();
            e.Property(x => x.Resolution).HasMaxLength(200);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => new { x.TargetType, x.TargetId });
        });

        b.Entity<ActivityEvent>(e =>
        {
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);  // stored as text, readable in SQL
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        b.Entity<Notification>(e =>
        {
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.Property(x => x.Link).HasMaxLength(500);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
        });


    }
}