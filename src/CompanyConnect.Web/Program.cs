using CompanyConnect.Web.Components;
using CompanyConnect.Web;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddScoped<ProtectedSessionStorage>();

builder.Services.AddScoped<AuthTokenStore>();
builder.Services.AddScoped<CircuitServicesAccessor>();
builder.Services.AddScoped<CircuitHandler, ServicesAccessorCircuitHandler>();
builder.Services.AddTransient<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.AuthApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!));
builder.Services.AddHttpClient<CompanyConnect.Web.PostsApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.GroupsApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.NotificationsApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.ProfileApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.AdminApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();

builder.Services.AddHttpClient<CompanyConnect.Web.CommunityApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.InsightsApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.SearchApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.EventsApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.QuizzesApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.KudosApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<CompanyConnect.Web.ChatApiClient>(c =>
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddScoped<LiveConnection>();
builder.Services.AddScoped<UnreadCounters>();
builder.Services.AddScoped<ChatWindows>();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health/live");
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();