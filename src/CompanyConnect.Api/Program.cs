using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Groups;
using CompanyConnect.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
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

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
