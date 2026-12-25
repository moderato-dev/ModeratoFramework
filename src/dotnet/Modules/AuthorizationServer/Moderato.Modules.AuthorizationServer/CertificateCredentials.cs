using System.Security.Cryptography.X509Certificates;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;

namespace Moderato.Modules.AuthorizationServer;

internal static class CertificateCredentials
{
    public static void AddTo(OpenIddictServerOptions server, AuthorizationServerCertificates certificates)
    {
        foreach (var certificate in certificates.Signing)
        {
            server.SigningCredentials.Add(
                new SigningCredentials(KeyOf(certificate, certificates), SecurityAlgorithms.RsaSha256));
        }

        foreach (var certificate in certificates.Encryption)
        {
            server.EncryptionCredentials.Add(
                new EncryptingCredentials(
                    KeyOf(certificate, certificates),
                    SecurityAlgorithms.RsaOAEP,
                    SecurityAlgorithms.Aes256CbcHmacSha512));
        }
    }

    // OpenIddict makes tokens with the first of each list. Runs after it has sorted them.
    public static void PutOnlyReadingLast(OpenIddictServerOptions server)
    {
        PutLast(server.SigningCredentials, credentials => credentials.Key is OnlyReadingKey);
        PutLast(server.EncryptionCredentials, credentials => credentials.Key is OnlyReadingKey);
    }

    private static void PutLast<T>(List<T> credentials, Func<T, bool> isLast)
    {
        T[] sorted = [.. credentials.OrderBy(isLast)];
        credentials.Clear();
        credentials.AddRange(sorted);
    }

    private static X509SecurityKey KeyOf(X509Certificate2 certificate, AuthorizationServerCertificates certificates)
    {
        using var key = certificate.GetRSAPrivateKey();
        if (key is null)
        {
            throw new InvalidOperationException(
                $"The certificate '{certificate.Subject}' ({certificate.Thumbprint}) of the authorization server is "
                + "not an RSA certificate with its private key.");
        }

        return certificates.OnlyReading.Any(reading => reading.Thumbprint == certificate.Thumbprint)
            ? new OnlyReadingKey(certificate)
            : new X509SecurityKey(certificate);
    }

    private sealed class OnlyReadingKey(
        X509Certificate2 certificate
    ) : X509SecurityKey(certificate);
}
