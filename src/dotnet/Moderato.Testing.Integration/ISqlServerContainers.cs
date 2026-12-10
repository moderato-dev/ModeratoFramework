namespace Moderato.Testing.Integration;

/// <summary>The Docker side of the resolution: a seam so the order can be tested without a daemon.</summary>
internal interface ISqlServerContainers
{
    /// <summary>Whether a Docker daemon answers.</summary>
    /// <returns><see langword="true"/> when containers can be started.</returns>
    bool IsDockerAvailable();

    /// <summary>Starts a SQL Server container and waits until it accepts connections.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The running server; disposing it removes the container.</returns>
    Task<IRunningSqlServer> StartAsync(CancellationToken cancellationToken);
}
