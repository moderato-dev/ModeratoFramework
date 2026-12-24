using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.Security.KeyVault.Secrets;

namespace Moderato.Settings.AzureKeyVault;

internal sealed class AzureKeyVaultSecretStore(
    SecretClient client,
    string namePrefix,
    TimeProvider time
) : ISecretStore
{
    private const int NotFound = 404;
    private const int Conflict = 409;
    private const int MaxAttempts = 10;
    private const int TagMaxLength = 256;

    private static readonly TimeSpan RecoveryPollInterval = TimeSpan.FromSeconds(1);

    public async Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        // The vault's own name is a hash: the tag tells an operator which setting it is.
        var secret = new KeyVaultSecret(NameInVault(name), value)
        {
            Properties = { Tags = { ["moderato-setting"] = name[..Math.Min(name.Length, TagMaxLength)] } },
        };
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await client.SetSecretAsync(secret, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (RequestFailedException exception) when (exception.Status == Conflict && attempt < MaxAttempts)
            {
                // A deleted secret keeps its name until the vault purges it: recover it, then replace the value.
                await RecoverAsync(secret.Name, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task<string?> FindAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            var secret = await client.GetSecretAsync(NameInVault(name), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return secret.Value.Value;
        }
        catch (RequestFailedException exception) when (exception.Status == NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await client.StartDeleteSecretAsync(NameInVault(name), cancellationToken).ConfigureAwait(false);
        }
        catch (RequestFailedException exception) when (exception.Status == NotFound)
        {
            // Nothing to delete.
        }
    }

    // Key Vault allows 127 letters, digits and dashes, and ignores case.
    private string NameInVault(string name) =>
        $"{namePrefix}-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))}";

    private async Task RecoverAsync(string nameInVault, CancellationToken cancellationToken)
    {
        try
        {
            await client.StartRecoverDeletedSecretAsync(nameInVault, cancellationToken).ConfigureAwait(false);
        }
        catch (RequestFailedException exception) when (exception.Status is NotFound or Conflict)
        {
            // Still being deleted, or already being recovered.
        }

        await Task.Delay(RecoveryPollInterval, time, cancellationToken).ConfigureAwait(false);
    }
}
