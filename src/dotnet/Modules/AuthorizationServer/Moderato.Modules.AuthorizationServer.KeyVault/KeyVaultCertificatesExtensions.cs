using System.Security.Cryptography.X509Certificates;
using Azure.Core;
using Azure.Security.KeyVault.Certificates;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The authorization server's certificates from Azure Key Vault.</summary>
public static class KeyVaultCertificatesExtensions
{
    /// <summary>Reads two certificates (RSA, private key exportable) at start, each with every enabled version that has
    /// not expired: a new version next to the old one is all a rotation needs. <paramref name="credential"/> is the
    /// app's identity; it reads certificates and secrets (the private key is a secret).</summary>
    public static AuthorizationServerModuleBuilder UseKeyVaultCertificates(
        this AuthorizationServerModuleBuilder server,
        Uri vault,
        TokenCredential credential,
        string signingCertificate,
        string encryptionCertificate,
        CertificateClientOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(credential);
        ArgumentException.ThrowIfNullOrWhiteSpace(signingCertificate);
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptionCertificate);

        return server.UseCertificates(provider =>
        {
            var client = new CertificateClient(vault, credential, options ?? new CertificateClientOptions());
            var now = (provider.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
            return new AuthorizationServerCertificates(
                Read(client, signingCertificate, now),
                Read(client, encryptionCertificate, now));
        });
    }

    private static List<X509Certificate2> Read(CertificateClient client, string name, DateTimeOffset now)
    {
        var versions = client.GetPropertiesOfCertificateVersions(name)
            .Where(version => version.Enabled == true && (version.ExpiresOn is null || version.ExpiresOn > now))
            .Select(version => version.Version)
            .ToList();
        return versions.Count > 0
            ? versions.ConvertAll(version => client.DownloadCertificate(name, version).Value)
            : throw new InvalidOperationException(
                $"Key Vault {client.VaultUri} has no enabled version of the certificate '{name}' that is still valid.");
    }
}
