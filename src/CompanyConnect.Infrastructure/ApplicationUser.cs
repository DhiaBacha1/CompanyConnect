using Microsoft.AspNetCore.Identity;

namespace CompanyConnect.Infrastructure;

public class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";
}
