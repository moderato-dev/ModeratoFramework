using System.Text.Json;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Messaging;

namespace Banking.IntegrationTests.Flows;

/// <summary>
/// Account opened → outbox → <c>RecordAccountOpened</c> (inbox) → primary account recorded and, for the first account,
/// the welcome bonus job scheduled a week later by the timeout on <c>banking.welcome-bonus-due.v1</c> (ADR-0041;
/// ADR-0021: scheduled by a subscriber, not by the use case).
/// </summary>
[Trait("Category", "slow")]
public sealed class WelcomingANewCustomer(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static readonly string Subscription = "banking." + AccountOpenedIntegrationEvent.MessageType;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_account_becomes_the_primary_account_and_gets_the_welcome_bonus_a_week_later()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Ada Lovelace");
        var accountId = await teller.OpenAccountAsync(customerId);

        // <snippet:relay-and-jobs>
        await api.RelayAsync(Cancellation); // every module's outbox to its subscribers
        await api.Jobs.AdvanceAsync(
            TimeSpan.FromDays(AccountConstants.WelcomeBonusDelayInDays) - TimeSpan.FromMinutes(1),
            api.Time.Advance,
            Cancellation);
        var beforeTheWeek = await teller.GetJsonAsync($"/api/banking/accounts/{accountId}");
        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(1), api.Time.Advance, Cancellation);
        // </snippet:relay-and-jobs>

        var customer = await teller.GetJsonAsync($"/api/banking/customers/{customerId}");
        var account = await teller.GetJsonAsync($"/api/banking/accounts/{accountId}");
        Assert.Equal(accountId.Value, customer.GetProperty("primaryAccountId").GetGuid());
        Assert.Equal(
            (0m, AccountConstants.WelcomeBonus),
            (beforeTheWeek.GetProperty("balance").GetDecimal(), account.GetProperty("balance").GetDecimal()));
    }

    [Fact]
    public async Task A_second_account_earns_no_welcome_bonus()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Grace Hopper");
        var first = await teller.OpenAccountAsync(customerId, "First");
        var second = await teller.OpenAccountAsync(customerId, "Second");

        await api.RelayAsync(Cancellation);
        await api.Jobs.AdvanceAsync(
            TimeSpan.FromDays(AccountConstants.WelcomeBonusDelayInDays + 1),
            api.Time.Advance,
            Cancellation);

        Assert.Equal(
            first.Value,
            (await teller.GetJsonAsync(
                $"/api/banking/customers/{customerId}")).GetProperty("primaryAccountId").GetGuid());
        Assert.Equal(
            0m,
            (await teller.GetJsonAsync($"/api/banking/accounts/{second}")).GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task An_event_delivered_twice_is_handled_once()
    {
        var envelope = Envelope(customerId: await RegisteredCustomerAsync("Barbara Liskov"));
        var pump = api.Services.GetRequiredService<IMessagePump>();

        var first = await pump.DeliverAsync(Subscription, envelope, deliveryCount: 1, Cancellation);
        var second = await pump.DeliverAsync(Subscription, envelope, deliveryCount: 2, Cancellation);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (first.Status, second.Status));
    }

    [Fact]
    public async Task An_event_about_a_customer_that_does_not_exist_is_rejected_to_the_dead_letters()
    {
        var pump = api.Services.GetRequiredService<IMessagePump>();

        var result = await pump.DeliverAsync(
            Subscription,
            Envelope(customerId: 999_999),
            deliveryCount: 1,
            Cancellation);

        Assert.Equal(DeliveryStatus.Rejected, result.Status);
        Assert.StartsWith("customers.not-found", result.Reason, StringComparison.Ordinal);
    }

    private async Task<long> RegisteredCustomerAsync(string name)
    {
        using var teller = api.Teller();
        return (await teller.RegisterCustomerAsync(name)).Value;
    }

    private MessageEnvelope Envelope(long customerId) => new()
    {
        MessageId = Guid.CreateVersion7(api.Time.GetUtcNow()),
        Type = AccountOpenedIntegrationEvent.MessageType,
        Source = "banking",
        OccurredAt = api.Time.GetUtcNow(),
        Body = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                accountId = Guid.CreateVersion7(
                api.Time.GetUtcNow()),
                customerId,
                openedAt = api.Time.GetUtcNow(),
                isFirstAccount = false
            },
            JsonSerializerOptions.Web),
        Headers = new Dictionary<string, string> { [ContextHeaders.TenantId] = BankingApi.Acme },
        PartitionKey = customerId.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
