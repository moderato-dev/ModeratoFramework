using Docker.DotNet.Models;
using DotNet.Testcontainers.Configurations;
using Testcontainers.MsSql;

namespace Moderato.Testing.Integration;

internal sealed class TestcontainersSqlServer : ISqlServerContainers
{
    // The same major version as the devcontainer (ADR-0017).
    public const string Image = "mcr.microsoft.com/mssql/server:2025-latest";

    // Without a limit SQL Server claims 80 % of the host's memory and starves parallel builds; 2 GiB is its minimum.
    public const long MemoryLimitBytes = 2L * 1024 * 1024 * 1024;

    public bool IsDockerAvailable() => TestcontainersSettings.OS.DockerEndpointAuthConfig is not null;

    public async Task<IRunningSqlServer> StartAsync(CancellationToken cancellationToken)
    {
        var container = new MsSqlBuilder(Image)
            .WithCreateParameterModifier(parameters =>
            {
                parameters.HostConfig ??= new HostConfig();
                parameters.HostConfig.Memory = MemoryLimitBytes;
            })
            .Build();
        try
        {
            await container.StartAsync(cancellationToken).ConfigureAwait(false);
            return new Running(container);
        }
        catch
        {
            await container.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private sealed class Running(
        MsSqlContainer container
    ) : IRunningSqlServer
    {
        public string ConnectionString { get; } = container.GetConnectionString();

        public ValueTask DisposeAsync() => container.DisposeAsync();
    }
}
