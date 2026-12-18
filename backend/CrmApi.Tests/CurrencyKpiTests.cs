using System.Net;

namespace CrmApi.Tests;

/// <summary>US-2.6 / D-02 and 00-safety-rules §3: base-currency KPI aggregation and immutable exchange rates.</summary>
[Collection(ApiCollection.Name)]
public class CurrencyKpiTests(ApiFixture fx) : ApiTestBase(fx)
{
    private async Task AddCurrencyAsync(string code, decimal rate) =>
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Post("/api/currencies", new { code, symbol = code, exchangeRateToBase = rate })).Status);

    private async Task<int> InvoiceAsync(string? currency, decimal total, ApiClient? who = null, int? owner = null)
    {
        var o = owner ?? Fx.Rep1Id;
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(o), o);
        return await Fx.CreateInvoiceViaApiAsync(who ?? Fx.Admin, deal.Id, total, currency);
    }

    private async Task<System.Text.Json.JsonElement> DashboardAsync(ApiClient? who = null) => (await (who ?? Fx.Admin).Get("/api/dashboard")).Json;

    [Fact]
    public async Task Revenue_and_pending_are_converted_to_the_base_currency_at_each_locked_rate()
    {
        await AddCurrencyAsync("EUR", 1.25m);
        var usd = await InvoiceAsync(null, 1000m);
        var eur = await InvoiceAsync("EUR", 1000m);
        await Fx.Admin.Post($"/api/invoices/{usd}/payments", new { amount = 1000m, method = "Cash" });
        await Fx.Admin.Post($"/api/invoices/{eur}/payments", new { amount = 400m, method = "Cash" });

        var d = await DashboardAsync();
        Assert.Equal(1500m, d.GetProperty("paidRevenue").GetDecimal());        // 1000 + 400 * 1.25
        Assert.Equal(750m, d.GetProperty("pendingBalance").GetDecimal());      // 600 * 1.25
        Assert.Equal(1, d.GetProperty("unpaidInvoices").GetInt32());           // only the EUR one is still open
        Assert.Equal("USD", d.GetProperty("baseCurrency").GetString());
    }

    [Fact]
    public async Task Changing_a_rate_later_never_moves_an_existing_invoice_or_the_kpis()
    {
        await AddCurrencyAsync("EUR", 1.25m);
        var eur = await InvoiceAsync("EUR", 1000m);
        await Fx.Admin.Post($"/api/invoices/{eur}/payments", new { amount = 400m, method = "Cash" });

        Assert.Equal(HttpStatusCode.OK,
            (await Fx.Admin.Put("/api/currencies/EUR", new { symbol = "EUR", exchangeRateToBase = 2m, isActive = true })).Status);

        var inv = await Fx.Admin.Get($"/api/invoices/{eur}");
        Assert.Equal(1.25m, inv.Json.GetProperty("lockedExchangeRate").GetDecimal());
        var d = await DashboardAsync();
        Assert.Equal(500m, d.GetProperty("paidRevenue").GetDecimal());
        Assert.Equal(750m, d.GetProperty("pendingBalance").GetDecimal());

        var next = await InvoiceAsync("EUR", 100m);                              // only new invoices pick up the new rate
        Assert.Equal(2m, (await Fx.Admin.Get($"/api/invoices/{next}")).Json.GetProperty("lockedExchangeRate").GetDecimal());
    }

    [Fact]
    public async Task Void_invoices_are_left_out_of_revenue_and_pending()
    {
        await AddCurrencyAsync("EUR", 1.25m);
        var eur = await InvoiceAsync("EUR", 1000m);
        await Fx.Admin.Post($"/api/invoices/{eur}/payments", new { amount = 400m, method = "Cash" });
        await Fx.Admin.Post($"/api/invoices/{eur}/void", new { reason = "test" });

        var d = await DashboardAsync();
        Assert.Equal(0m, d.GetProperty("paidRevenue").GetDecimal());
        Assert.Equal(0m, d.GetProperty("pendingBalance").GetDecimal());
        Assert.Equal(0, d.GetProperty("unpaidInvoices").GetInt32());
    }

    [Fact]
    public async Task A_rep_dashboard_only_counts_that_reps_invoices()
    {
        var mine = await InvoiceAsync(null, 300m, Fx.Rep1, Fx.Rep1Id);
        await InvoiceAsync(null, 900m, Fx.Admin, Fx.Rep2Id);
        await Fx.Rep1.Post($"/api/invoices/{mine}/payments", new { amount = 100m, method = "Cash" });

        var d = await DashboardAsync(Fx.Rep1);
        Assert.Equal(100m, d.GetProperty("paidRevenue").GetDecimal());
        Assert.Equal(200m, d.GetProperty("pendingBalance").GetDecimal());
    }

    [Fact]
    public async Task The_currency_is_locked_once_an_invoice_exists()
    {
        await AddCurrencyAsync("EUR", 1.25m);
        var eur = await InvoiceAsync("EUR", 100m);
        var deal = (await Fx.Admin.Get($"/api/invoices/{eur}")).Json.GetProperty("dealId").GetInt32();

        var edit = await Fx.Admin.Put($"/api/invoices/{eur}", new
        {
            dealId = deal, dueDate = (string?)null, currencyCode = "USD",
            items = new[] { new { description = "x", quantity = 1, unitPrice = 100, isTaxExempt = true } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, edit.Status);
    }

    [Fact]
    public async Task Unknown_and_inactive_currencies_cannot_be_used_on_a_new_invoice()
    {
        await AddCurrencyAsync("EUR", 1.25m);
        await Fx.Admin.Put("/api/currencies/EUR", new { symbol = "EUR", exchangeRateToBase = 1.25m, isActive = false });
        var deal = await Fx.AddDealAsync(await Fx.AddContactAsync(Fx.Rep1Id), Fx.Rep1Id);

        foreach (var code in new[] { "EUR", "XYZ" })
        {
            var res = await Fx.Admin.Post("/api/invoices", new
            {
                dealId = deal.Id, dueDate = (string?)null, currencyCode = code,
                items = new[] { new { description = "x", quantity = 1, unitPrice = 10, isTaxExempt = true } }
            });
            Assert.Equal(HttpStatusCode.BadRequest, res.Status);
        }
    }

    [Fact]
    public async Task The_base_currency_always_has_rate_1_and_stays_active()
    {
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Fx.Admin.Put("/api/currencies/USD", new { symbol = "$", exchangeRateToBase = 2m, isActive = true })).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Fx.Admin.Put("/api/currencies/USD", new { symbol = "$", exchangeRateToBase = 1m, isActive = false })).Status);
    }

    [Fact]
    public async Task Currency_rules_a_rep_cannot_edit_and_rates_are_validated()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Fx.Rep1.Post("/api/currencies", new { code = "EUR", symbol = "E", exchangeRateToBase = 1m })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Post("/api/currencies", new { code = "EU", symbol = "E", exchangeRateToBase = 1m })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Post("/api/currencies", new { code = "EUR", symbol = "E", exchangeRateToBase = 0m })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fx.Admin.Post("/api/currencies", new { code = "EUR", symbol = "E", exchangeRateToBase = 1.1234567m })).Status);
        await AddCurrencyAsync("EUR", 1.25m);
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Post("/api/currencies", new { code = "eur", symbol = "E", exchangeRateToBase = 1m })).Status);
    }

    [Fact]
    public async Task The_company_currency_can_change_only_while_no_invoice_exists()
    {
        object Settings(string currency) => new { companyName = "Test Co", logoUrl = (string?)null, currency, defaultTaxRate = 10m, address = (string?)null };

        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Put("/api/settings", Settings("GBP"))).Status);
        var list = (await Fx.Admin.Get("/api/currencies")).Json;
        Assert.Contains(list.EnumerateArray(), c => c.GetProperty("code").GetString() == "GBP" && c.GetProperty("isBase").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Put("/api/settings", Settings("USD"))).Status);

        await InvoiceAsync(null, 10m);
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Put("/api/settings", Settings("GBP"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Put("/api/settings", Settings("USD"))).Status);   // same currency still saves
    }
}
