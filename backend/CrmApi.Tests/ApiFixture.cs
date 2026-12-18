using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CrmApi.Tests;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";   // one shared host and database; tests in it run one at a time
}

/// <summary>Starts the real API in memory against a throwaway SQL Server database named CrmPortalDb_tests.
/// The real CrmPortalDb is never used: the server and login come from the API's appsettings.json (or CRM_TEST_CONNECTION),
/// the database name is always replaced, and the fixture refuses to run unless the name ends in "_tests".</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string TestDatabase = "CrmPortalDb_tests";
    public const string TestPassword = "Test@12345";      // test-only accounts in the throwaway database

    private WebApplicationFactory<Program> _factory = null!;
    private string _connectionString = "";
    private int _invoiceSeq;

    public ApiClient Admin { get; private set; } = null!;
    public ApiClient Rep1 { get; private set; } = null!;
    public ApiClient Rep2 { get; private set; } = null!;
    public int AdminId { get; private set; }
    public int Rep1Id { get; private set; }
    public int Rep2Id { get; private set; }

    public IServiceScope CreateScope() => _factory.Services.CreateScope();

    // ---------------------------------------------------------------- lifecycle

    public async Task InitializeAsync()
    {
        _connectionString = BuildTestConnectionString();
        await DropDatabaseAsync();                         // clean start even after a crashed run

        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _connectionString);
        Environment.SetEnvironmentVariable("Jwt__Issuer", "CrmApi");
        Environment.SetEnvironmentVariable("Jwt__Audience", "CrmPortal");
        Environment.SetEnvironmentVariable("Jwt__Key", "test-only-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz");
        Environment.SetEnvironmentVariable("ENABLE_LIVE_NOTIFICATIONS", null);   // tests must never go live

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Testing"));

        using (var scope = _factory.Services.CreateScope())   // starts the host, which runs the migrations
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var name = db.Database.GetDbConnection().Database;
            if (!name.EndsWith("_tests", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Refusing to run: the test host is using database '{name}'.");

            var hash = PasswordHasher.Hash(TestPassword);
            var admin = new User { FullName = "Test Admin", Email = "admin@test.local", Role = UserRole.Admin, PasswordHash = hash };
            var rep1 = new User { FullName = "Test Rep One", Email = "rep1@test.local", Role = UserRole.SalesRep, PasswordHash = hash };
            var rep2 = new User { FullName = "Test Rep Two", Email = "rep2@test.local", Role = UserRole.SalesRep, PasswordHash = hash };
            db.Users.AddRange(admin, rep1, rep2);
            db.CompanySettings.Add(new CompanySettings { CompanyName = "Test Co", Currency = "USD", DefaultTaxRate = 10m });
            db.Currencies.Add(new Currency { Code = "USD", Symbol = "$", ExchangeRateToBase = 1m });
            await db.SaveChangesAsync();
            AdminId = admin.Id; Rep1Id = rep1.Id; Rep2Id = rep2.Id;
        }

        Admin = await LoginAsync("admin@test.local");
        Rep1 = await LoginAsync("rep1@test.local");
        Rep2 = await LoginAsync("rep2@test.local");
    }

    public async Task DisposeAsync()
    {
        Admin?.Dispose(); Rep1?.Dispose(); Rep2?.Dispose();
        if (_factory is not null) await _factory.DisposeAsync();
        await DropDatabaseAsync();
    }

    private static string BuildTestConnectionString()
    {
        var raw = Environment.GetEnvironmentVariable("CRM_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(raw))
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CrmApi", "appsettings.json"))) dir = dir.Parent;
            if (dir is null) throw new InvalidOperationException("Cannot find CrmApi/appsettings.json. Set CRM_TEST_CONNECTION instead.");
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "CrmApi", "appsettings.json")));
            raw = json.RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString()!;
        }
        var b = new SqlConnectionStringBuilder(raw) { InitialCatalog = TestDatabase, Pooling = true };
        return b.ConnectionString;
    }

    private async Task DropDatabaseAsync()
    {
        var b = new SqlConnectionStringBuilder(_connectionString);
        if (!b.InitialCatalog.EndsWith("_tests", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Not a test database.");
        var name = b.InitialCatalog;
        b.InitialCatalog = "master";
        SqlConnection.ClearAllPools();
        await using var c = new SqlConnection(b.ConnectionString);
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = $"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END";
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<ApiClient> LoginAsync(string email)
    {
        var http = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add(AuthCookie.CsrfHeader, AuthCookie.CsrfValue);
        var res = await http.PostAsJsonAsync("/api/auth/login", new { email, password = TestPassword });
        res.EnsureSuccessStatusCode();
        var cookie = res.Headers.GetValues("Set-Cookie").First(c => c.StartsWith(AuthCookie.Name + "="));
        http.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        return new ApiClient(http);
    }

    // ---------------------------------------------------------------- data helpers

    public async Task<T> WithDb<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Clears business data (not users, base currency or the five seeded stages) so each test starts clean.</summary>
    public async Task ResetAsync()
    {
        using var scope = CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Payments.ExecuteDeleteAsync();
        await db.InvoiceItems.ExecuteDeleteAsync();
        await db.Invoices.ExecuteDeleteAsync();
        await db.ActivityNotes.ExecuteDeleteAsync();
        await db.Deals.ExecuteDeleteAsync();
        await db.Contacts.ExecuteDeleteAsync();
        await db.ReminderLogs.ExecuteDeleteAsync();
        await db.Currencies.Where(c => c.Code != "USD").ExecuteDeleteAsync();
        await db.Currencies.Where(c => c.Code == "USD").ExecuteUpdateAsync(s => s.SetProperty(c => c.ExchangeRateToBase, 1m).SetProperty(c => c.IsActive, true));
        await db.PipelineStages.Where(s => s.Id > 5).ExecuteDeleteAsync();
        await db.PipelineStages.Where(s => s.Id <= 5).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrderIndex, x => x.Id).SetProperty(x => x.Name,
            x => x.Id == 1 ? "New" : x.Id == 2 ? "Contacted" : x.Id == 3 ? "Proposal Sent" : x.Id == 4 ? "Won" : "Lost"));
        await db.CompanySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.EnableEmailReminders, false)
            .SetProperty(x => x.EnableWhatsAppReminders, false).SetProperty(x => x.Currency, "USD"));
    }

    private static int _contactSeq;

    public Task<Contact> AddContactAsync(int ownerId, string? name = null, string? email = null, string? phone = null,
        DateTime? createdAt = null, DateTime? lastContacted = null) => WithDb(async db =>
    {
        var n = Interlocked.Increment(ref _contactSeq);
        var c = new Contact
        {
            FullName = name ?? $"Test Contact {n}", Email = email, Phone = phone, AssignedToUserId = ownerId,
            CreatedAt = createdAt ?? DateTime.UtcNow, LastContactedAt = lastContacted
        };
        db.Contacts.Add(c);
        await db.SaveChangesAsync();
        return c;
    });

    public Task<Deal> AddDealAsync(Contact contact, int ownerId, int stageId = 1, DateTime? createdAt = null, string title = "Test Deal") =>
        WithDb(async db =>
        {
            var d = new Deal
            {
                Title = title, Value = 1000m, ContactId = contact.Id, AssignedToUserId = ownerId, StageId = stageId,
                CreatedAt = createdAt ?? DateTime.UtcNow, UpdatedAt = createdAt ?? DateTime.UtcNow
            };
            db.Deals.Add(d);
            await db.SaveChangesAsync();
            return d;
        });

    /// <summary>Adds an invoice straight to the database (for ageing / due dates the API would not allow).</summary>
    public Task<Invoice> AddInvoiceAsync(Deal deal, InvoiceStatus status, decimal total, DateTime? due, decimal amountPaid = 0m,
        int createdBy = 0, string currency = "USD", decimal rate = 1m) => WithDb(async db =>
    {
        var inv = new Invoice
        {
            InvoiceNumber = $"INV-T{Interlocked.Increment(ref _invoiceSeq):0000}", DealId = deal.Id, ContactId = deal.ContactId,
            CreatedByUserId = createdBy == 0 ? AdminId : createdBy, Status = status, Subtotal = total, Total = total,
            DueDate = due, AmountPaid = amountPaid, CurrencyCode = currency, LockedExchangeRate = rate
        };
        db.Invoices.Add(inv);
        await db.SaveChangesAsync();
        return inv;
    });

    /// <summary>Creates an invoice through the API with one tax-exempt line, so the total is exactly <paramref name="total"/>.</summary>
    public async Task<int> CreateInvoiceViaApiAsync(ApiClient who, int dealId, decimal total, string? currency = null)
    {
        var res = await who.Post("/api/invoices", new
        {
            dealId, dueDate = (string?)null, currencyCode = currency,
            items = new[] { new { description = "Service", quantity = 1, unitPrice = total, isTaxExempt = true } }
        });
        Assert.Equal(HttpStatusCode.Created, res.Status);
        return res.Json.GetProperty("id").GetInt32();
    }
}

public abstract class ApiTestBase(ApiFixture fx) : IAsyncLifetime
{
    protected ApiFixture Fx { get; } = fx;
    public virtual Task InitializeAsync() => Fx.ResetAsync();
    public virtual Task DisposeAsync() => Task.CompletedTask;
}

public sealed record ApiResult(HttpStatusCode Status, string Body, string? ContentType)
{
    public int Code => (int)Status;
    public JsonElement Json => JsonDocument.Parse(Body).RootElement.Clone();
    public string Message => Json.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
}

public sealed class ApiClient(HttpClient http) : IDisposable
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public async Task<ApiResult> Send(HttpMethod method, string path, HttpContent? content = null)
    {
        using var req = new HttpRequestMessage(method, path) { Content = content };
        using var res = await http.SendAsync(req);
        return new ApiResult(res.StatusCode, await res.Content.ReadAsStringAsync(), res.Content.Headers.ContentType?.MediaType);
    }

    private static StringContent Body(object? body) =>
        new(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json");

    public Task<ApiResult> Get(string path) => Send(HttpMethod.Get, path);
    public Task<ApiResult> Post(string path, object? body = null) => Send(HttpMethod.Post, path, Body(body ?? new { }));
    public Task<ApiResult> Put(string path, object? body = null) => Send(HttpMethod.Put, path, Body(body ?? new { }));
    public Task<ApiResult> Delete(string path) => Send(HttpMethod.Delete, path);

    /// <summary>Raw bytes of a download (export, template). Returns the UTF-8 text without the BOM.</summary>
    public async Task<(HttpStatusCode Status, string Text, string? ContentType)> Download(string path)
    {
        using var res = await http.GetAsync(path);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        var text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        return (res.StatusCode, text, res.Content.Headers.ContentType?.MediaType);
    }

    public Task<ApiResult> Import(byte[] content, string fileName = "contacts.csv", string contentType = "text/csv")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return Send(HttpMethod.Post, "/api/contacts/import", form);
    }

    public Task<ApiResult> Import(string csv, string fileName = "contacts.csv", string contentType = "text/csv") =>
        Import(Encoding.UTF8.GetBytes(csv), fileName, contentType);

    public void Dispose() => http.Dispose();
}
