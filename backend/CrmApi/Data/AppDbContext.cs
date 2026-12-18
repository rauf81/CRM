using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<ActivityNote> ActivityNotes => Set<ActivityNote>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();

    // Phase 2 safety rule: audit logs are append-only, even for Admins.
    private void GuardAuditLogs()
    {
        if (ChangeTracker.Entries<AuditLog>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit logs are append-only.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { GuardAuditLogs(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    { GuardAuditLogs(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<CompanySettings>(e =>
        {
            e.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.DefaultTaxRate).HasPrecision(5, 2);
        });

        b.Entity<Contact>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasOne(x => x.AssignedToUser).WithMany()
                .HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Deal>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.Stage).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.LossReason).HasMaxLength(500);
            e.HasOne(x => x.PipelineStage).WithMany()
                .HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contact).WithMany(c => c.Deals)
                .HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedToUser).WithMany()
                .HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ActivityNote>(e =>
        {
            e.Property(x => x.Note).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Contact).WithMany(c => c.ActivityNotes)
                .HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Deal).WithMany()
                .HasForeignKey(x => x.DealId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Author).WithMany()
                .HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Invoice>(e =>
        {
            e.HasIndex(x => x.InvoiceNumber).IsUnique();
            e.Property(x => x.InvoiceNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.TaxRate).HasPrecision(5, 2);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.PaymentMethod).HasMaxLength(50);
            e.Property(x => x.VoidReason).HasMaxLength(500);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(x => x.LockedExchangeRate).HasPrecision(12, 6);
            e.Property(x => x.AmountPaid).HasPrecision(12, 2);
            e.HasOne(x => x.Deal).WithMany()
                .HasForeignKey(x => x.DealId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contact).WithMany()
                .HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedBy).WithMany()
                .HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
            e.Property(x => x.Action).HasMaxLength(50).IsRequired();
            e.Property(x => x.Entity).HasMaxLength(50);
            e.Property(x => x.Details).HasMaxLength(2000);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.Property(x => x.MetadataJson);   // nvarchar(max)
        });

        b.Entity<PipelineStage>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.HasData(   // ids match the Phase 1 DealStage enum values (D-01)
                new PipelineStage { Id = 1, Name = "New", OrderIndex = 1, CreatedAt = new DateTime(2026, 12, 18) },
                new PipelineStage { Id = 2, Name = "Contacted", OrderIndex = 2, CreatedAt = new DateTime(2026, 12, 18) },
                new PipelineStage { Id = 3, Name = "Proposal Sent", OrderIndex = 3, CreatedAt = new DateTime(2026, 12, 18) },
                new PipelineStage { Id = 4, Name = "Won", OrderIndex = 4, IsSystemLocked = true, CreatedAt = new DateTime(2026, 12, 18) },
                new PipelineStage { Id = 5, Name = "Lost", OrderIndex = 5, IsSystemLocked = true, CreatedAt = new DateTime(2026, 12, 18) });
        });

        b.Entity<Payment>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0"));
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Method).HasMaxLength(50);
            e.Property(x => x.ReferenceNote).HasMaxLength(500);
            e.HasOne(x => x.Invoice).WithMany(i => i.Payments)
                .HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RecordedBy).WithMany()
                .HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Currency>(e =>
        {
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(3);
            e.Property(x => x.Symbol).HasMaxLength(5).IsRequired();
            e.Property(x => x.ExchangeRateToBase).HasPrecision(12, 6);
        });

        b.Entity<ReminderLog>(e =>
        {
            e.HasIndex(x => new { x.EntityType, x.EntityId });   // idempotency look-ups
            // A lead SLA alert may exist once per deal and channel, even if two instances race.
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.Channel }).IsUnique().HasFilter("[EntityType] = 'LEAD_SLA'");
            e.Property(x => x.EntityType).HasMaxLength(20).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(10).IsRequired();
            e.Property(x => x.Recipient).HasMaxLength(256).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
        });

        b.Entity<InvoiceItem>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Invoice).WithMany(i => i.Items)
                .HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
