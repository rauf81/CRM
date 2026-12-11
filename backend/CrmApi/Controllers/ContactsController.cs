using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-03 (own records only, D-02) and US-04 (overdue flag, D-01).</summary>
[ApiController]
[Route("api/contacts")]
[Authorize(Roles = Roles.AdminOrSalesRep)]
public class ContactsController(AppDbContext db) : ControllerBase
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
