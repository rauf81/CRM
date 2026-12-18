using CrmApi.Auth;
using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Data;

/// <summary>Creates the schema (if missing) and seeds demo data once, on an empty database.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.MigrateAsync();

        if (await db.Users.AnyAsync()) return; // already seeded

        // --- Users ---
        var admin = new User { FullName = "System Admin", Email = "admin@crm.com", Role = UserRole.Admin, PasswordHash = PasswordHasher.Hash("Admin@123") };
        var rep1 = new User { FullName = "Sales Rep One", Email = "rep1@crm.com", Role = UserRole.SalesRep, PasswordHash = PasswordHasher.Hash("Rep@123") };
        var rep2 = new User { FullName = "Sales Rep Two", Email = "rep2@crm.com", Role = UserRole.SalesRep, PasswordHash = PasswordHasher.Hash("Rep@123") };
        db.Users.AddRange(admin, rep1, rep2);

        // --- Company settings (single row) ---
        var settings = new CompanySettings
        {
            CompanyName = "Acme Trading Co.",
            Currency = "USD",
            DefaultTaxRate = 10m,
            Address = "100 Main Street, Springfield"
        };
        db.CompanySettings.Add(settings);

        var now = DateTime.UtcNow;

        // --- Contacts (some uncontacted > 24h to exercise the overdue flag, D-01) ---
        var c1 = new Contact { FullName = "Alice Johnson", Email = "alice@northwind.example", Phone = "+1-555-0101", CompanyName = "Northwind Ltd", AssignedToUser = rep1, CreatedAt = now.AddDays(-5), LastContactedAt = now.AddDays(-1) };
        var c2 = new Contact { FullName = "Bob Martinez", Email = "bob@contoso.example", Phone = "+1-555-0102", CompanyName = "Contoso", AssignedToUser = rep1, CreatedAt = now.AddDays(-3), LastContactedAt = null };
        var c3 = new Contact { FullName = "Carol Nguyen", Email = "carol@fabrikam.example", Phone = "+1-555-0103", CompanyName = "Fabrikam", AssignedToUser = rep2, CreatedAt = now.AddDays(-10), LastContactedAt = now.AddDays(-2) };
        var c4 = new Contact { FullName = "David Smith", Email = "david@globex.example", Phone = "+1-555-0104", CompanyName = "Globex", AssignedToUser = rep2, CreatedAt = now.AddHours(-2), LastContactedAt = null };
        db.Contacts.AddRange(c1, c2, c3, c4);

        // --- Deals (cover all 5 stages; Lost has a reason, D-05) ---
        var d1 = new Deal { Title = "Northwind – Annual Support", Value = 12000m, Stage = DealStage.Won, Contact = c1, AssignedToUser = rep1, CreatedAt = now.AddDays(-5), UpdatedAt = now.AddDays(-1) };
        var d2 = new Deal { Title = "Contoso – Website Revamp", Value = 8500m, Stage = DealStage.New, Contact = c2, AssignedToUser = rep1, CreatedAt = now.AddDays(-3), UpdatedAt = now.AddDays(-3) };
        var d3 = new Deal { Title = "Fabrikam – CRM Rollout", Value = 20000m, Stage = DealStage.ProposalSent, Contact = c3, AssignedToUser = rep2, CreatedAt = now.AddDays(-10), UpdatedAt = now.AddDays(-2) };
        var d4 = new Deal { Title = "Globex – Pilot Project", Value = 4000m, Stage = DealStage.Contacted, Contact = c4, AssignedToUser = rep2, CreatedAt = now.AddHours(-2), UpdatedAt = now.AddHours(-1) };
        var d5 = new Deal { Title = "Fabrikam – Training Package", Value = 3000m, Stage = DealStage.Lost, LossReason = "Budget cut this quarter", Contact = c3, AssignedToUser = rep2, CreatedAt = now.AddDays(-9), UpdatedAt = now.AddDays(-4) };
        foreach (var d in new[] { d1, d2, d3, d4, d5 }) d.StageId = (int)d.Stage;   // Phase 2 stage_id (matches seeded pipeline_stages)
        db.Deals.AddRange(d1, d2, d3, d4, d5);

        // --- Activity notes ---
        db.ActivityNotes.AddRange(
            new ActivityNote { Contact = c1, Deal = d1, Author = rep1, Note = "Intro call completed; client agreed to annual plan.", CreatedAt = now.AddDays(-4) },
            new ActivityNote { Contact = c3, Deal = d3, Author = rep2, Note = "Sent proposal v1 by email.", CreatedAt = now.AddDays(-2) },
            new ActivityNote { Contact = c4, Deal = d4, Author = rep2, Note = "Left voicemail, will retry tomorrow.", CreatedAt = now.AddHours(-1) });

        // --- Invoices (totals follow D-04: tax applies to non-exempt items only) ---
        var inv1 = BuildInvoice("INV-0001", d1, c1, rep1, settings.DefaultTaxRate, InvoiceStatus.Paid, now.AddDays(-2), now.AddDays(12),
            new InvoiceItem { Description = "Annual support plan", Quantity = 1, UnitPrice = 10000m },
            new InvoiceItem { Description = "Onboarding (tax-exempt)", Quantity = 1, UnitPrice = 2000m, IsTaxExempt = true });
        inv1.PaidDate = now.AddDays(-1);
        inv1.PaymentMethod = "Bank Transfer";

        var inv2 = BuildInvoice("INV-0002", d3, c3, rep2, settings.DefaultTaxRate, InvoiceStatus.Unpaid, now.AddDays(-1), now.AddDays(13),
            new InvoiceItem { Description = "CRM licence (10 seats)", Quantity = 10, UnitPrice = 1500m },
            new InvoiceItem { Description = "Setup fee", Quantity = 1, UnitPrice = 5000m });

        // Phase 2: base currency at rate 1; the Paid invoice is fully paid
        inv1.CurrencyCode = inv2.CurrencyCode = settings.Currency;
        inv1.AmountPaid = inv1.Total;
        if (!await db.Currencies.AnyAsync(c => c.Code == settings.Currency))
            db.Currencies.Add(new Currency { Code = settings.Currency, Symbol = settings.Currency, ExchangeRateToBase = 1m });
        db.Invoices.AddRange(inv1, inv2);

        await db.SaveChangesAsync();
    }

    private static Invoice BuildInvoice(string number, Deal deal, Contact contact, User creator, decimal taxRate,
        InvoiceStatus status, DateTime issued, DateTime due, params InvoiceItem[] items)
    {
        var subtotal = items.Sum(i => i.Quantity * i.UnitPrice);
        var taxable = items.Where(i => !i.IsTaxExempt).Sum(i => i.Quantity * i.UnitPrice);
        var tax = Math.Round(taxable * taxRate / 100m, 2);

        return new Invoice
        {
            InvoiceNumber = number,
            Deal = deal,
            Contact = contact,
            CreatedBy = creator,
            Status = status,
            TaxRate = taxRate,
            Subtotal = subtotal,
            TaxAmount = tax,
            Total = subtotal + tax,
            IssueDate = issued,
            DueDate = due,
            Items = items.ToList()
        };
    }
}
