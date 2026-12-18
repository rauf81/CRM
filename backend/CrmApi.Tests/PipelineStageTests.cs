using System.Net;
using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Tests;

/// <summary>D-05 and 00-safety-rules §4: Won and Lost are immutable system stages; audit logs are append-only.</summary>
[Collection(ApiCollection.Name)]
public class PipelineStageTests(ApiFixture fx) : ApiTestBase(fx)
{
    private const int Won = 4, Lost = 5;

    private async Task<int> AddStageAsync(string name)
    {
        var res = await Fx.Admin.Post("/api/pipeline-stages", new { name });
        Assert.True(res.Status is HttpStatusCode.OK or HttpStatusCode.Created, $"{res.Status} {res.Body}");
        return res.Json.GetProperty("id").GetInt32();
    }

    private async Task<List<(int Id, string Name, int Order, bool Locked, int Deals)>> StagesAsync()
    {
        var res = await Fx.Admin.Get("/api/pipeline-stages");
        return res.Json.EnumerateArray().Select(s => (s.GetProperty("id").GetInt32(), s.GetProperty("name").GetString()!,
            s.GetProperty("orderIndex").GetInt32(), s.GetProperty("isSystemLocked").GetBoolean(), s.GetProperty("dealCount").GetInt32())).ToList();
    }

    [Theory]
    [InlineData(Won)]
    [InlineData(Lost)]
    public async Task Won_and_Lost_cannot_be_renamed(int id)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Put($"/api/pipeline-stages/{id}", new { name = "Renamed" })).Status);
        Assert.Contains((await StagesAsync()), s => s.Id == id && s.Name is "Won" or "Lost");
    }

    [Theory]
    [InlineData(Won)]
    [InlineData(Lost)]
    public async Task Won_and_Lost_cannot_be_deleted_even_by_an_admin(int id)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Delete($"/api/pipeline-stages/{id}")).Status);
        Assert.Contains((await StagesAsync()), s => s.Id == id);
    }

    [Fact]
    public async Task Locked_stages_refuse_deletion_even_when_they_hold_no_deals()
    {
        // No deals reference them, so only the system-lock rule can be what refuses.
        var stages = await StagesAsync();
        Assert.All(stages.Where(s => s.Locked), s => Assert.Equal(0, s.Deals));
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Delete($"/api/pipeline-stages/{Won}")).Status);
    }

    [Fact]
    public async Task A_sales_rep_cannot_change_stages()
    {
        var id = await AddStageAsync("Rep Test");
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Post("/api/pipeline-stages", new { name = "X" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Put($"/api/pipeline-stages/{id}", new { name = "X" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Delete($"/api/pipeline-stages/{id}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Put("/api/pipeline-stages/order", new { stageIds = new[] { 1, 2, 3 } })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Fx.Rep1.Get("/api/pipeline-stages")).Status);            // reps may read
    }

    [Fact]
    public async Task A_new_stage_is_placed_above_the_locked_Won_and_Lost_rows()
    {
        await AddStageAsync("Qualified");
        var stages = await StagesAsync();
        var qualified = stages.Single(s => s.Name == "Qualified");
        Assert.True(qualified.Order < stages.Single(s => s.Id == Won).Order);
        Assert.Equal(["Won", "Lost"], stages.OrderBy(s => s.Order).TakeLast(2).Select(s => s.Name));
    }

    [Fact]
    public async Task Stage_names_must_be_unique_ignoring_case_and_cannot_reuse_Won_or_Lost()
    {
        await AddStageAsync("Negotiation");
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Post("/api/pipeline-stages", new { name = "negotiation" })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Post("/api/pipeline-stages", new { name = "Won" })).Status);
        var id = await AddStageAsync("Demo");
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Put($"/api/pipeline-stages/{id}", new { name = "Lost" })).Status);
    }

    [Fact]
    public async Task A_stage_that_still_holds_deals_cannot_be_deleted_until_it_is_empty()
    {
        var id = await AddStageAsync("Holding");
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id), Fx.Rep1Id, stageId: id);

        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Delete($"/api/pipeline-stages/{id}")).Status);
        Assert.Contains((await StagesAsync()), s => s.Id == id && s.Deals == 1);

        await Fx.WithDb(async db => { await db.Deals.Where(d => d.Id == deal.Id).ExecuteUpdateAsync(s => s.SetProperty(d => d.StageId, 1)); return 0; });
        Assert.Equal(HttpStatusCode.NoContent, (await Fx.Admin.Delete($"/api/pipeline-stages/{id}")).Status);
        Assert.DoesNotContain((await StagesAsync()), s => s.Id == id);
    }

    [Fact]
    public async Task Reordering_needs_every_unlocked_stage_exactly_once_and_never_includes_Won_or_Lost()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Put("/api/pipeline-stages/order", new { stageIds = new[] { 1, 2 } })).Status);          // missing one
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Put("/api/pipeline-stages/order", new { stageIds = new[] { 1, 2, 3, Won } })).Status);  // locked id
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Put("/api/pipeline-stages/order", new { stageIds = new[] { 1, 1, 2, 3 } })).Status);    // duplicate

        var ok = await Fx.Admin.Put("/api/pipeline-stages/order", new { stageIds = new[] { 3, 1, 2 } });
        Assert.Equal(HttpStatusCode.OK, ok.Status);
        var names = (await StagesAsync()).OrderBy(s => s.Order).Select(s => s.Name).ToList();
        Assert.Equal(["Proposal Sent", "New", "Contacted", "Won", "Lost"], names);
    }

    [Fact]
    public async Task A_deal_cannot_be_moved_to_a_stage_that_does_not_exist_and_Lost_needs_a_reason()
    {
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id), Fx.Rep1Id);

        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Post($"/api/deals/{deal.Id}/stage", new { stageId = 999 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Post($"/api/deals/{deal.Id}/stage", new { stageId = Lost })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Post($"/api/deals/{deal.Id}/stage", new { stageId = Lost, lossReason = "  " })).Status);

        var moved = await Fx.Rep1.Post($"/api/deals/{deal.Id}/stage", new { stageId = Lost, lossReason = "Budget" });
        Assert.Equal(HttpStatusCode.OK, moved.Status);
        Assert.Equal("Lost", moved.Json.GetProperty("stage").GetString());
    }

    [Fact]
    public async Task Stage_changes_are_audited_with_before_and_after_data()
    {
        var id = await AddStageAsync("Audited");
        await Fx.Admin.Put($"/api/pipeline-stages/{id}", new { name = "Audited 2" });

        var rename = await Fx.WithDb(db => db.AuditLogs.AsNoTracking().Where(a => a.Action == "PipelineStageRenamed").OrderByDescending(a => a.Id).FirstAsync());
        Assert.Contains("Audited", rename.MetadataJson);
        Assert.Contains("Audited 2", rename.MetadataJson);
        Assert.Equal(Fx.AdminId, rename.UserId);
    }

    // ---------------------------------------------------------------- audit log protection

    [Fact]
    public async Task Audit_rows_cannot_be_updated_or_deleted_through_the_data_layer()
    {
        await Fx.Admin.Get("/api/export/contacts");                      // writes one audit row

        await Assert.ThrowsAsync<InvalidOperationException>(() => Fx.WithDb(async db =>
        {
            var row = await db.AuditLogs.FirstAsync();
            row.Details = "tampered";
            await db.SaveChangesAsync();
            return 0;
        }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Fx.WithDb(async db =>
        {
            db.AuditLogs.Remove(await db.AuditLogs.FirstAsync());
            await db.SaveChangesAsync();
            return 0;
        }));
        Assert.NotEqual("tampered", (await Fx.WithDb(db => db.AuditLogs.AsNoTracking().FirstAsync())).Details);
    }

    [Fact]
    public async Task The_api_exposes_no_way_to_edit_or_delete_audit_logs()
    {
        await Fx.Admin.Get("/api/export/contacts");
        var id = (await Fx.WithDb(db => db.AuditLogs.AsNoTracking().OrderBy(a => a.Id).Select(a => a.Id).FirstAsync()));

        foreach (var res in new[]
        {
            await Fx.Admin.Put($"/api/audit-logs/{id}", new { details = "x" }),
            await Fx.Admin.Delete($"/api/audit-logs/{id}"),
            await Fx.Admin.Delete("/api/audit-logs"),
            await Fx.Admin.Post("/api/audit-logs", new { action = "Forged" }),
        })
            Assert.True(res.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"got {res.Status}");

        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Get("/api/audit-logs")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Get("/api/audit-logs")).Status);
    }
}
