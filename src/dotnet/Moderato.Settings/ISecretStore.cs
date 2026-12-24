namespace Moderato.Settings;

/// <summary>Where the values of secret settings are kept (ADR-0058). The host chooses one, there is no default:
/// <c>UseDatabaseSecretStore()</c> of the settings module, <c>AddAzureKeyVaultSecretStore()</c>, or an own adapter with
/// <see cref="SecretStoreServiceCollectionExtensions.AddSecretStore"/>. Singleton. Never put a value in a log or an
/// exception.</summary>
public interface ISecretStore
{
    /// <summary>The longest <c>name</c>.</summary>
    public const int NameMaxLength = 330;

    /// <summary>Stores the value, or replaces the one of that name; also after a delete.</summary>
    /// <param name="name">Any characters, case-sensitive: <c>Tenant/&lt;tenant ID&gt;/Shop:Mail:Password</c>.</param>
    /// <param name="value">The secret.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task SetAsync(string name, string value, CancellationToken cancellationToken);

    /// <summary>The value, or <see langword="null"/> when there is none.</summary>
    /// <param name="name">The name.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<string?> FindAsync(string name, CancellationToken cancellationToken);

    /// <summary>Deletes the value; does nothing when there is none.</summary>
    /// <param name="name">The name.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task DeleteAsync(string name, CancellationToken cancellationToken);
}
