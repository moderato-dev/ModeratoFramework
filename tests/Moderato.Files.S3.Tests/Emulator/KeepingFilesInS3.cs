using Amazon.Runtime;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Hosting;
using Moderato.Files.Contract;

namespace Moderato.Files.S3.Tests.Emulator;

public sealed class RustFs : IAsyncLifetime
{
    public const string AccessKey = "moderato-test";
    public const string SecretKey = "moderato-test-secret";

    private const ushort Port = 9000;

    private readonly IContainer _container = new ContainerBuilder("rustfs/rustfs:1.0.7")
        .WithEnvironment("RUSTFS_ACCESS_KEY", AccessKey)
        .WithEnvironment("RUSTFS_SECRET_KEY", SecretKey)
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(
            Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(Port).ForPath("/health")))
        .Build();

    public string Address => $"http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}";

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[Trait("Category", "storage")]
public sealed class KeepingFilesInS3(
    RustFs storage
) : BlobStoreWithLinksContract,
    IClassFixture<RustFs>,
    IDisposable
{
    private readonly IHost _host = FilesHost.With(
        files => files.UseS3(
            options => options.Credentials = new BasicAWSCredentials(RustFs.AccessKey, RustFs.SecretKey)),
        ("Moderato:Files:S3:ServiceUrl", storage.Address),
        ("Moderato:Files:S3:Region", "us-east-1"),
        ("Moderato:Files:S3:IsPathStyle", "true"));

    protected override IBlobStore Store => _host.Store();

    public void Dispose() => _host.Dispose();
}
