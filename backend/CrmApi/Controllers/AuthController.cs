using System.Security.Claims;
using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, JwtTokenService tokens, AuditService audit, IWebHostEnvironment env, IConfiguration config) : ControllerBase
{
    // The cookie is Secure outside Development. Trial setups without a certificate can switch that off with Security:AllowInsecureHttp=true.
    private bool SecureCookie => !env.IsDevelopment() && !config.GetValue<bool>("Security:AllowInsecureHttp");

    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]   // SEC-03: per-IP limit
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        var now = DateTime.UtcNow;

        // SEC-07: always do one hash verification, so unknown emails take as long as known ones.
        var passwordOk = PasswordHasher.Verify(request.Password, user?.PasswordHash ?? PasswordHasher.DummyHash);
        var locked = user?.LockoutUntil > now;

        // Same response for unknown email / wrong password / inactive / locked user.
        if (user is null || !user.IsActive || locked || !passwordOk)
        {
            if (user is not null && !locked && !passwordOk)
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFailedLogins) { user.LockoutUntil = now.Add(LockoutTime); user.FailedLoginCount = 0; }
                await db.SaveChangesAsync();
            }
            await audit.LogAsync(locked ? "LoginBlockedLocked" : "LoginFailed", "User", user?.Id, $"email={email}", user?.Id);
            return Unauthorized(new { message = "Invalid email or password." });
        }

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        if (PasswordHasher.NeedsRehash(user.PasswordHash))   // SEC-09: upgrade old hashes
            user.PasswordHash = PasswordHasher.Hash(request.Password);
        await db.SaveChangesAsync();

        var (token, expires) = tokens.CreateToken(user);
        Response.Cookies.Append(AuthCookie.Name, token, AuthCookie.Options(expires, secure: SecureCookie));
        await audit.LogAsync("LoginSuccess", "User", user.Id, null, user.Id);
        return new LoginResponse(expires,
            new UserDto(user.Id, user.FullName, user.Email, user.Role.ToString(), user.IsActive));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(AuthCookie.Name, new CookieOptions { Path = "/", SameSite = SameSiteMode.Strict, Secure = SecureCookie });
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Unauthorized();
        return new UserDto(user.Id, user.FullName, user.Email, user.Role.ToString(), user.IsActive);
    }

    /// <summary>SEC-08: users can rotate their own password.</summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest r)
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Unauthorized();
        if (!PasswordHasher.Verify(r.CurrentPassword, user.PasswordHash))
        {
            await audit.LogAsync("PasswordChangeFailed", "User", id);
            return BadRequest(new { message = "Current password is incorrect." });
        }
        var problem = PasswordPolicy.Validate(r.NewPassword, user.Email);
        if (problem is not null) return BadRequest(new { message = problem });

        user.PasswordHash = PasswordHasher.Hash(r.NewPassword);
        await db.SaveChangesAsync();
        await audit.LogAsync("PasswordChanged", "User", id);
        return NoContent();
    }
}
