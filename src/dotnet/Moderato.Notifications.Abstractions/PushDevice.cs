namespace Moderato.Notifications.Abstractions;

/// <summary>A browser or phone of a user that allowed push: what the browser handed over.</summary>
/// <param name="Id">The ID of the device.</param>
/// <param name="UserId">The user.</param>
/// <param name="Endpoint">The push service URL (HTTPS); unique per device.</param>
/// <param name="P256dh">The key of the browser, base64url.</param>
/// <param name="Auth">The auth secret, base64url.</param>
public sealed record PushDevice(
    Guid Id,
    string UserId,
    string Endpoint,
    string P256dh,
    string Auth
);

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
