using System.Net;
using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Tests;

/// <summary>Paged Leads list and the filterable, read-only audit view.</summary>
[Collection(ApiCollection.Name)]
public class PagingAndAuditViewTests(ApiFixture fx) : ApiTestBase(fx)
{
    private Task AddManyContactsAsync(int owner, int count) => Fx.WithDb(async db =>
    {
        var now = DateTime.UtcNow;
        db.Contacts.AddRange(Enumerable.Range(0, count).Select(i => new Contact
        {
            FullName = $"Person {i:000}", Email = $"person{i:000}@example.com", Phone = $"+1 555 {i:0000}",
            CompanyName = i % 2 == 0 ? "Even Co" : "Odd Co", AssignedToUserId = owner, CreatedAt = now.AddMinutes(-i)
        }));
        await db.SaveChangesAsync();
        return 0;
    });

    private async Task<(int Total, List<string> Names, int Page, int PageSize)> PageAsync(ApiClient who, string query)
    {
        var res = await who.Get("/api/contacts/paged" + query);
        Assert.Equal(HttpStatusCode.OK, res.Status);
        var j = res.Json;
        return (j.GetProperty("total").GetInt32(),
            j.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("fullName").GetString()!).ToList(),
            j.GetProperty("page").GetInt32(), j.GetProperty("pageSize").GetInt32());
    }

    // ---------------------------------------------------------------- paging

    [Fact]
    public async Task Pages_are_complete_ordered_newest_first_and_do_not_overlap()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 120);

        var p1 = await PageAsync(Fx.Rep1, "?page=1&pageSize=50");
        var p2 = await PageAsync(Fx.Rep1, "?page=2&pageSize=50");
        var p3 = await PageAsync(Fx.Rep1, "?page=3&pageSize=50");

        Assert.Equal(120, p1.Total);
        Assert.Equal([50, 50, 20], [p1.Names.Count, p2.Names.Count, p3.Names.Count]);
        Assert.Equal("Person 000", p1.Names[0]);                                  // newest first
        Assert.Equal(120, p1.Names.Concat(p2.Names).Concat(p3.Names).Distinct().Count());
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty_but_still_reports_the_total()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 15);
        var r = await PageAsync(Fx.Rep1, "?page=9&pageSize=50");
        Assert.Equal((15, 0), (r.Total, r.Names.Count));
    }

    [Theory]
    [InlineData("?page=0&pageSize=50", 1, 50)]
    [InlineData("?page=1&pageSize=1", 1, 10)]
    [InlineData("?page=1&pageSize=5000", 1, 100)]
    public async Task Page_and_page_size_are_kept_within_limits(string query, int page, int size)
    {
        var r = await PageAsync(Fx.Rep1, query);
        Assert.Equal((page, size), (r.Page, r.PageSize));
    }

    [Fact]
    public async Task Search_matches_name_email_phone_and_company_ignoring_case()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 30);
        Assert.Equal(1, (await PageAsync(Fx.Rep1, "?search=person007")).Total);                 // name or email
        Assert.Equal(1, (await PageAsync(Fx.Rep1, "?search=PERSON%20007")).Total);
        Assert.Equal(1, (await PageAsync(Fx.Rep1, "?search=555%200012")).Total);                // phone
        Assert.Equal(15, (await PageAsync(Fx.Rep1, "?search=even%20co")).Total);                // company
        Assert.Equal(0, (await PageAsync(Fx.Rep1, "?search=nobody-here")).Total);
        Assert.Equal(30, (await PageAsync(Fx.Rep1, "?search=%20%20")).Total);                   // blank search = everything
    }

    [Fact]
    public async Task Reps_only_page_through_their_own_contacts_and_admins_see_all()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 12);
        await Fx.AddContactAsync(Fx.Rep2Id, "Other Rep Contact");

        Assert.Equal(12, (await PageAsync(Fx.Rep1, "")).Total);
        Assert.Equal(1, (await PageAsync(Fx.Rep2, "")).Total);
        Assert.Equal(13, (await PageAsync(Fx.Admin, "")).Total);
        Assert.Equal(0, (await PageAsync(Fx.Rep1, "?search=Other%20Rep")).Total);             // search never reaches other reps' rows
    }

    [Fact]
    public async Task Search_text_is_treated_as_text_not_as_a_query()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 5);
        var r = await PageAsync(Fx.Rep1, "?search=%27%20OR%201%3D1%20--");
        Assert.Equal(0, r.Total);
    }

    [Fact]
    public async Task The_original_unpaged_list_still_works_for_the_deals_dropdown()
    {
        await AddManyContactsAsync(Fx.Rep1Id, 60);
        var res = await Fx.Rep1.Get("/api/contacts");
        Assert.Equal(60, res.Json.GetArrayLength());
    }

    // ---------------------------------------------------------------- audit view

    private async Task<List<System.Text.Json.JsonElement>> AuditAsync(string query)
    {
        var res = await Fx.Admin.Get("/api/audit-logs" + query);
        Assert.Equal(HttpStatusCode.OK, res.Status);
        return res.Json.EnumerateArray().ToList();
    }

    [Fact]
    public async Task The_audit_view_is_admin_only()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Get("/api/audit-logs")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Get("/api/audit-logs")).Status);
    }

    [Fact]
    public async Task Audit_entries_can_be_filtered_by_action_entity_and_user()
    {
        await Fx.Admin.Get("/api/export/contacts");
        await Fx.Rep1.Import("full_name\r\nAudit Person\r\n");

        var exports = await AuditAsync("?action=DataExported");
        Assert.NotEmpty(exports);
        Assert.All(exports, e => Assert.Equal("DataExported", e.GetProperty("action").GetString()));

        var byEntity = await AuditAsync("?entity=Contact");
        Assert.Contains(byEntity, e => e.GetProperty("action").GetString() == "ContactsImported");
        Assert.All(byEntity, e => Assert.Equal("Contact", e.GetProperty("entity").GetString()));

        var byUser = await AuditAsync($"?userId={Fx.Rep1Id}");
        Assert.NotEmpty(byUser);
        Assert.All(byUser, e => Assert.Equal(Fx.Rep1Id, e.GetProperty("userId").GetInt32()));
    }

    [Fact]
    public async Task Audit_entries_show_who_did_it()
    {
        await Fx.Admin.Get("/api/export/contacts");
        var row = (await AuditAsync("?action=DataExported")).First();
        Assert.Equal("Test Admin", row.GetProperty("userName").GetString());
    }

    [Fact]
    public async Task The_date_filter_covers_whole_days_and_excludes_other_days()
    {
        await Fx.Admin.Get("/api/export/contacts");
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        Assert.NotEmpty(await AuditAsync($"?action=DataExported&from={today}&to={today}"));

        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
        Assert.Empty(await AuditAsync($"?action=DataExported&from={tomorrow}"));
        var yesterday = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        Assert.Empty(await AuditAsync($"?action=DataExported&to={yesterday}"));
    }

    [Fact]
    public async Task Load_more_continues_after_the_last_row_without_repeating_or_skipping()
    {
        for (var i = 0; i < 6; i++) await Fx.Admin.Get("/api/export/contacts");

        var first = await AuditAsync("?action=DataExported&take=4");
        Assert.Equal(4, first.Count);
        var lastId = first[^1].GetProperty("id").GetInt64();
        var next = await AuditAsync($"?action=DataExported&take=4&beforeId={lastId}");

        Assert.All(next, e => Assert.True(e.GetProperty("id").GetInt64() < lastId));
        var all = first.Concat(next).Select(e => e.GetProperty("id").GetInt64()).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Equal(all.OrderByDescending(x => x), all);
        var expected = await Fx.WithDb(db => db.AuditLogs.CountAsync(a => a.Action == "DataExported"));
        Assert.Equal(Math.Min(8, expected), all.Count);
    }

    [Fact]
    public async Task Take_is_limited_and_metadata_is_returned_for_the_before_after_view()
    {
        await Fx.Admin.Put("/api/settings", new { companyName = "Renamed Co", logoUrl = (string?)null, currency = "USD", defaultTaxRate = 10m, address = (string?)null });
        Assert.True((await AuditAsync("?take=99999")).Count <= 500);

        var settings = (await AuditAsync("?entity=CompanySettings")).First();
        var meta = settings.GetProperty("metadataJson").GetString();
        Assert.Contains("before", meta);
        Assert.Contains("after", meta);
        Assert.Contains("Renamed Co", meta);
    }
}
