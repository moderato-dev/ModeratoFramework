using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Auditing.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AuditingEntityChanges(
    BankingDatabase database
) : IClassFixture<BankingDatabase>,
    IAsyncLifetime
{
    private const string Iban = "BE71096123456769";
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Now);
    private ServiceProvider? _services;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ServiceProvider Services => _services ??= database.CreateServices(_time);

    public async ValueTask InitializeAsync() => await database.Database.ResetAsync(cancellationToken: Token);

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
            await _services.DisposeAsync();
    }

    [Fact]
    public async Task Records_a_created_entity_with_its_store_generated_ID_and_its_values()
    {
        var id = await CreateCustomerAsync();

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(("banking", "customer", id.ToString(System.Globalization.CultureInfo.InvariantCulture), "created"),
            (record.Module, record.EntityType, record.EntityId, record.Action));
        Assert.Equal(
            [
                "creditLimit: number 2500.00",
                "iban: excluded",
                "isVip: flag true",
                "name: text Ada",
                "status: text Active"
            ],
            record.Changes.Select(Describe).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Records_a_created_entity_on_a_synchronous_save_too()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var customer = NewCustomer();
        db.Customers.Add(customer);

        SaveSynchronously(db);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(customer.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), record.EntityId);

        static void SaveSynchronously(BankingDbContext db) => db.SaveChanges();
    }

    [Fact]
    public async Task Records_the_changed_fields_with_their_old_and_new_values()
    {
        var id = await CreateCustomerAsync();
        _time.Advance(TimeSpan.FromMinutes(5));

        await ChangeCustomerAsync(id, customer =>
        {
            customer.Name = "Ada Lovelace";
            customer.CreditLimit = 3000.00m;
        });

        var record = (await database.ReadAuditTrailAsync())[^1];
        Assert.Equal(("changed", Now.AddMinutes(5)), (record.Action, record.OccurredAt));
        Assert.Equal(
            ["creditLimit: number 2500.00 -> number 3000.00", "name: text Ada -> text Ada Lovelace"],
            record.Changes.Select(Describe).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Records_the_fields_of_an_owned_value_under_its_navigation_and_property_name()
    {
        var id = await CreateCustomerAsync();

        await ChangeCustomerAsync(id, customer => customer.Address = new Address("Main street 1", "Ghent"));

        var record = (await database.ReadAuditTrailAsync())[^1];
        Assert.Equal(
            ["addressCity: text Ghent", "addressStreet: excluded"],
            record.Changes.Select(Describe).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("Main street 1", await database.ReadOutboxTextAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Records_a_changed_field_of_an_owned_value_with_its_old_and_new_value()
    {
        var id = await CreateCustomerAsync();
        await ChangeCustomerAsync(id, customer => customer.Address = new Address("Main street 1", "Ghent"));

        await ChangeCustomerAsync(id, customer => customer.Address = customer.Address! with { City = "Bruges" });

        Assert.Contains(
            "addressCity: text Ghent -> text Bruges",
            (await database.ReadAuditTrailAsync())[^1].Changes.Select(Describe));
    }

    [Fact]
    public async Task Records_a_deleted_entity_with_its_last_values()
    {
        var id = await CreateCustomerAsync();

        await ChangeCustomerAsync(id, customer => Db.Remove(customer));

        var record = (await database.ReadAuditTrailAsync())[^1];
        Assert.Equal("deleted", record.Action);
        Assert.Contains("name: text Ada -> -", record.Changes.Select(Describe));
    }

    [Fact]
    public async Task Never_stores_an_excluded_value_only_that_the_field_changed()
    {
        var id = await CreateCustomerAsync();

        await ChangeCustomerAsync(id, customer => customer.Iban = "NL91ABNA0417164300");

        Assert.Equal("iban: excluded", Describe(Assert.Single((await database.ReadAuditTrailAsync())[^1].Changes)));
        var outbox = await database.ReadOutboxTextAsync();
        Assert.DoesNotContain(Iban, outbox, StringComparison.Ordinal);
        Assert.DoesNotContain("NL91ABNA0417164300", outbox, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Records_nothing_when_only_ignored_fields_changed()
    {
        var id = await CreateCustomerAsync();

        await ChangeCustomerAsync(id, customer => customer.LastSeenAt = Now);

        Assert.Single(await database.ReadAuditTrailAsync());
    }

    [Fact]
    public async Task Records_who_and_when_without_values_at_level_Basic()
    {
        await using var scope = OpenScope("user-7");
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var noteId = Guid.CreateVersion7(Now);
        db.Notes.Add(new NoteRow { Id = noteId, Text = "Called the customer" });

        await db.SaveChangesAsync(Token);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            ("note", noteId.ToString("D"), "created", "user-7", Now),
            (record.EntityType, record.EntityId, record.Action, record.UserId, record.OccurredAt));
        Assert.Empty(record.Changes);
    }

    [Fact]
    public async Task Records_nothing_for_an_entity_audited_Off()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        db.Drafts.Add(new DraftRow { Id = Guid.CreateVersion7(Now), Text = "Draft" });

        await db.SaveChangesAsync(Token);

        Assert.Empty(await database.ReadAuditTrailAsync());
    }

    [Fact]
    public async Task Records_nothing_when_the_whole_module_is_audited_Off()
    {
        _services = database.CreateServices(_time, customerLevel: AuditLevel.Off);

        await CreateCustomerAsync();

        Assert.Empty(await database.ReadAuditTrailAsync());
    }

    [Fact]
    public async Task Records_nothing_and_saves_nothing_when_the_save_fails()
    {
        var noteId = Guid.CreateVersion7(Now);
        await Sql.ExecuteAsync(database.ConnectionString, $"""
            INSERT banking.Notes (Id, Text, CreatedAt, ChangedAt) VALUES ('{noteId}', 'Existing', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET())
            """, Token);
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        db.Customers.Add(NewCustomer());
        db.Notes.Add(new NoteRow { Id = noteId, Text = "Duplicate key" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));

        Assert.Empty(await database.ReadAuditTrailAsync());
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(database.ConnectionString, "SELECT COUNT(*) FROM banking.Customers"));
    }

    [Fact]
    public async Task Records_nothing_for_a_save_a_later_interceptor_refuses_and_leaves_the_next_save_alone()
    {
        // EF Core does not report a throw in SavingChanges as a failed save; the transaction begun for the identity
        // insert must not linger.
        await using var services = database.CreateServices(_time, configure: s =>
            s.ConfigureDbContext<BankingDbContext>(
                options => options.AddInterceptors(new RefuseCustomersNamed("Refused"))));
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var refused = NewCustomer();
        refused.Name = "Refused";
        db.Customers.Add(refused);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Token));
        db.ChangeTracker.Clear();

        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(Now), Text = "Next" });
        await db.SaveChangesAsync(Token);

        Assert.Null(db.Database.CurrentTransaction);
        Assert.Equal(["note"], (await database.ReadAuditTrailAsync()).Select(r => r.EntityType));
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(database.ConnectionString, "SELECT COUNT(*) FROM banking.Customers"));
    }

    [Fact]
    public async Task Joins_the_callers_transaction_and_rolls_back_with_it()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        await using (var transaction = await db.Database.BeginTransactionAsync(Token))
        {
            db.Customers.Add(NewCustomer());
            await db.SaveChangesAsync(Token);
            Assert.Single(await ReadUncommittedAuditTrailAsync(db));

            await transaction.RollbackAsync(Token);
        }

        Assert.Empty(await database.ReadAuditTrailAsync());
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(database.ConnectionString, "SELECT COUNT(*) FROM banking.Customers"));
    }

    [Fact]
    public async Task Joins_the_ambient_transaction_and_rolls_back_with_it()
    {
        await using var scope = OpenScope();
        using (new TransactionScope(TransactionScopeAsyncFlowOption.Enabled))
        {
            var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
            db.Customers.Add(NewCustomer());
            await db.SaveChangesAsync(Token);
            Assert.Single(await ReadUncommittedAuditTrailAsync(db));
        }

        Assert.Empty(await database.ReadAuditTrailAsync());
    }

    [Fact]
    public async Task Records_the_user_tenant_and_time_of_the_change()
    {
        await CreateCustomerAsync(userId: "user-42");

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            ("user-42", (Guid?)Guid.Parse(TestTenants.Acme), Now),
            (record.UserId, record.TenantId, record.OccurredAt));
    }

    [Fact]
    public async Task Belongs_to_the_current_audit_scope_with_its_key_parameters_and_parent()
    {
        var scopes = Services.GetRequiredService<IAuditScopeFactory>();
        using var parent = scopes.Begin("audit.customers.onboarded");
        using var action = scopes.Begin(
            "audit.customers.registered",
            new Dictionary<string, AuditValue> { ["customerName"] = "Ada" });

        await CreateCustomerAsync();

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            (action.Id.Value, parent.Id.Value, "audit.customers.registered"),
            (record.ScopeId, record.ParentScopeId, record.ScopeKey));
        Assert.Equal(new AuditWireValue("text", "Ada"), record.ScopeParameters["customerName"]);
    }

    [Fact]
    public async Task Gives_changes_outside_an_audit_scope_one_unscoped_scope_per_save()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(Now), Text = "One" });
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(Now), Text = "Two" });

        await db.SaveChangesAsync(Token);

        var records = await database.ReadAuditTrailAsync();
        Assert.Equal(2, records.Count);
        Assert.All(records, record => Assert.Equal(EntityFrameworkAuditing.UnscopedKey, record.ScopeKey));
        Assert.Single(records.Select(record => record.ScopeId).Distinct());
    }

    [Fact]
    public async Task Gives_every_record_its_own_ID()
    {
        var id = await CreateCustomerAsync();
        await ChangeCustomerAsync(id, customer => customer.Name = "Countess");

        var records = await database.ReadAuditTrailAsync();

        Assert.Equal(2, records.Select(record => record.RecordId).Distinct().Count());
    }

    private BankingDbContext Db { get; set; } = null!;

    private AsyncServiceScope OpenScope(string? userId = null)
    {
        var scope = Services.CreateAsyncScope();
        if (userId is not null)
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        return scope;
    }

    private static CustomerRow NewCustomer() => new()
    {
        Name = "Ada",
        Iban = Iban,
        CreditLimit = 2500.00m,
        IsVip = true,
        Status = CustomerStatus.Active,
    };

    private async Task<long> CreateCustomerAsync(string userId = "user-1")
    {
        await using var scope = OpenScope(userId);
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var customer = NewCustomer();
        db.Customers.Add(customer);
        await db.SaveChangesAsync(Token);
        return customer.Id;
    }

    private async Task ChangeCustomerAsync(long id, Action<CustomerRow> change, string userId = "user-2")
    {
        await using var scope = OpenScope(userId);
        Db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var customer = await Db.Customers.SingleAsync(c => c.Id == id, Token);
        change(customer);
        await Db.SaveChangesAsync(Token);
    }

    private static async Task<List<string>> ReadUncommittedAuditTrailAsync(BankingDbContext db) =>
        await db.Database.SqlQueryRaw<string>(
            "SELECT Type AS Value FROM banking.OutboxMessages WHERE Type = 'banking.audit-recorded.v1'").ToListAsync(
                Token);

    private static string Describe(AuditWireFieldChange change) => change.IsValueExcluded
        ? $"{change.Field}: excluded"
        : change.OldValue is null
            ? $"{change.Field}: {Describe(change.NewValue)}"
            : $"{change.Field}: {Describe(change.OldValue)} -> {Describe(change.NewValue)}";

    private static string Describe(AuditWireValue? value) => value is null ? "-" : $"{value.Kind} {value.Value}";

    /// <summary>
    /// Another package's guard after the audit interceptor (as the tenant write guard can be): refuses in
    /// SavingChanges.
    /// </summary>
    private sealed class RefuseCustomersNamed(
        string name
    ) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<CustomerRow>().Any(e => e.Entity.Name == name)
                ? throw new InvalidOperationException($"Customers named '{name}' are refused.")
                : ValueTask.FromResult(result);
    }
}
