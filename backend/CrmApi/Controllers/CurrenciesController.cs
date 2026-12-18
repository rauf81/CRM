using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-2.6: manual exchange-rate table, Admin managed. No delete: invoices keep their own locked rate, so a
/// currency is deactivated instead. The base (company) currency is always rate 1 and active.</summary>
[ApiController]
[Route("api/currencies")]
public class CurrenciesController(AppDbContext db, AuditService audit) : ControllerBase
{
    private async Task<string> BaseAsync() =>
        await db.CompanySettings.Select(s => s.Currency).FirstOrDefaultAsync() ?? "USD";

    private static CurrencyDto ToDto(Currency c, string baseCode) =>
        new(c.Code, c.Symbol, c.ExchangeRateToBase, c.IsActive, c.Code == baseCode);

    [HttpGet, Authorize(Roles = Roles.AdminOrSalesRep)]
    public async Task<List<CurrencyDto>> GetAll()
    {
        var b = await BaseAsync();
        var q = db.Currencies.AsNoTracking().AsQueryable();
        if (!User.IsAdmin()) q = q.Where(c => c.IsActive);           // reps only need the usable ones
        return (await q.ToListAsync()).OrderByDescending(c => c.Code == b).ThenBy(c => c.Code)
            .Select(c => ToDto(c, b)).ToList();
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CurrencyDto>> Create(CreateCurrencyRequest r)
    {
        var code = r.Code.Trim().ToUpperInvariant();
        if (Math.Round(r.ExchangeRateToBase, 6) != r.ExchangeRateToBase)
            return BadRequest(new { message = "The rate can have at most 6 decimal places." });
        if (await db.Currencies.AnyAsync(c => c.Code == code))
            return Conflict(new { message = $"{code} already exists." });

        var c = new Currency { Code = code, Symbol = r.Symbol.Trim(), ExchangeRateToBase = r.ExchangeRateToBase };
        db.Currencies.Add(c);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { message = $"{code} already exists." }); }
        await audit.LogAsync("CurrencyCreated", "Currency", null, $"code={code} rate={c.ExchangeRateToBase}",
            metadata: new { after = new { c.Code, c.Symbol, c.ExchangeRateToBase, c.IsActive } });
        return ToDto(c, await BaseAsync());
    }

    [HttpPut("{code}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CurrencyDto>> Update(string code, UpdateCurrencyRequest r)
    {
        code = code.Trim().ToUpperInvariant();
        var c = await db.Currencies.FirstOrDefaultAsync(x => x.Code == code);
        if (c is null) return NotFound();
        var b = await BaseAsync();
        if (code == b && (r.ExchangeRateToBase != 1m || !r.IsActive))
            return BadRequest(new { message = "The base currency always has rate 1 and stays active." });
        if (Math.Round(r.ExchangeRateToBase, 6) != r.ExchangeRateToBase)
            return BadRequest(new { message = "The rate can have at most 6 decimal places." });

        var before = new { c.Symbol, c.ExchangeRateToBase, c.IsActive };
        c.Symbol = r.Symbol.Trim(); c.ExchangeRateToBase = r.ExchangeRateToBase; c.IsActive = r.IsActive;
        await db.SaveChangesAsync();
        await audit.LogAsync("CurrencyUpdated", "Currency", null, $"code={code} rate={c.ExchangeRateToBase}",
            metadata: new { code, before, after = new { c.Symbol, c.ExchangeRateToBase, c.IsActive } });
        return ToDto(c, b);
    }
}
