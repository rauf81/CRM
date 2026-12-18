using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>SEC-10: read-only audit trail, Admin only.</summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = Roles.Admin)]
public class AuditController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AuditLogDto>>> Get(
        [FromQuery] int take = 100, [FromQuery] string? action = null, [FromQuery] string? entity = null,
        [FromQuery] int? userId = null, [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null,
        [FromQuery] long? beforeId = null)
    {
        take = Math.Clamp(take, 1, 500);
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action == action);
        if (!string.IsNullOrWhiteSpace(entity)) q = q.Where(a => a.Entity == entity);
        if (userId is int u) q = q.Where(a => a.UserId == u);
        if (from is DateTime f) q = q.Where(a => a.CreatedAt >= f);
        if (to is DateTime t) q = q.Where(a => a.CreatedAt < t.AddDays(1).Date);   // "to" is a whole day
        if (beforeId is long b) q = q.Where(a => a.Id < b);                         // "Load more"
        return await q.OrderByDescending(a => a.Id).Take(take)
            .Select(a => new AuditLogDto(a.Id, a.CreatedAt, a.UserId, a.Action, a.Entity, a.EntityId, a.Details, a.IpAddress, a.MetadataJson,
                db.Users.Where(x => x.Id == a.UserId).Select(x => x.FullName).FirstOrDefault()))
            .ToListAsync();
    }
}
