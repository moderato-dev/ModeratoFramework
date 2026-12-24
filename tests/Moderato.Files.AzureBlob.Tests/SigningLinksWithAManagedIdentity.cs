using System.Net;
using System.Text;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.Files.AzureBlob.Tests;

public sealed class SigningLinksWithAManagedIdentity : IDisposable
{
    private readonly DelegationKeyEndpoint _azure = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
    private readonly HttpClient _client;
    private readonly AzureBlobStore _store;

    public SigningLinksWithAManagedIdentity()
    {
        _client = new HttpClient(_azure);
        var options = new ServiceCollection()
            .Configure<AzureBlobOptions>(o => o.ServiceUri = new Uri("https://stshopprd.blob.core.windows.net"))
            .BuildServiceProvider()
            .GetRequiredService<IOptionsMonitor<AzureBlobOptions>>();
        _store = new AzureBlobStore(
            new AzureBlobAccounts(
                options,
                new ConfigurationBuilder().Build(),
                new FixedCredential(),
                new BlobClientOptions { Transport = new HttpClientTransport(_client) }),
            _time);
    }

    public void Dispose()
    {
        _client.Dispose();
        _azure.Dispose();
    }

    [Fact]
    public async Task Asks_Azure_for_one_key_and_signs_every_link_with_it_until_it_is_too_old()
    {
        var first = await LinkAsync();
        await LinkAsync();

        Assert.Contains("skoid=11111111-1111-1111-1111-111111111111", first.Query, StringComparison.Ordinal);
        Assert.Contains("sp=r&", first.Query, StringComparison.Ordinal);
        Assert.Equal(1, _azure.Requests);

        _time.Advance(TimeSpan.FromHours(4));
        await LinkAsync();

        Assert.Equal(2, _azure.Requests);
    }

    private Task<Uri> LinkAsync() => _store.CreateDownloadLinkAsync(
        new BlobLocation(new BlobContainer(null, "documents"), "floorplans/1"),
        new DownloadLink("attachment", "application/pdf", _time.GetUtcNow().AddMinutes(1)),
        TestContext.Current.CancellationToken);

    private sealed class DelegationKeyEndpoint : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var expiry = body.Split("<Expiry>")[1].Split("</Expiry>")[0];
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "<UserDelegationKey><SignedOid>11111111-1111-1111-1111-111111111111</SignedOid>"
                    + "<SignedTid>22222222-2222-2222-2222-222222222222</SignedTid>"
                    + $"<SignedStart>2026-12-24T09:00:00Z</SignedStart><SignedExpiry>{expiry}</SignedExpiry>"
                    + "<SignedService>b</SignedService><SignedVersion>2024-11-04</SignedVersion>"
                    + "<Value>c2VjcmV0</Value></UserDelegationKey>",
                    Encoding.UTF8,
                    "application/xml"),
            };
        }
    }

    private sealed class FixedCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("token", DateTimeOffset.MaxValue);

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
