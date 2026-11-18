using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Groups;
using CompanyConnect.Infrastructure;
using CompanyConnect.Application.Notifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using CompanyConnect.Api;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSignalR();
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured.");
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
    });
builder.Services.AddAuthorization();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default")!);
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
app.MapHub<NotificationsHub>("/hubs/notifications");

app.Run();
