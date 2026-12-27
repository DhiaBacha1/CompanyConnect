using System.Text.Json.Serialization;

namespace CompanyConnect.Domain.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KudosBadge
{
    TeamPlayer,
    CustomerHero,
    ProblemSolver,
    GreatIdea,
    ExtraMile,
    GoodVibes
}

// A public "thank you" from one colleague to another.
public class Kudos
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SenderId { get; set; }
    public User? Sender { get; set; }
    public Guid RecipientId { get; set; }
    public User? Recipient { get; set; }
    public KudosBadge Badge { get; set; }
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
