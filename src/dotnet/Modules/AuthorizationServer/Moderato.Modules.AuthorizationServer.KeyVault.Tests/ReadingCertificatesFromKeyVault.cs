using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Security.KeyVault.Certificates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Moderato.Modules.AuthorizationServer.KeyVault.Tests;

public sealed class ReadingCertificatesFromKeyVault
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset NextYear = Now.AddYears(1);
    private static readonly TimeSpan MakesTokensAfter = TimeSpan.FromDays(14);

    [Fact]
    public void Every_enabled_version_that_has_not_expired_is_active_with_its_private_key()
    {
        using var vault = new FakeVault();
        vault.Add("signing", "v1", NextYear);
        vault.Add("signing", "v2", NextYear.AddYears(1));
        vault.Add("signing", "disabled", NextYear, isEnabled: false);
        vault.Add("signing", "expired", Now.AddDays(-1));
        vault.Add("encryption", "v1", NextYear);

        var certificates = Read(vault);

        Assert.Equal(["CN=signing-v1", "CN=signing-v2"], certificates.Signing.Select(c => c.Subject).Order());
        Assert.Equal(["CN=encryption-v1"], certificates.Encryption.Select(c => c.Subject));
        Assert.All(certificates.Signing.Concat(certificates.Encryption), c => Assert.True(c.HasPrivateKey));
    }

    [Fact]
    public void A_certificate_without_a_valid_version_is_named_in_the_error()
    {
        using var vault = new FakeVault();
        vault.Add("signing", "v1", NextYear);
        vault.Add("encryption", "old", Now.AddDays(-1));

        var exception = Assert.Throws<InvalidOperationException>(() => Read(vault));

        Assert.Contains("'encryption'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_version_only_reads_until_every_instance_can_have_loaded_it()
    {
        using var vault = new FakeVault();
        vault.Add("signing", "v1", NextYear, created: Now.AddYears(-1));
        vault.Add("signing", "v2", NextYear.AddYears(1), created: Now - MakesTokensAfter);
        vault.Add("signing", "v3", NextYear.AddYears(2), created: Now - MakesTokensAfter + TimeSpan.FromSeconds(1));
        vault.Add("encryption", "v1", NextYear, created: Now.AddYears(-1));
        vault.Add("encryption", "v2", NextYear.AddYears(1), created: Now.AddDays(-1));

        var certificates = Read(vault);

        Assert.Equal(3, certificates.Signing.Count);
        Assert.Equal(2, certificates.Encryption.Count);
        Assert.Equal(["CN=signing-v3", "CN=encryption-v2"], certificates.OnlyReading.Select(c => c.Subject));
    }

    [Fact]
    public void When_every_version_is_new_the_oldest_makes_tokens()
    {
        using var vault = new FakeVault();
        vault.Add("signing", "v1", NextYear, created: Now.AddDays(-2));
        vault.Add("signing", "v2", NextYear.AddYears(1), created: Now.AddDays(-1));
        vault.Add("encryption", "v1", NextYear, created: Now);

        var certificates = Read(vault);

        Assert.Equal(["CN=signing-v2"], certificates.OnlyReading.Select(c => c.Subject));
    }

    private static AuthorizationServerCertificates Read(FakeVault vault)
    {
        var server = new AuthorizationServerModuleBuilder();
        using var transport = new HttpClientTransport(vault);
        server.UseKeyVaultCertificates(
            FakeVault.Address,
            DelegatedTokenCredential.Create((_, _) => new AccessToken("token", DateTimeOffset.MaxValue)),
            "signing",
            "encryption",
            MakesTokensAfter,
            new CertificateClientOptions { Transport = transport });
        using var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new FakeTimeProvider(Now))
            .BuildServiceProvider();
        return server.Certificates!(services);
    }

    // The three calls of the Key Vault REST API behind "download every version".
    private sealed class FakeVault : HttpMessageHandler
    {
        public static readonly Uri Address = new("https://test.vault.azure.net/");

        private readonly List<Entry> _entries = [];

        public void Add(
            string name,
            string version,
            DateTimeOffset expires,
            bool isEnabled = true,
            DateTimeOffset? created = null)
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest(
                $"CN={name}-{version}",
                key,
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(Now.AddYears(-1), expires);
            _entries.Add(
                new Entry(
                    name,
                    version,
                    expires,
                    created ?? Now.AddYears(-1),
                    isEnabled,
                    Convert.ToBase64String(certificate.RawData),
                    Convert.ToBase64String(certificate.Export(X509ContentType.Pfx))));
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
            object body = path is ["certificates", _, "versions"]
                ? new { value = _entries.Where(entry => entry.Name == path[1]).Select(Properties) }
                : Content(path[0], _entries.Single(entry => entry.Name == path[1] && entry.Version == path[2]));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            };
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(Send(request, cancellationToken));

        private static object Properties(Entry entry) => new
        {
            id = $"{Address}certificates/{entry.Name}/{entry.Version}",
            attributes = new
            {
                enabled = entry.IsEnabled,
                exp = entry.Expires.ToUnixTimeSeconds(),
                created = entry.Created.ToUnixTimeSeconds(),
            },
        };

        private static object Content(string kind, Entry entry) => kind == "secrets"
            ? new
            {
                id = $"{Address}secrets/{entry.Name}/{entry.Version}",
                value = entry.Pfx,
                contentType = "application/x-pkcs12",
            }
            : new
            {
                id = $"{Address}certificates/{entry.Name}/{entry.Version}",
                sid = $"{Address}secrets/{entry.Name}/{entry.Version}",
                cer = entry.Cer,
                attributes = new { enabled = entry.IsEnabled, exp = entry.Expires.ToUnixTimeSeconds() },
            };

        private sealed record Entry(
            string Name,
            string Version,
            DateTimeOffset Expires,
            DateTimeOffset Created,
            bool IsEnabled,
            string Cer,
            string Pfx
        );
    }
}
