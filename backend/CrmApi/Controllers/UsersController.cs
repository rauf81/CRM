using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-01: only Admins can list and create user accounts.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Admin)]
public class UsersController(AppDbContext db, AuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> GetAll() =>
        await db.Users.AsNoTracking()
            .OrderBy(u => u.FullName)
            .Select(u => new UserDto(u.Id, u.FullName, u.Email, u.Role.ToString(), u.IsActive))
            .ToListAsync();

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request)
    {
        if (!Enum.IsDefined(request.Role))
            return BadRequest(new { message = "Role must be Admin or SalesRep." });

        var email = request.Email.Trim().ToLowerInvariant();
        var problem = PasswordPolicy.Validate(request.Password, email);
        if (problem is not null) return BadRequest(new { message = problem });
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "A user with this email already exists." });

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = request.Role
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await audit.LogAsync("UserCreated", "User", user.Id, $"email={email} role={user.Role}");

        var dto = new UserDto(user.Id, user.FullName, user.Email, user.Role.ToString(), user.IsActive);
        return CreatedAtAction(nameof(GetAll), new { id = user.Id }, dto);
    }

    /// <summary>SEC-06: disabling a user takes effect on the very next request (tokens are re-checked).</summary>
    [HttpPost("{id:int}/deactivate")]
    public Task<IActionResult> Deactivate(int id) => SetActive(id, false);

    [HttpPost("{id:int}/activate")]
    public Task<IActionResult> Activate(int id) => SetActive(id, true);

    private async Task<IActionResult> SetActive(int id, bool active)
    {
        if (!active && id == User.Id()) return BadRequest(new { message = "You cannot deactivate your own account." });
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return NotFound();
        var was = u.IsActive;
        u.IsActive = active;
        if (active) { u.FailedLoginCount = 0; u.LockoutUntil = null; }
        await db.SaveChangesAsync();
        await audit.LogAsync(active ? "UserActivated" : "UserDeactivated", "User", id,
            metadata: new { before = new { isActive = was }, after = new { isActive = active } });
        return NoContent();
    }

    /// <summary>SEC-08: admin reset of another user's password; also clears any lockout.</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest r)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return NotFound();
        var problem = PasswordPolicy.Validate(r.NewPassword, u.Email);
        if (problem is not null) return BadRequest(new { message = problem });
        u.PasswordHash = PasswordHasher.Hash(r.NewPassword);
        u.FailedLoginCount = 0; u.LockoutUntil = null;
        await db.SaveChangesAsync();
        await audit.LogAsync("PasswordReset", "User", id);
        return NoContent();
    }
}
