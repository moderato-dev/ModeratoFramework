using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.EntityFrameworkCore.Auditing;

internal sealed class AuditRecorder<TDbContext>(
    string module,
    IServiceProvider scope
) : IAuditRecorder
    where TDbContext : DbContext
{
    public void Record(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Custom,
        AuditSubject? subject = null) =>
        scope.GetRequiredKeyedService<IAuditRecordSink>(module).Add(NewRecord(key, parameters, category, subject));

    public async Task RecordAndSaveAsync(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Custom,
        AuditSubject? subject = null,
        CancellationToken cancellationToken = default)
    {
        await SaveAtOnceAsync(NewRecord(key, parameters, category, subject), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RecordCurrentScopeAndSaveAsync(
        string entityType,
        string? entityId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        _ = scope.GetRequiredService<IAuditContext>().Current
            ?? throw new InvalidOperationException("A read is recorded inside an audit scope (.AuditedRead(...)).");
        var now = scope.GetRequiredService<TimeProvider>().GetUtcNow();
        var record = AuditRecordHeader.Of(scope, now, scope.GetService<ICurrentUser>()).ToRecord(
            Guid.CreateVersion7(now),
            module,
            entityType,
            entityId,
            AuditAction.Read);
        await SaveAtOnceAsync(record, cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveAtOnceAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        var headers = scope.GetRequiredService<IContextPropagator>().Capture();
        await using var own = scope.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var services = own.ServiceProvider;
        using var restored = services.GetRequiredService<IContextPropagator>().Restore(headers, services);
        services.GetRequiredKeyedService<IAuditRecordSink>(module).Add(record);
        await services.GetRequiredService<TDbContext>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private AuditRecord NewRecord(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters,
        AuditCategory category,
        AuditSubject? subject)
    {
        using var action = scope.GetRequiredService<IAuditScopeFactory>().Begin(key, parameters, category);
        var now = scope.GetRequiredService<TimeProvider>().GetUtcNow();
        return AuditRecordHeader.Of(scope, now, scope.GetService<ICurrentUser>()).ToRecord(
            Guid.CreateVersion7(now),
            module,
            subject?.EntityType,
            subject?.EntityId,
            category == AuditCategory.Read ? AuditAction.Read : AuditAction.Recorded);
    }
}
