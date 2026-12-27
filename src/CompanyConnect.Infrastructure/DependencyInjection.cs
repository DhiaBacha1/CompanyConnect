// DependencyInjection.cs
using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Moderation;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Groups;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using CompanyConnect.Application.Insights;
using CompanyConnect.Application.Search;
using CompanyConnect.Application.Events;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Application.Home;
using CompanyConnect.Application.Chat;
using CompanyConnect.Application.Recognition;


namespace CompanyConnect.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));
        services.AddHttpContextAccessor();
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 6;
        })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IReactionRepository, ReactionRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IGroupInvitationRepository, GroupInvitationRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationPublisher, SignalRNotificationPublisher>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IProfileReader, ProfileReader>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IModerationService, ModerationService>();
        services.AddScoped<ICommunityService, CommunityService>();
        services.AddScoped<IPostExtrasService, PostExtrasService>();
        services.AddScoped<ICurrentUser, AuthenticatedCurrentUser>();
        services.AddScoped<IMentionService, MentionService>();
        services.AddScoped<IGroupInsightsService, GroupInsightsService>();
        services.AddScoped<ISearchService, SearchService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IQuizService, QuizService>();
        services.AddScoped<IKudosService, KudosService>();
        services.AddScoped<IPostToolsService, PostToolsService>();
        services.AddScoped<IHomeService, HomeService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IChatPublisher, SignalRChatPublisher>();
        services.AddSingleton<PresenceTracker>();
        services.AddSingleton<ILiveSessions>(provider => provider.GetRequiredService<PresenceTracker>());
        services.AddSingleton<IPresence>(provider => provider.GetRequiredService<PresenceTracker>());
        services.AddScoped<IEngagementAnalyticsService, EngagementAnalyticsService>();
        return services;
    }
}