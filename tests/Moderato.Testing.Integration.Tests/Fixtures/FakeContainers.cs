namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>
/// Stands in for the Docker daemon and Testcontainers: no Docker needed to test the resolution order.
/// </summary>
internal sealed class FakeContainers(
    bool isDockerAvailable,
    int failedStarts = 0
) : ISqlServerContainers
{
    public const string ContainerConnectionString = "Server=127.0.0.1,49153;User "
        + "ID=sa;Password=Container1!;TrustServerCertificate=True";

    public int ProbeCount { get; private set; }

    public FakeRunningSqlServer? Started { get; private set; }

    public int StartAttempts { get; private set; }

    public bool IsDockerAvailable()
    {
        ProbeCount++;
        return isDockerAvailable;
    }

    public Task<IRunningSqlServer> StartAsync(CancellationToken cancellationToken)
    {
        StartAttempts++;
        if (StartAttempts <= failedStarts)
            throw new InvalidOperationException($"sqlservr exited at start (attempt {StartAttempts})");

        Started = new FakeRunningSqlServer();
        return Task.FromResult<IRunningSqlServer>(Started);
    }
}

internal sealed class FakeRunningSqlServer : IRunningSqlServer
{
    public string ConnectionString => FakeContainers.ContainerConnectionString;

    public bool IsDisposed { get; private set; }

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
