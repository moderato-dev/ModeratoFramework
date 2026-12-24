using Azure.Core;
using Microsoft.Extensions.Options;
using Moderato.Files.Contract;

namespace Moderato.Files.AzureBlob.Tests;

public sealed class ConnectingToAStorageAccount
{
    // The public, documented account of the storage emulator.
    internal const string EmulatorAccount =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey="
        + "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;";

    private static readonly BlobContainer Documents = new(null, "documents");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, null)]
    [InlineData("https://stshopprd.blob.core.windows.net", "files")]
    public async Task Needs_exactly_one_of_an_address_and_a_connection_string(string? address, string? connection)
    {
        using var host = FilesHost.With(
            files => files.UseAzureBlob(),
            ("Moderato:Files:AzureBlob:ServiceUri", address),
            ("Moderato:Files:AzureBlob:ConnectionStringName", connection));

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.Store().ContainerExistsAsync(Documents, Cancellation));

        Assert.Contains("set exactly one of ServiceUri", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_address_needs_a_credential()
    {
        using var host = FilesHost.With(
            files => files.UseAzureBlob(),
            ("Moderato:Files:AzureBlob:ServiceUri", "https://stshopprd.blob.core.windows.net"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.Store().ContainerExistsAsync(Documents, Cancellation));

        Assert.Contains("needs a TokenCredential", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_link_reads_one_file_of_the_named_account_until_it_expires()
    {
        using var host = FilesHost.With(
            files => files.UseAzureBlob(),
            ("Moderato:Files:AzureBlob:Accounts:acme:ConnectionStringName", "acme"),
            ("ConnectionStrings:acme", $"{EmulatorAccount}BlobEndpoint=https://stacme.example/;"));
        var blob = new BlobLocation(new BlobContainer("acme", "documents"), "floorplans/1");
        var link = new DownloadLink(
            "attachment",
            "application/pdf",
            new DateTimeOffset(2026, 12, 24, 9, 1, 0, TimeSpan.Zero));

        var location = await host.Store().CreateDownloadLinkAsync(blob, link, Cancellation);

        Assert.Equal("https://stacme.example/documents/floorplans/1", location.GetLeftPart(UriPartial.Path));
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        Assert.Equal("2026-12-24T09:01:00Z", query["se"]);
        Assert.Equal("r", query["sp"]);
        Assert.Equal("b", query["sr"]);
        Assert.Equal("https", query["spr"]);
    }

    [Fact]
    public async Task The_managed_identity_of_the_host_is_used_unless_the_options_hold_a_credential()
    {
        var credential = new RefusingCredential();
        using var host = FilesHost.With(
            files => files.UseAzureBlob(options => options.Credential = credential),
            ("Moderato:Files:AzureBlob:ServiceUri", "https://stshopprd.blob.core.windows.net"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => host.Store().ContainerExistsAsync(Documents, Cancellation));

        Assert.Equal(["https://storage.azure.com/.default"], credential.Scopes);
    }

    private sealed class RefusingCredential : TokenCredential
    {
        public string[] Scopes { get; private set; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scopes = requestContext.Scopes;
            throw new UnauthorizedAccessException();
        }

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
