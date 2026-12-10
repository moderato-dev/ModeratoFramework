using DotNet.Testcontainers.Configurations;
using Testcontainers.MsSql;

namespace Moderato.Testing.Integration;

/// <summary>Starts SQL Server through Testcontainers: the same major version as the devcontainer image (ADR-0017).</summary>
internal sealed class TestcontainersSqlServer : ISqlServerContainers
{
    /// <summary>The SQL Server image; matches the SQL Server 2025 installed in the devcontainer.</summary>
    public const string Image = "mcr.microsoft.com/mssql/server:2025-latest";

    /// <summary>Testcontainers pings the configured endpoints once per process; no endpoint means no daemon answered.</summary>
    /// <returns><see langword="true"/> when a Docker endpoint answered.</returns>
    public bool IsDockerAvailable() => TestcontainersSettings.OS.DockerEndpointAuthConfig is not null;

    /// <inheritdoc/>
    public async Task<IRunningSqlServer> StartAsync(CancellationToken cancellationToken)
    {
        var container = new MsSqlBuilder(Image).Build();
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

    private sealed class Running(MsSqlContainer container) : IRunningSqlServer
    {
        public string ConnectionString { get; } = container.GetConnectionString();

        public ValueTask DisposeAsync() => container.DisposeAsync();
    }
}
