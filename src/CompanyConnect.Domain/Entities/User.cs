namespace CompanyConnect.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Department { get; set; } = "";
    public string Location { get; set; } = "";
    public string Bio { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}