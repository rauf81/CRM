using System.ComponentModel.DataAnnotations;
using CrmApi.Models;

namespace CrmApi.Dtos;

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

public record UserDto(int Id, string FullName, string Email, string Role, bool IsActive);

// US-01: Admins assign the role at creation time.
public record CreateUserRequest(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required] UserRole Role);
