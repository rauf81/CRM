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
    public async Task<ActionResult<List<AuditLogDto>>> Get([FromQuery] int take = 100, [FromQuery] string? action = null)
    {
        take = Math.Clamp(take, 1, 500);
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action == action);
        return await q.OrderByDescending(a => a.Id).Take(take)
            .Select(a => new AuditLogDto(a.Id, a.CreatedAt, a.UserId, a.Action, a.Entity, a.EntityId, a.Details, a.IpAddress))
            .ToListAsync();
    }
}
