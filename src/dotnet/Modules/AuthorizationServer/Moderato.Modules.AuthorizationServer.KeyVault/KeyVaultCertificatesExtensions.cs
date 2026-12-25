using System.Security.Cryptography.X509Certificates;
using Azure.Core;
using Azure.Security.KeyVault.Certificates;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The authorization server's certificates from Azure Key Vault.</summary>
public static class KeyVaultCertificatesExtensions
{
    /// <summary>Reads two certificates (RSA, private key exportable) at start, each with every enabled version that has
    /// not expired. A version younger than <paramref name="newVersionMakesTokensAfter"/> only reads tokens: restart
    /// every instance within that time after a rotation (<see cref="TimeSpan.Zero"/>: one instance).
    /// <paramref name="credential"/> is the app's identity; it reads certificates and secrets (the private key is a
    /// secret).</summary>
    public static AuthorizationServerModuleBuilder UseKeyVaultCertificates(
        this AuthorizationServerModuleBuilder server,
        Uri vault,
        TokenCredential credential,
        string signingCertificate,
        string encryptionCertificate,
        TimeSpan newVersionMakesTokensAfter,
        CertificateClientOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(credential);
        ArgumentException.ThrowIfNullOrWhiteSpace(signingCertificate);
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptionCertificate);
        ArgumentOutOfRangeException.ThrowIfLessThan(newVersionMakesTokensAfter, TimeSpan.Zero);

        return server.UseCertificates(provider =>
        {
            var client = new CertificateClient(vault, credential, options ?? new CertificateClientOptions());
            var now = (provider.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
            var signing = Read(client, signingCertificate, now);
            var encryption = Read(client, encryptionCertificate, now);
            return new AuthorizationServerCertificates(
                [.. signing.Select(version => version.Certificate)],
                [.. encryption.Select(version => version.Certificate)])
            {
                OnlyReading =
                [
                    .. OnlyReading(signing, now - newVersionMakesTokensAfter),
                    .. OnlyReading(encryption, now - newVersionMakesTokensAfter),
                ],
            };
        });
    }

    // When every version is new, the oldest makes the tokens: the other instances have that one first.
    private static IEnumerable<X509Certificate2> OnlyReading(
        IReadOnlyList<LoadedVersion> versions,
        DateTimeOffset createdBefore)
    {
        var oldest = versions.Min(version => version.CreatedOn);
        return versions
            .Where(version => version.CreatedOn > createdBefore && version.CreatedOn > oldest)
            .Select(version => version.Certificate);
    }

    private static List<LoadedVersion> Read(CertificateClient client, string name, DateTimeOffset now)
    {
        var versions = client.GetPropertiesOfCertificateVersions(name)
            .Where(version => version.Enabled == true && (version.ExpiresOn is null || version.ExpiresOn > now))
            .ToList();
        return versions.Count > 0
            ? versions.ConvertAll(
                version => new LoadedVersion(
                    client.DownloadCertificate(name, version.Version).Value,
                    version.CreatedOn ?? now))
            : throw new InvalidOperationException(
                $"Key Vault {client.VaultUri} has no enabled version of the certificate '{name}' that is still valid.");
    }

    private sealed record LoadedVersion(X509Certificate2 Certificate, DateTimeOffset CreatedOn);
}
