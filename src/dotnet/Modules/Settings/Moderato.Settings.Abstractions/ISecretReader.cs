namespace Moderato.Settings.Abstractions;

/// <summary>Reads the value of a secret setting (singleton). Read it where it is used; never log it, return it from an
/// API or keep it.</summary>
public interface ISecretReader
{
    /// <summary>The current value.</summary>
    /// <param name="reference">The property of the settings class.</param>
    /// <param name="cancellationToken">Cancels the call to the store.</param>
    /// <exception cref="InvalidOperationException">The secret is gone from the store: an admin sets it again.
    /// </exception>
    Task<string> ReadAsync(SecretReference reference, CancellationToken cancellationToken);
}
