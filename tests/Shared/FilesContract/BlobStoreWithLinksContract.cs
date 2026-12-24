namespace Moderato.Files.Contract;

public abstract class BlobStoreWithLinksContract : BlobStoreContract
{
    [Fact]
    public async Task A_download_link_gives_the_file_as_a_named_attachment_without_signing_in()
    {
        var blob = await NewBlobAsync();
        await Store.WriteAsync(blob, Bytes("floorplan"), Cancellation);
        var link = new DownloadLink(
            "attachment; filename=\"plan.pdf\"",
            "application/pdf",
#pragma warning disable MOD0302 // The storage checks the link on its own, real clock.
            TimeProvider.System.GetUtcNow().AddMinutes(5));
#pragma warning restore MOD0302

        var location = await Store.CreateDownloadLinkAsync(blob, link, Cancellation);

        using var client = new HttpClient();
        using var response = await client.GetAsync(location, Cancellation);
        Assert.Equal("floorplan", await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment; filename=\"plan.pdf\"", response.Content.Headers.ContentDisposition?.ToString());
        using var unsigned = await client.GetAsync(new Uri(location.GetLeftPart(UriPartial.Path)), Cancellation);
        Assert.False(unsigned.IsSuccessStatusCode);
    }
}
