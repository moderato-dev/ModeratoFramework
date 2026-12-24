using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Hosting;
using Moderato.Files.Contract;

namespace Moderato.Files.AzureBlob.Tests.Emulator;

public sealed class Azurite : IAsyncLifetime
{
    private const ushort Port = 10000;

    private readonly IContainer _container = new ContainerBuilder("mcr.microsoft.com/azure-storage/azurite:3.35.0")
        .WithCommand("azurite-blob", "--blobHost", "0.0.0.0", "--skipApiVersionCheck", "--inMemoryPersistence")
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(Port))
        .Build();

    public string ConnectionString =>
        ConnectingToAStorageAccount.EmulatorAccount
        + $"BlobEndpoint=http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}/devstoreaccount1;";

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[Trait("Category", "storage")]
public sealed class KeepingFilesInAzureBlobStorage(
    Azurite azurite
) : BlobStoreWithLinksContract,
    IClassFixture<Azurite>,
    IDisposable
{
    private readonly IHost _host = FilesHost.With(
        files => files.UseAzureBlob(),
        ("Moderato:Files:AzureBlob:ConnectionStringName", "files"),
        ("ConnectionStrings:files", azurite.ConnectionString));

    protected override IBlobStore Store => _host.Store();

    public void Dispose() => _host.Dispose();
}
