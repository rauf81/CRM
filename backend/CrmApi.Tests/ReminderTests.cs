using CrmApi.Models;
using CrmApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CrmApi.Tests;

/// <summary>A clock the tests can move.</summary>
public sealed class TestClock(DateTime utcNow) : TimeProvider
{
    public DateTime Now { get; set; } = utcNow;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
}

public sealed class FakeNotifier : INotificationService
{
    public record Call(NotifyChannel Channel, string To, string Subject);
    public List<Call> Calls { get; } = new();
    public string Status { get; set; } = "DRY_RUN";
    public bool IsLive => Status != "DRY_RUN";
    public Task<NotifyResult> SendAsync(NotifyChannel channel, string to, string subject, string body, CancellationToken ct = default)
    {
        Calls.Add(new Call(channel, to, subject));
        return Task.FromResult(new NotifyResult(Status));
    }
}

/// <summary>US-2.3 / US-2.4 and 00-safety-rules §2: reminders are idempotent. 2026-12-18 is a Friday.</summary>
[Collection(ApiCollection.Name)]
public class ReminderJobTests(ApiFixture fx) : ApiTestBase(fx)
{
    private static readonly DateTime Fri9 = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    private readonly FakeNotifier _notify = new();

    private async Task EnableAsync(bool email, bool whatsApp) =>
        await Fx.WithDb(async db =>
        {
            await db.CompanySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.EnableEmailReminders, email).SetProperty(x => x.EnableWhatsAppReminders, whatsApp));
            return 0;
        });

    private async Task<T> RunAsync<T>(TestClock clock, Func<ReminderJobs, Task<T>> job)
    {
        using var scope = Fx.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmApi.Data.AppDbContext>();
        return await job(new ReminderJobs(db, _notify, clock, NullLogger<ReminderJobs>.Instance));
    }

    private Task<JobResult> LeadAsync(TestClock c) => RunAsync(c, j => j.CheckLeadSlaAsync());
    private Task<JobResult> InvoicesAsync(TestClock c) => RunAsync(c, j => j.CheckOverdueInvoicesAsync());
    private Task<List<ReminderLog>> LogsAsync() => Fx.WithDb(db => db.ReminderLogs.AsNoTracking().OrderBy(l => l.Id).ToListAsync());

    private async Task<Deal> OldNewDealAsync(DateTime createdAt, int owner = 0, DateTime? contactLast = null, int stage = ReminderJobs.NewStageId)
    {
        var o = owner == 0 ? Fx.Rep1Id : owner;
        var contact = await Fx.AddContactAsync(o, createdAt: createdAt.AddDays(-1), lastContacted: contactLast);
        return await Fx.AddDealAsync(contact, o, stage, createdAt);
    }

    // ---------------------------------------------------------------- lead SLA

    [Fact]
    public async Task A_lead_alert_goes_to_the_assigned_rep_once_per_deal_and_channel()
    {
        await EnableAsync(true, false);
        var deal = await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc));   // Wednesday
        var clock = new TestClock(Fri9.AddHours(3));

        var first = await LeadAsync(clock);
        Assert.Equal(new JobResult(1, 1, 0), first);
        var call = Assert.Single(_notify.Calls);
        Assert.Equal((NotifyChannel.Email, "rep1@test.local"), (call.Channel, call.To));

        Assert.Equal(0, (await LeadAsync(clock)).Sent);
        clock.Now = clock.Now.AddDays(10);                                  // even much later: never again
        Assert.Equal(0, (await LeadAsync(clock)).Sent);

        var log = Assert.Single(await LogsAsync());
        Assert.Equal(("LEAD_SLA", deal.Id, "EMAIL", "DRY_RUN"), (log.EntityType, log.EntityId, log.Channel, log.Status));
        Assert.Single(_notify.Calls);
    }

    [Fact]
    public async Task No_alert_before_24_working_hours()
    {
        await EnableAsync(true, false);
        await OldNewDealAsync(Fri9.AddHours(-10));
        Assert.Equal(0, (await LeadAsync(new TestClock(Fri9))).Sent);
        Assert.Empty(_notify.Calls);
    }

    [Fact]
    public async Task Weekend_hours_do_not_count_towards_the_24_hours()
    {
        await EnableAsync(true, false);
        await OldNewDealAsync(new DateTime(2026, 12, 18, 20, 0, 0, DateTimeKind.Utc));   // Friday 20:00 → 4 working hours that day

        var monday = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);               // 64 hours of wall-clock, 16 working
        Assert.Equal(0, (await LeadAsync(new TestClock(monday))).Sent);
        Assert.Equal(0, (await LeadAsync(new TestClock(monday.AddHours(8)))).Sent);        // Monday 20:00 = exactly 24, not more than 24
        Assert.Equal(1, (await LeadAsync(new TestClock(monday.AddHours(9)))).Sent);        // Monday 21:00 = 25 working hours
    }

    [Fact]
    public async Task A_lead_contacted_since_the_deal_was_created_is_skipped()
    {
        await EnableAsync(true, false);
        var created = new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc);
        await OldNewDealAsync(created, contactLast: created.AddHours(2));
        Assert.Equal(0, (await LeadAsync(new TestClock(Fri9))).Sent);
    }

    [Fact]
    public async Task Only_deals_still_in_the_New_stage_are_alerted()
    {
        await EnableAsync(true, false);
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc), stage: 2);
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc), stage: 4);
        Assert.Equal(0, (await LeadAsync(new TestClock(Fri9))).Checked);
    }

    [Fact]
    public async Task An_inactive_rep_gets_no_alert()
    {
        await EnableAsync(true, false);
        var rep = await Fx.WithDb(async db =>
        {
            var u = new User { FullName = "Gone Rep", Email = "gone@test.local", Role = UserRole.SalesRep, PasswordHash = "x", IsActive = false };
            db.Users.Add(u); await db.SaveChangesAsync(); return u;
        });
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc), owner: rep.Id);
        Assert.Equal(0, (await LeadAsync(new TestClock(Fri9))).Checked);
    }

    [Fact]
    public async Task Reps_get_email_only_because_they_have_no_phone_number()
    {
        await EnableAsync(true, true);
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc));
        await LeadAsync(new TestClock(Fri9));
        Assert.All(_notify.Calls, c => Assert.Equal(NotifyChannel.Email, c.Channel));
        Assert.All(await LogsAsync(), l => Assert.Equal("EMAIL", l.Channel));
    }

    [Fact]
    public async Task With_both_channels_disabled_nothing_is_sent_or_logged()
    {
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc));
        var d = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id, email: "c@example.com"), Fx.Rep1Id);
        await Fx.AddInvoiceAsync(deal, InvoiceStatus.Unpaid, 100m, d);

        var clock = new TestClock(Fri9);
        Assert.Equal(new JobResult(0, 0, 0), await LeadAsync(clock));
        Assert.Equal(new JobResult(0, 0, 0), await InvoicesAsync(clock));
        Assert.Empty(_notify.Calls);
        Assert.Empty(await LogsAsync());
    }

    // ---------------------------------------------------------------- overdue invoices

    private async Task<Invoice> OverdueInvoiceAsync(DateTime due, InvoiceStatus status = InvoiceStatus.Unpaid, string? email = "client@example.com",
        string? phone = "+1 555 0100", decimal paid = 0m)
    {
        var contact = await Fx.AddContactAsync(Fx.Rep1Id, name: "Client Co", email: email, phone: phone);
        var deal = await Fx.AddDealAsync(contact, Fx.Rep1Id, stageId: 3);
        return await Fx.AddInvoiceAsync(deal, status, 100m, due, paid);
    }

    [Fact]
    public async Task Invoice_reminders_follow_the_3_day_gap_and_stop_after_three()
    {
        await EnableAsync(true, false);
        var inv = await OverdueInvoiceAsync(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        var clock = new TestClock(Fri9);                                    // Dec 18

        Assert.Equal(1, (await InvoicesAsync(clock)).Sent);                 // 1st
        Assert.Equal(0, (await InvoicesAsync(clock)).Sent);                 // same day
        clock.Now = Fri9.AddDays(2);  Assert.Equal(0, (await InvoicesAsync(clock)).Sent);   // Dec 20: inside the gap
        clock.Now = Fri9.AddDays(3);  Assert.Equal(1, (await InvoicesAsync(clock)).Sent);   // Dec 21: 2nd
        clock.Now = Fri9.AddDays(5);  Assert.Equal(0, (await InvoicesAsync(clock)).Sent);
        clock.Now = Fri9.AddDays(6);  Assert.Equal(1, (await InvoicesAsync(clock)).Sent);   // Dec 24: 3rd
        clock.Now = Fri9.AddDays(9);  Assert.Equal(0, (await InvoicesAsync(clock)).Sent);   // never a 4th
        clock.Now = Fri9.AddDays(60); Assert.Equal(0, (await InvoicesAsync(clock)).Sent);

        var logs = await LogsAsync();
        Assert.Equal(3, logs.Count);
        Assert.All(logs, l => Assert.Equal(("INVOICE_OVERDUE", inv.Id, "EMAIL", "client@example.com"), (l.EntityType, l.EntityId, l.Channel, l.Recipient)));
        Assert.Equal(3, _notify.Calls.Count);
    }

    [Fact]
    public async Task Email_and_WhatsApp_are_counted_separately_and_go_to_the_clients_email_and_phone()
    {
        await EnableAsync(true, true);
        await OverdueInvoiceAsync(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        var clock = new TestClock(Fri9);

        Assert.Equal(2, (await InvoicesAsync(clock)).Sent);
        var logs = await LogsAsync();
        Assert.Contains(logs, l => l.Channel == "EMAIL" && l.Recipient == "client@example.com");
        Assert.Contains(logs, l => l.Channel == "WHATSAPP" && l.Recipient == "+1 555 0100");

        for (var i = 1; i <= 3; i++) { clock.Now = Fri9.AddDays(3 * i); await InvoicesAsync(clock); }
        Assert.Equal(6, (await LogsAsync()).Count);                           // 3 per channel, no more
    }

    [Fact]
    public async Task Only_unpaid_and_partially_paid_overdue_invoices_are_reminded()
    {
        await EnableAsync(true, false);
        var past = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var unpaid = await OverdueInvoiceAsync(past);
        var partial = await OverdueInvoiceAsync(past, InvoiceStatus.PartiallyPaid, paid: 40m);
        await OverdueInvoiceAsync(past, InvoiceStatus.Paid, paid: 100m);
        await OverdueInvoiceAsync(past, InvoiceStatus.Void);
        await OverdueInvoiceAsync(new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));    // due today: not overdue yet
        await OverdueInvoiceAsync(new DateTime(2027, 1, 30, 0, 0, 0, DateTimeKind.Utc));     // due later
        var noDue = await Fx.AddInvoiceAsync(await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id, email: "n@example.com"), Fx.Rep1Id), InvoiceStatus.Unpaid, 50m, null);

        var r = await InvoicesAsync(new TestClock(Fri9));
        Assert.Equal(2, r.Checked);
        Assert.Equal(["INVOICE_OVERDUE", "INVOICE_OVERDUE"], (await LogsAsync()).Select(l => l.EntityType));
        Assert.Equal([unpaid.Id, partial.Id], (await LogsAsync()).Select(l => l.EntityId).Order());
        Assert.DoesNotContain(await LogsAsync(), l => l.EntityId == noDue.Id);
    }

    [Fact]
    public async Task One_day_past_the_due_date_is_overdue_but_the_due_day_itself_is_not()
    {
        await EnableAsync(true, false);
        await OverdueInvoiceAsync(new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(0, (await InvoicesAsync(new TestClock(new DateTime(2026, 12, 17, 23, 0, 0, DateTimeKind.Utc)))).Sent);
        Assert.Equal(1, (await InvoicesAsync(new TestClock(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc)))).Sent);
    }

    [Fact]
    public async Task A_client_without_the_needed_address_is_skipped_and_nothing_is_logged()
    {
        await EnableAsync(true, true);
        await OverdueInvoiceAsync(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc), email: null, phone: null);
        var r = await InvoicesAsync(new TestClock(Fri9));
        Assert.Equal(0, r.Sent);
        Assert.Empty(await LogsAsync());
        Assert.Empty(_notify.Calls);
    }

    [Fact]
    public async Task A_paid_invoice_stops_further_reminders()
    {
        await EnableAsync(true, false);
        var inv = await OverdueInvoiceAsync(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        var clock = new TestClock(Fri9);
        await InvoicesAsync(clock);
        await Fx.WithDb(async db => { await db.Invoices.Where(i => i.Id == inv.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Paid)); return 0; });
        clock.Now = Fri9.AddDays(3);
        Assert.Equal(0, (await InvoicesAsync(clock)).Checked);
        Assert.Single(await LogsAsync());
    }

    // ---------------------------------------------------------------- failures and dry runs

    [Fact]
    public async Task A_failed_attempt_still_counts_so_a_broken_setup_cannot_spam()
    {
        await EnableAsync(true, false);
        await OldNewDealAsync(new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc));
        _notify.Status = "FAILED";
        var clock = new TestClock(Fri9);

        var first = await LeadAsync(clock);
        Assert.Equal(0, first.Sent);                                         // a failure is not a send
        Assert.Equal("FAILED", Assert.Single(await LogsAsync()).Status);

        _notify.Status = "SENT";
        await LeadAsync(clock);
        Assert.Single(_notify.Calls);                                        // not retried
        Assert.Single(await LogsAsync());
    }

    [Fact]
    public async Task Dry_run_results_are_logged_and_count_like_real_sends()
    {
        await EnableAsync(true, false);
        await OverdueInvoiceAsync(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        _notify.Status = "DRY_RUN";
        var clock = new TestClock(Fri9);
        await InvoicesAsync(clock);
        Assert.Equal("DRY_RUN", Assert.Single(await LogsAsync()).Status);
        Assert.Equal(0, (await InvoicesAsync(clock)).Sent);
    }

    [Fact]
    public async Task The_database_allows_one_lead_alert_per_deal_and_channel_but_repeated_invoice_reminders()
    {
        Task Add(string type, string channel) => Fx.WithDb(async db =>
        {
            db.ReminderLogs.Add(new ReminderLog { EntityType = type, EntityId = 77, Channel = channel, Recipient = "r", Status = "SENT" });
            await db.SaveChangesAsync(); return 0;
        });

        await Add("LEAD_SLA", "EMAIL");
        await Assert.ThrowsAsync<DbUpdateException>(() => Add("LEAD_SLA", "EMAIL"));
        await Add("LEAD_SLA", "WHATSAPP");
        await Add("INVOICE_OVERDUE", "EMAIL");
        await Add("INVOICE_OVERDUE", "EMAIL");
    }
}

/// <summary>00-safety-rules §2: dry-run unless ENABLE_LIVE_NOTIFICATIONS is explicitly "true"; secrets only from configuration.</summary>
public class NotificationServiceTests
{
    private sealed class CountingProvider : IWhatsAppProvider
    {
        public int Calls;
        public Task SendAsync(string toPhone, string body, CancellationToken ct) { Calls++; return Task.CompletedTask; }
    }

    private static NotificationService Make(Dictionary<string, string?> settings, IWhatsAppProvider? wa = null) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), NullLogger<NotificationService>.Instance, wa);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("false")]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("on")]
    public async Task Anything_but_true_is_a_dry_run_that_never_reaches_a_provider(string? flag)
    {
        var wa = new CountingProvider();
        var svc = Make(new() { ["ENABLE_LIVE_NOTIFICATIONS"] = flag, ["SMTP_HOST"] = "smtp.invalid", ["SMTP_FROM"] = "a@b.c" }, wa);

        Assert.False(svc.IsLive);
        Assert.Equal("DRY_RUN", (await svc.SendAsync(NotifyChannel.Email, "x@example.com", "s", "b")).Status);
        Assert.Equal("DRY_RUN", (await svc.SendAsync(NotifyChannel.WhatsApp, "+15550100", "s", "b")).Status);
        Assert.Equal(0, wa.Calls);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    public void Live_mode_needs_the_flag_to_be_true(string flag) =>
        Assert.True(Make(new() { ["ENABLE_LIVE_NOTIFICATIONS"] = flag }).IsLive);

    [Fact]
    public async Task Live_email_without_smtp_settings_fails_without_any_network_call()
    {
        var r = await Make(new() { ["ENABLE_LIVE_NOTIFICATIONS"] = "true" }).SendAsync(NotifyChannel.Email, "x@example.com", "s", "b");
        Assert.Equal("FAILED", r.Status);
        Assert.Contains("SMTP", r.Detail);
    }

    [Fact]
    public async Task Live_whatsapp_without_a_provider_fails()
    {
        var r = await Make(new() { ["ENABLE_LIVE_NOTIFICATIONS"] = "true" }).SendAsync(NotifyChannel.WhatsApp, "+15550100", "s", "b");
        Assert.Equal("FAILED", r.Status);
    }

    [Fact]
    public async Task Live_whatsapp_uses_the_registered_provider()
    {
        var wa = new CountingProvider();
        var r = await Make(new() { ["ENABLE_LIVE_NOTIFICATIONS"] = "true" }, wa).SendAsync(NotifyChannel.WhatsApp, "+15550100", "s", "b");
        Assert.Equal("SENT", r.Status);
        Assert.Equal(1, wa.Calls);
    }
}
