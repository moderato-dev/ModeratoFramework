using System.Collections.Concurrent;
using Hangfire.States;
using Hangfire.Storage;

namespace Moderato.Jobs.Hangfire.Tests.Fixtures;

/// <summary>
/// The IDs of this host's Hangfire servers, learned before anyone can see a job of theirs as processing.
/// </summary>
internal sealed class OwnServers : IApplyStateFilter
{
    private readonly ConcurrentDictionary<string, byte> _ids = new(StringComparer.Ordinal);

    public bool Contains(string serverId) => _ids.ContainsKey(serverId);

    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (context.NewState is ProcessingState processing)
        {
            _ids.TryAdd(processing.ServerId, 0);
        }
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        // Only the new state names a server.
    }
}
