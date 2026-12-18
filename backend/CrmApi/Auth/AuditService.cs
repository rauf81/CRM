using System.Security.Claims;
using System.Text.Json;
using CrmApi.Data;
using CrmApi.Models;

namespace CrmApi.Auth;

/// <summary>SEC-10 / SEC-16: records security-relevant actions with user, time and source IP.</summary>
public class AuditService(AppDbContext db, IHttpContextAccessor http, ILogger<AuditService> log)
{
    public async Task LogAsync(string action, string? entity = null, int? entityId = null, string? details = null, int? userId = null, object? metadata = null)
    {
        var ctx = http.HttpContext;
        var uid = userId ?? (int.TryParse(ctx?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (int?)null);
        var ip = ctx?.Connection.RemoteIpAddress?.ToString();
        db.AuditLogs.Add(new AuditLog
        {
            UserId = uid, Action = action, Entity = entity, EntityId = entityId,
            Details = details is { Length: > 2000 } ? details[..2000] : details, IpAddress = ip,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata)
        });
        await db.SaveChangesAsync();
        log.LogInformation("AUDIT {Action} {Entity}#{EntityId} user={UserId} ip={Ip}", action, entity, entityId, uid, ip);
    }
}
