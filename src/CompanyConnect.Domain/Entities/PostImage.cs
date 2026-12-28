namespace CompanyConnect.Domain.Entities;

// Stored in its own table so the image bytes are never loaded together with the post.
public class PostImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public string? BlobName { get; set; }   // set when the photo is in Azure Blob Storage: Data is then empty
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}