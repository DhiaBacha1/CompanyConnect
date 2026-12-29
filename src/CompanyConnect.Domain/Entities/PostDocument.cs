namespace CompanyConnect.Domain.Entities;

// A file attached to a post. In its own table, like the photos: its bytes are only read to download it.
public class PostDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public byte[] Data { get; set; } = [];
    public string? BlobName { get; set; }   // set when the file is in Azure Blob Storage: Data is then empty
    public int SortOrder { get; set; }
}
