// DevCurrentUser.cs  (temporary: replaced by Entra ID / Identity later)
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Infrastructure;

public class DevCurrentUser : ICurrentUser
{
    public static readonly Guid DevUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public Guid UserId => DevUserId;
    public string DisplayName => "Dev User";
}