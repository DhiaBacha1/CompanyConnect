using System.Security.Claims;
using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Http;

namespace CompanyConnect.Infrastructure;

public class AuthenticatedCurrentUser(IHttpContextAccessor httpContext) : ICurrentUser
{
    public Guid UserId
        => Guid.TryParse(httpContext.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("No signed-in user.");

    public string DisplayName
        => httpContext.HttpContext?.User.FindFirstValue(ClaimTypes.Name)
            ?? "Unknown user";
}
