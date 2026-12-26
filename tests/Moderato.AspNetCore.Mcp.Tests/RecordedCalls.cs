using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.AspNetCore.Mcp.Tests;

internal sealed record RecordedCall(
    string Module,
    string Key,
    AuditValue Tool,
    string? AiModel,
    string? UserId,
    WorkOrigin Origin
);

internal sealed class RecordedCalls
{
    private readonly ConcurrentQueue<RecordedCall> _calls = new();

    public IReadOnlyCollection<RecordedCall> All => _calls;

    public Exception? Failure { get; set; }

    public IAuditRecorder For(string module, IServiceProvider scope) => new Recorder(
        this,
        module,
        scope.GetRequiredService<IAuditScopeFactory>(),
        scope.GetRequiredService<ICurrentUser>(),
        scope.GetRequiredService<ICurrentOrigin>());

    private sealed class Recorder(
        RecordedCalls recorded,
        string module,
        IAuditScopeFactory scopes,
        ICurrentUser user,
        ICurrentOrigin origin
    ) : IAuditRecorder
    {
        public void Record(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null) =>
            throw new NotSupportedException();

        public Task RecordAndSaveAsync(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null,
            CancellationToken cancellationToken = default)
        {
            if (recorded.Failure is { } failure)
                throw failure;

            recorded._calls.Enqueue(new RecordedCall(
                module,
                key,
                parameters!["tool"],
                scopes.Current!.Extensions.TryGetValue("aiModel", out var model) ? (string)model.Value : null,
                user.UserId,
                origin.Origin));
            return Task.CompletedTask;
        }

        public Task RecordCurrentScopeAndSaveAsync(
            string entityType,
            string? entityId = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
