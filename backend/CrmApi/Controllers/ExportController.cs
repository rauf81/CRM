using System.Text;
using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-2.2: Admin-only CSV export of Contacts, Deals and Invoices. Every text cell is formula-sanitised.
/// There are no list filters in the UI yet, so each export covers every record.</summary>
[ApiController]
[Route("api/export")]
[Authorize(Roles = Roles.Admin)]
public class ExportController(AppDbContext db, AuditService audit) : ControllerBase
{
    [HttpGet("{resource}")]
    public async Task<IActionResult> Export(string resource)
    {
        var name = resource.Trim().ToLowerInvariant();
        var sb = new StringBuilder();
        int count;

        switch (name)
        {
            case "contacts":
            {
                var list = await db.Contacts.AsNoTracking().Include(c => c.AssignedToUser).OrderBy(c => c.Id).ToListAsync();
                sb.Append("full_name,email,phone,company_name,owner,created_at,last_contacted_at\r\n");
                foreach (var c in list)
                    sb.Append(string.Join(",", CsvTools.Cell(c.FullName), CsvTools.Cell(c.Email), CsvTools.PhoneCell(c.Phone),
                        CsvTools.Cell(c.CompanyName), CsvTools.Cell(c.AssignedToUser?.FullName),
                        CsvTools.Cell(c.CreatedAt), CsvTools.Cell(c.LastContactedAt))).Append("\r\n");
                count = list.Count;
                break;
            }
            case "deals":
            {
                var list = await db.Deals.AsNoTracking().Include(d => d.Contact).Include(d => d.PipelineStage)
                    .Include(d => d.AssignedToUser).OrderBy(d => d.Id).ToListAsync();
                sb.Append("title,contact,stage,value,owner,created_at,updated_at\r\n");
                foreach (var d in list)
                    sb.Append(CsvTools.Line(d.Title, d.Contact?.FullName, d.PipelineStage?.Name ?? d.Stage.ToString(), d.Value,
                        d.AssignedToUser?.FullName, d.CreatedAt, d.UpdatedAt));
                count = list.Count;
                break;
            }
            case "invoices":
            {
                var list = await db.Invoices.AsNoTracking().Include(i => i.Deal).Include(i => i.Contact)
                    .OrderBy(i => i.Id).ToListAsync();
                sb.Append("invoice_number,status,deal,contact,currency,subtotal,tax,total,amount_paid,balance_due,locked_exchange_rate,issue_date,due_date,paid_date\r\n");
                foreach (var i in list)
                    sb.Append(CsvTools.Line(i.InvoiceNumber, i.Status.ToString(), i.Deal?.Title, i.Contact?.FullName, i.CurrencyCode,
                        i.Subtotal, i.TaxAmount, i.Total, i.AmountPaid,
                        i.Status == Models.InvoiceStatus.Void ? 0m : i.Total - i.AmountPaid,
                        i.LockedExchangeRate, i.IssueDate, i.DueDate, i.PaidDate));
                count = list.Count;
                break;
            }
            default:
                return NotFound(new { message = "Unknown resource. Use contacts, deals or invoices." });
        }

        await audit.LogAsync("DataExported", "Export", null, $"resource={name} rows={count}",
            metadata: new { resource = name, rows = count });

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();   // BOM: Excel reads UTF-8
        return File(bytes, "text/csv; charset=utf-8", $"{name}-{DateTime.UtcNow:yyyy-MM-dd}.csv");
    }
}
