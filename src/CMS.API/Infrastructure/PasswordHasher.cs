using System.Security.Cryptography;
using System.Text;

namespace CMS.API.Infrastructure;

/// <summary>
/// The one place passwords are hashed. Both the AppUser default-password flow and the
/// login credential check must produce byte-identical hashes, so they share this helper —
/// two copies of this rule silently drifting apart would let logins fail for correct passwords.
/// </summary>
public static class PasswordHasher
{
    /// <summary>SHA-256 of the UTF-8 bytes, lowercase hex — matches the 64-char format of existing rows.</summary>
    public static string Sha256Hex(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
