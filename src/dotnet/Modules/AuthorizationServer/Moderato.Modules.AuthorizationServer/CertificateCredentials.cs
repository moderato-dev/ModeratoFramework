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
                new SigningCredentials(KeyOf(certificate), SecurityAlgorithms.RsaSha256));
        }

        foreach (var certificate in certificates.Encryption)
        {
            server.EncryptionCredentials.Add(
                new EncryptingCredentials(
                    KeyOf(certificate),
                    SecurityAlgorithms.RsaOAEP,
                    SecurityAlgorithms.Aes256CbcHmacSha512));
        }
    }

    private static X509SecurityKey KeyOf(X509Certificate2 certificate)
    {
        using var key = certificate.GetRSAPrivateKey();
        return key is not null
            ? new X509SecurityKey(certificate)
            : throw new InvalidOperationException(
                $"The certificate '{certificate.Subject}' ({certificate.Thumbprint}) of the authorization server is "
                + "not an RSA certificate with its private key.");
    }
}
