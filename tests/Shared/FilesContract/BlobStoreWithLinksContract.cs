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

    [Fact]
    public async Task An_upload_link_accepts_the_file_with_the_headers_it_names()
    {
        var blob = await NewBlobAsync();
#pragma warning disable MOD0302 // The storage checks the link on its own, real clock.
        var link = new UploadLink("application/pdf", 9, TimeProvider.System.GetUtcNow().AddMinutes(5));
#pragma warning restore MOD0302

        var signed = await Store.CreateUploadLinkAsync(blob, link, Cancellation);

        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, signed.Location);
        request.Content = new ByteArrayContent("floorplan"u8.ToArray());
        foreach (var (name, value) in signed.Headers)
        {
            if (!request.Headers.TryAddWithoutValidation(name, value))
                request.Content.Headers.TryAddWithoutValidation(name, value);
        }

        using var response = await client.SendAsync(request, Cancellation);
        response.EnsureSuccessStatusCode();
        var content = await Store.OpenReadAsync(blob, Cancellation);
        Assert.NotNull(content);
        await using var stream = content.Stream;
        Assert.Equal(9, content.Length);
    }
}
