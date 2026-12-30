using CompanyConnect.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Api;

public static class DemoCommand
{
    private const string Seed = "--seed-demo";
    private const string Remove = "--remove-demo";

    public static async Task<bool> RunAsync(WebApplication app, string[] args)
    {
        var seed = args.Contains(Seed);
        if (!seed && !args.Contains(Remove))
            return false;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!app.Environment.IsDevelopment() || !IsLocal(db.Database.GetConnectionString()))
        {
            Console.Error.WriteLine("Refused: the demo data is only for a local database, in the Development environment.");
            Environment.ExitCode = 1;
            return true;
        }

        var demo = new DemoData(db, DateTime.UtcNow);
        if (!seed)
        {
            await demo.RemoveAsync();
            Console.WriteLine("The demo data has been removed.");
            return true;
        }

        var password = app.Configuration["Demo:Password"];
        var summary = await demo.SeedAsync(string.IsNullOrWhiteSpace(password) ? null : password);
        Console.WriteLine($"Demo data ready: {summary.People} people, {summary.Groups} groups, {summary.Posts} posts, "
            + $"{summary.Comments} comments and {summary.Reactions} reactions.");
        Console.WriteLine(string.IsNullOrWhiteSpace(password)
            ? "Nobody can sign in with the demo accounts, because Demo:Password is not set."
            : $"The demo accounts, such as lucas.moreau{DemoData.EmailDomain}, use the password from Demo:Password.");
        return true;
    }

    private static bool IsLocal(string? connectionString)
    {
        var server = new SqlConnectionStringBuilder(connectionString).DataSource;
        if (server.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
            server = server[4..];
        var host = server.Split('\\', ',')[0].Trim();
        return new[] { "(localdb)", "(local)", ".", "localhost", "127.0.0.1", Environment.MachineName }
            .Contains(host, StringComparer.OrdinalIgnoreCase);
    }
}
