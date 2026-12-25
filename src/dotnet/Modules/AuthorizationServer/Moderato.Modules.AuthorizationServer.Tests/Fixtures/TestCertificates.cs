using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Moderato.Modules.AuthorizationServer.Tests;

internal static class TestCertificates
{
    public static X509Certificate2 Create(int validUntilYear)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(
            $"CN=until {validUntilYear}",
            key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(
            new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(validUntilYear, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    public static AuthorizationServerCertificates Both(params X509Certificate2[] certificates) =>
        new(certificates, certificates);
}
