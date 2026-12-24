using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Auditing.Tests;

public sealed class RegisteringEntityFrameworkAuditing
{
    [Fact]
    public void Publishes_the_modules_audit_records_under_its_own_message_type()
    {
        using var provider = Build(audit => audit.Entity<CustomerRow>("customer", c => c.Id));

        var publication = Assert.Single(provider.GetRequiredService<IMessagingRegistry>().Publications);

        Assert.Equal(("banking", "banking.audit-recorded.v1"), (publication.Module, publication.MessageType));
        Assert.True(publication.EventType.IsAssignableTo(typeof(AuditRecordedIntegrationEvent)));
    }

    [Fact]
    public void Registers_the_modules_audit_record_sink_keyed_and_scoped()
    {
        using var provider = Build(audit => audit.Entity<CustomerRow>("customer", c => c.Id));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredKeyedService<IAuditRecordSink>("banking"));
    }

    [Fact]
    public void Lists_the_audited_types_of_the_DbContext()
    {
        using var audited = Build(audit => audit.Entity<CustomerRow>("customer", c => c.Id));
        using var notAudited = new ServiceCollection().BuildServiceProvider();

        Assert.Equal([typeof(CustomerRow)], EntityFrameworkAuditing.AuditedTypes<BankingDbContext>(audited));
        Assert.Empty(EntityFrameworkAuditing.AuditedTypes<BankingDbContext>(notAudited));
    }

    [Fact]
    public void Rejects_a_row_type_registered_twice() =>
        Assert.Throws<InvalidOperationException>(() => Build(audit => audit
            .Entity<CustomerRow>("customer", c => c.Id)
            .Entity<CustomerRow>("client", c => c.Id)));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Rejects_an_empty_entity_type_key(string entityType) =>
        Assert.Throws<ArgumentException>(() => Build(audit => audit.Entity<CustomerRow>(entityType, c => c.Id)));

    [Fact]
    public void Rejects_a_field_name_for_a_property_the_row_does_not_have() =>
        Assert.Throws<ArgumentException>(
            () => Build(
                audit => audit.Entity<CustomerRow>(
                    "customer",
                    c => c.Id,
                    customer => customer.Field("Nickname", "nickname"))));

    private static ServiceProvider Build(Action<AuditedEntitiesBuilder> configure)
    {
        var services = new ServiceCollection();
        services.AddDbContext<BankingDbContext>(
            options => options.UseSqlServer("Server=unused;Database=unused;TrustServerCertificate=True"));
        services.AddMessaging(
            "banking",
            m => m.UseEntityFrameworkOutbox<BankingDbContext>().UseEntityFrameworkAuditing<BankingDbContext>(
                configure));
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}

/// <summary>The always-on "created/changed by and when" columns of a row (no database needed).</summary>
public sealed class MappingAuditColumns : IDisposable
{
    private readonly BankingDbContext _db = new(new DbContextOptionsBuilder<BankingDbContext>()
        .UseSqlServer("Server=unused;Database=unused;TrustServerCertificate=True").Options);

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("CreatedAt", "datetimeoffset", false)]
    [InlineData("CreatedBy", "nvarchar(128)", true)]
    [InlineData("ChangedAt", "datetimeoffset", false)]
    [InlineData("ChangedBy", "nvarchar(128)", true)]
    public void Adds_the_columns_as_shadow_properties(string column, string type, bool isNullable)
    {
        var table = Assert.Single(_db.Model.GetRelationalModel().Tables, t => t.Name == "Customers");
        var mapped = table.FindColumn(column);

        Assert.NotNull(mapped);
        Assert.Equal((type, isNullable), (mapped.StoreType, mapped.IsNullable));
        Assert.True(_db.Model.FindEntityType(typeof(CustomerRow))!.FindProperty(column)!.IsShadowProperty());
    }
}
