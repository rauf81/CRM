using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-02: company profile, currency and default tax rate (D-04).</summary>
[ApiController]
[Route("api/settings")]
public class SettingsController(AppDbContext db, AuditService audit) : ControllerBase
{
    // Readable by any signed-in user (invoice builder needs the defaults).
    [HttpGet, Authorize]
    public async Task<ActionResult<CompanySettingsDto>> Get()
    {
        var s = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync();
        return s is null
            ? new CompanySettingsDto("", null, "USD", 0, null)
            : new CompanySettingsDto(s.CompanyName, s.LogoUrl, s.Currency, s.DefaultTaxRate, s.Address);
    }

    [HttpPut, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CompanySettingsDto>> Update(UpdateCompanySettingsRequest r)
    {
        // SEC-14: only absolute https URLs are accepted for the logo.
        var logo = r.LogoUrl?.Trim();
        if (!string.IsNullOrEmpty(logo) &&
            (logo.Length > 500 || !Uri.TryCreate(logo, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            return BadRequest(new { message = "Logo URL must be an https:// address (max 500 characters)." });

        var s = await db.CompanySettings.FirstOrDefaultAsync();
        if (s is null) { s = new CompanySettings(); db.CompanySettings.Add(s); }
        var before = new { s.CompanyName, s.LogoUrl, s.Currency, s.DefaultTaxRate, s.Address };
        var newCurrency = r.Currency.Trim().ToUpperInvariant();
        if (s.Id != 0 && newCurrency != s.Currency && await db.Invoices.AnyAsync())
            return Conflict(new { message = "The base currency can't be changed once invoices exist: every exchange rate is relative to it." });

        s.CompanyName = r.CompanyName.Trim();
        s.LogoUrl = string.IsNullOrEmpty(logo) ? null : logo;
        s.Currency = newCurrency;
        var baseRow = await db.Currencies.FirstOrDefaultAsync(c => c.Code == newCurrency);   // base is always rate 1
        if (baseRow is null) db.Currencies.Add(new Currency { Code = newCurrency, Symbol = newCurrency, ExchangeRateToBase = 1m });
        else { baseRow.ExchangeRateToBase = 1m; baseRow.IsActive = true; }
        s.DefaultTaxRate = r.DefaultTaxRate;
        s.Address = r.Address?.Trim();
        await db.SaveChangesAsync();
        await audit.LogAsync("SettingsUpdated", "CompanySettings", s.Id, $"currency={s.Currency} taxRate={s.DefaultTaxRate}",
            metadata: new { before, after = new { s.CompanyName, s.LogoUrl, s.Currency, s.DefaultTaxRate, s.Address } });

        return new CompanySettingsDto(s.CompanyName, s.LogoUrl, s.Currency, s.DefaultTaxRate, s.Address);
    }
}
