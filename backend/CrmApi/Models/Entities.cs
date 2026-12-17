namespace CrmApi.Models;

public enum UserRole
{
    Admin = 1,
    SalesRep = 2
}

// Fixed pipeline stages (01-portal-brief.md / US-05)
public enum DealStage
{
    New = 1,
    Contacted = 2,
    ProposalSent = 3,
    Won = 4,
    Lost = 5
}

public enum InvoiceStatus
{
    Unpaid = 1,
    Paid = 2,   // locked for Sales Reps (D-03)
    Void = 3    // Admin only (D-03 / US-08)
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // SEC-03: temporary lockout after repeated failed logins
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }
}

// Single-row table: company profile + defaults (US-02, D-04)
public class CompanySettings
{
    public int Id { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string Currency { get; set; } = "USD";
    // Percentage, e.g. 10 means 10%
    public decimal DefaultTaxRate { get; set; }
    public string? Address { get; set; }
}

public class Contact
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? CompanyName { get; set; }

    // D-02: reps only see records assigned to them.
    public int AssignedToUserId { get; set; }
    public User? AssignedToUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Null = lead never contacted; drives the red "overdue" flag (D-01 / US-04).
    public DateTime? LastContactedAt { get; set; }

    public List<Deal> Deals { get; set; } = new();
    public List<ActivityNote> ActivityNotes { get; set; } = new();
}

public class Deal
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public DealStage Stage { get; set; } = DealStage.New;
    // Required when Stage == Lost (D-05).
    public string? LossReason { get; set; }

    public int ContactId { get; set; }
    public Contact? Contact { get; set; }

    public int AssignedToUserId { get; set; }
    public User? AssignedToUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class ActivityNote
{
    public int Id { get; set; }
    public int ContactId { get; set; }
    public Contact? Contact { get; set; }
    public int? DealId { get; set; }
    public Deal? Deal { get; set; }
    public int AuthorUserId { get; set; }
    public User? Author { get; set; }
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Invoice
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;

    public int DealId { get; set; }
    public Deal? Deal { get; set; }
    public int ContactId { get; set; }
    public Contact? Contact { get; set; }
    public int CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Unpaid;

    // Tax rate snapshot taken from CompanySettings when the invoice is created (D-04).
    public decimal TaxRate { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }

    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public DateTime? DueDate { get; set; }

    // US-07
    public DateTime? PaidDate { get; set; }
    public string? PaymentMethod { get; set; }

    public string? VoidReason { get; set; }

    public List<InvoiceItem> Items { get; set; } = new();
}

public class InvoiceItem
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    // D-04: per-item tax-exempt toggle
    public bool IsTaxExempt { get; set; }
}

// SEC-10: who did what, when (security-relevant actions)
public class AuditLog
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Entity { get; set; }
    public int? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
}
