using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Push;

/// <summary>Keeps devices in memory, for tests and small hosts without a database.</summary>
public sealed class InMemoryPushDeviceStore : IPushDeviceStore
{
    private readonly List<PushDevice> _devices = [];
    private readonly Lock _lock = new();

    /// <inheritdoc />
    public Task AddAsync(PushDevice device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        lock (_lock)
        {
            _devices.RemoveAll(d => d.Endpoint == device.Endpoint);
            _devices.Add(device);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PushDevice>> ForUserAsync(string userId, CancellationToken cancellationToken)
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<PushDevice>>([.. _devices.Where(d => d.UserId == userId)]);
    }

    /// <inheritdoc />
    public Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        lock (_lock)
            _devices.RemoveAll(d => d.Id == id);

        return Task.CompletedTask;
    }
}
