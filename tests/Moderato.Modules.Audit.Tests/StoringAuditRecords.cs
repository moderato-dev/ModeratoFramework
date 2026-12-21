using Moderato.Messaging;
using Moderato.Modules.Audit.Tests.Fixtures;

namespace Moderato.Modules.Audit.Tests;

/// <summary>
/// The audit module receives records at least once, from the relay in host scope; the pump restores the tenant of the
/// message. Each record is stored exactly once, with the tenant it carries; a record that does not fit its message is
/// dead-lettered.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StoringAuditRecords(
    AuditDatabase database
) : IClassFixture<AuditDatabase>,
    IAsyncLifetime
{
    private AuditApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await AuditApp.StartAsync(database.ConnectionString);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Stores_a_delivered_record_with_its_tenant()
    {
        var record = Records.Note(_app.Time, tenantId: "acme");

        var delivered = await _app.DeliverAsync(record, tenantId: "acme");

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal("acme", await TenantOfAsync(record.RecordId));
    }

    [Fact]
    public async Task A_redelivered_message_is_stored_once()
    {
        var record = Records.Note(_app.Time);
        var messageId = Guid.CreateVersion7(_app.Time.GetUtcNow());

        var first = await _app.DeliverAsync(record, "acme", messageId);
        var again = await _app.DeliverAsync(record, "acme", messageId);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (first.Status, again.Status));
        Assert.Equal(1, await CountAsync(record.RecordId));
    }

    [Fact]
    public async Task The_same_record_in_another_message_is_stored_once()
    {
        var record = Records.Note(_app.Time);

        var first = await _app.DeliverAsync(record, "acme");
        var republished = await _app.DeliverAsync(record, "acme");

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Handled), (first.Status, republished.Status));
        Assert.Equal(1, await CountAsync(record.RecordId));
    }

    [Fact]
    public async Task Stores_a_record_of_host_scope_work_without_a_tenant()
    {
        var record = Records.Note(_app.Time, tenantId: null);

        var delivered = await _app.DeliverAsync(record, tenantId: null);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal(1, await CountAsync(record.RecordId));
        Assert.Null(await TenantOfAsync(record.RecordId));
    }

    [Fact]
    public async Task Stores_the_tenant_of_a_record_made_during_host_maintenance()
    {
        // BypassForHostMaintenance: a host-scope save of acme's rows; the message has no tenant, the record names it.
        var record = Records.Note(_app.Time, tenantId: "acme");

        var delivered = await _app.DeliverAsync(record, tenantId: null);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal("acme", await TenantOfAsync(record.RecordId));
    }

    [Fact]
    public async Task Rejects_a_record_of_another_tenant_than_its_message()
    {
        var record = Records.Note(_app.Time, tenantId: "globex");

        var delivered = await _app.DeliverAsync(record, tenantId: "acme");

        Assert.Equal(DeliveryStatus.Rejected, delivered.Status);
        Assert.StartsWith("audit.record-of-other-tenant", delivered.Reason, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync(record.RecordId));
    }

    [Fact]
    public async Task Rejects_a_record_of_another_module_than_its_publisher()
    {
        var record = Records.Note(_app.Time, module: "banking");

        var delivered = await _app.DeliverAsync(record, "acme");

        Assert.Equal(DeliveryStatus.Rejected, delivered.Status);
        Assert.StartsWith("audit.record-of-other-module", delivered.Reason, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync(record.RecordId));
    }

    [Fact]
    public async Task Rejects_a_record_it_cannot_read()
    {
        var record = Records.Note(_app.Time, action: "renamed");

        var delivered = await _app.DeliverAsync(record, "acme");

        Assert.Equal(DeliveryStatus.Rejected, delivered.Status);
        Assert.StartsWith("audit.record-unreadable", delivered.Reason, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync(record.RecordId));
    }

    [Fact]
    public async Task Rejects_a_record_too_long_to_store()
    {
        var record = Records.Note(_app.Time, entityId: new string('7', 201));

        var delivered = await _app.DeliverAsync(record, "acme");

        Assert.Equal(DeliveryStatus.Rejected, delivered.Status);
        Assert.StartsWith("audit.record-unreadable", delivered.Reason, StringComparison.Ordinal);
    }

    private Task<int> CountAsync(Guid recordId) =>
        database.ScalarAsync<int>("SELECT COUNT(*) FROM audit.AuditRecords WHERE RecordId = @id", ("@id", recordId));

    private async Task<string?> TenantOfAsync(Guid recordId) =>
        await database.ScalarAsync<object>(
            "SELECT TenantId FROM audit.AuditRecords WHERE RecordId = @id",
            ("@id", recordId)) as string;
}
