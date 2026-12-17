namespace CrmApi.Auth;

/// <summary>SEC-08: minimum strength rules beyond length (length itself is enforced on the DTOs).</summary>
public static class PasswordPolicy
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password1234", "123456789012", "qwertyuiop12", "admin@123456", "letmein12345", "welcome12345",
        "password@123", "changeme1234", "iloveyou1234", "administrator", "passw0rd1234", "123456123456"
    };

    /// <summary>Returns an error message, or null when the password is acceptable.</summary>
    public static string? Validate(string password, string? email = null)
    {
        if (password.Length < 12) return "Password must be at least 12 characters.";
        if (password.Length > 128) return "Password must be at most 128 characters.";
        if (Common.Contains(password)) return "That password is too common. Choose another.";
        if (email is not null && password.Contains(email.Split('@')[0], StringComparison.OrdinalIgnoreCase) && email.Split('@')[0].Length >= 4)
            return "Password must not contain your email name.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "Password must contain letters and numbers.";
        return null;
    }
}
