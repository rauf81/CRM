using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Dtos;
using CrmApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Controllers;

/// <summary>US-2.7: Admin-managed pipeline. Won and Lost are system-locked (D-05) and enforced here, not in the UI.</summary>
[ApiController]
[Route("api/pipeline-stages")]
public class PipelineStagesController(AppDbContext db, AuditService audit) : ControllerBase
{
    private const string LockedMsg = "Won and Lost are system stages and cannot be renamed, reordered or deleted.";

    [HttpGet, Authorize(Roles = Roles.AdminOrSalesRep)]
    public async Task<List<PipelineStageDto>> GetAll()
    {
        // Deal counts are Admin-only so reps don't see other reps' volumes.
        var counts = User.IsAdmin()
            ? await db.Deals.GroupBy(d => d.StageId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key ?? 0, x => x.N)
            : new Dictionary<int, int>();
        var stages = await db.PipelineStages.AsNoTracking().OrderBy(s => s.OrderIndex).ToListAsync();
        return stages.Select(s => new PipelineStageDto(s.Id, s.Name, s.OrderIndex, s.IsSystemLocked, counts.GetValueOrDefault(s.Id))).ToList();
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<PipelineStageDto>> Create(CreateStageRequest r)
    {
        var name = r.Name.Trim();
        if (name.Length == 0) return BadRequest(new { message = "Stage name is required." });
        if (await db.PipelineStages.AnyAsync(s => s.Name == name))
            return Conflict(new { message = "A stage with that name already exists." });

        var stages = await db.PipelineStages.OrderBy(s => s.OrderIndex).ToListAsync();
        var middleCount = stages.Count(s => !s.IsSystemLocked);
        var stage = new PipelineStage { Name = name, OrderIndex = middleCount + 1 };
        db.PipelineStages.Add(stage);
        var next = middleCount + 2;                       // Won / Lost stay at the bottom
        foreach (var l in stages.Where(s => s.IsSystemLocked)) l.OrderIndex = next++;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { message = "A stage with that name already exists." }); }

        await audit.LogAsync("PipelineStageCreated", "PipelineStage", stage.Id, $"name={name}",
            metadata: new { after = new { stage.Name, stage.OrderIndex } });
        return new PipelineStageDto(stage.Id, stage.Name, stage.OrderIndex, false, 0);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<PipelineStageDto>> Rename(int id, RenameStageRequest r)
    {
        var s = await db.PipelineStages.FirstOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        if (s.IsSystemLocked) return BadRequest(new { message = LockedMsg });
        var name = r.Name.Trim();
        if (name.Length == 0) return BadRequest(new { message = "Stage name is required." });
        if (await db.PipelineStages.AnyAsync(x => x.Id != id && x.Name == name))
            return Conflict(new { message = "A stage with that name already exists." });

        var old = s.Name;
        s.Name = name;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { message = "A stage with that name already exists." }); }
        await audit.LogAsync("PipelineStageRenamed", "PipelineStage", id,
            metadata: new { before = new { Name = old }, after = new { Name = name } });
        return new PipelineStageDto(s.Id, s.Name, s.OrderIndex, false, await db.Deals.CountAsync(d => d.StageId == id));
    }

    /// <summary>Body lists every non-locked stage id once, in the new order. Won / Lost always stay last.</summary>
    [HttpPut("order"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<List<PipelineStageDto>>> Reorder(ReorderStagesRequest r)
    {
        var stages = await db.PipelineStages.ToListAsync();
        var middle = stages.Where(s => !s.IsSystemLocked).Select(s => s.Id).ToHashSet();
        if (r.StageIds.Count != middle.Count || !middle.SetEquals(r.StageIds))
            return BadRequest(new { message = "Send every non-locked stage id exactly once. Won and Lost always stay last." });

        var before = stages.OrderBy(s => s.OrderIndex).Select(s => s.Id).ToList();
        var i = 1;
        foreach (var id in r.StageIds) stages.First(s => s.Id == id).OrderIndex = i++;
        foreach (var l in stages.Where(s => s.IsSystemLocked).OrderBy(s => s.OrderIndex)) l.OrderIndex = i++;
        await db.SaveChangesAsync();
        await audit.LogAsync("PipelineStagesReordered", "PipelineStage", null,
            metadata: new { before, after = stages.OrderBy(s => s.OrderIndex).Select(s => s.Id).ToList() });
        return await GetAll();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await db.PipelineStages.FirstOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        if (s.IsSystemLocked) return BadRequest(new { message = LockedMsg });
        var n = await db.Deals.CountAsync(d => d.StageId == id);
        if (n > 0) return Conflict(new { message = $"{n} deal(s) are in this stage. Move them to another stage first." });

        db.PipelineStages.Remove(s);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { message = "Deals are in this stage. Move them to another stage first." }); }

        var rest = await db.PipelineStages.OrderBy(x => x.OrderIndex).ToListAsync();   // close the gap
        var i = 1;
        foreach (var x in rest) x.OrderIndex = i++;
        await db.SaveChangesAsync();
        await audit.LogAsync("PipelineStageDeleted", "PipelineStage", id,
            metadata: new { before = new { s.Id, s.Name, s.OrderIndex } });
        return NoContent();
    }
}
