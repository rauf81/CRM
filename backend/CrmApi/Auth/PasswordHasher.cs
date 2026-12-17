using System.Security.Cryptography;

namespace CrmApi.Auth;

/// <summary>PBKDF2 (SHA-256) password hashing. Format: iterations.salt.hash (base64).</summary>
public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    // SEC-09: OWASP guidance for PBKDF2-HMAC-SHA256. Older hashes keep working and are upgraded at next login.
    public const int Iterations = 600_000;

    /// <summary>SEC-07: verified when the user does not exist so response time does not reveal valid emails.</summary>
    public static readonly string DummyHash = Hash("dummy-password-for-timing-equalisation");

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations)) return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public static bool NeedsRehash(string stored) =>
        !int.TryParse(stored.Split('.')[0], out var it) || it < Iterations;
}
