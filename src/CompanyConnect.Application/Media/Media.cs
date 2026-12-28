using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CompanyConnect.Application.Media;

// What a row keeps of a photo: the bytes themselves, or the name of a file in Azure Blob Storage.
public record StoredPhoto(byte[] Data, string? BlobName);

public interface IPhotoStore
{
    Task<StoredPhoto> SaveAsync(byte[] data, string contentType, CancellationToken ct = default);

    // Works for both kinds of rows, so photos saved before the move to Azure stay readable.
    // Null when the file is missing.
    Task<byte[]?> LoadAsync(byte[] data, string? blobName, CancellationToken ct = default);
}

// An <img> tag cannot send the user's session, so its address carries a signature instead.
// The API only hands these addresses to people who may see the photo, and they stop working after a few hours.
public sealed class MediaLinks(string secret, TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(4);

    // Its own key: a photo link can never be mistaken for a session token.
    private readonly byte[] key = HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), 32, info: "5ca-connect/media-links"u8.ToArray());

    // Valid for 8 to 12 hours, so at least as long as a session. The same address comes back during 4 hours, so that browsers can cache the photo.
    public string ForPostImage(Guid imageId)
    {
        var window = clock.GetUtcNow().UtcTicks / Window.Ticks;
        return Sign("post-image", imageId, new DateTimeOffset((window + 3) * Window.Ticks, TimeSpan.Zero));
    }

    public bool IsValidForPostImage(Guid imageId, string? token) => IsValid("post-image", imageId, token);

    // Given when somebody clicks on a document, just long enough to start the download.
    public string ForDocument(Guid documentId)
        => Sign("post-document", documentId, clock.GetUtcNow().AddMinutes(2));

    public bool IsValidForDocument(Guid documentId, string? token) => IsValid("post-document", documentId, token);

    // Opens every profile picture, for one signed-in person, as long as their session lasts.
    public string ForAvatars(Guid viewerId, DateTimeOffset expiresAt)
        => $"{viewerId:N}.{Sign("avatars", viewerId, expiresAt)}";

    public bool IsValidForAvatars(string? token)
    {
        var dot = token?.IndexOf('.') ?? -1;
        return dot > 0
            && Guid.TryParseExact(token![..dot], "N", out var viewerId)
            && IsValid("avatars", viewerId, token[(dot + 1)..]);
    }

    private string Sign(string purpose, Guid id, DateTimeOffset expiresAt)
    {
        var expires = expiresAt.ToUnixTimeSeconds();
        return $"{expires.ToString(CultureInfo.InvariantCulture)}.{Base64Url.EncodeToString(Hash(purpose, id, expires))}";
    }

    private bool IsValid(string purpose, Guid id, string? token)
    {
        var parts = token?.Split('.');
        if (parts is not [var date, var signature]
            || !long.TryParse(date, NumberStyles.None, CultureInfo.InvariantCulture, out var expires)
            || expires <= clock.GetUtcNow().ToUnixTimeSeconds())
            return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Base64Url.EncodeToString(Hash(purpose, id, expires))),
            Encoding.ASCII.GetBytes(signature));
    }

    private byte[] Hash(string purpose, Guid id, long expires)
        => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{purpose}:{id:N}:{expires}")));
}
