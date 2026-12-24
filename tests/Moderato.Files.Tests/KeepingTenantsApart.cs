using Moderato.Files.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files.Tests;

public sealed class KeepingTenantsApart
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tenants_on_the_shared_database_share_a_container_with_a_folder_each()
    {
        using var host = new ShopHost();

        await WriteAsync(host, ShopHost.Acme);
        await WriteAsync(host, ShopHost.Globex);

        Assert.All(host.Store.Blobs.Keys, blob => Assert.Equal(new BlobContainer(null, "documents"), blob.Container));
        Assert.Equal(
            [TestTenants.Acme, TestTenants.Globex],
            host.Store.Blobs.Keys.Select(blob => blob.Key.Split('/')[0]).Order());
    }

    [Fact]
    public async Task A_tenant_with_its_own_database_has_its_own_container_and_account()
    {
        using var host = new ShopHost(configure: files => files.UseTenantIsolation<GlobexHasItsOwnDatabase>());

        await WriteAsync(host, ShopHost.Acme);
        await WriteAsync(host, ShopHost.Globex);

        Assert.Equal(
            [new BlobContainer(null, "documents"), GlobexDocuments],
            host.Store.Blobs.Keys.Select(blob => blob.Container));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_path_of_another_tenant_is_refused_for_every_operation(bool isHostScope)
    {
        using var host = new ShopHost();
        var path = await WriteAsync(host, ShopHost.Acme);
        var other = host.InScopeOf<IFileStorage>(isHostScope ? null : ShopHost.Globex);

        await RefusedAsync(() => other.OpenReadAsync("documents", path, Cancellation));
        await RefusedAsync(() => other.DownloadAsync("documents", path, new("a.pdf", "application/pdf"), Cancellation));
        await RefusedAsync(() => other.WriteAsync("documents", path, Stream.Null, Cancellation));
        await RefusedAsync(() => other.DeleteAsync("documents", path, Cancellation));
        Assert.Single(host.Store.Blobs);
    }

    [Fact]
    public async Task A_list_holds_only_the_files_of_the_tenant_in_that_folder()
    {
        using var host = new ShopHost();
        var path = await WriteAsync(host, ShopHost.Acme);
        await WriteAsync(host, ShopHost.Globex);

        var files = host.InScopeOf<IFileStorage>(ShopHost.Acme);
        var listed = await files.ListAsync("documents", "floorplans", Cancellation).ToListAsync(Cancellation);

        Assert.Equal(path, Assert.Single(listed).Path);
        Assert.Empty(await files.ListAsync("documents", "contracts", Cancellation).ToListAsync(Cancellation));
    }

    internal static BlobContainer GlobexDocuments { get; } =
        new("globex", "documents-" + TestTenants.Globex.Replace("-", "", StringComparison.Ordinal));

    private static async Task RefusedAsync(Func<Task> operation)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(operation);
        Assert.Contains("files never cross tenants", exception.Message, StringComparison.Ordinal);
    }

    private static async Task<FilePath> WriteAsync(ShopHost host, TenantId tenant)
    {
        var storage = host.InScopeOf<IFileStorage>(tenant);
        var path = storage.CreatePath("floorplans", Guid.NewGuid());
        await storage.WriteAsync("documents", path, new MemoryStream([1, 2, 3]), Cancellation);
        return path;
    }
}
