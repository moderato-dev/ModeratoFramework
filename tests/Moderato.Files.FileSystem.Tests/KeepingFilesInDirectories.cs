using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Files.Contract;

namespace Moderato.Files.FileSystem.Tests;

public sealed class KeepingFilesInDirectories : BlobStoreContract, IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("moderato-files-").FullName;
    private readonly IHost _host;

    public KeepingFilesInDirectories()
    {
        _host = FilesHost.With(
            files => files.UseFileSystem(),
            ("Moderato:Files:FileSystem:RootPath", Path.Combine(_root, "default")),
            ("Moderato:Files:FileSystem:Accounts:acme:RootPath", Path.Combine(_root, "acme")));
    }

    protected override IBlobStore Store => _host.Store();

    public void Dispose()
    {
        _host.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_named_account_has_its_own_root()
    {
        await Store.CreateContainerAsync(new BlobContainer("acme", "documents"), Cancellation);

        Assert.True(Directory.Exists(Path.Combine(_root, "acme", "documents")));
        Assert.False(await Store.ContainerExistsAsync(new BlobContainer(null, "documents"), Cancellation));
    }

    [Fact]
    public async Task An_upload_that_breaks_off_leaves_nothing_behind()
    {
        var container = new BlobContainer(null, "documents");
        await Store.CreateContainerAsync(container, Cancellation);

        await Assert.ThrowsAsync<IOException>(() => Store.WriteAsync(
            new BlobLocation(container, "floorplans/1"),
            new UploadStream(new byte[10], failsAt: 5),
            Cancellation));

        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_key_never_leaves_its_container()
    {
        var container = new BlobContainer(null, "documents");
        await Store.CreateContainerAsync(container, Cancellation);

        await Assert.ThrowsAsync<ArgumentException>(
            () => Store.OpenReadAsync(new BlobLocation(container, "../documents-of-another/1"), Cancellation));
    }

    [Fact]
    public async Task An_account_without_a_root_names_the_missing_setting()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => Store.ContainerExistsAsync(new BlobContainer("globex", "documents"), Cancellation));

        Assert.Contains(
            "Moderato:Files:FileSystem:Accounts:globex:RootPath is not set",
            exception.Message,
            StringComparison.Ordinal);
    }
}
