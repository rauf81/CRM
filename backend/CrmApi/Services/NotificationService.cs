using System.Net;
using System.Net.Mail;

namespace CrmApi.Services;

public enum NotifyChannel { Email, WhatsApp }

/// <summary>Status is SENT | DRY_RUN | FAILED.</summary>
public record NotifyResult(string Status, string? Detail = null);

/// <summary>CLAUDE.md: every email and WhatsApp message goes through this service.</summary>
public interface INotificationService
{
    /// <summary>True only when ENABLE_LIVE_NOTIFICATIONS is exactly "true"; anything else is a dry run.</summary>
    bool IsLive { get; }
    Task<NotifyResult> SendAsync(NotifyChannel channel, string to, string subject, string body, CancellationToken ct = default);
}

/// <summary>Seam for a WhatsApp provider (Q1 is undecided). No implementation is registered yet.</summary>
public interface IWhatsAppProvider
{
    Task SendAsync(string toPhone, string body, CancellationToken ct);
}

public class NotificationService(IConfiguration config, ILogger<NotificationService> log, IWhatsAppProvider? whatsApp = null)
    : INotificationService
{
    public bool IsLive => string.Equals(config["ENABLE_LIVE_NOTIFICATIONS"], "true", StringComparison.OrdinalIgnoreCase);

    private static string OneLine(string s) => s.Replace("\r", " ").Replace("\n", " ").Trim();

    public async Task<NotifyResult> SendAsync(NotifyChannel channel, string to, string subject, string body, CancellationToken ct = default)
    {
        to = OneLine(to); subject = OneLine(subject);
        if (!IsLive)
        {
            log.LogInformation("[DRY RUN] {Channel} to {To}: {Subject} | {Body}", channel, to, subject, OneLine(body));
            return new NotifyResult("DRY_RUN");
        }

        try
        {
            if (channel == NotifyChannel.Email) return await SendEmailAsync(to, subject, body, ct);
            if (whatsApp is null) return new NotifyResult("FAILED", "No WhatsApp provider configured.");
            await whatsApp.SendAsync(to, body, ct);
            return new NotifyResult("SENT");
        }
        catch (Exception ex)
        {
            log.LogWarning("{Channel} send failed: {Type}", channel, ex.GetType().Name);   // no message text: it may contain addresses
            return new NotifyResult("FAILED", ex.GetType().Name);
        }
    }

    private async Task<NotifyResult> SendEmailAsync(string to, string subject, string body, CancellationToken ct)
    {
        // Secrets live only in environment variables (00-safety-rules §2).
        var host = config["SMTP_HOST"]; var from = config["SMTP_FROM"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            return new NotifyResult("FAILED", "SMTP is not configured.");
        var port = int.TryParse(config["SMTP_PORT"], out var p) ? p : 587;

        using var client = new SmtpClient(host, port) { EnableSsl = true };
        if (!string.IsNullOrEmpty(config["SMTP_USER"]))
            client.Credentials = new NetworkCredential(config["SMTP_USER"], config["SMTP_PASSWORD"]);
        using var msg = new MailMessage(new MailAddress(from), new MailAddress(to)) { Subject = subject, Body = body };
        await client.SendMailAsync(msg, ct);
        return new NotifyResult("SENT");
    }
}
