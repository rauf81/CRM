using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-05: deals across fixed stages; Lost requires a reason (D-05). Reps see own deals (D-02).</summary>
[ApiController]
[Route("api/deals")]
[Authorize(Roles = Roles.AdminOrSalesRep)]
public class DealsController(AppDbContext db) : ControllerBase
{
    private IQueryable<Deal> Scoped()
    {
        var q = db.Deals.Include(d => d.Contact).Include(d => d.AssignedToUser).Include(d => d.PipelineStage).AsQueryable();
        return User.IsAdmin() ? q : q.Where(d => d.AssignedToUserId == User.Id());
    }

    /// <summary>Phase 1 enum column kept in step for the 5 default stages only (rollback safety); nothing reads it.</summary>
    private static DealStage Legacy(int stageId, DealStage fallback) => Enum.IsDefined((DealStage)stageId) ? (DealStage)stageId : fallback;

    internal static DealDto ToDto(Deal d) => new(
        d.Id, d.Title, d.Value, d.PipelineStage?.Name ?? d.Stage.ToString(), d.StageId ?? (int)d.Stage, d.LossReason,
        d.ContactId, d.Contact?.FullName ?? "", d.AssignedToUserId, d.AssignedToUser?.FullName ?? "",
        d.CreatedAt, d.UpdatedAt);

    [HttpGet]
    public async Task<ActionResult<List<DealDto>>> GetAll()
    {
        var list = await Scoped().AsNoTracking().OrderByDescending(d => d.UpdatedAt).ToListAsync();
        return list.Select(ToDto).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DealDto>> Get(int id)
    {
        var d = await Scoped().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return d is null ? NotFound() : ToDto(d);
    }

    [HttpPost]
    public async Task<ActionResult<DealDto>> Create(CreateDealRequest r)
    {
        // The contact must be visible to the caller; the deal inherits the contact's owner.
        var contactQ = db.Contacts.AsQueryable();
        if (!User.IsAdmin()) contactQ = contactQ.Where(c => c.AssignedToUserId == User.Id());
        var contact = await contactQ.FirstOrDefaultAsync(c => c.Id == r.ContactId);
        if (contact is null) return BadRequest(new { message = "Contact not found." });

        // A new deal starts in the first non-locked stage of the pipeline.
        var first = await db.PipelineStages.Where(s => !s.IsSystemLocked).OrderBy(s => s.OrderIndex).FirstAsync();
        var d = new Deal
        {
            Title = r.Title.Trim(), Value = r.Value, ContactId = contact.Id,
            AssignedToUserId = contact.AssignedToUserId, Stage = Legacy(first.Id, DealStage.New), StageId = first.Id
        };
        db.Deals.Add(d);
        await db.SaveChangesAsync();

        var created = await Scoped().AsNoTracking().FirstAsync(x => x.Id == d.Id);
        return CreatedAtAction(nameof(Get), new { id = d.Id }, ToDto(created));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DealDto>> Update(int id, UpdateDealRequest r)
    {
        var d = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return NotFound();
        d.Title = r.Title.Trim();
        d.Value = r.Value;
        d.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ToDto(d);
    }

    /// <summary>Move a deal to any of the 5 fixed stages. D-05: Lost is rejected without a reason.</summary>
    [HttpPost("{id:int}/stage")]
    public async Task<ActionResult<DealDto>> MoveStage(int id, MoveDealRequest r)
    {
        var stage = await db.PipelineStages.FirstOrDefaultAsync(s => s.Id == r.StageId);
        if (stage is null) return BadRequest(new { message = "Invalid stage." });

        var d = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return NotFound();

        if (stage.IsSystemLocked && stage.Name == "Lost")
        {
            if (string.IsNullOrWhiteSpace(r.LossReason))
                return BadRequest(new { message = "A loss reason is required when marking a deal as Lost." });
            d.LossReason = r.LossReason.Trim();
        }
        else
        {
            d.LossReason = null;
        }

        d.StageId = stage.Id;
        d.PipelineStage = stage;
        d.Stage = Legacy(stage.Id, d.Stage);
        d.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ToDto(d);
    }
}
