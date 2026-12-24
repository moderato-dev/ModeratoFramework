using System.Collections.Concurrent;
using Moderato.Auditing.Abstractions;

namespace Moderato.Modules.Tenants.Tests.Fixtures;

public sealed class RecordedSecurityEvents : ISecurityEventRecorder
{
    private readonly ConcurrentQueue<SecurityEvent> _events = [];

    public IReadOnlyList<SecurityEvent> All => [.. _events];

    public Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
    {
        _events.Enqueue(securityEvent);
        return Task.CompletedTask;
    }
}
