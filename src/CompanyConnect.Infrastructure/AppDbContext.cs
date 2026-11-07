// AppDbContext.cs
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Post> Posts => Set<Post>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.HasData(new User
            {
                Id = DevCurrentUser.DevUserId,
                DisplayName = "Dev User",
                Email = "dev@company.local",
                CreatedAt = new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc)
            });
        });

        b.Entity<Post>(e =>
        {
            e.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}