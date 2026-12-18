using System.ComponentModel.DataAnnotations;
using CrmApi.Models;

namespace CrmApi.Dtos;

public record LoginRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128)] string Password);

public record LoginResponse(DateTime ExpiresAt, UserDto User);

public record UserDto(int Id, string FullName, string Email, string Role, bool IsActive);

// US-01: Admins assign the role at creation time. SEC-08: 12+ characters (further rules in PasswordPolicy).
public record CreateUserRequest(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password,
    [Required] UserRole Role);

public record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword);

public record ResetPasswordRequest([Required, StringLength(128, MinimumLength = 12)] string NewPassword);

public record AuditLogDto(long Id, DateTime CreatedAt, int? UserId, string Action, string? Entity, int? EntityId, string? Details, string? IpAddress, string? MetadataJson, string? UserName = null);
