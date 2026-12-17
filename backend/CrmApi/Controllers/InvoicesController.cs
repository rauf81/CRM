using CrmApi.Auth;
using System.Text.Json;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-06 (itemized + tax, D-04), US-07 (mark Paid, locks), US-08 (Admin void, D-03).</summary>
[ApiController]
[Route("api/invoices")]
[Authorize(Roles = Roles.AdminOrSalesRep)]
public class InvoicesController(AppDbContext db, AuditService audit) : ControllerBase
{
    private IQueryable<Invoice> Scoped()
    {
        var q = db.Invoices
            .Include(i => i.Items).Include(i => i.Deal).Include(i => i.Contact).Include(i => i.CreatedBy)
            .AsQueryable();
        // D-02: reps only see invoices for deals assigned to them.
        return User.IsAdmin() ? q : q.Where(i => i.Deal!.AssignedToUserId == User.Id());
    }

    private async Task<string> CurrencyAsync() =>
        await db.CompanySettings.Select(s => s.Currency).FirstOrDefaultAsync() ?? "USD";

    private static InvoiceDto ToDto(Invoice i, string currency) => new(
        i.Id, i.InvoiceNumber, i.Status.ToString(), i.DealId, i.Deal?.Title ?? "",
        i.ContactId, i.Contact?.FullName ?? "", i.CreatedBy?.FullName ?? "",
        i.TaxRate, i.Subtotal, i.TaxAmount, i.Total, currency,
        i.IssueDate, i.DueDate, i.PaidDate, i.PaymentMethod, i.VoidReason,
        i.Status != InvoiceStatus.Unpaid,
        i.Items.Select(x => new InvoiceItemDto(x.Id, x.Description, x.Quantity, x.UnitPrice, x.IsTaxExempt,
            Math.Round(x.Quantity * x.UnitPrice, 2))).ToList());

    /// <summary>D-04: tax applies to non-exempt items at the rate snapshot.</summary>
    private static void Recalculate(Invoice inv)
    {
        inv.Subtotal = Math.Round(inv.Items.Sum(i => i.Quantity * i.UnitPrice), 2);
        var taxable = inv.Items.Where(i => !i.IsTaxExempt).Sum(i => i.Quantity * i.UnitPrice);
        inv.TaxAmount = Math.Round(taxable * inv.TaxRate / 100m, 2);
        inv.Total = inv.Subtotal + inv.TaxAmount;
    }

    [HttpGet]
    public async Task<ActionResult<List<InvoiceDto>>> GetAll()
    {
        var cur = await CurrencyAsync();
        var list = await Scoped().AsNoTracking().OrderByDescending(i => i.IssueDate).ThenByDescending(i => i.Id).ToListAsync();
        return list.Select(i => ToDto(i, cur)).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceDto>> Get(int id)
    {
        var i = await Scoped().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return i is null ? NotFound() : ToDto(i, await CurrencyAsync());
    }

    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> Create(SaveInvoiceRequest r)
    {
        var dealQ = db.Deals.AsQueryable();
        if (!User.IsAdmin()) dealQ = dealQ.Where(d => d.AssignedToUserId == User.Id());
        var deal = await dealQ.FirstOrDefaultAsync(d => d.Id == r.DealId);
        if (deal is null) return BadRequest(new { message = "Deal not found." });

        var settings = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync();

        // Sequential number; the unique index guards against a race and SEC-15: a collision is retried, not a 500.
        Invoice inv;
        for (var attempt = 1; ; attempt++)
        {
            var last = await db.Invoices.OrderByDescending(i => i.Id).Select(i => i.InvoiceNumber).FirstOrDefaultAsync();
            var next = last is not null && int.TryParse(last.Replace("INV-", ""), out var n) ? n + 1 : 1;

            inv = new Invoice
            {
                InvoiceNumber = $"INV-{next:D4}",
                DealId = deal.Id,
                ContactId = deal.ContactId,
                CreatedByUserId = User.Id(),
                TaxRate = settings?.DefaultTaxRate ?? 0,   // D-04 default pulled automatically
                DueDate = r.DueDate,
                Items = r.Items.Select(x => new InvoiceItem
                {
                    Description = x.Description.Trim(), Quantity = x.Quantity, UnitPrice = x.UnitPrice, IsTaxExempt = x.IsTaxExempt
                }).ToList()
            };
            Recalculate(inv);
            db.Invoices.Add(inv);
            try { await db.SaveChangesAsync(); break; }
            catch (DbUpdateException) when (attempt < 3) { db.ChangeTracker.Clear(); }
        }
        await audit.LogAsync("InvoiceCreated", "Invoice", inv.Id, $"number={inv.InvoiceNumber} total={inv.Total}");

        var created = await Scoped().AsNoTracking().FirstAsync(x => x.Id == inv.Id);
        return CreatedAtAction(nameof(Get), new { id = inv.Id }, ToDto(created, await CurrencyAsync()));
    }

    /// <summary>Unpaid: anyone with access. Paid: Admin only ("void or adjust", D-03). Void: never.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<InvoiceDto>> Update(int id, SaveInvoiceRequest r)
    {
        var inv = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (inv is null) return NotFound();

        if (inv.Status == InvoiceStatus.Void)
            return Conflict(new { message = "A void invoice cannot be edited." });
        if (inv.Status == InvoiceStatus.Paid && !User.IsAdmin())
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "This invoice is Paid and locked. Only an Admin can adjust it." });

        var before = $"status={inv.Status} subtotal={inv.Subtotal} tax={inv.TaxAmount} total={inv.Total} items={inv.Items.Count} due={inv.DueDate:O}";
        inv.DueDate = r.DueDate;
        db.InvoiceItems.RemoveRange(inv.Items);
        inv.Items = r.Items.Select(x => new InvoiceItem
        {
            Description = x.Description.Trim(), Quantity = x.Quantity, UnitPrice = x.UnitPrice, IsTaxExempt = x.IsTaxExempt
        }).ToList();
        Recalculate(inv);
        await db.SaveChangesAsync();
        await audit.LogAsync(inv.Status == InvoiceStatus.Paid ? "PaidInvoiceAdjusted" : "InvoiceUpdated", "Invoice", inv.Id,
            $"before[{before}] after[subtotal={inv.Subtotal} tax={inv.TaxAmount} total={inv.Total} items={inv.Items.Count} due={inv.DueDate:O}]");
        return ToDto(inv, await CurrencyAsync());
    }

    /// <summary>US-07: record payment date + method; invoice becomes locked.</summary>
    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<InvoiceDto>> MarkPaid(int id, MarkPaidRequest r)
    {
        var method = PaymentMethods.All.FirstOrDefault(m => m.Equals(r.PaymentMethod.Trim(), StringComparison.OrdinalIgnoreCase));
        if (method is null)
            return BadRequest(new { message = $"Payment method must be one of: {string.Join(", ", PaymentMethods.All)}." });

        var inv = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (inv is null) return NotFound();
        if (inv.Status != InvoiceStatus.Unpaid)
            return Conflict(new { message = $"Invoice is already {inv.Status}." });

        inv.Status = InvoiceStatus.Paid;
        inv.PaidDate = r.PaidDate ?? DateTime.UtcNow;
        inv.PaymentMethod = method;
        await db.SaveChangesAsync();
        await audit.LogAsync("InvoicePaid", "Invoice", inv.Id, $"method={method} total={inv.Total}");
        return ToDto(inv, await CurrencyAsync());
    }

    /// <summary>D-03 / US-08: only Admins can void.</summary>
    [HttpPost("{id:int}/void")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<InvoiceDto>> Void(int id, VoidInvoiceRequest r)
    {
        var inv = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (inv is null) return NotFound();
        if (inv.Status == InvoiceStatus.Void) return Conflict(new { message = "Invoice is already void." });

        inv.Status = InvoiceStatus.Void;
        inv.VoidReason = r.Reason.Trim();
        await db.SaveChangesAsync();
        await audit.LogAsync("InvoiceVoided", "Invoice", inv.Id, $"reason={inv.VoidReason}");
        return ToDto(inv, await CurrencyAsync());
    }
}
