using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using CrmApi.Services;
using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-03 (own records only, D-02) and US-04 (overdue flag, D-01).</summary>
[ApiController]
[Route("api/contacts")]
[Authorize(Roles = Roles.AdminOrSalesRep)]
public class ContactsController(AppDbContext db, AuditService audit) : ControllerBase
{
    private IQueryable<Contact> Scoped()
    {
        var q = db.Contacts.Include(c => c.AssignedToUser).AsQueryable();
        return User.IsAdmin() ? q : q.Where(c => c.AssignedToUserId == User.Id());
    }

    internal static ContactDto ToDto(Contact c, DateTime now) => new(
        c.Id, c.FullName, c.Email, c.Phone, c.CompanyName,
        c.AssignedToUserId, c.AssignedToUser?.FullName ?? "",
        c.CreatedAt, c.LastContactedAt, Rules.IsOverdue(c.CreatedAt, c.LastContactedAt, now));

    [HttpGet]
    public async Task<ActionResult<List<ContactDto>>> GetAll()
    {
        var now = DateTime.UtcNow;
        var list = await Scoped().AsNoTracking().OrderByDescending(c => c.CreatedAt).ToListAsync();
        return list.Select(c => ToDto(c, now)).ToList();
    }

    /// <summary>Paged list with search, so the Leads screen stays fast with thousands of contacts. Same scope rules as GetAll.</summary>
    [HttpGet("paged")]
    public async Task<ActionResult<ContactPageDto>> GetPaged([FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] string? search = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);
        var q = Scoped().AsNoTracking();
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            if (term.Length > 100) term = term[..100];
            q = q.Where(c => c.FullName.Contains(term) || (c.Email != null && c.Email.Contains(term))
                             || (c.Phone != null && c.Phone.Contains(term)) || (c.CompanyName != null && c.CompanyName.Contains(term)));
        }
        var total = await q.CountAsync();
        var rows = await q.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var now = DateTime.UtcNow;
        return new ContactPageDto(rows.Select(c => ToDto(c, now)).ToList(), total, page, pageSize);
    }

    // ---- US-2.1: bulk CSV import (00-safety-rules §1, D-04) ----

    private static readonly string[] CsvTypes = ["text/csv", "application/vnd.ms-excel"];

    [HttpGet("csv-template")]
    public IActionResult CsvTemplate() =>
        File(Encoding.UTF8.GetBytes("full_name,email,phone,company_name\r\nJane Doe,jane@example.com,+1 555 0100,Example Ltd\r\n"),
            "text/csv", "contacts-template.csv");

    private static string NormPhone(string? p) => new((p ?? "").Where(char.IsDigit).ToArray());
    private static string NormEmail(string? e) => (e ?? "").Trim().ToLowerInvariant();

    [HttpPost("import"), RequestSizeLimit(CsvTools.MaxBytes + 4096)]
    public async Task<ActionResult<ImportResultDto>> Import(IFormFile? file)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "Choose a CSV file to upload." });
        if (file.Length > CsvTools.MaxBytes) return BadRequest(new { message = "The file is larger than 2 MB." });
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Only .csv files are accepted." });
        var type = (file.ContentType ?? "").Split(';')[0].Trim();
        if (!CsvTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { message = "Only CSV files (text/csv) are accepted." });

        string text;
        using (var reader = new StreamReader(file.OpenReadStream(), new UTF8Encoding(false), true)) text = await reader.ReadToEndAsync();
        var rows = CsvTools.Parse(text);
        if (rows.Count == 0) return BadRequest(new { message = "The file is empty." });

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string n) => header.IndexOf(n);
        int cName = Col("full_name"), cEmail = Col("email"), cPhone = Col("phone"), cCompany = Col("company_name");
        if (cName < 0) return BadRequest(new { message = "The header row must contain a full_name column. Download the template." });
        var data = rows.Skip(1).ToList();
        if (data.Count > CsvTools.MaxRows)
            return BadRequest(new { message = $"The file has {data.Count} rows; the limit is {CsvTools.MaxRows}." });
        string Get(string[] r, int c) => c >= 0 && c < r.Length ? r[c].Trim() : "";

        // Existing contacts (everyone's, so a duplicate is caught even if another rep owns it). Accepted rows join the sets too.
        var existing = await db.Contacts.AsNoTracking().Select(c => new { c.Email, c.Phone }).ToListAsync();
        var emails = existing.Select(c => NormEmail(c.Email)).Where(e => e.Length > 0).ToHashSet();
        var phones = existing.Select(c => NormPhone(c.Phone)).Where(p => p.Length > 0).ToHashSet();
        var email = new EmailAddressAttribute();
        var ownerId = User.Id();

        int imported = 0;
        var errors = new StringBuilder("row,full_name,email,phone,company_name,reason\r\n");
        void Skip(int rowNo, string n, string e, string p, string co, string reason) =>
            errors.Append(CsvTools.Line(rowNo, n, e, p, co, reason));

        for (var i = 0; i < data.Count; i++)
        {
            var rowNo = i + 2;                          // spreadsheet row number (header is row 1)
            var r = data[i];
            string n = Get(r, cName), e = Get(r, cEmail), p = Get(r, cPhone), co = Get(r, cCompany);

            string? bad = null;
            if (n.Length == 0) bad = "full_name is required";
            else if (n.Length > 150) bad = "full_name is longer than 150 characters";
            else if (e.Length > 256 || (e.Length > 0 && !email.IsValid(e))) bad = "email is not valid";
            else if (p.Length > 30) bad = "phone is longer than 30 characters";
            else if (co.Length > 200) bad = "company_name is longer than 200 characters";
            else if (e.Length > 0 && emails.Contains(NormEmail(e))) bad = "Duplicate email";
            else if (NormPhone(p).Length > 0 && phones.Contains(NormPhone(p))) bad = "Duplicate phone";
            if (bad is not null) { Skip(rowNo, n, e, p, co, bad); continue; }

            var c = new Contact
            {
                FullName = CsvTools.Sanitize(n), Email = e.Length > 0 ? e : null,
                Phone = p.Length > 0 ? CsvTools.SanitizePhone(p) : null,
                CompanyName = co.Length > 0 ? CsvTools.Sanitize(co) : null, AssignedToUserId = ownerId
            };
            try
            {
                db.Contacts.Add(c);
                await db.SaveChangesAsync();
                imported++;
                if (e.Length > 0) emails.Add(NormEmail(e));
                if (NormPhone(p).Length > 0) phones.Add(NormPhone(p));
            }
            catch (DbUpdateException)
            {
                db.Entry(c).State = EntityState.Detached;     // one bad row never stops the rest
                Skip(rowNo, n, e, p, co, "Could not be saved");
            }
        }

        var skipped = data.Count - imported;
        await audit.LogAsync("ContactsImported", "Contact", null, $"imported={imported} skipped={skipped}",
            metadata: new { imported, skipped, rows = data.Count });
        return new ImportResultDto(imported, skipped, skipped > 0 ? errors.ToString() : null);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ContactDto>> Get(int id)
    {
        var c = await Scoped().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return c is null ? NotFound() : ToDto(c, DateTime.UtcNow);
    }

    // NOTE: Q6 (can reps create their own leads?) is still unclear. Until answered, reps create
    // leads assigned to themselves; only Admins may assign a lead to another user.
    [HttpPost]
    public async Task<ActionResult<ContactDto>> Create(SaveContactRequest r)
    {
        var ownerId = User.IsAdmin() && r.AssignedToUserId is int a ? a : User.Id();
        if (!await db.Users.AnyAsync(u => u.Id == ownerId && u.IsActive))
            return BadRequest(new { message = "Assigned user does not exist." });

        var c = new Contact
        {
            FullName = r.FullName.Trim(), Email = r.Email?.Trim(), Phone = r.Phone?.Trim(),
            CompanyName = r.CompanyName?.Trim(), AssignedToUserId = ownerId
        };
        db.Contacts.Add(c);
        await db.SaveChangesAsync();
        await db.Entry(c).Reference(x => x.AssignedToUser).LoadAsync();
        return CreatedAtAction(nameof(Get), new { id = c.Id }, ToDto(c, DateTime.UtcNow));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ContactDto>> Update(int id, SaveContactRequest r)
    {
        var c = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();

        c.FullName = r.FullName.Trim();
        c.Email = r.Email?.Trim();
        c.Phone = r.Phone?.Trim();
        c.CompanyName = r.CompanyName?.Trim();
        if (User.IsAdmin() && r.AssignedToUserId is int newOwner && newOwner != c.AssignedToUserId)
        {
            if (!await db.Users.AnyAsync(u => u.Id == newOwner && u.IsActive))
                return BadRequest(new { message = "Assigned user does not exist." });
            c.AssignedToUserId = newOwner;
        }
        await db.SaveChangesAsync();
        await db.Entry(c).Reference(x => x.AssignedToUser).LoadAsync();
        return ToDto(c, DateTime.UtcNow);
    }

    [HttpGet("{id:int}/activities")]
    public async Task<ActionResult<List<ActivityNoteDto>>> Activities(int id)
    {
        if (!await Scoped().AnyAsync(c => c.Id == id)) return NotFound();
        return await db.ActivityNotes.AsNoTracking()
            .Where(n => n.ContactId == id)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new ActivityNoteDto(n.Id, n.ContactId, n.DealId, n.Author!.FullName, n.Note, n.CreatedAt))
            .ToListAsync();
    }

    /// <summary>US-04: logging a contact activity clears the overdue flag.</summary>
    [HttpPost("{id:int}/activities")]
    public async Task<ActionResult<ActivityNoteDto>> LogActivity(int id, CreateActivityRequest r)
    {
        var c = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (r.DealId is int dealId && !await db.Deals.AnyAsync(d => d.Id == dealId && d.ContactId == id))
            return BadRequest(new { message = "Deal does not belong to this contact." });

        var author = await db.Users.FindAsync(User.Id());
        var note = new ActivityNote { ContactId = id, DealId = r.DealId, AuthorUserId = User.Id(), Note = r.Note.Trim() };
        db.ActivityNotes.Add(note);
        c.LastContactedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return new ActivityNoteDto(note.Id, id, note.DealId, author?.FullName ?? "", note.Note, note.CreatedAt);
    }
}
