using System.Net;
using System.Text;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moderato.Files.Contract;

namespace Moderato.Files.AzureBlob.Tests;

public sealed class ScanningWithDefender : IDisposable
{
    private readonly TagsEndpoint _azure = new();
    private readonly HttpClient _client;

    public ScanningWithDefender() => _client = new HttpClient(_azure);

    [Theory]
    [InlineData("Malware Scanning scan result", "No threats found", typeof(ScanClean))]
    [InlineData("Malware scanning scan result", "No threats found", typeof(ScanClean))]
    [InlineData("Malware Scanning scan result", "Malicious", typeof(ScanThreat))]
    [InlineData("Malware Scanning scan result", "Error", typeof(ScanFailure))]
    [InlineData("Malware Scanning scan result", "Not scanned", typeof(ScanFailure))]
    [InlineData("project", "No threats found", typeof(ScanWaiting))]
    public async Task The_tag_of_Defender_is_the_answer(string key, string value, Type expected)
    {
        _azure.Tags = $"<Tag><Key>{key}</Key><Value>{value}</Value></Tag>";

        var result = await ScanAsync();

        Assert.Equal(expected, result.Value?.GetType());
        Assert.Equal("/uploads/floorplans/1", _azure.Path);
    }

    [Fact]
    public async Task Without_a_tag_the_scan_still_runs() =>
        Assert.True(await ScanAsync() is ScanWaiting);

    [Fact]
    public void It_scans_only_files_in_Azure()
    {
        using var host = FilesHost.With(
            files => files.UseAdapter("Other", _ => { }).UseDefenderForStorage());

        var exception = Assert.Throws<InvalidOperationException>(
            () => host.Services.GetRequiredService<IFileScanner>());

        Assert.Contains("UseAzureBlob()", exception.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _client.Dispose();
        _azure.Dispose();
    }

    private Task<FileScanResult> ScanAsync()
    {
        var options = new ServiceCollection()
            .Configure<AzureBlobOptions>(o =>
            {
                o.ServiceUri = new Uri("https://stshopprd.blob.core.windows.net");
                o.Credential = new FixedCredential();
            })
            .BuildServiceProvider()
            .GetRequiredService<IOptionsMonitor<AzureBlobOptions>>();
        var accounts = new AzureBlobAccounts(
            options,
            new ConfigurationBuilder().Build(),
            hostCredential: null,
            new BlobClientOptions { Transport = new HttpClientTransport(_client) });
        return new DefenderFileScanner(accounts).ScanAsync(
            new ScannedFile(
                new AzureBlobStore(accounts, new FakeTimeProvider()),
                new BlobLocation(new BlobContainer(null, "uploads"), "floorplans/1"),
                1,
                default),
            TestContext.Current.CancellationToken);
    }

    private sealed class TagsEndpoint : HttpMessageHandler
    {
        public string Tags { get; set; } = string.Empty;

        public string? Path { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            Assert.Contains("comp=tags", request.RequestUri.Query, StringComparison.Ordinal);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $"<Tags><TagSet>{Tags}</TagSet></Tags>",
                    Encoding.UTF8,
                    "application/xml"),
            });
        }
    }
}
