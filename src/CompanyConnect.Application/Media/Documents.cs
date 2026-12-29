using System.Globalization;
using System.Text;
using System.IO.Compression;

namespace CompanyConnect.Application.Media;

public record UploadedDocument(byte[] Data, string FileName);

public record PostDocumentDto(Guid Id, string FileName, long Size);

public record PostDocumentFile(byte[] Data, string ContentType, string FileName);

// A file already in the storage, waiting for its post.
public record StoredFile(StoredPhoto Stored, string FileName, string ContentType, long Size);
public record PostMedia(IReadOnlyList<StoredFile> Images, IReadOnlyList<StoredFile> Documents);

public static class DocumentRules
{
    public const int MaxDocuments = 3;
    public const int MaxBytes = 10 * 1024 * 1024;
    // Photos and documents together. App Service on Windows refuses larger requests by default (28.6 MB).
    public const int MaxTotalBytes = 25 * 1024 * 1024;
    public const int MaxNameLength = 150;

    // The formats with macros (.docm, .xlsm) and the old Office ones (.doc, .xls) are left out on purpose.
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".txt"] = "text/plain",
        [".csv"] = "text/csv"
    };

    public static void Validate(IReadOnlyList<UploadedDocument> documents)
    {
        if (documents.Count > MaxDocuments)
            throw new ArgumentException($"A post can have at most {MaxDocuments} documents.");

        foreach (var document in documents)
        {
            var name = CleanName(document.FileName);
            if (document.Data.Length == 0)
                throw new ArgumentException($"“{name}” is empty.");
            if (document.Data.Length > MaxBytes)
                throw new ArgumentException($"“{name}” is larger than 10 MB.");
            if (!ContentTypes.ContainsKey(Path.GetExtension(name)))
                throw new ArgumentException($"“{name}” is not a supported document (PDF, Word, Excel, PowerPoint, TXT or CSV).");
            if (!MatchesItsExtension(name, document.Data))
                throw new ArgumentException($"“{name}” does not contain what its name says, or it is damaged.");
        }
    }

    public static string ContentTypeOf(string name)
        => ContentTypes.GetValueOrDefault(Path.GetExtension(name), "application/octet-stream");

    // Keeps the readable part of the name. Invisible characters could disguise the real extension.
    public static string CleanName(string? fileName)
    {
        var name = (fileName ?? "").Split('/', '\\')[^1];
        name = string.Concat(name.EnumerateRunes().Where(r => Rune.GetUnicodeCategory(r) is not (
            UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator))).Trim();
        if (name.Length <= MaxNameLength) return name;

        var extension = Path.GetExtension(name);
        if (extension.Length > 10) extension = "";
        var end = MaxNameLength - extension.Length;
        if (char.IsHighSurrogate(name[end - 1])) end--;
        return name[..end] + extension;
    }

    // Never trust the name alone: look at the content.
    private static bool MatchesItsExtension(string name, byte[] data)
        => Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" => data.AsSpan().StartsWith("%PDF-"u8),
            ".docx" => IsOffice(data, "word/"),
            ".xlsx" => IsOffice(data, "xl/"),
            ".pptx" => IsOffice(data, "ppt/"),
            _ => Array.IndexOf(data, (byte)0) < 0 || data is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..]   // plain or UTF-16 text
        };

    private static bool IsOffice(byte[] data, string folder)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            return zip.GetEntry("[Content_Types].xml") is not null
                && zip.Entries.Any(e => e.FullName.StartsWith(folder, StringComparison.Ordinal));
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
