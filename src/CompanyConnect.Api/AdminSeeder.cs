using CompanyConnect.Application.Admin;
using CompanyConnect.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace CompanyConnect.Api;

// Makes sure the "Admin" role exists and promotes the emails listed in
// the "Admin:Emails" setting. Keep real addresses in user secrets, not in appsettings.json.
public static class AdminSeeder
{
    public static HashSet<string> GetAdminEmails(IConfiguration configuration)
        => (configuration.GetSection("Admin:Emails").Get<string[]>() ?? [])
            .Select(e => e.Trim().ToLowerInvariant())
            .Where(e => e.Length > 0)
            .ToHashSet();

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            if (!await roles.RoleExistsAsync(AppRoles.Admin))
                await roles.CreateAsync(new IdentityRole<Guid>(AppRoles.Admin) { Id = Guid.NewGuid() });

            foreach (var email in GetAdminEmails(configuration))
            {
                var user = await users.FindByEmailAsync(email);
                if (user is not null && !await users.IsInRoleAsync(user, AppRoles.Admin))
                {
                    await users.AddToRoleAsync(user, AppRoles.Admin);
                    logger.LogInformation("Granted the Admin role to {Email}.", email);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not seed the Admin role.");
        }
    }
}