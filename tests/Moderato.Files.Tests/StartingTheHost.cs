using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Files.Tests.Fixtures;

namespace Moderato.Files.Tests;

public sealed class StartingTheHost
{
    private static readonly BlobContainer Documents = new(null, "documents");

    [Theory]
    [InlineData("ContainerCreation", null, "Moderato:Files:ContainerCreation is not set")]
    [InlineData("ContainerCreation", "7", "Moderato:Files:ContainerCreation is not set")]
    [InlineData("Containers:documents:Delivery", null, "Moderato:Files:Containers:documents:Delivery is not set")]
    [InlineData("Containers:documents:StorageName", "Shop_Documents", "'Shop_Documents' is not a container name")]
    [InlineData("DownloadLinkLifetime", "02:00:00", "use 1 second to 1 hour")]
    public async Task Fails_without_a_valid_choice(string setting, string? value, string expected)
    {
        using var host = new ShopHost(settings: [(setting, value)]);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(host.StartAsync);

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.Empty(host.Store.Containers);
    }

    [Fact]
    public async Task Fails_when_a_container_is_missing_and_the_infrastructure_creates_them()
    {
        using var host = new ShopHost(settings:
        [
            ("ContainerCreation", "Check"),
            ("Containers:documents:StorageName", "shop-documents"),
        ]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(host.StartAsync);

        Assert.Contains("Missing file containers: 'shop-documents'", exception.Message, StringComparison.Ordinal);
        Assert.Empty(host.Store.Containers);
    }

    [Fact]
    public async Task Succeeds_when_the_infrastructure_created_every_container()
    {
        using var host = new ShopHost(settings: [("ContainerCreation", "Check")]);
        host.Store.Containers.Add(Documents);

        await host.StartAsync();
    }

    [Fact]
    public async Task Creates_the_shared_containers_and_those_of_tenants_with_their_own_database()
    {
        using var host = new ShopHost(configure: files => files.UseTenantIsolation<GlobexHasItsOwnDatabase>());

        await host.StartAsync();

        Assert.Equivalent(
            new[] { Documents, KeepingTenantsApart.GlobexDocuments },
            host.Store.Containers,
            strict: true);
    }

    [Fact]
    public async Task A_new_tenant_gets_its_containers_from_the_step_that_creates_it()
    {
        using var host = new ShopHost(
            configure: files => files.UseTenantIsolation<GlobexHasItsOwnDatabase>(),
            settings: [("ContainerCreation", "Check")]);
        var containers = host.InScopeOf<IFileContainers>(null);

        await containers.CreateForTenantAsync(ShopHost.Acme, TestContext.Current.CancellationToken);
        await containers.CreateForTenantAsync(ShopHost.Globex, TestContext.Current.CancellationToken);

        Assert.Equal([KeepingTenantsApart.GlobexDocuments], host.Store.Containers);
    }

    [Fact]
    public async Task Fails_when_a_storage_name_leaves_no_room_for_the_tenant()
    {
        using var host = new ShopHost(
            configure: files => files.UseTenantIsolation<GlobexHasItsOwnDatabase>(),
            settings: [("Containers:documents:StorageName", new string('d', 31))]);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(host.StartAsync);

        Assert.Contains("use at most 30 characters", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_when_a_container_redirects_but_the_storage_has_no_links()
    {
        using var host = new ShopHost(
            new InMemoryBlobStore { CanCreateDownloadLinks = false },
            settings: [("Containers:documents:Delivery", "Redirect")]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(host.StartAsync);

        Assert.Contains("'documents' cannot be Redirect; choose Stream", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Needs_exactly_one_adapter()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        Assert.Throws<InvalidOperationException>(() => builder.AddModeratoFiles(_ => { }));
        Assert.Throws<InvalidOperationException>(
            () => builder.AddModeratoFiles(files => files.UseAdapter("A", _ => { }).UseAdapter("B", _ => { })));
    }
}
