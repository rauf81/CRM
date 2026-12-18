using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Services;

public record JobResult(int Checked, int Sent, int Skipped);

/// <summary>US-2.3 and US-2.4. Idempotent: every attempt is written to reminder_logs and checked before the next one.</summary>
public class ReminderJobs(AppDbContext db, INotificationService notify, TimeProvider clock, ILogger<ReminderJobs> log)
{
    public const string LeadSla = "LEAD_SLA";
    public const string InvoiceOverdue = "INVOICE_OVERDUE";
    public const int MaxInvoiceReminders = 3;     // Q4
    public const int InvoiceGapDays = 3;          // Q4
    public const int NewStageId = 1;              // the seeded "New" stage (may be renamed or moved)

    private static string Chan(NotifyChannel c) => c == NotifyChannel.Email ? "EMAIL" : "WHATSAPP";

    private async Task<List<NotifyChannel>> EnabledAsync(CancellationToken ct)
    {
        var s = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var list = new List<NotifyChannel>();
        if (s?.EnableEmailReminders == true) list.Add(NotifyChannel.Email);
        if (s?.EnableWhatsAppReminders == true) list.Add(NotifyChannel.WhatsApp);
        return list;
    }

    private async Task<bool> SendAndLogAsync(string entityType, int entityId, NotifyChannel ch, string to, string subject, string body, CancellationToken ct)
    {
        var r = await notify.SendAsync(ch, to, subject, body, ct);
        db.ReminderLogs.Add(new ReminderLog
        {
            EntityType = entityType, EntityId = entityId, Channel = Chan(ch),
            Recipient = to.Length > 256 ? to[..256] : to, Status = r.Status, SentAt = clock.GetUtcNow().UtcDateTime
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // Unique index hit: another instance already logged this SLA alert. Nothing more to do.
            foreach (var e in db.ChangeTracker.Entries<ReminderLog>().Where(e => e.State == EntityState.Added).ToList()) e.State = EntityState.Detached;
            return false;
        }
        return r.Status != "FAILED";
    }

    /// <summary>Hourly. At most one alert per deal and channel, ever.</summary>
    public async Task<JobResult> CheckLeadSlaAsync(CancellationToken ct = default)
    {
        var channels = await EnabledAsync(ct);
        if (channels.Count == 0) return new JobResult(0, 0, 0);
        var now = clock.GetUtcNow().UtcDateTime;

        var candidates = await db.Deals.AsNoTracking()
            .Include(d => d.Contact).Include(d => d.AssignedToUser)
            .Where(d => d.StageId == NewStageId && d.CreatedAt < now.AddHours(-24) && d.AssignedToUser!.IsActive)
            .ToListAsync(ct);
        // 24 WORKING hours (D-01), and still uncontacted since the deal was created.
        var due = candidates.Where(d => Rules.WorkingHoursBetween(d.CreatedAt, now) > 24
                                        && (d.Contact?.LastContactedAt is null || d.Contact.LastContactedAt < d.CreatedAt)).ToList();
        var ids = due.Select(d => d.Id).ToList();
        var done = (await db.ReminderLogs.AsNoTracking().Where(l => l.EntityType == LeadSla && ids.Contains(l.EntityId))
            .Select(l => new { l.EntityId, l.Channel }).ToListAsync(ct)).Select(l => (l.EntityId, l.Channel)).ToHashSet();

        int sent = 0, skipped = 0;
        foreach (var d in due)
            foreach (var ch in channels)
            {
                if (done.Contains((d.Id, Chan(ch)))) { skipped++; continue; }
                if (ch == NotifyChannel.WhatsApp) { log.LogInformation("Lead SLA: reps have no phone number, WhatsApp skipped for deal {Id}", d.Id); skipped++; continue; }
                var to = d.AssignedToUser!.Email;
                var ok = await SendAndLogAsync(LeadSla, d.Id, ch, to, $"Lead needs attention: {d.Title}",
                    $"Hi {d.AssignedToUser.FullName},\n\nThe deal \"{d.Title}\" ({d.Contact?.FullName}) has been in New for more than 24 working hours without contact. Please follow up.", ct);
                if (ok) sent++; else skipped++;
            }
        return new JobResult(due.Count, sent, skipped);
    }

    /// <summary>Daily 09:00. Unpaid / Partially Paid invoices 1+ day past due: max 3 per channel, 3 calendar days apart.</summary>
    public async Task<JobResult> CheckOverdueInvoicesAsync(CancellationToken ct = default)
    {
        var channels = await EnabledAsync(ct);
        if (channels.Count == 0) return new JobResult(0, 0, 0);
        var now = clock.GetUtcNow().UtcDateTime;
        var company = (await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct))?.CompanyName ?? "Our company";

        var invoices = await db.Invoices.AsNoTracking().Include(i => i.Contact)
            .Where(i => (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.PartiallyPaid)
                        && i.DueDate != null && i.DueDate.Value.Date < now.Date)
            .ToListAsync(ct);
        var ids = invoices.Select(i => i.Id).ToList();
        var logs = (await db.ReminderLogs.AsNoTracking().Where(l => l.EntityType == InvoiceOverdue && ids.Contains(l.EntityId))
            .Select(l => new { l.EntityId, l.Channel, l.SentAt }).ToListAsync(ct))
            .GroupBy(l => (l.EntityId, l.Channel)).ToDictionary(g => g.Key, g => (Count: g.Count(), Last: g.Max(x => x.SentAt)));

        int sent = 0, skipped = 0;
        foreach (var inv in invoices)
            foreach (var ch in channels)
            {
                if (logs.TryGetValue((inv.Id, Chan(ch)), out var h)
                    && (h.Count >= MaxInvoiceReminders || h.Last.Date > now.Date.AddDays(-InvoiceGapDays)))
                { skipped++; continue; }

                var to = ch == NotifyChannel.Email ? inv.Contact?.Email : inv.Contact?.Phone;
                if (string.IsNullOrWhiteSpace(to)) { log.LogInformation("Overdue invoice {Id}: no {Ch} address, skipped", inv.Id, ch); skipped++; continue; }

                var balance = inv.Total - inv.AmountPaid;
                var ok = await SendAndLogAsync(InvoiceOverdue, inv.Id, ch, to.Trim(), $"Invoice {inv.InvoiceNumber} is overdue",
                    $"Dear {inv.Contact?.FullName},\n\nInvoice {inv.InvoiceNumber} from {company} was due on {inv.DueDate:yyyy-MM-dd}. " +
                    $"The balance of {balance:0.00} {inv.CurrencyCode} is still open. Please arrange payment.", ct);
                if (ok) sent++; else skipped++;
            }
        return new JobResult(invoices.Count, sent, skipped);
    }
}
