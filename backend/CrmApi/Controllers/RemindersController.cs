using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

public record ReminderStatusDto(bool LiveMode, bool EmailEnabled, bool WhatsAppEnabled);
public record UpdateReminderSettingsRequest(bool EmailEnabled, bool WhatsAppEnabled);
public record ReminderLogDto(long Id, string EntityType, int EntityId, string Channel, string Recipient, string Status, DateTime SentAt);

/// <summary>Phase 2 reminders: toggles, log view and manual "run now". Everything still goes through the dry-run gate.</summary>
[ApiController]
[Route("api/reminders")]
[Authorize(Roles = Roles.Admin)]
public class RemindersController(AppDbContext db, AuditService audit, INotificationService notify, ReminderJobs jobs) : ControllerBase
{
    private async Task<ReminderStatusDto> StatusAsync()
    {
        var s = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync();
        return new ReminderStatusDto(notify.IsLive, s?.EnableEmailReminders ?? false, s?.EnableWhatsAppReminders ?? false);
    }

    [HttpGet("status")]
    public async Task<ReminderStatusDto> Status() => await StatusAsync();

    [HttpPut("settings")]
    public async Task<ActionResult<ReminderStatusDto>> Update(UpdateReminderSettingsRequest r)
    {
        var s = await db.CompanySettings.FirstOrDefaultAsync();
        if (s is null) return Conflict(new { message = "Save the company settings first." });
        var before = new { s.EnableEmailReminders, s.EnableWhatsAppReminders };
        s.EnableEmailReminders = r.EmailEnabled; s.EnableWhatsAppReminders = r.WhatsAppEnabled;
        await db.SaveChangesAsync();
        await audit.LogAsync("ReminderSettingsChanged", "Settings", s.Id, $"email={r.EmailEnabled} whatsapp={r.WhatsAppEnabled}",
            metadata: new { before, after = new { EnableEmailReminders = r.EmailEnabled, EnableWhatsAppReminders = r.WhatsAppEnabled } });
        return await StatusAsync();
    }

    [HttpGet("logs")]
    public async Task<List<ReminderLogDto>> Logs() =>
        await db.ReminderLogs.AsNoTracking().OrderByDescending(l => l.Id).Take(50)
            .Select(l => new ReminderLogDto(l.Id, l.EntityType, l.EntityId, l.Channel, l.Recipient, l.Status, l.SentAt)).ToListAsync();

    [HttpPost("run/{job}")]
    public async Task<ActionResult<JobResult>> Run(string job, CancellationToken ct)
    {
        JobResult r;
        switch (job)
        {
            case "lead-sla": r = await jobs.CheckLeadSlaAsync(ct); break;
            case "overdue-invoices": r = await jobs.CheckOverdueInvoicesAsync(ct); break;
            default: return NotFound(new { message = "Unknown job. Use lead-sla or overdue-invoices." });
        }
        await audit.LogAsync("ReminderJobRun", "Reminder", null, $"job={job} checked={r.Checked} sent={r.Sent} skipped={r.Skipped} live={notify.IsLive}",
            metadata: new { job, r.Checked, r.Sent, r.Skipped, live = notify.IsLive });
        return r;
    }
}
