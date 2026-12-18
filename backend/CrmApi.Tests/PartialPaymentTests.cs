using System.Net;
using CrmApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmApi.Tests;

/// <summary>US-2.5 / D-03 and 00-safety-rules §3: partial payments, status transitions, overpayment block.</summary>
[Collection(ApiCollection.Name)]
public class PartialPaymentTests(ApiFixture fx) : ApiTestBase(fx)
{
    private async Task<(int DealId, int InvoiceId)> NewInvoiceAsync(decimal total = 100m, ApiClient? who = null, int? ownerId = null)
    {
        var owner = ownerId ?? Fx.Rep1Id;
        var contact = await Fx.AddContactAsync(owner);
        var deal = await Fx.AddDealAsync(contact, owner);
        return (deal.Id, await Fx.CreateInvoiceViaApiAsync(who ?? Fx.Admin, deal.Id, total));
    }

    private Task<ApiResult> Pay(int id, decimal amount, string method = "Cash", ApiClient? who = null) =>
        (who ?? Fx.Admin).Post($"/api/invoices/{id}/payments", new { amount, method });

    [Fact]
    public async Task Status_moves_Unpaid_to_PartiallyPaid_to_Paid()
    {
        var (_, id) = await NewInvoiceAsync(100m);

        var first = await Pay(id, 40m);
        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal("PartiallyPaid", first.Json.GetProperty("status").GetString());
        Assert.Equal(40m, first.Json.GetProperty("amountPaid").GetDecimal());
        Assert.Equal(60m, first.Json.GetProperty("balanceDue").GetDecimal());
        Assert.Equal(1, first.Json.GetProperty("payments").GetArrayLength());

        var second = await Pay(id, 60m, "Bank Transfer");
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal("Paid", second.Json.GetProperty("status").GetString());
        Assert.Equal(0m, second.Json.GetProperty("balanceDue").GetDecimal());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, second.Json.GetProperty("paidDate").ValueKind);
        Assert.Equal(2, second.Json.GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task Payment_above_the_balance_is_rejected_and_the_ledger_is_unchanged()
    {
        var (_, id) = await NewInvoiceAsync(100m);

        var over = await Pay(id, 100.01m);
        Assert.Equal(HttpStatusCode.BadRequest, over.Status);

        var inv = await Fx.Admin.Get($"/api/invoices/{id}");
        Assert.Equal("Unpaid", inv.Json.GetProperty("status").GetString());
        Assert.Equal(0m, inv.Json.GetProperty("amountPaid").GetDecimal());
        Assert.Equal(0, inv.Json.GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task Payment_above_the_remaining_balance_is_rejected()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        Assert.Equal(HttpStatusCode.OK, (await Pay(id, 70m)).Status);

        Assert.Equal(HttpStatusCode.BadRequest, (await Pay(id, 30.01m)).Status);
        var ok = await Pay(id, 30m);                       // exactly the balance is fine
        Assert.Equal("Paid", ok.Json.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.123)]
    public async Task Zero_negative_and_three_decimal_amounts_are_rejected(double amount)
    {
        var (_, id) = await NewInvoiceAsync(100m);
        Assert.Equal(HttpStatusCode.BadRequest, (await Pay(id, (decimal)amount)).Status);
    }

    [Fact]
    public async Task Unknown_payment_method_is_rejected()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        Assert.Equal(HttpStatusCode.BadRequest, (await Pay(id, 10m, "Bitcoin")).Status);
    }

    [Fact]
    public async Task A_paid_invoice_accepts_no_more_payments()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        await Pay(id, 100m);
        Assert.Equal(HttpStatusCode.Conflict, (await Pay(id, 1m)).Status);
    }

    [Fact]
    public async Task A_void_invoice_accepts_no_payments()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        Assert.Equal(HttpStatusCode.OK, (await Fx.Admin.Post($"/api/invoices/{id}/void", new { reason = "test" })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Pay(id, 10m)).Status);
    }

    [Fact]
    public async Task Legacy_pay_endpoint_pays_the_remaining_balance_as_a_ledger_row()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        await Pay(id, 25m);

        var res = await Fx.Admin.Post($"/api/invoices/{id}/pay", new { paidDate = (string?)null, paymentMethod = "Cheque" });
        Assert.Equal(HttpStatusCode.OK, res.Status);
        Assert.Equal("Paid", res.Json.GetProperty("status").GetString());
        Assert.Equal(100m, res.Json.GetProperty("amountPaid").GetDecimal());
        Assert.Equal(75m, res.Json.GetProperty("payments")[1].GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task A_rep_can_record_a_payment_but_cannot_edit_an_invoice_that_has_payments()
    {
        var (dealId, id) = await NewInvoiceAsync(100m, Fx.Rep1, Fx.Rep1Id);
        Assert.Equal(HttpStatusCode.OK, (await Pay(id, 10m, who: Fx.Rep1)).Status);

        var edit = await Fx.Rep1.Put($"/api/invoices/{id}", new
        {
            dealId, dueDate = (string?)null,
            items = new[] { new { description = "x", quantity = 1, unitPrice = 5, isTaxExempt = true } }
        });
        Assert.Equal(HttpStatusCode.Forbidden, edit.Status);
    }

    [Fact]
    public async Task A_rep_cannot_pay_another_reps_invoice()
    {
        var (_, id) = await NewInvoiceAsync(100m, Fx.Admin, Fx.Rep1Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Pay(id, 10m, who: Fx.Rep2)).Status);
    }

    [Fact]
    public async Task Admin_cannot_cut_the_total_below_what_is_paid_and_a_higher_total_reopens_the_balance()
    {
        var (dealId, id) = await NewInvoiceAsync(100m);
        await Pay(id, 100m);

        object Edit(int price) => new
        {
            dealId, dueDate = (string?)null,
            items = new[] { new { description = "Service", quantity = 1, unitPrice = price, isTaxExempt = true } }
        };
        Assert.Equal(HttpStatusCode.Conflict, (await Fx.Admin.Put($"/api/invoices/{id}", Edit(50))).Status);

        var raised = await Fx.Admin.Put($"/api/invoices/{id}", Edit(150));
        Assert.Equal(HttpStatusCode.OK, raised.Status);
        Assert.Equal("PartiallyPaid", raised.Json.GetProperty("status").GetString());
        Assert.Equal(50m, raised.Json.GetProperty("balanceDue").GetDecimal());
    }

    [Fact]
    public async Task The_database_itself_refuses_a_payment_of_zero_or_less()
    {
        var (_, id) = await NewInvoiceAsync(100m);
        await Assert.ThrowsAsync<DbUpdateException>(() => Fx.WithDb(async db =>
        {
            db.Payments.Add(new Payment { InvoiceId = id, Amount = 0m, PaymentDate = DateTime.UtcNow, Method = "Cash", RecordedByUserId = Fx.AdminId });
            await db.SaveChangesAsync();
            return 0;
        }));
    }

    [Fact]
    public async Task Two_simultaneous_payments_can_never_overpay()
    {
        var (_, id) = await NewInvoiceAsync(100m);

        var results = await Task.WhenAll(Pay(id, 60m), Pay(id, 60m));

        Assert.True(results.Count(r => r.Status == HttpStatusCode.OK) <= 1, "both payments were accepted");
        var paid = await Fx.WithDb(db => db.Payments.Where(p => p.InvoiceId == id).SumAsync(p => (decimal?)p.Amount));
        Assert.True((paid ?? 0m) <= 100m, $"ledger holds {paid}");
        var inv = await Fx.WithDb(db => db.Invoices.AsNoTracking().FirstAsync(i => i.Id == id));
        Assert.Equal(paid ?? 0m, inv.AmountPaid);          // invoice total always matches the ledger
    }
}
