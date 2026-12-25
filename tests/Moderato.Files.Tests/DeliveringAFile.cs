using Moderato.Files.Abstractions;
using Moderato.Files.Tests.Fixtures;

namespace Moderato.Files.Tests;

public sealed class DeliveringAFile
{
    private static readonly FileDownloadHeaders Plan = new("plan.pdf", "application/pdf");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Gives_the_content_when_the_container_streams()
    {
        using var host = new ShopHost();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var path = await WriteAsync(storage);

        var download = await storage.DownloadAsync("documents", path, Plan, Cancellation);

        Assert.Equal("3 bytes", Describe(download));
    }

    [Fact]
    public async Task Gives_nothing_when_the_file_is_not_there()
    {
        using var host = new ShopHost();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);

        var path = storage.CreatePath("floorplans", Guid.NewGuid());

        var download = await storage.DownloadAsync("documents", path, Plan, Cancellation);

        Assert.Equal("missing", Describe(download));
    }

    [Fact]
    public async Task Gives_a_link_that_expires_when_the_container_redirects()
    {
        using var host = Redirecting();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var path = await WriteAsync(storage);

        var download = await storage.DownloadAsync("documents", path, Plan, Cancellation);

        Assert.Equal(
            $"https://storage.example/documents/{path}?signed until {host.Time.GetUtcNow().AddSeconds(30):O}",
            Describe(download));
        Assert.Equal("application/pdf", host.Store.LastLink?.ContentType);
    }

    [Theory]
    [InlineData("plan.pdf", "attachment; filename=\"plan.pdf\"; filename*=utf-8''plan.pdf")]
    [InlineData("plané.pdf", "attachment; filename=\"plan_.pdf\"; filename*=utf-8''plan%C3%A9.pdf")]
    [InlineData("a\"\r\nb.pdf", "attachment; filename=\"a___b.pdf\"; filename*=utf-8''a%22%0D%0Ab.pdf")]
    public async Task A_link_always_downloads_under_the_file_name(string fileName, string expected)
    {
        using var host = Redirecting();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var path = await WriteAsync(storage);

        await storage.DownloadAsync("documents", path, Plan with { FileName = fileName }, Cancellation);

        Assert.Equal(expected, host.Store.LastLink?.ContentDisposition);
    }

    [Fact]
    public async Task The_server_itself_always_reads_the_content()
    {
        using var host = Redirecting();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var path = await WriteAsync(storage);

        var content = await storage.OpenReadAsync("documents", path, Cancellation);

        Assert.Equal(3, content?.Length);
    }

    [Fact]
    public async Task A_container_the_host_does_not_know_names_the_setting()
    {
        using var host = new ShopHost();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var path = storage.CreatePath("floorplans", Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => storage.OpenReadAsync("invoices", path, Cancellation));

        Assert.Contains("add Moderato:Files:Containers:invoices", exception.Message, StringComparison.Ordinal);
    }

    private static string Describe(FileDownload download) => download switch
    {
        FileContent content => $"{content.Length} bytes",
        FileRedirect redirect => $"{redirect.Location} until {redirect.ExpiresAt:O}",
        FileMissing => "missing",
    };

    private static ShopHost Redirecting() => new(settings:
    [
        ("Containers:documents:Delivery", "Redirect"),
        ("DownloadLinkLifetime", "00:00:30"),
    ]);

    private static async Task<FilePath> WriteAsync(IFileStorage storage)
    {
        var path = storage.CreatePath("floorplans", Guid.NewGuid());
        await storage.WriteAsync("documents", path, new MemoryStream([1, 2, 3]), Cancellation);
        return path;
    }
}
