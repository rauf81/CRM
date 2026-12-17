namespace CrmApi.Auth;

/// <summary>SEC-05: the session token travels in an HttpOnly cookie so page scripts cannot read it.</summary>
public static class AuthCookie
{
    public const string Name = "crm_auth";
    public const string CsrfHeader = "X-Requested-With";
    public const string CsrfValue = "XMLHttpRequest";

    public static CookieOptions Options(DateTime expiresUtc, bool secure) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Strict,
        Expires = expiresUtc,
        Path = "/"
    };
}
