using CrmApi.Auth;
using System.Text.Json;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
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
            .Include(i => i.Payments).ThenInclude(p => p.RecordedBy)
            .AsQueryable();
        // D-02: reps only see invoices for deals assigned to them.
        return User.IsAdmin() ? q : q.Where(i => i.Deal!.AssignedToUserId == User.Id());
    }

    private async Task<string> BaseCurrencyAsync() =>
        await db.CompanySettings.Select(s => s.Currency).FirstOrDefaultAsync() ?? "USD";

    private static InvoiceDto ToDto(Invoice i, string baseCurrency) => new(
        i.Id, i.InvoiceNumber, i.Status.ToString(), i.DealId, i.Deal?.Title ?? "",
        i.ContactId, i.Contact?.FullName ?? "", i.CreatedBy?.FullName ?? "",
        i.TaxRate, i.Subtotal, i.TaxAmount, i.Total, i.CurrencyCode,
        i.IssueDate, i.DueDate, i.PaidDate, i.PaymentMethod, i.VoidReason,
        i.Status != InvoiceStatus.Unpaid,
        i.Items.Select(x => new InvoiceItemDto(x.Id, x.Description, x.Quantity, x.UnitPrice, x.IsTaxExempt,
            Math.Round(x.Quantity * x.UnitPrice, 2))).ToList(),
        i.AmountPaid, i.Status == InvoiceStatus.Void ? 0m : i.Total - i.AmountPaid, i.LockedExchangeRate, baseCurrency,
        i.Payments.OrderBy(p => p.PaymentDate).ThenBy(p => p.Id)
            .Select(p => new PaymentDto(p.Id, p.Amount, p.PaymentDate, p.Method, p.ReferenceNote, p.RecordedBy?.FullName ?? "", p.CreatedAt)).ToList());

    /// <summary>D-03: status follows the payments ledger (Unpaid -> Partially Paid -> Paid). Void is never changed here.</summary>
    private static void ApplyPaymentStatus(Invoice inv)
    {
        if (inv.Status == InvoiceStatus.Void) return;
        inv.AmountPaid = inv.Payments.Sum(p => p.Amount);
        if (inv.AmountPaid <= 0)
        { if (!(inv.Total == 0 && inv.Status == InvoiceStatus.Paid)) inv.Status = InvoiceStatus.Unpaid; }
        else inv.Status = inv.AmountPaid >= inv.Total ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        if (inv.Status != InvoiceStatus.Paid) { inv.PaidDate = null; inv.PaymentMethod = null; }
    }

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
        var cur = await BaseCurrencyAsync();
        var list = await Scoped().AsNoTracking().OrderByDescending(i => i.IssueDate).ThenByDescending(i => i.Id).ToListAsync();
        return list.Select(i => ToDto(i, cur)).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceDto>> Get(int id)
    {
        var i = await Scoped().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return i is null ? NotFound() : ToDto(i, await BaseCurrencyAsync());
    }

    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> Create(SaveInvoiceRequest r)
    {
        var dealQ = db.Deals.AsQueryable();
        if (!User.IsAdmin()) dealQ = dealQ.Where(d => d.AssignedToUserId == User.Id());
        var deal = await dealQ.FirstOrDefaultAsync(d => d.Id == r.DealId);
        if (deal is null) return BadRequest(new { message = "Deal not found." });

        var settings = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync();

        var baseCur = await BaseCurrencyAsync();
        var code = string.IsNullOrWhiteSpace(r.CurrencyCode) ? baseCur : r.CurrencyCode.Trim().ToUpperInvariant();
        var currency = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code && c.IsActive);
        if (currency is null)
            return BadRequest(new { message = $"Currency {code} is not available. Ask an Admin to add or activate it." });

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
                CurrencyCode = currency.Code, LockedExchangeRate = currency.ExchangeRateToBase,   // D-02: rate locked at creation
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
        await audit.LogAsync("InvoiceCreated", "Invoice", inv.Id, $"number={inv.InvoiceNumber} total={inv.Total} {inv.CurrencyCode}@{inv.LockedExchangeRate}");

        var created = await Scoped().AsNoTracking().FirstAsync(x => x.Id == inv.Id);
        return CreatedAtAction(nameof(Get), new { id = inv.Id }, ToDto(created, await BaseCurrencyAsync()));
    }

    /// <summary>Unpaid: anyone with access. Paid: Admin only ("void or adjust", D-03). Void: never.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<InvoiceDto>> Update(int id, SaveInvoiceRequest r)
    {
        var inv = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (inv is null) return NotFound();

        if (inv.Status == InvoiceStatus.Void)
            return Conflict(new { message = "A void invoice cannot be edited." });
        if (!string.IsNullOrWhiteSpace(r.CurrencyCode) && !r.CurrencyCode.Trim().Equals(inv.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "The currency and exchange rate are locked once an invoice is created." });
        var hadPayments = inv.Status is InvoiceStatus.Paid or InvoiceStatus.PartiallyPaid;
        if (hadPayments && !User.IsAdmin())
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "This invoice has payments and is locked. Only an Admin can adjust it." });

        var before = $"status={inv.Status} subtotal={inv.Subtotal} tax={inv.TaxAmount} total={inv.Total} items={inv.Items.Count} due={inv.DueDate:O}";
        inv.DueDate = r.DueDate;
        db.InvoiceItems.RemoveRange(inv.Items);
        inv.Items = r.Items.Select(x => new InvoiceItem
        {
            Description = x.Description.Trim(), Quantity = x.Quantity, UnitPrice = x.UnitPrice, IsTaxExempt = x.IsTaxExempt
        }).ToList();
        Recalculate(inv);
        if (inv.Total < inv.AmountPaid)
            return Conflict(new { message = $"The total cannot be less than the {inv.AmountPaid:0.00} already paid." });
        ApplyPaymentStatus(inv);
        await db.SaveChangesAsync();
        await audit.LogAsync(hadPayments ? "PaidInvoiceAdjusted" : "InvoiceUpdated", "Invoice", inv.Id,
            $"before[{before}] after[subtotal={inv.Subtotal} tax={inv.TaxAmount} total={inv.Total} items={inv.Items.Count} due={inv.DueDate:O}]");
        return ToDto(inv, await BaseCurrencyAsync());
    }

    /// <summary>Phase 2 (D-03, US-2.5): one installment. Rejects overpayment; status follows the ledger.</summary>
    [HttpPost("{id:int}/payments")]
    public Task<ActionResult<InvoiceDto>> AddPayment(int id, RecordPaymentRequest r)
        => RecordPaymentAsync(id, r.Amount, r.PaymentDate, r.Method, r.ReferenceNote, "PaymentRecorded");

    /// <summary>US-07 (kept): pays the remaining balance in one go.</summary>
    [HttpPost("{id:int}/pay")]
    public Task<ActionResult<InvoiceDto>> MarkPaid(int id, MarkPaidRequest r)
        => RecordPaymentAsync(id, null, r.PaidDate, r.PaymentMethod, null, "InvoicePaid");

    private async Task<ActionResult<InvoiceDto>> RecordPaymentAsync(
        int id, decimal? amount, DateTime? date, string methodInput, string? note, string action)
    {
        var method = PaymentMethods.All.FirstOrDefault(m => m.Equals(methodInput.Trim(), StringComparison.OrdinalIgnoreCase));
        if (method is null)
            return BadRequest(new { message = $"Payment method must be one of: {string.Join(", ", PaymentMethods.All)}." });
        if (amount is not null && Math.Round(amount.Value, 2) != amount.Value)
            return BadRequest(new { message = "The amount can have at most 2 decimal places." });

        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        try
        {
            var inv = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
            if (inv is null) return NotFound();
            if (inv.Status is InvoiceStatus.Paid or InvoiceStatus.Void)
                return Conflict(new { message = $"Invoice is already {inv.Status}." });

            var paidSoFar = inv.Payments.Sum(p => p.Amount);
            var balance = inv.Total - paidSoFar;
            var pay = amount ?? balance;                       // /pay records the remaining balance
            if (pay > balance)
                return BadRequest(new { message = $"The payment of {pay:0.00} is more than the balance due of {balance:0.00}." });

            var beforeStatus = inv.Status;
            var when = date ?? DateTime.UtcNow;
            if (pay > 0)
                inv.Payments.Add(new Payment
                {
                    Amount = pay, PaymentDate = when, Method = method, ReferenceNote = note?.Trim(), RecordedByUserId = User.Id()
                });
            else inv.Status = InvoiceStatus.Paid;              // zero-total invoice: nothing to collect
            ApplyPaymentStatus(inv);
            if (inv.Status == InvoiceStatus.Paid) { inv.PaidDate = when; inv.PaymentMethod = method; }
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            await audit.LogAsync(action, "Invoice", id, $"number={inv.InvoiceNumber} amount={pay:0.00} {inv.CurrencyCode} method={method}",
                metadata: new
                {
                    before = new { status = beforeStatus.ToString(), amountPaid = paidSoFar },
                    after = new { status = inv.Status.ToString(), amountPaid = inv.AmountPaid },
                    payment = new { amount = pay, method, date = when, note }
                });
            var fresh = await Scoped().AsNoTracking().FirstAsync(x => x.Id == id);
            return ToDto(fresh, await BaseCurrencyAsync());
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            return Conflict(new { message = "The invoice changed at the same time. Please reload and try again." });
        }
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
        return ToDto(inv, await BaseCurrencyAsync());
    }
}
