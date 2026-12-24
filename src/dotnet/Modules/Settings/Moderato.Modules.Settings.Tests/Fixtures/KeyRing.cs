using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Settings.Tests.Fixtures;

// A key ring outside the database that instances of an app share.
public sealed class KeyRing : IXmlRepository, IDisposable
{
    private readonly ConcurrentQueue<XElement> _keys = new();
    private readonly X509Certificate2 _certificate = CreateCertificate();

    public IReadOnlyCollection<XElement> GetAllElements() => [.. _keys.Select(key => new XElement(key))];

    public void StoreElement(XElement element, string friendlyName) => _keys.Enqueue(new XElement(element));

    public void AddTo(IServiceCollection services, bool isProtected = true)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("shop");
        services.Configure<KeyManagementOptions>(options => options.XmlRepository = this);
        if (isProtected)
            dataProtection.ProtectKeysWithCertificate(_certificate);
    }

    public void Dispose() => _certificate.Dispose();

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=shop", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }
}
