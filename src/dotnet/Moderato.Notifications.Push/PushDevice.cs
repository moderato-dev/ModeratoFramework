using Moderato.WebPush;

namespace Moderato.Notifications.Push;

/// <summary>A browser or phone of a user that allowed push.</summary>
/// <param name="Id">The ID of the device.</param>
/// <param name="UserId">The user.</param>
/// <param name="Subscription">What the browser handed over.</param>
public sealed record PushDevice(Guid Id, string UserId, WebPushSubscription Subscription);

/// <summary>Stores the push devices of users; the app connects its database. Managing the devices in the UI comes
/// later.</summary>
public interface IPushDeviceStore
{
    /// <summary>Saves a device; the same endpoint replaces the earlier one.</summary>
    /// <param name="device">The device.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task.</returns>
    Task AddAsync(PushDevice device, CancellationToken cancellationToken);

    /// <summary>Reads the devices of a user.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The devices.</returns>
    Task<IReadOnlyList<PushDevice>> ForUserAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Removes a device, for example when the push service says it is gone.</summary>
    /// <param name="id">The device.</param>
    /// <param name="cancellationToken">Cancels the remove.</param>
    /// <returns>A task.</returns>
    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}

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
            _devices.RemoveAll(d => d.Subscription.Endpoint == device.Subscription.Endpoint);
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
