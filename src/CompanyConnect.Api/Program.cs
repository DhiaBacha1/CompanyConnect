using CompanyConnect.Application.Auth;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Groups;
using CompanyConnect.Infrastructure;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Media;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using CompanyConnect.Api;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSignalR();
// The signing key is never committed: use user secrets in development, an environment variable elsewhere.
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException(
        "Jwt:Key is missing or shorter than 32 bytes. In development, run: " +
        "dotnet user-secrets set \"Jwt:Key\" \"<random key>\" --project src/CompanyConnect.Api " +
        "(elsewhere, set the Jwt__Key environment variable).");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
             ValidateIssuer = true,
             ValidIssuer = builder.Configuration["Jwt:Issuer"],
             ValidateAudience = true,
             ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true
        };
        options.Events = new JwtBearerEvents
        {
            // Runs after the token signature is verified. We re-check the account in the database, so:
            //  - a deactivated (or deleted) user is rejected immediately, not when the token expires;
            //  - role changes (promote / demote) apply immediately, without logging in again.
            OnTokenValidated = async context =>
            {
                var identity = context.Principal?.Identity as ClaimsIdentity;
                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (identity is null || userId is null)
                {
                    context.Fail("Invalid token.");
                    return;
                }

                var users = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();
                var user = await users.FindByIdAsync(userId);
                if (user is null || await users.IsLockedOutAsync(user))
                {
                    context.Fail("This account is not active.");
                    return;
                }

                foreach (var claim in identity.FindAll(identity.RoleClaimType).ToList())
                    identity.RemoveClaim(claim);
                foreach (var role in await users.GetRolesAsync(user))
                    identity.AddClaim(new Claim(identity.RoleClaimType, role));
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddHostedService<EventReminderWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default")!);
builder.Services.AddPhotoStorage(builder.Configuration);
builder.Services.AddSingleton(services => new MediaLinks(jwtKey, services.GetRequiredService<TimeProvider>()));
builder.Services.AddScoped<CreatePostHandler>();
builder.Services.AddScoped<GetFeedHandler>();
builder.Services.AddScoped<CreateCommentHandler>();
builder.Services.AddScoped<GetCommentsHandler>();
builder.Services.AddScoped<ToggleReactionHandler>();
builder.Services.AddScoped<CreateGroupPostHandler>();
builder.Services.AddScoped<GetGroupFeedHandler>();
builder.Services.AddScoped<CreateGroupHandler>();
builder.Services.AddScoped<GetGroupsHandler>();
builder.Services.AddScoped<GetGroupHandler>();
builder.Services.AddScoped<JoinGroupHandler>();
builder.Services.AddScoped<InviteToGroupHandler>();
builder.Services.AddScoped<GetMyInvitationsHandler>();
builder.Services.AddScoped<RespondToGroupInvitationHandler>();
builder.Services.AddScoped<GetGroupMembersHandler>();
builder.Services.AddScoped<GetNotificationsHandler>();
builder.Services.AddScoped<CountUnreadNotificationsHandler>();
builder.Services.AddScoped<MarkNotificationReadHandler>();

var app = builder.Build();
if (await DemoCommand.RunAsync(app, args))
    return;
await AdminSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });   // the process answers
app.MapHealthChecks("/health/ready");                                                     // and the database too
app.MapHub<NotificationsHub>("/hubs/notifications", options => options.CloseOnAuthenticationExpiration = true);

app.Run();
