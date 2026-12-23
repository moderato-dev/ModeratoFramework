using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;

public enum CustomerStatus
{
    Prospect,
    Active,
}

/// <summary>Storage row of the customer aggregate: identity key, so its ID is known only after the insert.</summary>
public sealed class CustomerRow
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Iban { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }

    public decimal CreditLimit { get; set; }

    public bool IsVip { get; set; }

    public CustomerStatus Status { get; set; }

    /// <summary>
    /// A small value on the customer's own table (EF Core <c>OwnsOne</c>, ADR-0050); none until it is given.
    /// </summary>
    public Address? Address { get; set; }
}

/// <summary>A postal address: an owned value mapped to columns of its owner's table.</summary>
/// <param name="Street">The street and number (personal data: audited without its value).</param>
/// <param name="City">The city.</param>
public sealed record Address(string Street, string City);

/// <summary>A row with a client-side key (known before the insert).</summary>
public sealed class NoteRow
{
    public Guid Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>A row whose entity type is audited at <see cref="AuditLevel.Off"/>.</summary>
public sealed class DraftRow
{
    public Guid Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>The banking module's DbContext: schema <c>banking</c>, outbox, audit columns on every row.</summary>
public sealed class BankingDbContext(
    DbContextOptions<BankingDbContext> options
) : DbContext(options)
{
    public const string Schema = "banking";

    public DbSet<CustomerRow> Customers => Set<CustomerRow>();

    public DbSet<NoteRow> Notes => Set<NoteRow>();

    public DbSet<DraftRow> Drafts => Set<DraftRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<CustomerRow>(customer =>
        {
            customer.ToTable("Customers");
            customer.Property(c => c.Name).HasMaxLength(100);
            customer.Property(c => c.Iban).HasMaxLength(34);
            customer.Property(c => c.CreditLimit).HasPrecision(18, 2);
            customer.OwnsOne(c => c.Address, address =>
            {
                address.Property(a => a.Street).HasColumnName("AddressStreet").HasMaxLength(100);
                address.Property(a => a.City).HasColumnName("AddressCity").HasMaxLength(100);
            });
            customer.HasAuditColumns();
        });
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.ToTable("Notes");
            note.Property(n => n.Id).ValueGeneratedNever();
            note.Property(n => n.Text).HasMaxLength(200);
            note.HasAuditColumns();
        });
        modelBuilder.Entity<DraftRow>(draft =>
        {
            draft.ToTable("Drafts");
            draft.Property(d => d.Id).ValueGeneratedNever();
            draft.Property(d => d.Text).HasMaxLength(200);
            draft.HasAuditColumns();
        });
    }
}

/// <summary>The tenant of the scope (the MultiTenancy package sets it from the request in a real host).</summary>
public sealed class FakeTenantContext(
    string? tenantId
) : ITenantContext
{
    public TenantId? TenantId { get; } = tenantId is null
        ? null
        : Moderato.MultiTenancy.Primitives.TenantId.Parse(tenantId, null);
}

/// <summary>The banking module's database, migrated as its FluentMigrator migration would.</summary>
public sealed class BankingDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public const string AuditColumns = """
        CreatedAt datetimeoffset NOT NULL, CreatedBy nvarchar(128) NULL, ChangedAt datetimeoffset NOT NULL, ChangedBy nvarchar(128) NULL
        """;

    public string ConnectionString => Database.ConnectionString;

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA banking;", cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            OutboxTableScripts.CreateV1(BankingDbContext.Schema),
            cancellationToken);
        await Sql.ExecuteAsync(connectionString, $"""
            CREATE TABLE banking.Customers (
                Id bigint IDENTITY NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL, Iban nvarchar(34) NULL, LastSeenAt datetimeoffset NULL,
                CreditLimit decimal(18, 2) NOT NULL, IsVip bit NOT NULL, Status int NOT NULL,
                AddressStreet nvarchar(100) NULL, AddressCity nvarchar(100) NULL, {AuditColumns});
            CREATE TABLE banking.Notes (Id uniqueidentifier NOT NULL PRIMARY KEY, Text nvarchar(200) NOT NULL, {AuditColumns});
            CREATE TABLE banking.Drafts (Id uniqueidentifier NOT NULL PRIMARY KEY, Text nvarchar(200) NOT NULL, {AuditColumns});
            """, cancellationToken);
    }

    /// <summary>
    /// The banking module as a host wires it: DbContext, auditing, policy, messaging with the EF Core outbox.
    /// </summary>
    public ServiceProvider CreateServices(
        FakeTimeProvider time,
        AuditLevel customerLevel = AuditLevel.Full,
        string? tenantId = TestTenants.Acme,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddScoped<ITenantContext>(_ => new FakeTenantContext(tenantId));
        services.AddDbContext<BankingDbContext>(options => options.UseSqlServer(ConnectionString));
        services.AddAuditPolicy("banking", AuditLevel.Basic, banking => banking
            .Entity(
                "customer",
                customerLevel,
                customer => customer.ExcludeValue("iban").ExcludeValue("addressStreet").Ignore("lastSeenAt"))
            .Entity("draft", AuditLevel.Off));
        services.AddMessaging("banking", m => m
            .UseEntityFrameworkOutbox<BankingDbContext>()
            .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit
                .Entity<CustomerRow>("customer", customer => customer.Id)
                .Entity<NoteRow>("note", note => note.Id)
                .Entity<DraftRow>("draft", draft => draft.Id)));
        configure?.Invoke(services);
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>
    /// The audit messages in the banking outbox, in append order, as the audit module will read them.
    /// </summary>
    public async Task<IReadOnlyList<AuditRecordedIntegrationEvent>> ReadAuditTrailAsync()
    {
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new Microsoft.Data.SqlClient.SqlCommand(
            "SELECT Body FROM banking.OutboxMessages WHERE Type = 'banking.audit-recorded.v1' ORDER BY Sequence",
            connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var records = new List<AuditRecordedIntegrationEvent>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            records.Add(
                JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(
                    (byte[])reader[0],
                    JsonSerializerOptions.Web)!);
        }

        return records;
    }

    /// <summary>The raw bodies, to prove what is not in them.</summary>
    public Task<string> ReadOutboxTextAsync() =>
        Sql.ScalarAsync<string>(
            ConnectionString,
            "SELECT COALESCE(STRING_AGG(CAST(Body AS varchar(max)), ' '), '') FROM banking.OutboxMessages");
}
