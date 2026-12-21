using Docker.DotNet.Models;
using DotNet.Testcontainers.Configurations;
using Testcontainers.MsSql;

namespace Moderato.Testing.Integration;

/// <summary>
/// Starts SQL Server through Testcontainers: the same major version as the devcontainer image (ADR-0017).
/// </summary>
internal sealed class TestcontainersSqlServer : ISqlServerContainers
{
    /// <summary>The SQL Server image; matches the SQL Server 2025 installed in the devcontainer.</summary>
    public const string Image = "mcr.microsoft.com/mssql/server:2025-latest";

    /// <summary>
    /// The container's memory limit: SQL Server sizes itself to 80 % of what it sees, so without a limit it claims the
    /// host's memory and starves parallel builds; 2 GiB is SQL Server's minimum (below ≈ 1 GiB it does not get ready at
    /// all).
    /// </summary>
    public const long MemoryLimitBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// Testcontainers pings the configured endpoints once per process; no endpoint means no daemon answered.
    /// </summary>
    /// <returns><see langword="true"/> when a Docker endpoint answered.</returns>
    public bool IsDockerAvailable() => TestcontainersSettings.OS.DockerEndpointAuthConfig is not null;

    /// <inheritdoc/>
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
