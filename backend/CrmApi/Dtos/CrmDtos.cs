using System.ComponentModel.DataAnnotations;
using CrmApi.Models;

namespace CrmApi.Dtos;

// ---- Company settings (US-02) ----
public record CompanySettingsDto(string CompanyName, string? LogoUrl, string Currency, decimal DefaultTaxRate, string? Address);

public record UpdateCompanySettingsRequest(
    [Required, StringLength(200)] string CompanyName,
    [StringLength(500)] string? LogoUrl,
    [Required, StringLength(3, MinimumLength = 3)] string Currency,
    [Range(0, 100)] decimal DefaultTaxRate,
    string? Address);

// ---- Contacts / leads (US-03, US-04) ----
public record ContactDto(
    int Id, string FullName, string? Email, string? Phone, string? CompanyName,
    int AssignedToUserId, string AssignedToName,
    DateTime CreatedAt, DateTime? LastContactedAt, bool IsOverdue);

public record SaveContactRequest(
    [Required, StringLength(150)] string FullName,
    [EmailAddress] string? Email,
    string? Phone,
    string? CompanyName,
    // Admin only; ignored for Sales Reps (they are always the owner).
    int? AssignedToUserId);

public record ContactPageDto(List<ContactDto> Items, int Total, int Page, int PageSize);

public record ImportResultDto(int Imported, int Skipped, string? ErrorsCsv);

public record ActivityNoteDto(int Id, int ContactId, int? DealId, string AuthorName, string Note, DateTime CreatedAt);

public record CreateActivityRequest([Required, StringLength(2000)] string Note, int? DealId);

// ---- Deals (US-05) ----
public record DealDto(
    int Id, string Title, decimal Value, string Stage, int StageId, string? LossReason,
    int ContactId, string ContactName, int AssignedToUserId, string AssignedToName,
    DateTime CreatedAt, DateTime UpdatedAt);

public record CreateDealRequest(
    [Required, StringLength(200)] string Title,
    [Range(0, 1_000_000_000)] decimal Value,
    int ContactId);

public record UpdateDealRequest(
    [Required, StringLength(200)] string Title,
    [Range(0, 1_000_000_000)] decimal Value);

// D-05: LossReason is required when Stage == Lost.
public record MoveDealRequest([Range(1, int.MaxValue)] int StageId, string? LossReason);

// ---- Pipeline stages (Phase 2, US-2.7) ----
public record PipelineStageDto(int Id, string Name, int OrderIndex, bool IsSystemLocked, int DealCount);
public record CreateStageRequest([Required, StringLength(50, MinimumLength = 1)] string Name);
public record RenameStageRequest([Required, StringLength(50, MinimumLength = 1)] string Name);
public record ReorderStagesRequest([Required] List<int> StageIds);

// ---- Invoices (US-06, US-07, US-08) ----
public record InvoiceItemDto(int Id, string Description, decimal Quantity, decimal UnitPrice, bool IsTaxExempt, decimal LineTotal);

public record InvoiceDto(
    int Id, string InvoiceNumber, string Status, int DealId, string DealTitle,
    int ContactId, string ContactName, string CreatedByName,
    decimal TaxRate, decimal Subtotal, decimal TaxAmount, decimal Total, string Currency,
    DateTime IssueDate, DateTime? DueDate, DateTime? PaidDate, string? PaymentMethod, string? VoidReason,
    bool IsLocked, List<InvoiceItemDto> Items,
    decimal AmountPaid, decimal BalanceDue, decimal LockedExchangeRate, string BaseCurrency, List<PaymentDto> Payments);

public record PaymentDto(int Id, decimal Amount, DateTime PaymentDate, string? Method, string? ReferenceNote, string RecordedByName, DateTime CreatedAt);

public record InvoiceItemRequest(
    [Required, StringLength(300)] string Description,
    [Range(0.01, 1_000_000)] decimal Quantity,
    [Range(0, 1_000_000_000)] decimal UnitPrice,
    bool IsTaxExempt);

public record SaveInvoiceRequest(
    int DealId,
    DateTime? DueDate,
    [Required, MinLength(1)] List<InvoiceItemRequest> Items,
    [StringLength(3, MinimumLength = 3)] string? CurrencyCode = null);   // create only; locked afterwards

public record RecordPaymentRequest(
    [Range(0.01, 9_999_999_999.99)] decimal Amount, DateTime? PaymentDate,
    [Required] string Method, [StringLength(500)] string? ReferenceNote);

// ---- Currencies (Phase 2, US-2.6) ----
public record CurrencyDto(string Code, string Symbol, decimal ExchangeRateToBase, bool IsActive, bool IsBase);
public record CreateCurrencyRequest(
    [Required, RegularExpression("^[A-Za-z]{3}$")] string Code,
    [Required, StringLength(5, MinimumLength = 1)] string Symbol,
    [Range(0.000001, 999999.999999)] decimal ExchangeRateToBase);
public record UpdateCurrencyRequest(
    [Required, StringLength(5, MinimumLength = 1)] string Symbol,
    [Range(0.000001, 999999.999999)] decimal ExchangeRateToBase, bool IsActive);

public record MarkPaidRequest(DateTime? PaidDate, [Required] string PaymentMethod);

public record VoidInvoiceRequest([Required, StringLength(500)] string Reason);

// ---- Dashboard (US-08, US-04) ----
public record DashboardDto(
    int TotalLeads, decimal ActiveDealsValue, decimal PaidRevenue, int UnpaidInvoices,
    List<ContactDto> OverdueLeads, List<DealDto> RecentDeals, decimal PendingBalance, string BaseCurrency);

public static class PaymentMethods
{
    // Q9 (payment method list) is still open; common defaults, case-insensitive match.
    public static readonly string[] All = ["Cash", "Bank Transfer", "Credit Card", "Cheque", "Other"];
}
