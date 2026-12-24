using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Identity.Tests;

internal sealed class RecordedSecurityEvents : ISecurityEventRecorder
{
    private readonly List<SecurityEvent> _events = [];

    public IReadOnlyList<SecurityEvent> All
    {
        get
        {
            lock (_events)
                return [.. _events];
        }
    }

    public Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken = default)
    {
        lock (_events)
            _events.Add(securityEvent);
        return Task.CompletedTask;
    }
}
