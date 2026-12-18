namespace CrmApi.Services;

/// <summary>checkLeadSLA hourly (and once shortly after start-up, which is safe because it is idempotent);
/// checkOverdueInvoices daily at 09:00 server local time (REMINDER_DAILY_HOUR changes the hour). No catch-up for a missed 09:00.</summary>
public class ReminderWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<ReminderWorker> log) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stop) =>
        Task.WhenAll(Loop(stop, "checkLeadSLA", FirstHourly, _ => DateTime.Now.Date.AddHours(DateTime.Now.Hour + 1),
                          (j, ct) => j.CheckLeadSlaAsync(ct)),
                     Loop(stop, "checkOverdueInvoices", NextDaily, NextDaily,
                          (j, ct) => j.CheckOverdueInvoicesAsync(ct)));

    private DateTime NextDaily(DateTime _)
    {
        var hour = int.TryParse(config["REMINDER_DAILY_HOUR"], out var h) && h is >= 0 and <= 23 ? h : 9;
        var next = DateTime.Now.Date.AddHours(hour);
        return next > DateTime.Now ? next : next.AddDays(1);
    }

    private static DateTime FirstHourly(DateTime _) => DateTime.Now.AddMinutes(1);

    private async Task Loop(CancellationToken stop, string name, Func<DateTime, DateTime> first, Func<DateTime, DateTime> next,
                            Func<ReminderJobs, CancellationToken, Task<JobResult>> run)
    {
        var at = first(DateTime.Now);
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(at - DateTime.Now > TimeSpan.Zero ? at - DateTime.Now : TimeSpan.Zero, stop); }
            catch (OperationCanceledException) { return; }
            try
            {
                using var scope = scopes.CreateScope();
                var r = await run(scope.ServiceProvider.GetRequiredService<ReminderJobs>(), stop);
                log.LogInformation("{Job}: checked {Checked}, sent {Sent}, skipped {Skipped}", name, r.Checked, r.Sent, r.Skipped);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError("{Job} failed: {Type}", name, ex.GetType().Name);   // the loop keeps going
            }
            at = next(DateTime.Now);
        }
    }
}
