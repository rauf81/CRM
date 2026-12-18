using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Tests;

/// <summary>US-2.1 / US-2.2, D-04 and 00-safety-rules §1: duplicate skipping, limits, formula sanitising, Admin-only export.</summary>
[Collection(ApiCollection.Name)]
public class CsvImportExportTests(ApiFixture fx) : ApiTestBase(fx)
{
    private const string Header = "full_name,email,phone,company_name\r\n";

    private static (int Imported, int Skipped, string? Errors) Result(ApiResult r) => (
        r.Json.GetProperty("imported").GetInt32(), r.Json.GetProperty("skipped").GetInt32(),
        r.Json.GetProperty("errorsCsv").GetString());

    private Task<List<Models.Contact>> AllContacts() => Fx.WithDb(db => db.Contacts.AsNoTracking().OrderBy(c => c.Id).ToListAsync());

    [Fact]
    public async Task Valid_rows_are_imported_and_owned_by_the_importing_user()
    {
        var res = await Fx.Rep1.Import(Header + "Ann Lee,ann@example.com,+44 20 7946 0958,Acme\r\nBen Ray,ben@example.com,,\r\n");
        Assert.Equal(HttpStatusCode.OK, res.Status);
        var (imported, skipped, errors) = Result(res);
        Assert.Equal((2, 0, null), (imported, skipped, errors));

        var contacts = await AllContacts();
        Assert.Equal(2, contacts.Count);
        Assert.All(contacts, c => Assert.Equal(Fx.Rep1Id, c.AssignedToUserId));
        Assert.Equal("+44 20 7946 0958", contacts[0].Phone);        // a real phone keeps its leading +
    }

    [Fact]
    public async Task A_duplicate_email_is_skipped_regardless_of_case_and_spaces()
    {
        await Fx.AddContactAsync(Fx.Rep2Id, email: "dup@example.com");     // another rep's contact still counts
        var (imported, skipped, errors) = Result(await Fx.Rep1.Import(Header + "Dupe,  DUP@Example.com ,,\r\n"));
        Assert.Equal((0, 1), (imported, skipped));
        Assert.Contains("Duplicate email", errors);
    }

    [Fact]
    public async Task A_duplicate_phone_is_skipped_even_when_formatted_differently()
    {
        await Fx.AddContactAsync(Fx.Rep1Id, phone: "+1-555-0104");
        var (imported, skipped, errors) = Result(await Fx.Rep1.Import(Header + "Dupe,,(1) 555 0104,\r\n"));
        Assert.Equal((0, 1), (imported, skipped));
        Assert.Contains("Duplicate phone", errors);
    }

    [Fact]
    public async Task Duplicates_inside_the_same_file_are_caught()
    {
        var (imported, skipped, errors) = Result(await Fx.Rep1.Import(
            Header + "First,same@example.com,+1 555 0199,\r\nSecond,SAME@example.com,,\r\nThird,,1-555-0199,\r\n"));
        Assert.Equal((1, 2), (imported, skipped));
        Assert.Contains("Duplicate email", errors);
        Assert.Contains("Duplicate phone", errors);
    }

    [Fact]
    public async Task Invalid_rows_are_skipped_with_a_reason_and_do_not_stop_the_rest()
    {
        var res = await Fx.Rep1.Import(Header + ",noname@example.com,,\r\nBad Mail,not-an-email,,\r\nGood,good@example.com,,\r\n");
        var (imported, skipped, errors) = Result(res);
        Assert.Equal((1, 2), (imported, skipped));
        Assert.Contains("full_name is required", errors);
        Assert.Contains("email is not valid", errors);
        Assert.StartsWith("row,full_name,email,phone,company_name,reason", errors);
        Assert.Contains("\r\n2,", errors);                         // spreadsheet row numbers: header is row 1
        Assert.Contains("\r\n3,", errors);
    }

    [Fact]
    public async Task Formula_text_is_stored_with_a_quote_prefix()
    {
        await Fx.Rep1.Import(Header + "=cmd|' /C calc'!A0,f@example.com,@SUM(1),-evil\r\n");
        var c = Assert.Single(await AllContacts());
        Assert.Equal("'=cmd|' /C calc'!A0", c.FullName);
        Assert.Equal("'@SUM(1)", c.Phone);
        Assert.Equal("'-evil", c.CompanyName);
    }

    [Fact]
    public async Task The_errors_report_is_sanitised_too()
    {
        await Fx.AddContactAsync(Fx.Rep1Id, email: "taken@example.com");
        var (_, _, errors) = Result(await Fx.Rep1.Import(Header + "=EVIL(),taken@example.com,,\r\n"));
        Assert.Contains("'=EVIL()", errors);
        Assert.DoesNotContain("\r\n2,=EVIL", errors);
    }

    [Fact]
    public async Task Quoted_cells_with_commas_quotes_and_line_breaks_round_trip()
    {
        await Fx.Rep1.Import(Header + "\"Smith, \"\"Bob\"\"\nJr\",bob@example.com,,\"Co, Ltd\"\r\n");
        var c = Assert.Single(await AllContacts());
        Assert.Equal("Smith, \"Bob\"\nJr", c.FullName);
        Assert.Equal("Co, Ltd", c.CompanyName);
    }

    [Fact]
    public async Task Importing_the_same_file_twice_adds_nothing_the_second_time()
    {
        var csv = Header + "One,one@example.com,,\r\nTwo,,+1 555 0111,\r\n";
        Assert.Equal(2, Result(await Fx.Rep1.Import(csv)).Imported);
        var again = Result(await Fx.Rep1.Import(csv));
        Assert.Equal((0, 2), (again.Imported, again.Skipped));
        Assert.Equal(2, (await AllContacts()).Count);
    }

    [Fact]
    public async Task Files_with_the_wrong_type_name_or_header_are_rejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Import(Header + "A,a@x.com,,\r\n", "contacts.csv", "application/pdf")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Import(Header + "A,a@x.com,,\r\n", "contacts.exe", "text/csv")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Import("name,email\r\nA,a@x.com\r\n")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Rep1.Import("")).Status);
        Assert.Empty(await AllContacts());
    }

    [Fact]
    public async Task Excel_style_csv_content_type_is_accepted()
    {
        var res = await Fx.Rep1.Import(Header + "Excel,excel@example.com,,\r\n", "contacts.csv", "application/vnd.ms-excel");
        Assert.Equal(1, Result(res).Imported);
    }

    [Fact]
    public async Task One_thousand_rows_are_accepted_and_one_thousand_and_one_are_not()
    {
        string Rows(int n) => Header + string.Concat(Enumerable.Range(0, n).Select(i => $"Bulk {i},bulk{i}@example.com,,\r\n"));

        var tooMany = await Fx.Rep1.Import(Rows(1001));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.Status);
        Assert.Empty(await AllContacts());                              // nothing was imported from the rejected file

        var ok = await Fx.Rep1.Import(Rows(1000));
        Assert.Equal(1000, Result(ok).Imported);
    }

    [Fact]
    public async Task A_file_over_2_MB_is_rejected()
    {
        var big = new StringBuilder(Header);
        while (big.Length < 2 * 1024 * 1024 + 1000) big.Append("Padding Name,pad@example.com,,Padding Company Ltd\r\n");
        var res = await Fx.Rep1.Import(big.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        Assert.Empty(await AllContacts());
    }

    [Fact]
    public async Task The_sample_template_downloads_as_csv_with_the_expected_columns()
    {
        var (status, text, type) = await Fx.Rep1.Download("/api/contacts/csv-template");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("text/csv", type);
        Assert.StartsWith("full_name,email,phone,company_name", text);
    }

    // ---------------------------------------------------------------- export

    [Fact]
    public async Task Export_is_admin_only()
    {
        foreach (var resource in new[] { "contacts", "deals", "invoices" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Get($"/api/export/{resource}")).Status);
            Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Get($"/api/export/{resource}")).Status);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Fx.Admin.Get("/api/export/users")).Status);
    }

    [Fact]
    public async Task Exported_contacts_sanitise_values_that_were_saved_before_the_import_rules_existed()
    {
        await Fx.AddContactAsync(Fx.Rep1Id, name: "=HYPERLINK(\"http://evil\")", email: "x@example.com", phone: "@x");
        var (status, text, type) = await Fx.Admin.Download("/api/export/contacts");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("text/csv", type);
        Assert.StartsWith("full_name,email,phone,company_name,owner,created_at,last_contacted_at", text);
        Assert.Contains("'=HYPERLINK", text);
        Assert.Contains(",'@x,", text);
        foreach (var line in text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1))
            Assert.DoesNotMatch(@"^[=+\-@]", line);
    }

    [Fact]
    public async Task Exported_money_is_plain_numbers_and_the_row_count_matches()
    {
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id), Fx.Rep1Id);
        await Fx.AddInvoiceAsync(deal, Models.InvoiceStatus.Unpaid, 250m, null, amountPaid: 100m);

        var (_, invoices, _) = await Fx.Admin.Download("/api/export/invoices");
        var lines = invoices.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains(",USD,250.00,0.00,250.00,100.00,150.00,1.00,", lines[1]);   // currency, subtotal, tax, total, paid, balance, rate

        var (_, deals, _) = await Fx.Admin.Download("/api/export/deals");
        Assert.Equal(2, deals.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Import_and_export_are_written_to_the_audit_log()
    {
        await Fx.Rep1.Import(Header + "Audit Me,audit@example.com,,\r\n");
        await Fx.Admin.Get("/api/export/contacts");
        var actions = await Fx.WithDb(db => db.AuditLogs.AsNoTracking().Select(a => a.Action).ToListAsync());
        Assert.Contains("ContactsImported", actions);
        Assert.Contains("DataExported", actions);
    }
}
