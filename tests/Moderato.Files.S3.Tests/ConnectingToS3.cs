using Amazon.Runtime;
using Microsoft.Extensions.Options;
using Moderato.Files.Contract;

namespace Moderato.Files.S3.Tests;

public sealed class ConnectingToS3
{
    private static readonly BlobLocation Floorplan = new(new BlobContainer(null, "shop-documents"), "floorplans/1");

    private static readonly DownloadLink Link = new(
        "attachment",
        "application/pdf",
#pragma warning disable MOD0302 // The SDK counts the lifetime of a link from the real clock.
        TimeProvider.System.GetUtcNow().AddMinutes(1));
#pragma warning restore MOD0302

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Needs_a_region_or_an_address()
    {
        using var host = FilesHost.With(files => files.UseS3());

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.Store().CreateDownloadLinkAsync(Floorplan, Link, Cancellation));

        Assert.Contains("set Region (AWS) or ServiceUrl", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Region", "eu-west-1", "https://shop-documents.s3.eu-west-1.amazonaws.com/floorplans/1")]
    [InlineData("ServiceUrl", "https://storage.example.com", "https://shop-documents.storage.example.com/floorplans/1")]
    public async Task A_link_points_at_the_configured_storage(string setting, string value, string expected)
    {
        using var host = FilesHost.With(
            files => files.UseS3(options => options.Credentials = new BasicAWSCredentials("key", "secret")),
            ($"Moderato:Files:S3:{setting}", value));

        var location = await host.Store().CreateDownloadLinkAsync(Floorplan, Link, Cancellation);

        Assert.Equal(expected, location.GetLeftPart(UriPartial.Path));
        var expires = System.Web.HttpUtility.ParseQueryString(location.Query)["X-Amz-Expires"];
        Assert.InRange(int.Parse(expires!, System.Globalization.CultureInfo.InvariantCulture), 1, 60);
    }
}
