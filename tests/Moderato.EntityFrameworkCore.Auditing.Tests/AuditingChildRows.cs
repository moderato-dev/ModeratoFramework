using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Auditing.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AuditingChildRows(
    BankingDatabase database
) : IClassFixture<BankingDatabase>,
    IAsyncLifetime
{
    private const string CardNumber = "6703 1111 2222 3333";
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.Database.ResetAsync(cancellationToken: Token);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_new_aggregate_records_its_rows_with_the_IDs_the_database_gave_them()
    {
        await using var services = Services();
        var (_, cards) = await CreateAsync(services);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            [
                $"cards.alerts.above [{cards[0]}/1 created]: - -> 50.00",
                $"cards.label [{cards[0]} created]: - -> Travel",
                $"cards.label [{cards[1]} created]: - -> Work",
                $"cards.limit [{cards[0]} created]: - -> 100.00",
                $"cards.limit [{cards[1]} created]: - -> 200.00",
                $"cards.number [{cards[0]} created]: excluded",
                $"cards.number [{cards[1]} created]: excluded",
            ],
            RowChanges(record));
    }

    [Fact]
    public async Task Changing_one_row_shows_the_old_and_new_value_in_the_record_of_the_aggregate()
    {
        await using var services = Services();
        var (id, cards) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => Card(customer, "Work").Limit = 250.00m);

        var record = await LastRecordAsync(count: 2);
        Assert.Equal(
            ("customer", id.ToString(CultureInfo.InvariantCulture), "changed", "audit.customers.cards-changed"),
            (record.EntityType, record.EntityId, record.Action, record.ScopeKey));
        Assert.Equal([$"cards.limit [{cards[1]} changed]: 200.00 -> 250.00"], record.Changes.Select(Describe));
    }

    [Fact]
    public async Task Adding_one_row_shows_it_as_created()
    {
        await using var services = Services();
        var (id, cards) = await CreateAsync(services);

        await ChangeAsync(
            services,
            id,
            customer => customer.Cards.Add(new Card { Label = "Home", Number = CardNumber, Limit = 5.00m }));

        var record = await LastRecordAsync(count: 2);
        Assert.Equal("changed", record.Action);
        var added = record.Changes[0].Row!.Id;
        Assert.True(long.Parse(added!, CultureInfo.InvariantCulture) > cards[1]);
        Assert.Equal(
            [
                $"cards.label [{added} created]: - -> Home",
                $"cards.limit [{added} created]: - -> 5.00",
                $"cards.number [{added} created]: excluded",
            ],
            RowChanges(record));
    }

    [Fact]
    public async Task Removing_one_row_shows_it_as_deleted_with_its_last_values_and_its_own_rows()
    {
        await using var services = Services();
        var (id, cards) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => customer.Cards.Remove(Card(customer, "Travel")));

        var record = await LastRecordAsync(count: 2);
        Assert.Equal("changed", record.Action);
        Assert.Equal(
            [
                $"cards.alerts.above [{cards[0]}/1 deleted]: 50.00 -> -",
                $"cards.label [{cards[0]} deleted]: Travel -> -",
                $"cards.limit [{cards[0]} deleted]: 100.00 -> -",
                $"cards.number [{cards[0]} deleted]: excluded",
            ],
            RowChanges(record));
    }

    [Fact]
    public async Task A_changed_row_of_a_row_is_found_when_nothing_above_it_changed()
    {
        await using var services = Services();
        var (id, cards) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => Card(customer, "Travel").Alerts[0].Above = 75.00m);

        Assert.Equal(
            [$"cards.alerts.above [{cards[0]}/1 changed]: 50.00 -> 75.00"],
            (await LastRecordAsync(count: 2)).Changes.Select(Describe));
    }

    [Fact]
    public async Task A_row_replaced_by_one_with_the_same_key_is_a_changed_row()
    {
        await using var services = Services();
        var (id, cards) = await CreateAsync(services);

        await ChangeAsync(services, id, customer =>
        {
            var alerts = Card(customer, "Travel").Alerts;
            alerts.Clear();
            alerts.Add(new CardAlert { Id = 1, Above = 60.00m });
        });

        Assert.Equal(
            [$"cards.alerts.above [{cards[0]}/1 changed]: 50.00 -> 60.00"],
            (await LastRecordAsync(count: 2)).Changes.Select(Describe));
    }

    [Fact]
    public async Task A_field_the_policy_leaves_out_never_appears()
    {
        await using var services = Services();
        var (id, _) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => Card(customer, "Work").Number = "6703 9999 8888 7777");
        await ChangeAsync(services, id, customer => Card(customer, "Work").Uses = 3);

        Assert.Equal("cards.number", Assert.Single((await LastRecordAsync(count: 2)).Changes).Field);
        var outbox = await database.ReadOutboxTextAsync();
        Assert.DoesNotContain(CardNumber, outbox, StringComparison.Ordinal);
        Assert.DoesNotContain("6703 9999 8888 7777", outbox, StringComparison.Ordinal);
        Assert.DoesNotContain("cards.uses", outbox, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rows_the_policy_ignores_as_a_whole_leave_no_record()
    {
        await using var services = Services(customer => customer.Ignore("cards"));
        var (id, _) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => customer.Cards.Clear());

        Assert.Empty(RowChanges(Assert.Single(await database.ReadAuditTrailAsync())));
    }

    [Fact]
    public async Task Rows_without_values_as_a_whole_show_only_which_fields_changed()
    {
        await using var services = Services(customer => customer.ExcludeValue("cards"));
        var (id, _) = await CreateAsync(services);

        await ChangeAsync(services, id, customer => Card(customer, "Work").Limit = 250.00m);

        Assert.Equal(["cards.limit [ changed]: excluded"], (await LastRecordAsync(count: 2)).Changes.Select(Describe));
    }

    [Fact]
    public async Task An_added_row_without_a_field_to_record_still_shows()
    {
        await using var services = Services(customer => customer.Ignore("cards.alerts.above"));

        var (_, cards) = await CreateAsync(services);

        Assert.Contains(
            $"cards.alerts [{cards[0]}/1 created]: - -> -",
            RowChanges(Assert.Single(await database.ReadAuditTrailAsync())));
    }

    private ServiceProvider Services(Action<AuditEntityBuilder>? customerFields = null) =>
        database.CreateServices(_time, customerFields: customerFields);

    private static Card Card(CustomerRow customer, string label) => customer.Cards.Single(card => card.Label == label);

    private static async Task<(long Id, long[] Cards)> CreateAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var customer = new CustomerRow { Name = "Ada", CreditLimit = 1m };
        customer.Cards.Add(
            new Card
            {
                Label = "Travel",
                Number = CardNumber,
                Limit = 100.00m,
                Alerts = { new CardAlert { Id = 1, Above = 50.00m } },
            });
        customer.Cards.Add(new Card { Label = "Work", Number = CardNumber, Limit = 200.00m });
        db.Customers.Add(customer);
        await db.SaveChangesAsync(Token);
        return (customer.Id, [Card(customer, "Travel").Id, Card(customer, "Work").Id]);
    }

    private static async Task ChangeAsync(ServiceProvider services, long id, Action<CustomerRow> change)
    {
        await using var scope = services.CreateAsyncScope();
        using var action = scope.ServiceProvider.GetRequiredService<IAuditScopeFactory>()
            .Begin("audit.customers.cards-changed");
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        change(await db.Customers.SingleAsync(customer => customer.Id == id, Token));
        await db.SaveChangesAsync(Token);
    }

    private async Task<AuditRecordedIntegrationEvent> LastRecordAsync(int count)
    {
        var records = await database.ReadAuditTrailAsync();
        Assert.Equal(count, records.Count);
        return records[^1];
    }

    private static IEnumerable<string> RowChanges(AuditRecordedIntegrationEvent record) =>
        record.Changes.Where(change => change.Row is not null).Select(Describe).Order(StringComparer.Ordinal);

    private static string Describe(AuditWireFieldChange change)
    {
        var values = change.IsValueExcluded
            ? "excluded"
            : $"{change.OldValue?.Value ?? "-"} -> {change.NewValue?.Value ?? "-"}";
        return $"{change.Field} [{change.Row?.Id} {change.Row?.Action}]: {values}";
    }
}
