using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-08 KPI cards + overdue lead alerts (US-04). Reps get the same numbers scoped to their own records.</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.AdminOrSalesRep)]
public class DashboardController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get()
    {
        var admin = User.IsAdmin();
        var uid = User.Id();
        var now = DateTime.UtcNow;

        var contacts = db.Contacts.Include(c => c.AssignedToUser).AsNoTracking().AsQueryable();
        var deals = db.Deals.Include(d => d.Contact).Include(d => d.AssignedToUser).AsNoTracking().AsQueryable();
        var invoices = db.Invoices.AsNoTracking().AsQueryable();
        if (!admin)
        {
            contacts = contacts.Where(c => c.AssignedToUserId == uid);
            deals = deals.Where(d => d.AssignedToUserId == uid);
            invoices = invoices.Where(i => i.Deal!.AssignedToUserId == uid);
        }

        var totalLeads = await contacts.CountAsync();
        // Active = still in play (not Won / Lost).
        var activeValue = await deals
            .Where(d => d.Stage != DealStage.Won && d.Stage != DealStage.Lost)
            .SumAsync(d => (decimal?)d.Value) ?? 0m;
        var paidRevenue = await invoices.Where(i => i.Status == InvoiceStatus.Paid).SumAsync(i => (decimal?)i.Total) ?? 0m;
        var unpaid = await invoices.CountAsync(i => i.Status == InvoiceStatus.Unpaid);

        // Cheap pre-filter in SQL (>24h wall-clock), then exact working-hours check in memory.
        var cutoff = now.AddHours(-24);
        var overdue = (await contacts.Where(c => c.LastContactedAt == null && c.CreatedAt < cutoff).ToListAsync())
            .Where(c => Rules.IsOverdue(c.CreatedAt, c.LastContactedAt, now))
            .OrderBy(c => c.CreatedAt)
            .Select(c => ContactsController.ToDto(c, now))
            .ToList();

        var recent = (await deals.OrderByDescending(d => d.UpdatedAt).Take(5).ToListAsync())
            .Select(DealsController.ToDto).ToList();

        return new DashboardDto(totalLeads, activeValue, paidRevenue, unpaid, overdue, recent);
    }
}
